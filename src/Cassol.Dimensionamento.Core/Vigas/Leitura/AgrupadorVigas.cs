using System.Globalization;
using Cassol.Dimensionamento.Core.Vigas.VPL;

namespace Cassol.Dimensionamento.Core.Vigas.Leitura;

/// <summary>
/// Um cenário de laje da marca (P18): a mesma marca pode apoiar lajes diferentes; cada laje distinta
/// vira um cenário com a sua EntradaVPL (mesma seção e mesmo vão de cálculo do grupo).
/// O dimensionamento usa o pior caso entre os cenários (DimensionadorGrupo).
/// </summary>
/// <param name="Incompativel">A laje é mais alta que o assento da peça (não cabe): o cenário fica fora do
/// pior caso — peças a separar em outra marca ou modelo a corrigir (decisão 2026-11-26).</param>
public sealed record CenarioLaje(LajeLida Laje, int NPecas, EntradaVPL Entrada, IReadOnlyList<string> Avisos,
                                 bool Incompativel = false);

/// <summary>Grupo de vigas com a mesma Marca de tipo.</summary>
public sealed class GrupoViga
{
    /// <summary>Marca de tipo ("" = sem marca).</summary>
    public required string Marca { get; init; }
    public string Rotulo => Marca.Length == 0 ? "(sem marca)" : Marca;
    public required IReadOnlyList<VigaLida> Instancias { get; init; }
    /// <summary>Comprimento (cm, arredondado a 0,1) → nº de peças, em ordem crescente.</summary>
    public required IReadOnlyList<(double Cm, int N)> Histograma { get; init; }
    /// <summary>Vão de cálculo: moda de PEÇA-Comprimento por faixas de ±10 cm (maior da faixa; empate → a maior), em cm.</summary>
    public double? VaoCm { get; init; }
    /// <summary>Tipo (seção) usado no grupo — o mais frequente.</summary>
    public VigaLida? Secao { get; init; }
    /// <summary>Entrada com seção + vão + padrões, sem laje (base da janela de entradas). Vao = 0 se o
    /// modelo não tem PEÇA-Comprimento (informar na janela); null se a seção está incompleta.</summary>
    public EntradaVPL? EntradaBase { get; init; }
    public required IReadOnlyList<CenarioLaje> Cenarios { get; init; }
    public required IReadOnlyList<string> Avisos { get; init; }
    /// <summary>Dá para dimensionar (seção completa, vão e ao menos uma laje LP).</summary>
    public bool Pronto => EntradaBase is { Vao: > 0 } && Cenarios.Any(c => !c.Incompativel);
}

/// <summary>
/// Agrupamento das vigas lidas por Marca de tipo — regras da etapa 5 (docs/03, docs/07 §8):
/// vão = moda de PEÇA-Comprimento (empate → o maior); bf = bw − ASSENTO-Largura; capa = a do piso
/// apoiado; laje do lado cujo piso é LPxx (P20); lajes diferentes na mesma marca = cenários (P18);
/// ASSENTO-Altura ≠ laje + capa → aviso (P19).
/// </summary>
public static class AgrupadorVigas
{
    /// <summary>Resolução do histograma de comprimentos (cm) — absorve ruído do Revit (307,399 × 307,404).</summary>
    public const double ResolucaoCm = 0.1;
    /// <summary>Comprimentos que diferem até isto (cm) contam como o mesmo vão na moda (V07 da obra real:
    /// 947,5/952,5/952,6/952,8/953,1 são a mesma peça modelada com ruído). Decisão 2026-11-26.</summary>
    public const double ToleranciaVaoCm = 10.0;
    private const double Tol = 0.05;

    public static string F(double v) => v.ToString("0.##", CultureInfo.GetCultureInfo("pt-BR"));

    public static bool MarcaVazia(string? m) => string.IsNullOrWhiteSpace(m) || m.Trim() == "0";

    /// <summary>
    /// Moda dos comprimentos por faixas: em ordem crescente, um comprimento entra na faixa corrente se
    /// difere no máximo <see cref="ToleranciaVaoCm"/> do primeiro da faixa; o valor da faixa é o MAIOR
    /// comprimento dela (a favor da segurança). Vence a faixa com mais peças; empate → a de maior valor.
    /// <paramref name="histograma"/> é o histograma bruto (0,1 cm), para relatório. null se vazio.
    /// </summary>
    public static double? Moda(IEnumerable<double> comprimentosCm, out List<(double Cm, int N)> histograma) =>
        Moda(comprimentosCm, out histograma, out _);

