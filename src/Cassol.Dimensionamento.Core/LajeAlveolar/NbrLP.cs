using System.Globalization;

namespace Cassol.Dimensionamento.Core.LajeAlveolar;

/// <summary>Resultado da verificação de uma configuração pela calculadora NBR (porte de lp_nbr.VerificacaoNBR).</summary>
public sealed record VerificacaoNbrLP(string Lp, string Escolha, int NAlveolos, double GamaA, double GamaB, double Q, double G3,
                                      double VrdSem, double? VrdCom, double Mrd, double Mr, double Critica,
                                      double AsNegA, double AsNegB, bool Passou, IReadOnlyList<string> Falhas,
                                      IReadOnlyList<string> Avisos)
{
    /// <summary>q + g3 (kN/m²).</summary>
    public double Solicitante => Q + G3;

    /// <summary>Entradas escritas na aba Calculadora (chaves "C!D23" …) — o memorial (planilha NBR) usa as mesmas.</summary>
    public IReadOnlyDictionary<string, double> Entradas { get; init; } = new Dictionary<string, double>();

    /// <summary>RC4/JQ9 (gravação aprovada pelo usuário 2026-12-08): TAXA-CA da continuidade em kg/m² = 0,2 × As⁻ (cm²/m) — fórmula
    /// da coluna R da planilha simples (barra de L/4 · 0,8 kg/(cm²·m) por apoio, ÷ L) — somando os dois apoios (F14 = A, F18 = B,
    /// mm²/m ÷ 100). 0 sem continuidade. Arredondada em 2 casas.</summary>
    public double TaxaCa => Math.Round(0.2 * (Pos(AsNegA) + Pos(AsNegB)) / 100.0, 2);
    private static double Pos(double x) => double.IsNaN(x) || x < 0 ? 0 : x;
}

/// <summary>
/// Verificação pela calculadora NBR 14861 (PREENCHIM+CONT) e solução com alvéolos preenchidos / continuidade (etapa JC4) —
/// porte de engine/lp_nbr.py (paridade com o golden tests/golden/otimizador_lp_casos.json). Só LP20 e LP26,5 (RC1).
/// Decisão (difere da caixa E34 da planilha — SJ7, decisão do usuário 2026-12-08): MIN(cortante COM preenchimento D94 se houver
/// alvéolos, senão D93; MRd D32; Mr D33) ≥ 0,98·(q + g3) e verificações OK (E97, E103, E142–E144, E147). Procura: configurações
/// da planilha da menor para a maior; em cada uma, sem alvéolos e depois 2 … nº de alvéolos da LP. Comprimento = W7 (RA3).
/// </summary>
public static class NbrLP
{
    public static IReadOnlyList<string> Secoes => MotorNbrLP.Secoes;
    public const double KgfKn = 0.01;               // kgf/m² → kN/m² (2500 → 25, planilha do Marcelo)
    public const double G3Padrao = 200.0;           // kgf/m² — RC2
    public const double FatorDecisao = 0.98;        // E34
    public const string Metodo = "calculadora NBR 14861 (PREENCHIM+CONT)";

    private static readonly (string Celula, string Nome)[] Verificacoes =
    {
        ("C!E97", "fendilhamento"), ("C!E103", "tração no topo (ato da protensão)"), ("C!E142", "contraflecha inicial"),
        ("C!E143", "contraflecha 30 dias"), ("C!E144", "contraflecha 15 dias"), ("C!E147", "flecha final"),
    };

    private static string F2(double x) => x.ToString("F2", CultureInfo.InvariantCulture);

    public static VerificacaoNbrLP Verificar(string lp, string escolha, double vao, double capa, double sc, int nAlveolos,
                                             double gamaA = 0, double gamaB = 0, double g3 = G3Padrao, double? fckCapa = null)
    {
        lp = MotorLP.NormalizarLp(lp);
        double qKn = (sc - g3) * KgfKn, g3Kn = g3 * KgfKn;
        var ent = Entradas(escolha, vao, capa, sc, nAlveolos, gamaA, gamaB, g3, fckCapa);
        var c = MotorNbrLP.CalcularCelulas(lp, ent);
        double vrdSem = c["C!D93"].NumeroOuNaN;
        double? vrdCom = nAlveolos > 0 ? c["C!D94"].NumeroOuNaN : null;
        double mrd = c["C!D32"].NumeroOuNaN, mr = c["C!D33"].NumeroOuNaN;
        var parcelas = new[] { vrdCom ?? vrdSem, mrd, mr };
        double crit = parcelas.Any(double.IsNaN) ? double.NaN : parcelas.Min();
        var falhas = new List<string>();
        if (!(crit >= FatorDecisao * (qKn + g3Kn)))
            falhas.Add($"sobrecarga crítica {F2(crit)} < {FatorDecisao.ToString(CultureInfo.InvariantCulture)}·{F2(qKn + g3Kn)} kN/m²");
        foreach (var (cel, nome) in Verificacoes)
            if (c[cel].Texto != "OK") falhas.Add($"{nome}: {c[cel]}");
        var avisos = new[] { "C!E149", "C!E150", "C!E151" }.Select(k => c[k]).Where(x => x.EhTexto && !x.Texto!.StartsWith("Sem"))
                                                             .Select(x => x.Texto!).ToList();
        return new VerificacaoNbrLP(lp, escolha, nAlveolos, gamaA, gamaB, qKn, g3Kn, vrdSem, vrdCom, mrd, mr, crit,
                                    c["C!F14"].NumeroOuNaN, c["C!F18"].NumeroOuNaN, falhas.Count == 0, falhas, avisos)
        {
            Entradas = ent,
        };
    }

