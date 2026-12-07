using System.Globalization;
using System.Text.RegularExpressions;

// Namespace "LajeAlveolar" (não "Lajes"): "Lajes" colidiria com as propriedades Lajes dos motores T/I (intocados).
namespace Cassol.Dimensionamento.Core.LajeAlveolar;

/// <summary>Uma linha da tabela de cordoalhas da planilha (Mmáx kgf·m/m; Vmáx kgf/m — por metro de largura).</summary>
public sealed record ConfigLP(string Texto, double MMax, double VMax, string Celula);

/// <summary>Tabela de uma LP (linha 3..8 da Plan1). Configs da maior para a menor (como na planilha);
/// Testadas = índices conferidos pela fórmula J, na ORDEM DA FÓRMULA (menor → maior) — regra RJ4/SJ1.</summary>
public sealed record TabelaLP(string Nome, int Linha, double Pp, double VaoMax, string CelulaVaoMax,
                              IReadOnlyList<ConfigLP> Configs, IReadOnlyList<int> Testadas, string Saida);

/// <summary>Entrada da planilha de laje: L3 sobrecarga (kgf/m²), L4 vão (m), L5 capa (cm).</summary>
/// TabelaCapa (JQ10): true = Mmáx/Vmáx da tabela de esforços na capa real (plugin); false = réplica da planilha (capa 5).
public sealed record EntradaLP(double Sc = 2000, double Vao = 7.8, double Capa = 5, bool TabelaCapa = false);

/// <summary>Resultado de uma LP (uma linha da planilha + a escolha J).</summary>
public sealed record ResultadoLinhaLP(string Lp, double Pp, double Sc, double GCapa, double Q, double Vao, double Msd, double Vsd,
                                      double VaoMax, IReadOnlyDictionary<string, bool> Checks, string Escolha, bool Passou,
                                      int? NCabos, double? Diametro);

/// <summary>
/// Motor da laje LP (etapa J6) — porte de engine/lp_engine.py (oráculo; golden tests/golden/lp_casos.json = Excel 16).
/// Réplica da aba Plan1 de "LAJE 01 - LP26,5 SC2000 LMÁX=07,80M.xlsx" (docs/02-planilha-LP.md). Só fórmulas vivas.
/// Arquivo próprio: nada das vigas.
/// </summary>
public static class MotorLP
{
    public const string NaoPassa = "NÃO PASSA";

    private static ConfigLP C(string t, double m, double v, string cel) => new(t, m, v, cel);

