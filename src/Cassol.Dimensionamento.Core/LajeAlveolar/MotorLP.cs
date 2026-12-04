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
public sealed record EntradaLP(double Sc = 2000, double Vao = 7.8, double Capa = 5);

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
    private static string EscolhaLp15(TabelaLP t, double h, double i)
    {
        var c13 = t.Configs[0];
        var c14 = t.Configs[1];
        if (h < c14.MMax) return i < c14.VMax ? c14.Texto : c13.Texto;
        return h > c13.MMax ? NaoPassa : c13.Texto;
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
            escolha = EscolhaLp15(t, h, i);
        else
        {
            foreach (var k in t.Testadas)
            {
                var c = t.Configs[k];
                checks[c.Texto] = c.MMax >= h && c.VMax >= i && t.VaoMax >= g;    // AND(M≥H, V≥I, vão_máx≥G)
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
