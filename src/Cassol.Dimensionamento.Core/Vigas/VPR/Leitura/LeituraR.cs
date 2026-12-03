using Cassol.Dimensionamento.Core.Vigas.Leitura;
using static Cassol.Dimensionamento.Core.Vigas.Leitura.AgrupadorVigas;

namespace Cassol.Dimensionamento.Core.Vigas.VPR.Leitura;

// Pilha da VP-R (fase R4a, 2026-12-03 — docs/10-plano-VPR.md). Usa SEM ALTERAR os tipos/helpers da L (LajeLida, PadroesProjeto,
// LimitesTaxa, AgrupadorVigas.Moda/MarcaVazia/F/EspessuraNominal). Nada aqui muda resultado da L/T/I.
// Vigas R são de fechamento: por padrão SEM laje e SEM parede (caixas desligadas na janela); a laje detectada no modelo
// só serve para pré-preencher a caixa "Laje" se o projetista ligá-la.

/// <summary>Uma instância de viga R lida do modelo (cm). Seção = SEÇÃO-Largura × SEÇÃO-Altura do tipo.</summary>
public sealed record VigaLidaR
{
    public long Id { get; init; }
    public string Marca { get; init; } = "";
    public string NomeTipo { get; init; } = "";
    public double? Bw { get; init; }                 // SEÇÃO-Largura
    public double? H { get; init; }                  // SEÇÃO-Altura
    public double? ComprimentoCm { get; init; }      // PEÇA-Comprimento
    public LajeLida? LajeEsquerda { get; init; }
    public LajeLida? LajeDireita { get; init; }
    public string StatusPisos { get; init; } = "OK";
    public string MensagemPisos { get; init; } = "";
}

/// <summary>Grupo de vigas R com a mesma Marca de tipo.</summary>
public sealed class GrupoVigaR
{
    public required string Marca { get; init; }
    public string Rotulo => Marca.Length == 0 ? "(sem marca)" : Marca;
    public required IReadOnlyList<VigaLidaR> Instancias { get; init; }
    public required IReadOnlyList<(double Cm, int N)> Histograma { get; init; }
    public double? VaoCm { get; init; }
    public VigaLidaR? Secao { get; init; }
    /// <summary>Entrada de cálculo (seção modelada + vão + obra; sem laje e sem parede salvo se ligadas na janela).
    /// null se a seção está incompleta no modelo.</summary>
    public EntradaVPR? EntradaBase { get; init; }
    /// <summary>Laje LP mais frequente apoiada nas peças (só para pré-preencher a caixa "Laje").</summary>
    public LajeLida? LajeDetectada { get; init; }
    public required IReadOnlyList<string> Avisos { get; init; }
    public bool Pronto => EntradaBase is { Vao: > 0 };
}

/// <summary>Padrões da R: obra (CAA, fck, fckj, fck capa, uso) + motor da R (capa 0, laje "0", parede 0).</summary>
public static class PadroesVPR
{
    public static EntradaVPR Base(PadroesProjeto obra) => new()
    {
        Caa = obra.Base.Caa, Fck = obra.Base.Fck, Fckj = obra.Base.Fckj, FckCp = obra.Base.FckCp, Uso = obra.Base.Uso,
        Capa = 0, Laje = "0", VaoLaje = 0, Rev = 0, Acd = 0, HPar = 0,
    };

    /// <summary>Tetos da tipologia "R" (padroes_projeto.json + arquivo do usuário).</summary>
    public static LimitesTaxa Limites(PadroesProjeto obra) => obra.Limites("R");
}