    public static readonly IReadOnlyDictionary<string, TabelaLP> Tabelas = new[]
    {
        new TabelaLP("LP15", 3, 245, 9.5, "C45",
            new[] { C("9 x 9,5mm", 6490, 6000, "B13"), C("7 x 9,5mm", 5180, 5254, "B14"), C("5 x 9,5mm", 3760, 4509, "B15") },
            new[] { 1, 0 }, "J3"),
        new TabelaLP("LP20", 4, 285, 12, "C46",
            new[] { C("7 x 12,7mm", 11900, 6087, "B21"), C("5 x 12,7mm", 8850, 5023, "B22"),
                    C("7 x 9,5mm", 6930, 4425, "B23"), C("5 x 9,5mm", 4960, 3837, "B24") },
            new[] { 2, 1, 0 }, "J4"),
        new TabelaLP("LP26,5", 5, 370, 15, "C47",
            new[] { C("10 x 12,7mm", 21850, 7879, "F13"), C("8 x 12,7mm", 17950, 6900, "F14"),
                    C("6 x 12,7mm", 13700, 5921, "F15"), C("4 x 12,7mm", 9040, 4941, "F16"),
                    C("6 x 9,5mm", 7470, 4608, "F17"), C("4 x 9,5mm", 5040, 4066, "F18") },
            new[] { 2, 1, 0 }, "J5"),
        new TabelaLP("LP32", 6, 410, 16, "C48",
            new[] { C("11 x 12,7mm", 29890, 10192, "F24"), C("10 x 12,7mm", 27450, 9604, "F25"),
                    C("9 x 12,7mm", 25020, 9017, "F26"), C("8 x 12,7mm", 22410, 8430, "F27"),
                    C("7 x 12,7mm", 19680, 7842, "F28"), C("5 x 12,7mm", 14330, 6668, "F29") },
            new[] { 4, 2, 0 }, "J6"),
        new TabelaLP("LP40", 7, 470, 17, "C49",
            new[] { C("14 x 12,7mm", 44230, 12514, "J13"), C("13 x 12,7mm", 41340, 11915, "J14"),
                    C("11 x 12,7mm", 35400, 10717, "J15"), C("10 x 12,7mm", 32490, 10118, "J16"),
                    C("9 x 12,7mm", 29670, 9519, "J17"), C("8 x 12,7mm", 26580, 8920, "J18"),
                    C("7 x 12,7mm", 23200, 8321, "J19"), C("5 x 12,7mm", 17000, 7122, "J20") },
            new[] { 2, 1, 0 }, "J7"),
        new TabelaLP("LP50", 8, 650, 17, "C50",
            new[] { C("14 x 12,7mm", 55820, 14697, "J25"), C("13 x 12,7mm", 52430, 14078, "J26"),
                    C("11 x 12,7mm", 44840, 12838, "J27"), C("10 x 12,7mm", 40780, 12218, "J28"),
                    C("9 x 12,7mm", 37030, 11599, "J29"), C("8 x 12,7mm", 33270, 10979, "J30"),
                    C("7 x 12,7mm", 29110, 10359, "J31"), C("5 x 12,7mm", 20980, 9119, "J32") },
            new[] { 2, 1, 0 }, "J8"),
    }.ToDictionary(t => t.Nome);