    /// <summary>Células de entrada da aba Calculadora. fckCapa null = o da planilha (40 MPa) — não escrito.</summary>
    public static Dictionary<string, double> Entradas(string escolha, double vao, double capa, double sc, int nAlveolos,
                                                      double gamaA = 0, double gamaB = 0, double g3 = G3Padrao, double? fckCapa = null)
    {
        var (n, phi) = MotorLP.Cabos(escolha) ?? throw new ArgumentException($"configuração inválida: {escolha}");
        var (n95, n127) = phi == 9.5 ? (n, 0) : (0, n);
        var ent = new Dictionary<string, double>
        {
            ["C!D23"] = vao, ["C!D73"] = capa * 10, ["C!D28"] = (sc - g3) * KgfKn, ["C!D29"] = g3 * KgfKn, ["C!D26"] = gamaA,
            ["C!D27"] = gamaB, ["C!D37"] = n95, ["C!D40"] = n127, ["C!D74"] = nAlveolos,
        };
        if (fckCapa is double f) ent["C!D57"] = f;
        return ent;
    }

    /// <summary>Continuidade automática (usuário 2026-12-08): menor γM (= nos dois apoios) de 0 a 0,80 em passos de 0,05
    /// (planilha: engaste parcial &lt; 0,85). O usuário pode editar na janela e então vale o valor digitado.</summary>
    public const double GamaPasso = 0.05, GamaMax = 0.80;
    public static readonly IReadOnlyList<double> GamasAuto =
        Enumerable.Range(0, (int)Math.Round(GamaMax / GamaPasso) + 1).Select(i => Math.Round(GamaPasso * i, 2)).ToList();

    /// <summary>det = resultado da LP no motor J2 com a mesma entrada. Devolve a 1ª configuração (menor → maior) / nº de alvéolos
    /// (0, 2, …) que passa com gamaA/gamaB. autoContinuidade: ignora gamaA/gamaB e repete a busca para cada γM de GamasAuto
    /// (γM = 0 primeiro — sem continuidade o resultado é o mesmo de antes). Porte de lp_nbr.resolver.</summary>
    public static SolucaoAlveolosLP? Resolver(string lp, EntradaLP e, ResultadoLinhaLP det, double gamaA = 0, double gamaB = 0,
                                             double g3 = G3Padrao, double? fckCapa = null, bool autoContinuidade = false)
    {
        lp = MotorLP.NormalizarLp(lp);
        if (!Secoes.Contains(lp)) return null;
        var t = MotorLP.Tabelas[lp];
        var sec = MotorCortanteLP.Secoes[lp];
        var gamas = autoContinuidade ? GamasAuto.Select(g => (g, g)).ToList() : new List<(double, double)> { (gamaA, gamaB) };
        foreach (var (ga, gb) in gamas)
            foreach (var k in t.Testadas)                                       // menor → maior
            {
                var cfg = t.Configs[k];
                var (n, phi) = MotorLP.Cabos(cfg.Texto)!.Value;
                foreach (int na in new[] { 0 }.Concat(Enumerable.Range(AlveolosLP.MinAlveolos, sec.NAlveolos - AlveolosLP.MinAlveolos + 1)))
                {
                    var ver = Verificar(lp, cfg.Texto, e.Vao, e.Capa, e.Sc, na, ga, gb, g3, fckCapa);
                    if (!ver.Passou) continue;
                    var (n95, n127) = phi == 9.5 ? (n, 0) : (0, n);
                    var base0 = MotorCortanteLP.EntradaPadrao(lp, e.Capa, n95, n127, 0, det.Q, det.Vao);
                    double vrkSem = MotorCortanteLP.Calcular(base0)["vrk1"]!.Value;
                    double comp, vrk;
                    if (na == 0) (comp, vrk) = (0.0, vrkSem);
                    else
                    {
                        var ra = MotorCortanteLP.Calcular(base0 with { NAlv = na });
                        (comp, vrk) = (Math.Max(ra["lpreenc"]!.Value, AlveolosLP.ComprimentoMin), ra["vrk1_a1"]!.Value);
                    }
                    return new SolucaoAlveolosLP(cfg.Texto, n, phi, na, sec.NAlveolos, comp, det.Vsd, vrkSem, vrk)
                    {
                        Metodo = Metodo, Nbr = ver,
                    };
                }
            }
        return null;
    }
}