/// <summary>
/// Agrupamento das vigas R por Marca de tipo (regras da L/T/I): vão = moda de PEÇA-Comprimento (faixas de 10 cm);
/// seção = tipo mais frequente (aviso se a marca tem tipos diferentes). Laje detectada só como informação.
/// </summary>
public static class AgrupadorVigasR
{
    public static List<GrupoVigaR> Agrupar(IEnumerable<VigaLidaR> vigas, PadroesProjeto obra)
    {
        var grupos = new List<GrupoVigaR>();
        foreach (var g in vigas.GroupBy(v => MarcaVazia(v.Marca) ? "" : v.Marca.Trim())
                               .OrderBy(g => g.Key.Length == 0 ? 1 : 0).ThenBy(g => g.Key, StringComparer.Ordinal))
            grupos.Add(Montar(g.Key, g.ToList(), obra));
        return grupos;
    }

    private static GrupoVigaR Montar(string marca, List<VigaLidaR> inst, PadroesProjeto obra)
    {
        var avisos = new List<string>();
        if (marca.Length == 0)
            avisos.Add($"{inst.Count} viga(s) com Marca de tipo vazia ou \"0\" — preencha a marca no tipo");

        var porTipo = inst.GroupBy(v => (v.NomeTipo, v.Bw, v.H))
                          .OrderByDescending(t => t.Count()).ThenBy(t => t.Key.NomeTipo, StringComparer.Ordinal).ToList();
        var secao = porTipo[0].First();
        if (porTipo.Count > 1)
            avisos.Add($"marca com {porTipo.Count} tipos diferentes ({string.Join(", ", porTipo.Select(t => $"{t.Key.NomeTipo} ×{t.Count()}"))}) — usando {secao.NomeTipo}");

        var faltando = new List<string>();
        if (secao.Bw is null) faltando.Add("SEÇÃO-Largura");
        if (secao.H is null) faltando.Add("SEÇÃO-Altura");
        if (faltando.Count > 0) avisos.Add($"tipo {secao.NomeTipo}: {string.Join(", ", faltando)} ausente(s)");

        var comps = inst.Where(v => v.ComprimentoCm is > 0).Select(v => v.ComprimentoCm!.Value).ToList();
        double? vao = Moda(comps, out var hist, out var faixas);
        if (comps.Count < inst.Count) avisos.Add($"{inst.Count - comps.Count} viga(s) sem PEÇA-Comprimento");
        if (vao is null) avisos.Add("sem PEÇA-Comprimento — informar o vão na janela");
        if (hist.Count > 1)
            avisos.Add($"comprimentos diferentes: {string.Join("; ", faixas.Select(t => $"{t.N}× até {F(t.Cm)}"))} cm (faixas de {F(ToleranciaVaoCm)} cm) → vão de cálculo {F(vao!.Value)} cm (moda)");

        // laje detectada (informativo): a LP mais frequente entre os dois lados de todas as peças
        var lajes = inst.SelectMany(v => new[] { v.LajeEsquerda, v.LajeDireita }).Where(l => l is { ModeloValido: true }).Cast<LajeLida>().ToList();
        var laje = lajes.GroupBy(l => l.Rotulo).OrderByDescending(x => x.Count()).ThenBy(x => x.Key, StringComparer.Ordinal)
                        .Select(x => x.First()).FirstOrDefault();
        if (laje is not null)
            avisos.Add($"laje {laje.Rotulo} ({laje.Modelo}) apoiada em peça(s) da marca — R de fechamento: a caixa \"Laje\" vem desligada; ligue nas entradas se a laje carrega a viga");

        EntradaVPR? baseE = null;
        if (faltando.Count == 0)
        {
            baseE = PadroesVPR.Base(obra) with { Vao = (vao ?? 0) / 100.0, Bw = secao.Bw!.Value, Bf = secao.Bw!.Value, H = secao.H!.Value };
            if (secao.Bw % 5 != 0 || secao.H % 5 != 0)
                avisos.Add($"tipo {secao.NomeTipo}: seção {F(secao.Bw!.Value)}x{F(secao.H!.Value)} fora do passo de 5 cm");
        }

        return new GrupoVigaR
        {
            Marca = marca, Instancias = inst, Histograma = hist, VaoCm = vao, Secao = secao,
            EntradaBase = baseE, LajeDetectada = laje, Avisos = avisos,
        };
    }
}