    /// <summary>JQ10 (2026-12-07): "TABELA DE ESFORCOS LAJES CASSOL.xls" — (Mmáx, Vmáx) por LP × configuração × capa
    /// {0 = sem capa, 5, 6, 7}. Coluna 5 = tabela da planilha (a LP32 da planilha usa a de capa 7). Só com EntradaLP.TabelaCapa.</summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<int, (double M, double V)>>> TabelaCapas =
        new Dictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<int, (double M, double V)>>>
        {
            ["LP15"] = new Dictionary<string, IReadOnlyDictionary<int, (double M, double V)>>
            {
                ["9 x 9,5mm"] = new Dictionary<int, (double M, double V)> { [0] = (4130, 4444), [5] = (6490, 6000), [6] = (6680, 6304), [7] = (7070, 6607) },
                ["7 x 9,5mm"] = new Dictionary<int, (double M, double V)> { [0] = (3350, 3880), [5] = (5180, 5254), [6] = (5310, 5522), [7] = (5620, 5788) },
                ["5 x 9,5mm"] = new Dictionary<int, (double M, double V)> { [0] = (2460, 3317), [5] = (3760, 4509), [6] = (3870, 4741), [7] = (4100, 4970) },
            },
            ["LP20"] = new Dictionary<string, IReadOnlyDictionary<int, (double M, double V)>>
            {
                ["7 x 12,7mm"] = new Dictionary<int, (double M, double V)> { [0] = (8400, 4952), [5] = (11900, 6087), [6] = (12060, 6309), [7] = (12600, 6529) },
                ["5 x 12,7mm"] = new Dictionary<int, (double M, double V)> { [0] = (6340, 4075), [5] = (8850, 5023), [6] = (8950, 5208), [7] = (9310, 5392) },
                ["7 x 9,5mm"] = new Dictionary<int, (double M, double V)> { [0] = (4970, 3580), [5] = (6930, 4425), [6] = (7230, 4590), [7] = (7270, 4752) },
                ["5 x 9,5mm"] = new Dictionary<int, (double M, double V)> { [0] = (3500, 3094), [5] = (4960, 3837), [6] = (5020, 3980), [7] = (5250, 4123) },
            },
            ["LP26,5"] = new Dictionary<string, IReadOnlyDictionary<int, (double M, double V)>>
            {
                ["10 x 12,7mm"] = new Dictionary<int, (double M, double V)> { [0] = (16400, 6802), [5] = (21850, 7879), [6] = (21940, 8090), [7] = (22710, 8299) },
                ["8 x 12,7mm"] = new Dictionary<int, (double M, double V)> { [0] = (13600, 5950), [5] = (17950, 6900), [6] = (17970, 7085), [7] = (18570, 7269) },
                ["6 x 12,7mm"] = new Dictionary<int, (double M, double V)> { [0] = (10600, 5098), [5] = (13700, 5921), [6] = (13780, 6080), [7] = (14240, 6238) },
                ["4 x 12,7mm"] = new Dictionary<int, (double M, double V)> { [0] = (7210, 4246), [5] = (9040, 4941), [6] = (9350, 5075), [7] = (9690, 5208) },
                ["6 x 9,5mm"] = new Dictionary<int, (double M, double V)> { [0] = (6000, 3956), [5] = (7470, 4608), [6] = (7780, 4734), [7] = (8030, 4858) },
                ["4 x 9,5mm"] = new Dictionary<int, (double M, double V)> { [0] = (4030, 3485), [5] = (5040, 4066), [6] = (5210, 4178), [7] = (5410, 4288) },
            },
            ["LP32"] = new Dictionary<string, IReadOnlyDictionary<int, (double M, double V)>>
            {
                ["11 x 12,7mm"] = new Dictionary<int, (double M, double V)> { [0] = (21550, 8638), [5] = (27950, 9756), [6] = (29090, 9975), [7] = (29890, 10192) },
                ["10 x 12,7mm"] = new Dictionary<int, (double M, double V)> { [0] = (21400, 8140), [5] = (25650, 9194), [6] = (26820, 9400), [7] = (27450, 9604) },
                ["9 x 12,7mm"] = new Dictionary<int, (double M, double V)> { [0] = (19500, 7642), [5] = (23340, 8633), [6] = (24300, 8826), [7] = (25020, 9017) },
                ["8 x 12,7mm"] = new Dictionary<int, (double M, double V)> { [0] = (17640, 7145), [5] = (20970, 8071), [6] = (21900, 8251), [7] = (22410, 8430) },
                ["7 x 12,7mm"] = new Dictionary<int, (double M, double V)> { [0] = (15680, 6647), [5] = (18600, 7509), [6] = (19120, 7677), [7] = (19680, 7842) },
                ["5 x 12,7mm"] = new Dictionary<int, (double M, double V)> { [0] = (11400, 5652), [5] = (13560, 6386), [6] = (13910, 6528), [7] = (14330, 6668) },
            },
            ["LP40"] = new Dictionary<string, IReadOnlyDictionary<int, (double M, double V)>>
            {
                ["14 x 12,7mm"] = new Dictionary<int, (double M, double V)> { [0] = (37850, 11383), [5] = (44230, 12514), [6] = (45020, 12736), [7] = (46090, 12955) },
                ["13 x 12,7mm"] = new Dictionary<int, (double M, double V)> { [0] = (35900, 10840), [5] = (41340, 11915), [6] = (42310, 12125), [7] = (43310, 12334) },
                ["11 x 12,7mm"] = new Dictionary<int, (double M, double V)> { [0] = (30950, 9755), [5] = (35400, 10717), [6] = (36200, 10905), [7] = (37470, 11090) },
                ["10 x 12,7mm"] = new Dictionary<int, (double M, double V)> { [0] = (28380, 9212), [5] = (32490, 10118), [6] = (33260, 10294), [7] = (34500, 10469) },
                ["9 x 12,7mm"] = new Dictionary<int, (double M, double V)> { [0] = (25850, 8669), [5] = (29670, 9519), [6] = (30270, 9684), [7] = (30990, 9847) },
                ["8 x 12,7mm"] = new Dictionary<int, (double M, double V)> { [0] = (23200, 8126), [5] = (26580, 8920), [6] = (27180, 9073), [7] = (27830, 9226) },
                ["7 x 12,7mm"] = new Dictionary<int, (double M, double V)> { [0] = (20500, 7583), [5] = (23200, 8321), [6] = (23780, 8463), [7] = (24320, 8604) },
                ["5 x 12,7mm"] = new Dictionary<int, (double M, double V)> { [0] = (15400, 6497), [5] = (17000, 7122), [6] = (17330, 7242), [7] = (17720, 7361) },
            },
            ["LP50"] = new Dictionary<string, IReadOnlyDictionary<int, (double M, double V)>>
            {
                ["14 x 12,7mm"] = new Dictionary<int, (double M, double V)> { [0] = (50210, 13701), [5] = (55820, 14697), [6] = (56930, 14890), [7] = (58010, 15081) },
                ["13 x 12,7mm"] = new Dictionary<int, (double M, double V)> { [0] = (46950, 13128), [5] = (52430, 14078), [6] = (53430, 14261), [7] = (54450, 14442) },
                ["11 x 12,7mm"] = new Dictionary<int, (double M, double V)> { [0] = (40310, 11984), [5] = (44840, 12838), [6] = (45710, 13002), [7] = (46570, 13165) },
                ["10 x 12,7mm"] = new Dictionary<int, (double M, double V)> { [0] = (37060, 11411), [5] = (40780, 12218), [6] = (41950, 12373), [7] = (42750, 12526) },
                ["9 x 12,7mm"] = new Dictionary<int, (double M, double V)> { [0] = (33470, 10839), [5] = (37030, 11599), [6] = (37780, 11744), [7] = (38480, 11887) },
                ["8 x 12,7mm"] = new Dictionary<int, (double M, double V)> { [0] = (30200, 10266), [5] = (33270, 10979), [6] = (33880, 11115), [7] = (34520, 11249) },
                ["7 x 12,7mm"] = new Dictionary<int, (double M, double V)> { [0] = (26380, 9694), [5] = (29110, 10359), [6] = (29640, 10486), [7] = (30240, 10610) },
                ["5 x 12,7mm"] = new Dictionary<int, (double M, double V)> { [0] = (18990, 8549), [5] = (20980, 9119), [6] = (21550, 9227), [7] = (21970, 9333) },
            },
        };

