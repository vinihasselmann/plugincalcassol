using Cassol.Dimensionamento.Core.Vigas.Leitura;
using static Cassol.Dimensionamento.Core.Vigas.Leitura.AgrupadorVigas;

namespace Cassol.Dimensionamento.Core.Telhas;

// W2/W3 (docs/20, 2026-12-09) — leitura das telhas W (família CASSOL-PREO-Viga-W), apoios em vigas (qualquer tipologia), entradas
// editáveis por marca e plano de gravação (RW2: só troca o tipo, para um tipo W já existente no projeto). Sem Revit; testável.

/// <summary>Ponto em cm (coordenadas do modelo).</summary>
public readonly record struct PontoCm(double X, double Y, double Z);

/// <summary>Viga candidata a apoio de W: eixo (pontas em cm), cota do topo, largura, tipologia e marca.</summary>
public sealed record VigaApoioW
{
    public long Id { get; init; }
    public string Tipologia { get; init; } = "";    // L, T, I, R, J, U… (sufixo da família CASSOL-PREO-Viga-X)
    public string Marca { get; init; } = "";
    public PontoCm A { get; init; }
    public PontoCm B { get; init; }
    public double ZTopoCm { get; init; }
    public double BwCm { get; init; } = 40;
}

/// <summary>Viga em que uma ponta da W apoia. Lado = de que lado do eixo da viga fica a W (+1 / −1).</summary>
public sealed record ApoioW(long VigaId, string Tipologia, string Marca, int Lado, int Ponta);

/// <summary>Uma peça W lida no modelo.</summary>
public sealed record TelhaLidaW
{
    public long Id { get; init; }
    public string Marca { get; init; } = "";        // Marca de tipo
    public string NomeTipo { get; init; } = "";
    public long TipoId { get; init; }
    public double? ComprimentoCm { get; init; }     // PEÇA-Comprimento
    public double? LarguraCm { get; init; }         // SEÇÃO-Largura
    public PontoCm A { get; init; }
    public PontoCm B { get; init; }
    public double ZFundoCm { get; init; }
    public IReadOnlyList<ApoioW> Apoios { get; init; } = Array.Empty<ApoioW>();
    /// <summary>W37 / W53 / W53E pelo prefixo do nome do tipo ("" se não reconhece).</summary>
    public string Tipo => TipoDoNome(NomeTipo);

    public static string TipoDoNome(string nomeTipo)
    {
        var m = System.Text.RegularExpressions.Regex.Match(nomeTipo ?? "", @"^\s*(W\d+E?)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return m.Success ? m.Groups[1].Value.ToUpperInvariant() : "";
    }
}

/// <summary>Detecção geométrica dos apoios das W (a mesma regra da J — RCL3 — generalizada para qualquer viga).</summary>
public static class ApoiosTelhaW
{
    /// <summary>Uma ponta da W sobre o eixo da viga (distância ≤ bw/2 + tol, dentro do comprimento ± tol) e o fundo da W na cota do
    /// topo da viga (± tol). Cada ponta apoia no máximo numa viga (a mais próxima do eixo). W inclinada (2026-12-09): o fundo é
    /// avaliado em cada ponta = fundo mais baixo (bbox) + desnível do eixo naquela ponta — antes a cota única do fundo mais baixo
    /// descartava o apoio da ponta alta (ex.: 30.362, W em J a 1465 e em I a 1505).</summary>
    public static List<ApoioW> Detectar(PontoCm wa, PontoCm wb, double zFundoCm, IReadOnlyList<VigaApoioW> vigas, double tolCm = 30)
    {
        var r = new List<ApoioW>();
        for (int ponta = 0; ponta < 2; ponta++)
        {
            var p = ponta == 0 ? wa : wb;
            var outra = ponta == 0 ? wb : wa;
            double zPonta = zFundoCm + (p.Z - Math.Min(wa.Z, wb.Z));
            ApoioW? melhor = null;
            double dMelhor = double.MaxValue;
            foreach (var v in vigas)
            {
                if (Math.Abs(zPonta - v.ZTopoCm) > tolCm) continue;
                double dx = v.B.X - v.A.X, dy = v.B.Y - v.A.Y, comp = Math.Sqrt(dx * dx + dy * dy);
                if (comp < 1) continue;
                double ux = dx / comp, uy = dy / comp;
                double px = p.X - v.A.X, py = p.Y - v.A.Y;
                double s = px * ux + py * uy;
                double d = Math.Abs(px * uy - py * ux);
                if (s < -tolCm || s > comp + tolCm || d > v.BwCm / 2 + tolCm || d >= dMelhor) continue;
                double lado = (outra.X - v.A.X) * uy - (outra.Y - v.A.Y) * ux;
                melhor = new ApoioW(v.Id, v.Tipologia, v.Marca, lado >= 0 ? 1 : -1, ponta);
                dMelhor = d;
            }
            if (melhor is not null) r.Add(melhor);
        }
        return r;
    }
}

/// <summary>Grupo de W com a mesma Marca de tipo.</summary>
public sealed class GrupoTelhaW
{
    public required string Marca { get; init; }
    public string Rotulo => Marca.Length == 0 ? "(sem marca)" : Marca;
    public required IReadOnlyList<TelhaLidaW> Instancias { get; init; }
    public required IReadOnlyList<(double Cm, int N)> Histograma { get; init; }
    public double? VaoCm { get; init; }
    public string Tipo { get; init; } = "";          // W37/W53/W53E do tipo mais frequente
    public string NomeTipo { get; init; } = "";
    public long TipoId { get; init; }
    public required IReadOnlyList<string> Avisos { get; init; }
    /// <summary>Vigas de apoio (marca/tipologia distintas) com o nº de pontas de W apoiadas.</summary>
    public IReadOnlyList<(string Tipologia, string Marca, int Pontas)> Apoios =>
        Instancias.SelectMany(i => i.Apoios).GroupBy(a => (a.Tipologia, a.Marca))
                  .OrderBy(g => g.Key.Tipologia, StringComparer.Ordinal).ThenBy(g => g.Key.Marca, StringComparer.Ordinal)
                  .Select(g => (g.Key.Tipologia, g.Key.Marca, g.Count())).ToList();
    public string ApoiosTexto => Apoios.Count == 0 ? "nenhum apoio detectado"
        : string.Join(", ", Apoios.Select(a => $"{a.Tipologia} {(a.Marca.Length == 0 ? "(sem marca)" : a.Marca)} ×{a.Pontas}"));
}

/// <summary>Agrupamento das W por Marca de tipo: vão = moda de PEÇA-Comprimento (faixas de 10 cm, como as vigas); tipo = o mais frequente.</summary>
public static class AgrupadorTelhasW
{
    public static List<GrupoTelhaW> Agrupar(IEnumerable<TelhaLidaW> telhas) =>
        telhas.GroupBy(t => MarcaVazia(t.Marca) ? "" : t.Marca.Trim())
              .OrderBy(g => g.Key.Length == 0 ? 1 : 0).ThenBy(g => g.Key, StringComparer.Ordinal)
              .Select(g => Montar(g.Key, g.ToList())).ToList();

