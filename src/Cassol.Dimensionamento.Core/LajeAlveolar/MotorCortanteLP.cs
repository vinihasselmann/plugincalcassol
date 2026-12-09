namespace Cassol.Dimensionamento.Core.LajeAlveolar;

/// <summary>Constantes de uma aba da planilha de cortante (seção da LP), exatamente como na planilha (docs/02-planilha-LP-cortante.md).</summary>
public sealed record SecaoCortanteLP(string Nome, double H, double Ac, double AAlv, int NAlveolos, double BAlv, double DLinha,
                                     double Fck, double SbwExt, double SbwInt, double Fpi127, double FckAlv);

/// <summary>Entradas por caso (células da aba): D11 capa, M9/M10/M11 cabos, M12 Fpi, I11 alvéolos, H12 fck do preenchimento,
/// W2 carga total (kgf/m²) e W4 vão (m) — os dois últimos só para o comprimento a preencher.</summary>
public sealed record EntradaCortanteLP(string Lp, double Capa, int NFio7 = 0, int N95 = 0, int N127 = 0, double Fpi = 0,
                                       int NAlv = 0, double FckAlv = 0, double? Q = null, double? Vao = null);

/// <summary>
/// Motor da cortante das lajes LP com alvéolos preenchidos (etapa JA4) — porte de engine/lp_cortante_engine.py (oráculo;
/// golden tests/golden/lp_cortante_casos.json = Excel 16, 40 casos × 6 abas). NBR 14861 §7.3, kgf/m:
/// VRk1 (Q11) sem preenchimento, VRk1,a1 (Q20) fábrica, VRk1,a2 (Q29) obra, Lpreenc (W7) em cada apoio.
/// Operações na ordem do Excel/Python. Arquivo próprio: nada das vigas.
/// </summary>
public static class MotorCortanteLP
{
    public const double AreaFio7 = 0.385, Area95 = 0.548, Area127 = 0.987;   // E34:E36, cm²
    public const double Fpi95 = 6327;                                          // tabela auxiliar (cordoalha 9,5 a 0,75) — JQ12

    public static readonly IReadOnlyDictionary<string, SecaoCortanteLP> Secoes = new[]
    {
        new SecaoCortanteLP("LP15", 15, 1047.11, 95.03, 8, 11, 3.5, 50, 2 * 4.48, 24.4, 6327, 40),
        new SecaoCortanteLP("LP20", 20, 1289.93, 188.69, 6, 15.5, 3.5, 50, 2 * 5.4, 5 * 3.4, 10640, 30),
        new SecaoCortanteLP("LP26,5", 26.5, 1869.61, 268.8, 5, 18.5, 3.5, 50, 6.35 * 2, 3.9 * 4, 10640, 40),
        new SecaoCortanteLP("LP32", 32, 1948, 482.47, 4, 22.9, 3.5, 45, 6.5 * 2, 5.4 * 3, 11400, 40),
        new SecaoCortanteLP("LP40", 40, 2093, 696.12, 4, 23, 3.5, 50, 5.87 * 2, 5.3 * 3, 10640, 40),
        new SecaoCortanteLP("LP50", 50, 3296.86, 738.65, 4, 20.4, 3.5, 30, 23, 20.4, 11400, 30),
    }.ToDictionary(s => s.Nome);

    /// <summary>Entrada com os padrões da JQ12: Fpi da aba para 12,7 e 6 327 só com cordoalhas 9,5; fck do preenchimento da aba.</summary>
    public static EntradaCortanteLP EntradaPadrao(string lp, double capa, int n95 = 0, int n127 = 0, int nAlv = 0,
                                                  double? q = null, double? vao = null)
    {
        var s = Secoes[MotorLP.NormalizarLp(lp)];
        double fpi = n95 != 0 && n127 == 0 ? Fpi95 : s.Fpi127;
        return new EntradaCortanteLP(s.Nome, capa, 0, n95, n127, fpi, nAlv, s.FckAlv, q, vao);
    }