    /// <summary>(Mmáx, Vmáx) na capa real: coluna exata (0/5/6/7); entre colunas, interpolação linear; acima de 7 cm, regra de
    /// três com a variação por cm entre as capas 5 e 7 (decisão do usuário 2026-12-07). Porte de lp_engine.capacidade.</summary>
    public static (double M, double V) Capacidade(string lp, string texto, double capa)
    {
        var col = TabelaCapas[lp][texto];
        if (capa < 0) throw new ArgumentOutOfRangeException(nameof(capa), $"capa negativa: {capa}");
        if (capa == Math.Floor(capa) && col.TryGetValue((int)capa, out var exato)) return exato;
        int a, b;
        if (capa > 7) (a, b) = (5, 7);
        else
        {
            var ks = col.Keys.OrderBy(k => k).ToList();
            a = ks.Where(k => k < capa).Max();
            b = ks.Where(k => k > capa).Min();
        }
        double f = (capa - a) / (b - a);
        return (col[a].M + (col[b].M - col[a].M) * f, col[a].V + (col[b].V - col[a].V) * f);
    }

    /// <summary>Mmáx/Vmáx usados: da planilha (capa 5) ou, com e.TabelaCapa, da tabela na capa real (JQ10).</summary>
    public static (double M, double V) MMaxVMax(TabelaLP t, ConfigLP c, EntradaLP e) =>
        e.TabelaCapa ? Capacidade(t.Nome, c.Texto, e.Capa) : (c.MMax, c.VMax);