    public static double? Moda(IEnumerable<double> comprimentosCm, out List<(double Cm, int N)> histograma,
                               out List<(double Cm, int N)> faixas)
    {
        var arred = comprimentosCm
            .Select(c => Math.Round(Math.Round(c / ResolucaoCm, MidpointRounding.AwayFromZero) * ResolucaoCm, 6))
            .OrderBy(c => c).ToList();
        histograma = arred.GroupBy(c => c).Select(g => (g.Key, g.Count())).ToList();
        faixas = new List<(double, int)>();
        int i = 0;
        while (i < arred.Count)
        {
            double inicio = arred[i];
            int j = i;
            while (j + 1 < arred.Count && arred[j + 1] - inicio <= ToleranciaVaoCm + 1e-9) j++;
            faixas.Add((arred[j], j - i + 1));
            i = j + 1;
        }
        if (faixas.Count == 0) return null;
        int max = faixas.Max(t => t.N);
        return faixas.Where(t => t.N == max).Max(t => t.Cm);
    }

    /// <summary>Lajes LP da instância (P20): o lado com Modelo LPxx; os dois se forem LPs diferentes.</summary>
    public static List<LajeLida> LajesDaInstancia(VigaLida v, List<string> avisos)
    {
        var lados = new[] { v.LajeEsquerda, v.LajeDireita }.Where(l => l is not null).Cast<LajeLida>()
                        .GroupBy(l => l.Rotulo).Select(g => g.First()).ToList();
        var validas = lados.Where(l => l.ModeloValido).ToList();
        foreach (var l in lados.Where(l => !l.ModeloValido))
            if (validas.Count > 0)
                avisos.Add($"viga {v.Id}: piso {l.Rotulo} do outro lado ignorado (Modelo \"{l.Modelo}\" não é LP)");
            else
                avisos.Add($"viga {v.Id}: piso {l.Rotulo} com Modelo \"{l.Modelo}\" — não é LP15/LP20/LP26,5/LP32/LP40/LP50");
        if (validas.Count > 1)
            avisos.Add($"viga {v.Id}: lajes LP nos dois lados ({string.Join(" × ", validas.Select(l => l.Rotulo))}) — as duas entram como cenário");
        if (v.StatusPisos == "AMBIGUO")
            avisos.Add($"viga {v.Id}: laje ambígua ({v.MensagemPisos})");
        else if (lados.Count == 0)
            avisos.Add($"viga {v.Id}: sem laje apoiada ({v.StatusPisos})");
        return validas;
    }

    /// <summary>Espessura nominal pelo nome do modelo: "LP26,5" → 26,5.</summary>
    public static double EspessuraNominal(string modelo) =>
        double.Parse(modelo[2..].Replace(',', '.'), CultureInfo.InvariantCulture);

    public static List<GrupoViga> Agrupar(IEnumerable<VigaLida> vigas, PadroesProjeto padroes)
    {
        var grupos = new List<GrupoViga>();
        foreach (var g in vigas.GroupBy(v => MarcaVazia(v.Marca) ? "" : v.Marca.Trim())
                               .OrderBy(g => g.Key.Length == 0 ? 1 : 0).ThenBy(g => g.Key, StringComparer.Ordinal))
            grupos.Add(Montar(g.Key, g.ToList(), padroes));
        return grupos;
    }