    /// <summary>Todas as variáveis da aba (chaves = as do Python/golden). "v"/"lpreenc" = null sem carga/vão (W7 = #DIV/0!).</summary>
    public static IReadOnlyDictionary<string, double?> Calcular(EntradaCortanteLP e)
    {
        var s = Secoes[MotorLP.NormalizarLp(e.Lp)];
        var r = new Dictionary<string, double?>();
        double m14 = s.SbwExt, m15 = s.SbwInt;
        r["sbw_ext"] = m14; r["sbw_int"] = m15;
        double d18 = 0.3 * Math.Pow(s.Fck, 2.0 / 3);                                  // D18 fctm
        double d19 = 0.7 * d18;                                                       // D19
        double d20 = d19 / 1.4;                                                       // D20
        double d21 = d20 * 10;                                                        // D21 kgf/cm²
        r["fctm"] = d18; r["fctk_inf"] = d19; r["fctd_mpa"] = d20; r["fctd"] = d21;
        double d22 = (e.NFio7 * AreaFio7) + (e.N95 * Area95) + (e.N127 * Area127);    // D22 As
        double d23 = m14 + m15;                                                       // D23 Σbw,1
        double d24 = (s.H + e.Capa) - s.DLinha;                                       // D24 d
        double h18 = 1.6 - (d24 / 100);                                               // H18 k
        double d25 = d22 / (d23 * d24);                                               // D25 ρ1
        double d26 = (0.8 * e.Fpi) * (e.NFio7 + e.N95 + e.N127);                      // D26 Np
        double d27 = d26 / s.Ac;                                                      // D27 σcp,1
        r["as_"] = d22; r["sbw1"] = d23; r["d"] = d24; r["k"] = h18; r["rho1"] = d25; r["np"] = d26; r["scp1"] = d27;
        double h14 = 0.85 * 5600 * Math.Pow(e.FckAlv, 1.0 / 2);                       // H14 Ec (preenchimento)
        double h15 = 0.85 * 5600 * Math.Pow(s.Fck, 1.0 / 2);                          // H15 Ep (laje)
        double h22 = s.Ac + (e.NAlv * s.AAlv);                                        // H22 Ac2
        double h23 = m14 + m15 + (0.5 * e.NAlv * s.BAlv * (h14 / h15));               // H23 Σbw,2
        double h25 = d22 / (h23 * d24);                                               // H25 ρ2
        double h27 = d26 / h22;                                                       // H27 σcp,2
        r["ec_alv"] = h14; r["ep"] = h15; r["ac2"] = h22; r["sbw2"] = h23; r["rho2"] = h25; r["scp2"] = h27;
        // sem preenchimento
        double q7 = 0.25 * d21 * h18 * (1.2 + (40 * d25)) * d23 * d24;
        double q8 = 0.15 * d27 * d23 * d24;
        double q9 = q7 + q8, q10 = q9 / 1.25, q11 = q10 / 1.4;
        r["vc1"] = q7; r["vp1"] = q8; r["vrd1_peca"] = q9; r["vrd1"] = q10; r["vrk1"] = q11;
        // fábrica
        double q16 = 0.25 * d21 * h18 * (1.2 + (40 * h25)) * h23 * d24;
        double q17 = 0.15 * h27 * h23 * d24;
        double q18 = q16 + q17, q19 = q18 / 1.25;
        r["vc2"] = q16; r["vp2"] = q17; r["vrd1_a1_peca"] = q18; r["vrd1_a1"] = q19; r["vrk1_a1"] = q19 / 1.4;
        // obra
        double q25 = 0.25 * d21 * h18 * (1.2 + (40 * h25)) * h23 * d24;
        double q26 = 0.15 * d27 * d23 * d24;
        double q27 = q25 + q26, q28 = q27 / 1.25;
        r["vc2_obra"] = q25; r["vp1_obra"] = q26; r["vrd1_a2_peca"] = q27; r["vrd1_a2"] = q28; r["vrk1_a2"] = q28 / 1.4;
        // comprimento a preencher (W5, W7)
        if (e.Q is not double q || e.Vao is not double vao || q * vao == 0)
        {
            r["v"] = e.Q is double q0 && e.Vao is double v0 ? (v0 * q0) / 2 : null;
            r["lpreenc"] = null;
        }
        else
        {
            double w5 = (vao * q) / 2;
            r["v"] = w5;
            r["lpreenc"] = ((vao / 2) - (((vao / 2) * q11) / w5)) + 0.15;            // W7
        }
        return r;
    }
}