    /// <summary>LP15 → LP50 (ordem de espessura; sugestão de troca — RJ6).</summary>
    public static readonly IReadOnlyList<string> OrdemLp = new[] { "LP15", "LP20", "LP26,5", "LP32", "LP40", "LP50" };

    /// <summary>'LP26.5' / ' lp26,5 ' → 'LP26,5'.</summary>
    public static string NormalizarLp(string? modelo)
    {
        var s = (modelo ?? "").Trim().ToUpperInvariant().Replace('.', ',');
        if (s.StartsWith("LP", StringComparison.Ordinal)) s = "LP" + s[2..].Trim();
        return s;
    }

    private static readonly Regex ReCabos = new(@"^\s*(\d+)\s*x\s*(\d+(?:[.,]\d+)?)\s*mm\s*$", RegexOptions.CultureInvariant);

    /// <summary>'11 x 12,7mm' → (11, 12.7); 'NÃO PASSA' → null (RJ5: LAJE-Número / LAJE-Diâmetro dos Cabos).</summary>
    public static (int N, double Diametro)? Cabos(string? texto)
    {
        var m = ReCabos.Match(texto ?? "");
        if (!m.Success) return null;
        return (int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
                double.Parse(m.Groups[2].Value.Replace(',', '.'), CultureInfo.InvariantCulture));
    }

    /// <summary>J3 = IF(H3&lt;C14, IF(I3&lt;D14, B14, B13), IF(H3&gt;C13, "NÃO PASSA", B13)) — copiado como está (SJ2).</summary>
    private static string EscolhaLp15(TabelaLP t, double h, double i, EntradaLP e)
    {
        var c13 = t.Configs[0];
        var c14 = t.Configs[1];
        var (m13, _) = MMaxVMax(t, c13, e);
        var (m14, v14) = MMaxVMax(t, c14, e);
        if (h < m14) return i < v14 ? c14.Texto : c13.Texto;
        return h > m13 ? NaoPassa : c13.Texto;
    }

    /// <summary>Linha {t.Linha} da Plan1 + a escolha J{t.Linha}.</summary>
    public static ResultadoLinhaLP CalcularLp(TabelaLP t, EntradaLP e)
    {
        double d = e.Sc;                                   // D = $L$3
        double gCapa = ((e.Capa + 1) / 100) * 2500;        // E = (($L$5+1)/100)*2500
        double q = t.Pp + d + gCapa;                       // F = C + D + E
        double g = e.Vao;                                  // G = L$4
        double h = (q * (g * g)) / 8;                      // H = (F*G^2)/8
        double i = (q * g) / 2;                            // I = (F*G)/2
        var checks = new Dictionary<string, bool>();
        string escolha;
        if (t.Nome == "LP15")
            escolha = EscolhaLp15(t, h, i, e);
        else
        {
            foreach (var k in t.Testadas)
            {
                var c = t.Configs[k];
                var (mMax, vMax) = MMaxVMax(t, c, e);
                checks[c.Texto] = mMax >= h && vMax >= i && t.VaoMax >= g;    // AND(M≥H, V≥I, vão_máx≥G)
            }
            escolha = t.Testadas.Select(k => t.Configs[k].Texto).FirstOrDefault(x => checks[x]) ?? NaoPassa;
        }
        var cb = Cabos(escolha);
        return new ResultadoLinhaLP(t.Nome, t.Pp, d, gCapa, q, g, h, i, t.VaoMax, checks, escolha, escolha != NaoPassa,
                                    cb?.N, cb?.Diametro);
    }

    /// <summary>Todas as LP (linhas 3–8), como a planilha.</summary>
    public static IReadOnlyDictionary<string, ResultadoLinhaLP> Calcular(EntradaLP e) =>
        OrdemLp.ToDictionary(n => n, n => CalcularLp(Tabelas[n], e));
}