    private static GrupoViga Montar(string marca, List<VigaLida> inst, PadroesProjeto padroes)
    {
        var avisos = new List<string>();
        if (marca.Length == 0)
            avisos.Add($"{inst.Count} viga(s) com Marca de tipo vazia ou \"0\" — preencha a marca no tipo");

        // --- seção: o tipo mais frequente
        var porTipo = inst.GroupBy(v => (v.NomeTipo, v.H, v.Bw, v.Hsup, v.AssentoLargura))
                          .OrderByDescending(t => t.Count()).ThenBy(t => t.Key.NomeTipo, StringComparer.Ordinal).ToList();
        var secao = porTipo[0].First();
        if (porTipo.Count > 1)
            avisos.Add($"marca com {porTipo.Count} tipos diferentes ({string.Join(", ", porTipo.Select(t => $"{t.Key.NomeTipo} ×{t.Count()}"))}) — usando {secao.NomeTipo}");
        var faltando = new List<string>();
        if (secao.H is null) faltando.Add("SEÇÃO-Altura");
        if (secao.Bw is null) faltando.Add("SEÇÃO-Largura");
        if (secao.Hsup is null) faltando.Add("ASSENTO-Altura");
        if (secao.AssentoLargura is null) faltando.Add("ASSENTO-Largura");
        if (faltando.Count > 0) avisos.Add($"tipo {secao.NomeTipo}: {string.Join(", ", faltando)} ausente(s)");

        // --- vão: moda
        var comps = inst.Where(v => v.ComprimentoCm is > 0).Select(v => v.ComprimentoCm!.Value).ToList();
        double? vao = Moda(comps, out var hist, out var faixas);
        if (comps.Count < inst.Count) avisos.Add($"{inst.Count - comps.Count} viga(s) sem PEÇA-Comprimento");
        if (vao is null) avisos.Add("sem PEÇA-Comprimento — informar o vão na janela");
        if (hist.Count > 1)
            avisos.Add($"comprimentos diferentes: {string.Join("; ", faixas.Select(t => $"{t.N}× até {F(t.Cm)}"))} cm (faixas de {F(ToleranciaVaoCm)} cm) → vão de cálculo {F(vao!.Value)} cm (moda)");

        EntradaVPL? baseE = null;
        if (faltando.Count == 0)
            baseE = padroes.Base with
            {
                Vao = (vao ?? 0) / 100.0, H = secao.H!.Value, Bw = secao.Bw!.Value, Bf = secao.Bf!.Value,
            };

        // --- cenários de laje (P18)
        var lajesPorInst = inst.Select(v => LajesDaInstancia(v, avisos)).ToList();
        var cenarios = new List<CenarioLaje>();
        if (baseE is not null)
            foreach (var grp in lajesPorInst.SelectMany(l => l).GroupBy(l => l.Rotulo).OrderByDescending(x => x.Count()).ThenBy(x => x.Key, StringComparer.Ordinal))
                cenarios.Add(Cenario(grp.First(), grp.Count(), baseE, secao, padroes));
        foreach (var c in cenarios.Where(c => c.Incompativel))
            avisos.Add($"PEÇAS INCOMPATÍVEIS: {c.NPecas} peça(s) apoiam {c.Laje.Rotulo} ({c.Laje.Modelo}), mais alta que o assento " +
                       $"de {F(secao.Hsup ?? 0)} cm — separar a marca ou corrigir o modelo (fora do pior caso)");
        var compat = cenarios.Where(c => !c.Incompativel).ToList();
        if (compat.Count > 1)
            avisos.Add($"marca apoia {compat.Count} lajes diferentes ({string.Join(", ", compat.Select(c => $"{c.Laje.Rotulo} ×{c.NPecas}"))}) — dimensiona pelo pior caso");
        if (baseE is not null && cenarios.Count == 0)
            avisos.Add("nenhuma laje LP detectada — informar a laje na janela");

        return new GrupoViga
        {
            Marca = marca, Instancias = inst, Histograma = hist, VaoCm = vao, Secao = secao,
            EntradaBase = baseE, Cenarios = cenarios, Avisos = avisos,
        };
    }

    internal static CenarioLaje Cenario(LajeLida laje, int n, EntradaVPL baseE, VigaLida secao, PadroesProjeto padroes)
    {
        var av = new List<string>();
        string r = laje.Rotulo;
        double capa = laje.CapaCm ?? padroes.CapaSeAusente;
        if (laje.CapaCm is null) av.Add($"{r}: camada de capa não encontrada — usando {F(capa)} cm");
        if (!new ConfigOtimizador().CapasPermitidas.Any(c => Math.Abs(c - capa) < Tol))
            av.Add($"{r}: capa {F(capa)} cm fora de 5/7/10");
        // espessura física = nominal do nome (LP26,5 → 26,5); a tabela da planilha usa 27 para LP26,5 no cálculo
        double esp = EspessuraNominal(laje.Modelo);
        if (laje.EstruturaCm is double s && Math.Abs(s - esp) > Tol)
            av.Add($"{r}: camada estrutural {F(s)} cm ≠ {laje.Modelo}");
        if (laje.EstruturaCm is double s2) esp = s2;
        bool incompativel = secao.Hsup is double hsI && hsI < esp - Tol;   // a laje não cabe no assento
        if (!incompativel && secao.Hsup is double hs && Math.Abs(hs - (esp + capa)) > Tol)   // P19
            av.Add($"{r}: ASSENTO-Altura {F(hs)} ≠ {laje.Modelo} + capa {F(capa)} = {F(esp + capa)} cm — conferir a forma");

        double rev = padroes.Rev, acd = baseE.Acd;
        if (laje.SobrecargaTotal is double tot)
        {
            acd = tot - rev;
            if (acd < 0) { av.Add($"{r}: LAJE-Sobrecarga {F(tot)} < revestimento {F(rev)} — acidental = 0"); acd = 0; }
        }
        else av.Add($"{r}: LAJE-Sobrecarga ausente — acidental padrão {F(acd)} kgf/m²");
        double vaoLaje = baseE.VaoLaje;
        if (laje.VaoLajeCm is > 0) vaoLaje = laje.VaoLajeCm.Value / 100.0;
        else av.Add($"{r}: LAJE-Vão ausente — padrão {F(vaoLaje * 100)} cm");

        var e = baseE with { Laje = laje.Modelo, Capa = Math.Round(capa, 2), Rev = rev, Acd = acd, VaoLaje = vaoLaje };
        return new CenarioLaje(laje, n, e, av, incompativel);
    }
}