/// <summary>Solução com alvéolos preenchidos (JA3/JA4).</summary>
public sealed record SolucaoAlveolosLP(string Escolha, int NCabos, double Diametro, int NAlveolos, int NAlveolosMax, double Comprimento,
                                       double V, double VrkSem, double VrkFabrica, string Tipo = AlveolosLP.TipoFabrica)
{
    /// <summary>JC4: "planilha de cortante" (AlveolosLP) ou a calculadora NBR (NbrLP — LP20/LP26,5).</summary>
    public string Metodo { get; init; } = "planilha de cortante";
    /// <summary>JC4: verificação pela calculadora NBR, quando é o método.</summary>
    public VerificacaoNbrLP? Nbr { get; init; }

    public string Texto => (NAlveolos == 0
        ? $"{Escolha} pela {Metodo}, sem preenchimento"
        : $"{Escolha} + {NAlveolos} alvéolos preenchidos ({Tipo.ToLowerInvariant()}) em {Comprimento.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',')} m em cada apoio")
        + TextoContinuidade;

    /// <summary>Continuidade da calculadora NBR (γM,A / γM,B), quando houver.</summary>
    public string TextoContinuidade => Nbr is not { } n || (n.GamaA <= 0 && n.GamaB <= 0) ? ""
        : $" + continuidade γM,A {n.GamaA.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)} / γM,B {n.GamaB.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}".Replace('.', ',');
}

/// <summary>
/// Alvéolos preenchidos (etapa JA4) — porte de engine/lp_alveolos.py (regras RA1–RA4, docs/17). Só quando a laje NÃO PASSA pela
/// tabela: configurações da planilha (menor → maior; nunca outras — processo fabril) que passam no momento e no vão; menor nº
/// de alvéolos (2 … nº da LP) com VRk1,a1 ≥ V; comprimento W7 (mínimo 0,15 m).
/// </summary>
public static class AlveolosLP
{
    public const string TipoFabrica = "Fábrica";
    public const int MinAlveolos = 2;
    public const double ComprimentoMin = 0.15;

    public static SolucaoAlveolosLP? Resolver(string lp, EntradaLP e, ResultadoLinhaLP det)
    {
        lp = MotorLP.NormalizarLp(lp);
        var t = MotorLP.Tabelas[lp];
        var sec = MotorCortanteLP.Secoes[lp];
        foreach (var k in t.Testadas)
        {
            var c = t.Configs[k];
            var (mMax, _) = MotorLP.MMaxVMax(t, c, e);
            if (det.Msd > mMax) continue;
            if (lp != "LP15" && det.Vao > t.VaoMax) continue;
            var (n, phi) = MotorLP.Cabos(c.Texto)!.Value;
            var (n95, n127) = phi == 9.5 ? (n, 0) : (0, n);
            var base0 = MotorCortanteLP.EntradaPadrao(lp, e.Capa, n95, n127, 0, det.Q, det.Vao);
            double vrkSem = MotorCortanteLP.Calcular(base0)["vrk1"]!.Value;
            for (int na = MinAlveolos; na <= sec.NAlveolos; na++)
            {
                var r = MotorCortanteLP.Calcular(base0 with { NAlv = na });
                double vrkFab = r["vrk1_a1"]!.Value;
                if (vrkFab >= det.Vsd)
                    return new SolucaoAlveolosLP(c.Texto, n, phi, na, sec.NAlveolos, Math.Max(r["lpreenc"]!.Value, ComprimentoMin),
                                                 det.Vsd, vrkSem, vrkFab);
            }
        }
        return null;
    }
}