    private static GrupoTelhaW Montar(string marca, List<TelhaLidaW> inst)
    {
        var avisos = new List<string>();
        if (marca.Length == 0) avisos.Add($"{inst.Count} telha(s) W com Marca de tipo vazia ou \"0\" — preencha a marca no tipo");
        var porTipo = inst.GroupBy(t => (t.TipoId, t.NomeTipo)).OrderByDescending(g => g.Count())
                          .ThenBy(g => g.Key.NomeTipo, StringComparer.Ordinal).ToList();
        var tipo = porTipo[0].Key;
        if (porTipo.Count > 1)
            avisos.Add($"marca com {porTipo.Count} tipos ({string.Join(", ", porTipo.Select(t => $"{t.Key.NomeTipo} ×{t.Count()}"))}) — usando {tipo.NomeTipo}");
        string w = TelhaLidaW.TipoDoNome(tipo.NomeTipo);
        if (MotorTelhaW.Tabela(w) is null) avisos.Add($"tipo \"{tipo.NomeTipo}\": telha não reconhecida (W37/W53/W53E no início do nome) — escolha na janela");

        var comps = inst.Where(t => t.ComprimentoCm is > 0).Select(t => t.ComprimentoCm!.Value).ToList();
        double? vao = Moda(comps, out var hist, out var faixas);
        if (comps.Count < inst.Count) avisos.Add($"{inst.Count - comps.Count} telha(s) sem PEÇA-Comprimento");
        if (vao is null) avisos.Add("sem PEÇA-Comprimento — informar o vão na janela");
        if (hist.Count > 1)
            avisos.Add($"comprimentos diferentes: {string.Join("; ", faixas.Select(t => $"{t.N}× até {F(t.Cm)}"))} cm → vão {F(vao!.Value)} cm (moda)");
        int sem = inst.Count(t => t.Apoios.Count == 0), meia = inst.Count(t => t.Apoios.Count == 1);
        if (sem > 0) avisos.Add($"{sem} telha(s) sem apoio detectado em viga Cassol");
        if (meia > 0) avisos.Add($"{meia} telha(s) com apoio detectado só numa ponta");
        return new GrupoTelhaW
        {
            Marca = marca, Instancias = inst, Histograma = hist, VaoCm = vao, Tipo = w, NomeTipo = tipo.NomeTipo, TipoId = tipo.TipoId,
            Avisos = avisos,
        };
    }
}

/// <summary>Entradas editáveis de uma marca W (janela; RW1: cargas da planilha REAÇÃO editáveis; peso vazio = tabela).</summary>
public sealed record EntradasMarcaW
{
    public string Marca { get; init; } = "";
    public double VaoCm { get; init; }
    public string Tipo { get; init; } = "W37";
    public double? PesoW { get; init; }
    public double TelhaMet { get; init; } = 0.015;
    public double Iluminacao { get; init; } = 8;
    public double Dutos { get; init; } = 20;
    public double Sprinkler { get; init; } = 10;
    public double Forro { get; init; } = 20;
    public double Acidental { get; init; } = 25;
}

public static class EditorEntradasW
{
    public static IReadOnlyList<string> Tipos => MotorTelhaW.Tipos.Select(t => t.Tipo).ToList();

    public static EntradasMarcaW Inicial(GrupoTelhaW g)
    {
        var p = new EntradaW();
        return new EntradasMarcaW
        {
            Marca = g.Rotulo, VaoCm = Math.Round(g.VaoCm ?? 0, 2), Tipo = MotorTelhaW.Tabela(g.Tipo) is null ? "W37" : g.Tipo,
            TelhaMet = p.TelhaMet, Iluminacao = p.Iluminacao, Dutos = p.Dutos, Sprinkler = p.Sprinkler, Forro = p.Forro, Acidental = p.Acidental,
        };
    }

    public static List<string> Validar(EntradasMarcaW m)
    {
        var e = new List<string>();
        if (m.VaoCm <= 0) e.Add("informe o vão da telha");
        if (MotorTelhaW.Tabela(m.Tipo) is null) e.Add($"tipo \"{m.Tipo}\" inválido (W37, W53 ou W53E)");
        if (m.PesoW is <= 0) e.Add("peso da W precisa ser > 0 (vazio = tabela)");
        if (new[] { m.TelhaMet, m.Iluminacao, m.Dutos, m.Sprinkler, m.Forro, m.Acidental }.Any(x => x < 0)) e.Add("cargas negativas");
        return e;
    }

    public static EntradaW Entrada(EntradasMarcaW m) => new()
    {
        Vao = m.VaoCm / 100.0, Tipo = m.Tipo, PesoW = m.PesoW, TelhaMet = m.TelhaMet, Iluminacao = m.Iluminacao, Dutos = m.Dutos,
        Sprinkler = m.Sprinkler, Forro = m.Forro, Acidental = m.Acidental,
    };

    /// <summary>RW2 sobre as entradas (erros de validação → null).</summary>
    public static ResultadoW? Dimensionar(EntradasMarcaW m) => Validar(m).Count > 0 ? null : MotorTelhaW.Dimensionar(Entrada(m));
}

/// <summary>Tipo da família W existente no projeto (para a troca — RW2/RW3).</summary>
public sealed record TipoWExistente(long Id, string Nome, int Instancias)
{
    public string Tipo => TelhaLidaW.TipoDoNome(Nome);
}

/// <summary>Troca de tipo planejada para uma marca W.</summary>
public sealed record AcaoW(string Marca, IReadOnlyList<long> Instancias, string TipoDe, string TipoPara, long? TipoParaId, string NomeTipoPara,
                           string Aviso)
{
    public bool Troca => TipoParaId is not null;
}

public static class PlanoGravacaoW
{
    /// <summary>
    /// RW3 (proposta, 2026-12-09): o resultado pede outro tipo W → as peças da marca passam para um tipo JÁ EXISTENTE da família W
    /// cujo nome começa por esse tipo (W37/W53/W53E têm geometria própria — abas, fundo, altura — não dá para só renomear). Vários →
    /// o mais usado no projeto, depois o nome. Nenhum → não troca, aviso para carregar o tipo. Sem mudança de tipo → null.
    /// </summary>
    public static AcaoW? Montar(GrupoTelhaW g, ResultadoW r, IReadOnlyList<TipoWExistente> tipos)
    {
        if (!r.Passou || r.Tipo is null || r.Tipo == g.Tipo) return null;
        var ids = g.Instancias.Select(i => i.Id).ToList();
        var cand = tipos.Where(t => t.Tipo == r.Tipo).OrderByDescending(t => t.Instancias).ThenBy(t => t.Nome, StringComparer.Ordinal).ToList();
        if (cand.Count == 0)
            return new AcaoW(g.Rotulo, ids, g.Tipo, r.Tipo, null, "",
                             $"nenhum tipo {r.Tipo} na família W deste projeto — carregue/crie o tipo e rode de novo");
        var d = cand[0];
        return new AcaoW(g.Rotulo, ids, g.Tipo, r.Tipo, d.Id, d.Nome,
                         cand.Count > 1 ? $"{cand.Count} tipos {r.Tipo} no projeto — usado {d.Nome} (o mais usado)" : "");
    }
}
