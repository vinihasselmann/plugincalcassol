// GERADO por tests/gerar_lp_nbr.py — não editar à mão. Porte C# (etapa JC4) de engine/lp_nbr_engine.py.
using static Cassol.Dimensionamento.Core.LajeAlveolar.FuncoesPlanilha;

namespace Cassol.Dimensionamento.Core.LajeAlveolar;

/// <summary>
/// Calculadora NBR 14861 de laje alveolar com preenchimento de alvéolos e continuidade (planilhas PREENCHIM+CONT, LP20 e
/// LP26,5) — réplica célula a célula, gerada da mesma tradução das fórmulas que o motor Python (paridade com o golden
/// tests/golden/lp_nbr_casos.json, validado no Excel). Cada linha = uma célula (aba!endereço + rótulo). Chaves: C = Calculadora,
/// G = Geral, F = Calculo de Flechas. Unidades da planilha (kN, m, mm, MPa).
/// </summary>
public static class MotorNbrLP
{
    public static readonly IReadOnlyList<string> Secoes = new[] { "LP20", "LP26,5" };

    /// <summary>Constantes / entradas de cada planilha (valores salvos no arquivo).</summary>
    public static readonly IReadOnlyDictionary<string, Dictionary<string, double>> Constantes = new Dictionary<string, Dictionary<string, double>>
    {
        ["LP26,5"] = new Dictionary<string, double>
        {
            ["C!D23"] = 7.3,   // Calculadora LAP-H26,5_10x12,7mm!D23 Llaje (m)
            ["C!D24"] = 0.15,   // Calculadora LAP-H26,5_10x12,7mm!D24 Lapoio (m)
            ["C!D26"] = 0.05,   // Calculadora LAP-H26,5_10x12,7mm!D26 gM,A
            ["C!D27"] = 0.0,   // Calculadora LAP-H26,5_10x12,7mm!D27 gM,B
            ["C!D28"] = 25.0,   // Calculadora LAP-H26,5_10x12,7mm!D28 q (kN/m2)
            ["C!D29"] = 10.0,   // Calculadora LAP-H26,5_10x12,7mm!D29 g3 (kN/m2)
            ["C!D37"] = 0.0,   // Calculadora LAP-H26,5_10x12,7mm!D37 n = número de cordoalhas (9,5 mm)
            ["C!D38"] = 80.0,   // Calculadora LAP-H26,5_10x12,7mm!D38 Pi (kN/cabo)
            ["C!D39"] = 55.0,   // Calculadora LAP-H26,5_10x12,7mm!D39 As,nom (mm²) - Cordoalha 9,5 mm
            ["C!D40"] = 10.0,   // Calculadora LAP-H26,5_10x12,7mm!D40 n = número de cordoalhas (12,7 mm)
            ["C!D41"] = 106.0,   // Calculadora LAP-H26,5_10x12,7mm!D41 Pi (kN/cabo)
            ["C!D42"] = 101.0,   // Calculadora LAP-H26,5_10x12,7mm!D42 As,nom (mm²) - Cordoalha 12,7 mm
            ["C!D44"] = 5.0,   // Calculadora LAP-H26,5_10x12,7mm!D44 Perdas Iniciais %
            ["C!D45"] = 20.0,   // Calculadora LAP-H26,5_10x12,7mm!D45 Perdas Totais %
            ["C!D46"] = 200.0,   // Calculadora LAP-H26,5_10x12,7mm!D46 Ep,(s) (kN/mm2)
            ["C!D55"] = 50.0,   // Calculadora LAP-H26,5_10x12,7mm!D55 fck (MPa)
            ["C!D56"] = 35.0,   // Calculadora LAP-H26,5_10x12,7mm!D56 fcj (1 dia) (MPa)
            ["C!D57"] = 40.0,   // Calculadora LAP-H26,5_10x12,7mm!D57 fck (capa) (Mpa)
            ["C!D67"] = 1.3,   // Calculadora LAP-H26,5_10x12,7mm!D67 gc (laje)
            ["C!D70"] = 265.0,   // Calculadora LAP-H26,5_10x12,7mm!D70 hlaje (mm)
            ["C!D71"] = 1245.0,   // Calculadora LAP-H26,5_10x12,7mm!D71 blaje (mm)
            ["C!D72"] = 35.0,   // Calculadora LAP-H26,5_10x12,7mm!D72 d` (mm)
            ["C!D73"] = 100.0,   // Calculadora LAP-H26,5_10x12,7mm!D73 hcapa (mm)
            ["C!D74"] = 2.0,   // Calculadora LAP-H26,5_10x12,7mm!D74
            ["C!D75"] = 44.0,   // Calculadora LAP-H26,5_10x12,7mm!D75 bw,int (mm)
            ["C!D76"] = 4.0,   // Calculadora LAP-H26,5_10x12,7mm!D76 número de nervuras internas
            ["C!D77"] = 66.0,   // Calculadora LAP-H26,5_10x12,7mm!D77 bw,ext (mm)
            ["C!D80"] = 186900.0,   // Calculadora LAP-H26,5_10x12,7mm!D80 Ac (mm²)
            ["C!D82"] = 1611094546.0,   // Calculadora LAP-H26,5_10x12,7mm!D82 Ic (mm4)
            ["C!D83"] = 133.15,   // Calculadora LAP-H26,5_10x12,7mm!D83 ycg (mm)
            ["C!D84"] = 180.0,   // Calculadora LAP-H26,5_10x12,7mm!D84 balv (mm)
            ["C!D100"] = 12.7,   // Calculadora LAP-H26,5_10x12,7mm!D100 f (mm) - Cord. Inferiores
            ["C!D101"] = 2.0,   // Calculadora LAP-H26,5_10x12,7mm!D101 número de cordoalhas inferiores / nervura
            ["C!D105"] = 50.0,   // Calculadora LAP-H26,5_10x12,7mm!D105 Cordoalhas Superiores com 9,5 mm
            ["C!D106"] = 0.0,   // Calculadora LAP-H26,5_10x12,7mm!D106 Número de cordoalhas superiores
            ["C!D113"] = 0.6,   // Calculadora LAP-H26,5_10x12,7mm!D113 fator de combinação ELS-F y1,fiss NBR6118
            ["C!D131"] = 1.8,   // Calculadora LAP-H26,5_10x12,7mm!D131 Coeficiente jp
            ["C!D132"] = 2.5,   // Calculadora LAP-H26,5_10x12,7mm!D132 Coeficiente jg1
            ["C!D133"] = 2.5,   // Calculadora LAP-H26,5_10x12,7mm!D133 Coeficiente jg2
            ["C!D134"] = 2.0,   // Calculadora LAP-H26,5_10x12,7mm!D134 Coeficiente  j(g3 + q)
            ["C!D135"] = 0.4,   // Calculadora LAP-H26,5_10x12,7mm!D135 fator de combinação y1,def
            ["G!D25"] = 50.0,   // Geral!D25 fck (alveolo) (MPa)
            ["G!D66"] = 0.0,   // Geral!D66 n (As,alv)
            ["G!D151"] = 30.0,   // Geral!D151 d''sup (mm)
            ["G!D225"] = 1.2,   // Geral!D225 a
            ["G!D300"] = 1.0,   // Geral!D300 es (%)
            ["G!O303"] = 1.5,   // Geral!O303 e(%)
        },
        ["LP20"] = new Dictionary<string, double>
        {
            ["C!D23"] = 7.3,   // Calculadora LAP-H20 Verificação!D23 Llaje (m)
            ["C!D24"] = 0.15,   // Calculadora LAP-H20 Verificação!D24 Lapoio (m)
            ["C!D26"] = 0.35,   // Calculadora LAP-H20 Verificação!D26 gM,A
            ["C!D27"] = 0.0,   // Calculadora LAP-H20 Verificação!D27 gM,B
            ["C!D28"] = 13.0,   // Calculadora LAP-H20 Verificação!D28 q (kN/m2)
            ["C!D29"] = 5.0,   // Calculadora LAP-H20 Verificação!D29 g3 (kN/m2)
            ["C!D37"] = 0.0,   // Calculadora LAP-H20 Verificação!D37 n = número de cordoalhas (9,5 mm)
            ["C!D38"] = 80.0,   // Calculadora LAP-H20 Verificação!D38 Pi (kN/cabo)
            ["C!D39"] = 55.0,   // Calculadora LAP-H20 Verificação!D39 As,nom (mm²) - Cordoalha 9,5 mm
            ["C!D40"] = 7.0,   // Calculadora LAP-H20 Verificação!D40 n = número de cordoalhas (12,7 mm)
            ["C!D41"] = 106.4,   // Calculadora LAP-H20 Verificação!D41 Pi (kN/cabo)
            ["C!D42"] = 101.0,   // Calculadora LAP-H20 Verificação!D42 As,nom (mm²) - Cordoalha 12,7 mm
            ["C!D44"] = 5.0,   // Calculadora LAP-H20 Verificação!D44 Perdas Iniciais %
            ["C!D45"] = 20.0,   // Calculadora LAP-H20 Verificação!D45 Perdas Totais %
            ["C!D46"] = 200.0,   // Calculadora LAP-H20 Verificação!D46 Ep,(s) (kN/mm2)
            ["C!D55"] = 50.0,   // Calculadora LAP-H20 Verificação!D55 fck (MPa)
            ["C!D56"] = 35.0,   // Calculadora LAP-H20 Verificação!D56 fcj (1 dia) (MPa)
            ["C!D57"] = 40.0,   // Calculadora LAP-H20 Verificação!D57 fck (capa) (Mpa)
            ["C!D67"] = 1.3,   // Calculadora LAP-H20 Verificação!D67 gc (laje)
            ["C!D70"] = 200.0,   // Calculadora LAP-H20 Verificação!D70 hlaje (mm)
            ["C!D71"] = 1245.0,   // Calculadora LAP-H20 Verificação!D71 blaje (mm)
            ["C!D72"] = 35.0,   // Calculadora LAP-H20 Verificação!D72 d` (mm)
            ["C!D73"] = 50.0,   // Calculadora LAP-H20 Verificação!D73 hcapa (mm)
            ["C!D74"] = 2.0,   // Calculadora LAP-H20 Verificação!D74
            ["C!D75"] = 38.0,   // Calculadora LAP-H20 Verificação!D75 bw,int (mm)
            ["C!D76"] = 5.0,   // Calculadora LAP-H20 Verificação!D76 número de nervuras internas
            ["C!D77"] = 59.0,   // Calculadora LAP-H20 Verificação!D77 bw,ext (mm)
            ["C!D80"] = 137795.0,   // Calculadora LAP-H20 Verificação!D80 Ac (mm²)
            ["C!D82"] = 671000000.0,   // Calculadora LAP-H20 Verificação!D82 Ic (mm4)
            ["C!D83"] = 101.5,   // Calculadora LAP-H20 Verificação!D83 ycg (mm)
            ["C!D84"] = 150.0,   // Calculadora LAP-H20 Verificação!D84 balv (mm)
            ["C!D100"] = 12.7,   // Calculadora LAP-H20 Verificação!D100 f (mm) - Cord. Inferiores
            ["C!D101"] = 1.0,   // Calculadora LAP-H20 Verificação!D101 número de cordoalhas inferiores / nervura
            ["C!D105"] = 50.0,   // Calculadora LAP-H20 Verificação!D105 Cordoalhas Superiores com 9,5 mm
            ["C!D106"] = 0.0,   // Calculadora LAP-H20 Verificação!D106 Número de cordoalhas superiores
            ["C!D113"] = 0.6,   // Calculadora LAP-H20 Verificação!D113 fator de combinação ELS-F y1,fiss NBR6118
            ["C!D131"] = 1.8,   // Calculadora LAP-H20 Verificação!D131 Coeficiente jp
            ["C!D132"] = 2.5,   // Calculadora LAP-H20 Verificação!D132 Coeficiente jg1
            ["C!D133"] = 2.5,   // Calculadora LAP-H20 Verificação!D133 Coeficiente jg2
            ["C!D134"] = 2.0,   // Calculadora LAP-H20 Verificação!D134 Coeficiente  j(g3 + q)
            ["C!D135"] = 0.4,   // Calculadora LAP-H20 Verificação!D135 fator de combinação y1,def
            ["G!D25"] = 50.0,   // Geral!D25 fck (alveolo) (MPa)
            ["G!D66"] = 0.0,   // Geral!D66 n (As,alv)
            ["G!D151"] = 30.0,   // Geral!D151 d''sup (mm)
            ["G!D225"] = 1.2,   // Geral!D225 a
            ["G!D300"] = 1.0,   // Geral!D300 es (%)
            ["G!O303"] = 1.5,   // Geral!O303 e(%)
        },
    };

    /// <summary>Recalcula todas as células vivas da calculadora da <paramref name="lp"/> ("LP20" ou "LP26,5");
    /// <paramref name="entrada"/> ({"C!D23": 7.8, …}) sobrescreve as constantes.</summary>
    public static Dictionary<string, V> CalcularCelulas(string lp, IReadOnlyDictionary<string, double>? entrada = null)
    {
        if (!Constantes.TryGetValue(lp, out var k0))
            throw new KeyNotFoundException($"calculadora NBR só para LP20 e LP26,5 (RC1), não {lp}");
        var c = new Dictionary<string, V>(400);
        foreach (var (k, x) in k0) c[k] = x;
        if (entrada is not null) foreach (var (k, x) in entrada) c[k] = x;
        V v(string k) => c.TryGetValue(k, out var x) ? x : 0.0;

        // Geral!D48 Pi (kN/cabo) - (12,7 mm)
        try { c["G!D48"] = v("C!D41"); } catch (ErroPlanilha) { c["G!D48"] = V.Erro; }
        // Geral!D47 n = número de cordoalhas (12,7 mm)
        try { c["G!D47"] = v("C!D40"); } catch (ErroPlanilha) { c["G!D47"] = V.Erro; }
        // Geral!D46 Pi (kN/cabo) - (9,5 mm)
        try { c["G!D46"] = v("C!D38"); } catch (ErroPlanilha) { c["G!D46"] = V.Erro; }
        // Geral!D45 n = número de cordoalhas (9,5 mm)
        try { c["G!D45"] = v("C!D37"); } catch (ErroPlanilha) { c["G!D45"] = V.Erro; }
        // Geral!D141 Perdas Iniciais % (1/100)
        try { c["G!D141"] = v("C!D44"); } catch (ErroPlanilha) { c["G!D141"] = V.Erro; }
        // Geral!D192 Perdas Iniciais (transitório) %
        try { c["G!D192"] = v("G!D141"); } catch (ErroPlanilha) { c["G!D192"] = V.Erro; }
        // Geral!D193 Np,0_inf (kN)
        try { c["G!D193"] = ((((v("G!D48") * v("G!D47")) + (v("G!D46") * v("G!D45")))) * ((1.0 - (v("G!D192") / 100.0)))); } catch (ErroPlanilha) { c["G!D193"] = V.Erro; }
        // Geral!D59 Ac (mm²)
        try { c["G!D59"] = v("C!D80"); } catch (ErroPlanilha) { c["G!D59"] = V.Erro; }
        // Geral!D184 Ac (m²)
        try { c["G!D184"] = (v("G!D59") * 1e-06); } catch (ErroPlanilha) { c["G!D184"] = V.Erro; }
        // Geral!D62 ycg (mm)
        try { c["G!D62"] = v("C!D83"); } catch (ErroPlanilha) { c["G!D62"] = V.Erro; }
        // Geral!D36 d` (mm)
        try { c["G!D36"] = v("C!D72"); } catch (ErroPlanilha) { c["G!D36"] = V.Erro; }
        // Geral!D143 ep,inf (mm)
        try { c["G!D143"] = (v("G!D62") - v("G!D36")); } catch (ErroPlanilha) { c["G!D143"] = V.Erro; }
        // Geral!D190 ep,inf (mm)
        try { c["G!D190"] = v("G!D143"); } catch (ErroPlanilha) { c["G!D190"] = V.Erro; }
        // Geral!D158 ycg (mm)
        try { c["G!D158"] = v("G!D62"); } catch (ErroPlanilha) { c["G!D158"] = V.Erro; }
        // Geral!D188 ycg,inf (mm)
        try { c["G!D188"] = v("G!D158"); } catch (ErroPlanilha) { c["G!D188"] = V.Erro; }
        // Geral!D61 Ic (mm4)
        try { c["G!D61"] = v("C!D82"); } catch (ErroPlanilha) { c["G!D61"] = V.Erro; }
        // Geral!D187 Ic (mm4)
        try { c["G!D187"] = v("G!D61"); } catch (ErroPlanilha) { c["G!D187"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D25 Lef (m)
        try { c["C!D25"] = (lp == "LP20" ? (V)((v("C!D23") - (v("C!D24") * 2.0))) : (V)((v("C!D23") - v("C!D24")))); } catch (ErroPlanilha) { c["C!D25"] = V.Erro; }
        // Geral!D173 L (m) - vão laje bi-apoiada
        try { c["G!D173"] = v("C!D25"); } catch (ErroPlanilha) { c["G!D173"] = V.Erro; }
        // Geral!D145 f (mm) - Cord. Inferiores
        try { c["G!D145"] = v("C!D100"); } catch (ErroPlanilha) { c["G!D145"] = V.Erro; }
        // Geral!D183 L(x) = 1,2.Lpt1 = 1,2.70f (m)
        try { c["G!D183"] = (((1.2 * 70.0) * v("G!D145")) / 1000.0); } catch (ErroPlanilha) { c["G!D183"] = V.Erro; }
        // Geral!D185 Mpp,x (kN.m)
        try { c["G!D185"] = (((((v("G!D184") * 25.0) * v("G!D173")) / 2.0) * v("G!D183")) - (((25.0 * v("G!D184")) * _pot(v("G!D183"), 2.0)) / 2.0)); } catch (ErroPlanilha) { c["G!D185"] = V.Erro; }
        // Geral!D176 sx,sup (kN/m²)
        try { c["G!D176"] = (((v("G!D193") / v("G!D184")) - (((((v("G!D193") * v("G!D190")) / 1000.0) * v("G!D188")) / 1000.0) / ((v("G!D187") * 1e-12)))) + (((v("G!D185") * v("G!D188")) / 1000.0) / ((v("G!D187") * 1e-12)))); } catch (ErroPlanilha) { c["G!D176"] = V.Erro; }
        // Geral!D175 sx,sup (MPa)
        try { c["G!D175"] = (v("G!D176") / 1000.0); } catch (ErroPlanilha) { c["G!D175"] = V.Erro; }
        // Geral!D149 Pi,sup (kN/cabo)
        try { c["G!D149"] = v("C!D105"); } catch (ErroPlanilha) { c["G!D149"] = V.Erro; }
        // Geral!D177 n. cordoalhas superiores (totais)
        try { c["G!D177"] = v("C!D106"); } catch (ErroPlanilha) { c["G!D177"] = V.Erro; }
        // Geral!D197 Np,0_sup (kN)
        try { c["G!D197"] = ((v("G!D149") * v("G!D177")) * ((1.0 - (v("G!D141") / 100.0)))); } catch (ErroPlanilha) { c["G!D197"] = V.Erro; }
        // Geral!D34 hlaje (mm)
        try { c["G!D34"] = v("C!D70"); } catch (ErroPlanilha) { c["G!D34"] = V.Erro; }
        // Geral!D152 ep,sup (mm)
        try { c["G!D152"] = (-(((v("G!D34") - v("G!D158")) - v("G!D151")))); } catch (ErroPlanilha) { c["G!D152"] = V.Erro; }
        // Geral!D191 ep,sup(mm)
        try { c["G!D191"] = v("G!D152"); } catch (ErroPlanilha) { c["G!D191"] = V.Erro; }
        // Geral!D159 h (mm)
        try { c["G!D159"] = v("G!D34"); } catch (ErroPlanilha) { c["G!D159"] = V.Erro; }
        // Geral!D189 ycg,sup (mm)
        try { c["G!D189"] = (v("G!D159") - v("G!D188")); } catch (ErroPlanilha) { c["G!D189"] = V.Erro; }
        // Geral!D178 sp0,sup (kN/m²)
        try { c["G!D178"] = ((v("G!D197") / v("G!D184")) + (((((v("G!D197") * (-v("G!D191"))) / 1000.0) * ((v("G!D189") / 1000.0))) / ((v("G!D187") * 1e-13))) / 1000.0)); } catch (ErroPlanilha) { c["G!D178"] = V.Erro; }
        // Geral!D179 sx,sup_resut (MPa)
        try { c["G!D179"] = (v("G!D175") + (v("G!D178") / 1000.0)); } catch (ErroPlanilha) { c["G!D179"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D103 sx,sup (MPa)
        try { c["C!D103"] = v("G!D179"); } catch (ErroPlanilha) { c["C!D103"] = V.Erro; }
        // Geral!D23 fcj (1 dia) (MPa)
        try { c["G!D23"] = v("C!D56"); } catch (ErroPlanilha) { c["G!D23"] = V.Erro; }
        // Geral!D172 fctm,j (1 dia)
        try { c["G!D172"] = (-((0.3 * _pot((v("G!D23")), ((2.0 / 3.0)))))); } catch (ErroPlanilha) { c["G!D172"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D104 fctm,j (1 dia)  (MPa)
        try { c["C!D104"] = v("G!D172"); } catch (ErroPlanilha) { c["C!D104"] = V.Erro; }
        // Geral!D198 Np,0,Res (kN)
        try { c["G!D198"] = (v("G!D197") + v("G!D193")); } catch (ErroPlanilha) { c["G!D198"] = V.Erro; }
        // Geral!D51 Perdas Totais %
        try { c["G!D51"] = v("C!D45"); } catch (ErroPlanilha) { c["G!D51"] = V.Erro; }
        // Geral!D207 Perdas (transitório) %
        try { c["G!D207"] = v("G!D51"); } catch (ErroPlanilha) { c["G!D207"] = V.Erro; }
        // Geral!D208 Np,Res (final) (kN)
        try { c["G!D208"] = (v("G!D198") * ((1.0 - (((v("G!D207") - v("G!D141"))) / 100.0)))); } catch (ErroPlanilha) { c["G!D208"] = V.Erro; }
        // Geral!D227 Np,Res (final) (kN)
        try { c["G!D227"] = v("G!D208"); } catch (ErroPlanilha) { c["G!D227"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D43 As,total (mm²)
        try { c["C!D43"] = ((v("C!D42") * v("C!D40")) + (v("C!D37") * v("C!D39"))); } catch (ErroPlanilha) { c["C!D43"] = V.Erro; }
        // Geral!D49 As (mm²)
        try { c["G!D49"] = v("C!D43"); } catch (ErroPlanilha) { c["G!D49"] = V.Erro; }
        // Geral!D58 Ep,(s) (kN/mm2)
        try { c["G!D58"] = v("C!D46"); } catch (ErroPlanilha) { c["G!D58"] = V.Erro; }
        // Geral!D22 fck (MPa)
        try { c["G!D22"] = v("C!D55"); } catch (ErroPlanilha) { c["G!D22"] = V.Erro; }
        // Geral!D31 Ec,laje (kN/mm2)
        try { c["G!D31"] = ((5600.0 * (_pot(v("G!D22"), ((1.0 / 2.0))))) / 1000.0); } catch (ErroPlanilha) { c["G!D31"] = V.Erro; }
        // Geral!D212 ap = Ep(s) / Ec
        try { c["G!D212"] = (v("G!D58") / v("G!D31")); } catch (ErroPlanilha) { c["G!D212"] = V.Erro; }
        // Geral!D232 Ac,hom (mm²)
        try { c["G!D232"] = (v("G!D59") + (v("G!D49") * ((v("G!D212") - 1.0)))); } catch (ErroPlanilha) { c["G!D232"] = V.Erro; }
        // Geral!D199 ep,Result. (mm)
        try { c["G!D199"] = ((((v("G!D197") * v("G!D191")) + (v("G!D193") * v("G!D190")))) / v("G!D198")); } catch (ErroPlanilha) { c["G!D199"] = V.Erro; }
        // Geral!D246 ep,res,final (mm)
        try { c["G!D246"] = v("G!D199"); } catch (ErroPlanilha) { c["G!D246"] = V.Erro; }
        // Geral!D35 blaje (mm)
        try { c["G!D35"] = v("C!D71"); } catch (ErroPlanilha) { c["G!D35"] = V.Erro; }
        // Geral!D37 hcapa (mm)
        try { c["G!D37"] = v("C!D73"); } catch (ErroPlanilha) { c["G!D37"] = V.Erro; }
        // Geral!D24 fck (capa) (Mpa)
        try { c["G!D24"] = v("C!D57"); } catch (ErroPlanilha) { c["G!D24"] = V.Erro; }
        // Geral!D32 Ec,capa (kN/mm2)
        try { c["G!D32"] = ((5600.0 * (_pot(v("G!D24"), ((1.0 / 2.0))))) / 1000.0); } catch (ErroPlanilha) { c["G!D32"] = V.Erro; }
        // Geral!D238 Icapa (mm4)
        try { c["G!D238"] = (((v("G!D35") * _pot(v("G!D37"), 3.0)) / 12.0) * ((v("G!D32") / v("G!D31")))); } catch (ErroPlanilha) { c["G!D238"] = V.Erro; }
        // Geral!D237 Acapa (mm²)
        try { c["G!D237"] = (((v("G!D35") * v("G!D37")) * v("G!D32")) / v("G!D31")); } catch (ErroPlanilha) { c["G!D237"] = V.Erro; }
        // Geral!D239 ycg,capa (mm)
        try { c["G!D239"] = (v("G!D37") / 2.0); } catch (ErroPlanilha) { c["G!D239"] = V.Erro; }
        // Geral!D230 Ac (mm²)
        try { c["G!D230"] = v("G!D59"); } catch (ErroPlanilha) { c["G!D230"] = V.Erro; }
        // Geral!D210 ycg (mm)
        try { c["G!D210"] = v("G!D188"); } catch (ErroPlanilha) { c["G!D210"] = V.Erro; }
        // Geral!D229 ycg (mm)
        try { c["G!D229"] = v("G!D210"); } catch (ErroPlanilha) { c["G!D229"] = V.Erro; }
        // Geral!D231 ap = Ep(s) / Ec
        try { c["G!D231"] = (v("G!D58") / v("G!D31")); } catch (ErroPlanilha) { c["G!D231"] = V.Erro; }
        // Geral!D41 d (mm)
        try { c["G!D41"] = (v("G!D34") - v("G!D36")); } catch (ErroPlanilha) { c["G!D41"] = V.Erro; }
        // Geral!D42 dtot = d + hcapa (mm)
        try { c["G!D42"] = (v("G!D41") + v("G!D37")); } catch (ErroPlanilha) { c["G!D42"] = V.Erro; }
        // Geral!D240 ycc,hom (mm)
        try { c["G!D240"] = (((((v("G!D237") * v("G!D239")) + (v("G!D230") * v("G!D229"))) + ((v("G!D49") * ((v("G!D231") - 1.0))) * v("G!D42")))) / v("G!D232")); } catch (ErroPlanilha) { c["G!D240"] = V.Erro; }
        // Geral!D228 Ic (mm4)
        try { c["G!D228"] = v("G!D61"); } catch (ErroPlanilha) { c["G!D228"] = V.Erro; }
        // Geral!D243 Ihom,final,cc (mm4)
        try { c["G!D243"] = ((((v("G!D238") + (v("G!D237") * _pot(((v("G!D240") - v("G!D239"))), 2.0))) + v("G!D228")) + (v("G!D230") * _pot(((v("G!D240") - v("G!D229"))), 2.0))) + ((v("G!D49") * ((v("G!D231") - 1.0))) * _pot(((v("G!D240") - v("G!D42"))), 2.0))); } catch (ErroPlanilha) { c["G!D243"] = V.Erro; }
        // Geral!D242 yt,hom,final (mm)
        try { c["G!D242"] = (v("G!D42") - v("G!D240")); } catch (ErroPlanilha) { c["G!D242"] = V.Erro; }
        // Geral!D244 Wt,hom,final,cc (mm3)
        try { c["G!D244"] = (v("G!D243") / v("G!D242")); } catch (ErroPlanilha) { c["G!D244"] = V.Erro; }
        // Geral!D27 fctk,inf (MPa) - 28 dias
        try { c["G!D27"] = (((0.3 * _pot((v("G!D22")), ((2.0 / 3.0))))) * 0.7); } catch (ErroPlanilha) { c["G!D27"] = V.Erro; }
        // Geral!D245 fctm (MPa)
        try { c["G!D245"] = v("G!D27"); } catch (ErroPlanilha) { c["G!D245"] = V.Erro; }
        // Geral!D224 Mcr,s.capa (kN.m) / peça
        try { c["G!D224"] = ((((((v("G!D227") / v("G!D232")) + ((v("G!D227") * v("G!D246")) / v("G!D244"))) + (v("G!D225") * ((v("G!D245") / 1000.0))))) * v("G!D244")) / 1000.0); } catch (ErroPlanilha) { c["G!D224"] = V.Erro; }
        // Geral!D265 Mcr,s.capa (kN.m) / peça
        try { c["G!D265"] = v("G!D224"); } catch (ErroPlanilha) { c["G!D265"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D109 Mr,c.capa (kN.m) / peça
        try { c["C!D109"] = v("G!D265"); } catch (ErroPlanilha) { c["C!D109"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D112 Vão entre apoios (m)
        try { c["C!D112"] = v("C!D25"); } catch (ErroPlanilha) { c["C!D112"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D30 [q + g3]Sk (kN/m2)
        try { c["C!D30"] = (v("C!D28") + v("C!D29")); } catch (ErroPlanilha) { c["C!D30"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D114 fator de combinação efetivo ELS-F y1,fiss,ef
        try { c["C!D114"] = ((((v("C!D28") + (v("C!D29") / v("C!D113")))) / (v("C!D30"))) * v("C!D113")); } catch (ErroPlanilha) { c["C!D114"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!G27 Coef. Engast. Parcial Direito (g < 85%)
        try { c["C!G27"] = v("C!D26"); } catch (ErroPlanilha) { c["C!G27"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!G28 Sobrecarga Variável
        try { c["C!G28"] = ((v("C!G27") * 2.0) / ((3.0 - v("C!G27")))); } catch (ErroPlanilha) { c["C!G28"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!G29 Sobrecarga Permanente
        try { c["C!G29"] = v("C!D27"); } catch (ErroPlanilha) { c["C!G29"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!G30 Sobrecarga Máxima de Serviço (Combinação Rara)
        try { c["C!G30"] = ((v("C!G29") * 2.0) / ((3.0 - v("C!G29")))); } catch (ErroPlanilha) { c["C!G30"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!G32 Sobrecarga Crítica no ELU - MRd
        try { c["C!G32"] = (((((((3.0 * v("C!G28")) * ((2.0 - v("C!G30")))) / ((4.0 - (v("C!G28") * v("C!G30"))))) * 1.0) / 12.0) * v("C!D30")) * _pot(v("C!D25"), 2.0)); } catch (ErroPlanilha) { c["C!G32"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!G33 Sobrecarga Crítica no ELS-F - Mr
        try { c["C!G33"] = (((((((3.0 * v("C!G30")) * ((2.0 - v("C!G28")))) / ((4.0 - (v("C!G28") * v("C!G30"))))) * 1.0) / 12.0) * v("C!D30")) * _pot(v("C!D25"), 2.0)); } catch (ErroPlanilha) { c["C!G33"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!G35
        try { c["C!G35"] = ((((1.0 / 8.0) * v("C!D30")) * _pot(v("C!D25"), 2.0)) - (((v("C!G32") + v("C!G33"))) / 2.0)); } catch (ErroPlanilha) { c["C!G35"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!G36 Características da Armadura Ativa
        try { c["C!G36"] = ((v("C!G35") / (((((1.0 / 8.0)) * _pot(v("C!D25"), 2.0)) * v("C!D30")))) * 100.0); } catch (ErroPlanilha) { c["C!G36"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!G40 n = número de cordoalhas (12,7 mm)
        try { c["C!G40"] = (100.0 / v("C!G36")); } catch (ErroPlanilha) { c["C!G40"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D115 q + g3 (kN/m2)
        try { c["C!D115"] = (((((v("C!D109") - ((((((((((v("C!D73") * v("C!D71")) / 1000000.0)) * 7.0) / 5.0) + (v("C!D80") / 1000000.0))) * 25.0) * _pot(v("C!D112"), 2.0)) / 8.0))) * (((8.0 / v("C!D114")) / _pot(v("C!D112"), 2.0)))) / ((v("C!D71") / 1000.0))) * v("C!G40")); } catch (ErroPlanilha) { c["C!D115"] = V.Erro; }
        // Geral!D55 σpi (MPa)
        try { c["G!D55"] = (((((v("G!D48") * v("G!D47")) + (v("G!D46") * v("G!D45")))) / (v("G!D49"))) * 1000.0); } catch (ErroPlanilha) { c["G!D55"] = V.Erro; }
        // Geral!D292 spi (MPa)
        try { c["G!D292"] = v("G!D55"); } catch (ErroPlanilha) { c["G!D292"] = V.Erro; }
        // Geral!D226 Perdas (transitório) %
        try { c["G!D226"] = v("G!D51"); } catch (ErroPlanilha) { c["G!D226"] = V.Erro; }
        // Geral!D288 Perdas Totais (%)
        try { c["G!D288"] = v("G!D226"); } catch (ErroPlanilha) { c["G!D288"] = V.Erro; }
        // Geral!D294 sp,final (MPa)
        try { c["G!D294"] = (v("G!D292") * ((1.0 - (v("G!D288") / 100.0)))); } catch (ErroPlanilha) { c["G!D294"] = V.Erro; }
        // Geral!D298 epn (%)
        try { c["G!D298"] = ((v("G!D294") / ((v("G!D58") * 1000.0))) * 100.0); } catch (ErroPlanilha) { c["G!D298"] = V.Erro; }
        // Geral!D52 Npi (kN)
        try { c["G!D52"] = (((v("G!D48") * v("G!D47")) + (v("G!D46") * v("G!D45")))); } catch (ErroPlanilha) { c["G!D52"] = V.Erro; }
        // Geral!D289 Np,0 (kN)
        try { c["G!D289"] = v("G!D52"); } catch (ErroPlanilha) { c["G!D289"] = V.Erro; }
        // Geral!D287 Perdas Iniciais (%)
        try { c["G!D287"] = v("G!D141"); } catch (ErroPlanilha) { c["G!D287"] = V.Erro; }
        // Geral!D290 Np,i (kN)
        try { c["G!D290"] = (v("G!D289") * ((1.0 - (v("G!D287") / 100.0)))); } catch (ErroPlanilha) { c["G!D290"] = V.Erro; }
        // Geral!D305 Ac,hom (mm²)
        try { c["G!D305"] = v("G!D232"); } catch (ErroPlanilha) { c["G!D305"] = V.Erro; }
        // Geral!D308 ep,res,final (mm)
        try { c["G!D308"] = (v("G!D246") / 1000.0); } catch (ErroPlanilha) { c["G!D308"] = V.Erro; }
        // Geral!D209 Ic (mm4)
        try { c["G!D209"] = v("G!D61"); } catch (ErroPlanilha) { c["G!D209"] = V.Erro; }
        // Geral!D213 Ac,hom (mm²)
        try { c["G!D213"] = (v("G!D59") + (v("G!D49") * ((v("G!D212") - 1.0)))); } catch (ErroPlanilha) { c["G!D213"] = V.Erro; }
        // Geral!D215 ysc,hom (mm)
        try { c["G!D215"] = ((((v("G!D210") * v("G!D59")) + ((v("G!D49") * ((v("G!D212") - 1.0))) * v("G!D41")))) / v("G!D213")); } catch (ErroPlanilha) { c["G!D215"] = V.Erro; }
        // Geral!D233 Ic,hom,inic,sc (mm4)
        try { c["G!D233"] = ((v("G!D209") + (v("G!D59") * _pot(((v("G!D210") - v("G!D215"))), 2.0))) + ((v("G!D49") * ((v("G!D212") - 1.0))) * _pot(((v("G!D41") - v("G!D215"))), 2.0))); } catch (ErroPlanilha) { c["G!D233"] = V.Erro; }
        // Geral!D306 Ic,hom,inic,sc (mm4)
        try { c["G!D306"] = v("G!D233"); } catch (ErroPlanilha) { c["G!D306"] = V.Erro; }
        // Geral!D89 Ac (m²)
        try { c["G!D89"] = (v("G!D59") * 1e-06); } catch (ErroPlanilha) { c["G!D89"] = V.Erro; }
        // Geral!D104 Ac (m²)
        try { c["G!D104"] = v("G!D89"); } catch (ErroPlanilha) { c["G!D104"] = V.Erro; }
        // Geral!D118 Ac (m²)
        try { c["G!D118"] = v("G!D104"); } catch (ErroPlanilha) { c["G!D118"] = V.Erro; }
        // Geral!B130
        try { c["G!B130"] = v("C!D25"); } catch (ErroPlanilha) { c["G!B130"] = V.Erro; }
        // Geral!B267
        try { c["G!B267"] = v("G!B130"); } catch (ErroPlanilha) { c["G!B267"] = V.Erro; }
        // Geral!D295 L (m) - vão laje bi-apoiada
        try { c["G!D295"] = v("G!B267"); } catch (ErroPlanilha) { c["G!D295"] = V.Erro; }
        // Geral!D297 Mg1 (kN.m)
        try { c["G!D297"] = (((v("G!D118") * 25.0) * _pot(v("G!D295"), 2.0)) / 8.0); } catch (ErroPlanilha) { c["G!D297"] = V.Erro; }
        // Geral!D296 scg,cabos (kN/m2)
        try { c["G!D296"] = ((((((v("G!D290") / (v("G!D305"))) + ((v("G!D290") * _pot(((v("G!D308") * 1000.0)), 2.0)) / (v("G!D306"))))) - ((((v("G!D297") * 1000.0) * v("G!D308")) * 1000.0) / v("G!D306")))) * 1000000.0); } catch (ErroPlanilha) { c["G!D296"] = V.Erro; }
        // Geral!D299 ecp (%) - CG Concreto
        try { c["G!D299"] = ((v("G!D296") / ((v("G!D31") * 1000000.0))) * 100.0); } catch (ErroPlanilha) { c["G!D299"] = V.Erro; }
        // Geral!D301 etotal (%)
        try { c["G!D301"] = ((v("G!D298") + v("G!D299")) + v("G!D300")); } catch (ErroPlanilha) { c["G!D301"] = V.Erro; }
        // Geral!N306 Ic,hom,inic,sc (mm4)
        try { c["G!N306"] = ((((((1507.0 - 1496.0)) * ((v("G!D301") - 1.25))) / ((1.5 - 1.25))) + 1496.0)); } catch (ErroPlanilha) { c["G!N306"] = V.Erro; }
        // Geral!O306 Ic,hom,inic,sc (mm4)
        try { c["G!O306"] = ((((((1517.0 - 1507.0)) * ((v("G!D301") - 1.5))) / ((1.75 - 1.5))) + 1507.0)); } catch (ErroPlanilha) { c["G!O306"] = V.Erro; }
        // Geral!D302 spd (MPa)
        try { c["G!D302"] = (_vf(_lt(v("G!D301"), v("G!O303"))) ? (V)(v("G!N306")) : (V)(v("G!O306"))); } catch (ErroPlanilha) { c["G!D302"] = V.Erro; }
        // Geral!D304 Ap (m²)
        try { c["G!D304"] = (v("G!D49") / 1000000.0); } catch (ErroPlanilha) { c["G!D304"] = V.Erro; }
        // Geral!D303 Ft (kN)
        try { c["G!D303"] = ((v("G!D302") * v("G!D304")) * 1000.0); } catch (ErroPlanilha) { c["G!D303"] = V.Erro; }
        // Geral!D309 x (m)
        try { c["G!D309"] = (v("G!D303") / ((((((((0.8 * (v("G!D35"))) * v("G!D32")) / v("G!D31")) / 1000.0) * v("G!D24")) / v("C!D67")) * 1000.0))); } catch (ErroPlanilha) { c["G!D309"] = V.Erro; }
        // Geral!D310 z (m)
        try { c["G!D310"] = (((v("G!D42") / 1000.0) - (0.4 * v("G!D309")))); } catch (ErroPlanilha) { c["G!D310"] = V.Erro; }
        // Geral!D286 MRd (kN.m) / peça
        try { c["G!D286"] = (v("G!D303") * v("G!D310")); } catch (ErroPlanilha) { c["G!D286"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D118 MRd (kN.m) / peça
        try { c["C!D118"] = v("G!D286"); } catch (ErroPlanilha) { c["C!D118"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D85 g1 (kN/m2)
        try { c["C!D85"] = (((v("C!D80") * 25.0) / 1.245) / 1000000.0); } catch (ErroPlanilha) { c["C!D85"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D86 g2 (kN/m2)
        try { c["C!D86"] = (((((v("C!D73") * v("C!D71"))) * 25.0) / 1.245) / 1000000.0); } catch (ErroPlanilha) { c["C!D86"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D124 q + g3 (kN/m2)
        try { c["C!D124"] = (((((((v("C!D118") - ((((((1.3 * v("C!D85")) + (((1.4 * v("C!D86")) * 6.0) / 5.0))) * _pot(v("C!D25"), 2.0)) / 8.0) * 1.245))) * 8.0) / _pot(v("C!D25"), 2.0)) / 1.245) * v("C!G40")) / 1.4); } catch (ErroPlanilha) { c["C!D124"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D141 Vão entre apoios (m)
        try { c["C!D141"] = v("C!D25"); } catch (ErroPlanilha) { c["C!D141"] = V.Erro; }
        // Calculo de Flechas!D30 Np,0,Res (transit) (kN)
        try { c["F!D30"] = v("G!D198"); } catch (ErroPlanilha) { c["F!D30"] = V.Erro; }
        // Calculo de Flechas!D32 ep,Result. (mm)
        try { c["F!D32"] = v("G!D199"); } catch (ErroPlanilha) { c["F!D32"] = V.Erro; }
        // Calculo de Flechas!C19 L (m)
        try { c["F!C19"] = v("C!D25"); } catch (ErroPlanilha) { c["F!C19"] = V.Erro; }
        // Calculo de Flechas!B24
        try { c["F!B24"] = v("F!C19"); } catch (ErroPlanilha) { c["F!B24"] = V.Erro; }
        // Geral!D214 Ic,hom (mm4)
        try { c["G!D214"] = ((v("G!D209") + (v("G!D59") * _pot(((v("G!D210") - v("G!D215"))), 2.0))) + ((v("G!D49") * ((v("G!D212") - 1.0))) * _pot(((v("G!D41") - v("G!D215"))), 2.0))); } catch (ErroPlanilha) { c["G!D214"] = V.Erro; }
        // Calculo de Flechas!D34 Ic,hom (m4)
        try { c["F!D34"] = (v("G!D214") / 1000000000000.0); } catch (ErroPlanilha) { c["F!D34"] = V.Erro; }
        // Geral!D30 Ec,laje (1 dia) (kN/mm2)
        try { c["G!D30"] = ((5600.0 * (_pot(v("G!D23"), ((1.0 / 2.0))))) / 1000.0); } catch (ErroPlanilha) { c["G!D30"] = V.Erro; }
        // Calculo de Flechas!D33 Ec,laje (1 dia) (kN/m2)
        try { c["F!D33"] = (v("G!D30") * 1000000.0); } catch (ErroPlanilha) { c["F!D33"] = V.Erro; }
        // Calculo de Flechas!D35 EI_Laje (1dia) (kN.m2)
        try { c["F!D35"] = (v("F!D34") * v("F!D33")); } catch (ErroPlanilha) { c["F!D35"] = V.Erro; }
        // Calculo de Flechas!D36 g1 (kN/m2)
        try { c["F!D36"] = ((v("G!D89") / ((v("G!D35") / 1000.0))) * 25.0); } catch (ErroPlanilha) { c["F!D36"] = V.Erro; }
        // Calculo de Flechas!G24
        try { c["F!G24"] = (((((((-v("F!D30")) * ((v("F!D32") / 1000.0))) * _pot((v("F!B24")), 2.0)) / 8.0) / v("F!D35")) * 1000.0) + (((((5.0 * v("F!D36")) * _pot(v("F!B24"), 4.0)) / 384.0) / v("F!D35")) * 1000.0)); } catch (ErroPlanilha) { c["F!G24"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!N159 Variação na contraflecha antes do transporte - Comission 6.1 Hollow Co
        try { c["C!N159"] = v("F!G24"); } catch (ErroPlanilha) { c["C!N159"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D142 Contra-Flecha Inicial (mm) no tempo t0
        try { c["C!D142"] = v("C!N159"); } catch (ErroPlanilha) { c["C!D142"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D143 Contra-Flecha com Estocagem de 30 dias (mm)
        try { c["C!D143"] = (v("C!D142") * v("C!D131")); } catch (ErroPlanilha) { c["C!D143"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D144 Contra-Flecha com Estocagem de 15 dias (mm)
        try { c["C!D144"] = (v("C!D142") * 1.5); } catch (ErroPlanilha) { c["C!D144"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D145 Limite para Contra-Flecha Final (mm)
        try { c["C!D145"] = (((-v("C!D141")) * 1000.0) / 250.0); } catch (ErroPlanilha) { c["C!D145"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D32 [q + g3]MRd (kN/m2)
        try { c["C!D32"] = v("C!D124"); } catch (ErroPlanilha) { c["C!D32"] = V.Erro; }
        // Calculo de Flechas!C24
        try { c["F!C24"] = v("C!D32"); } catch (ErroPlanilha) { c["F!C24"] = V.Erro; }
        // Geral!D60 Ac + Acapa (mm²)
        try { c["G!D60"] = (v("G!D59") + (((v("G!D37") * v("G!D35")) * v("G!D32")) / v("G!D31"))); } catch (ErroPlanilha) { c["G!D60"] = V.Erro; }
        // Geral!D253 Ac + Acapa (m²)
        try { c["G!D253"] = (v("G!D60") * 1e-06); } catch (ErroPlanilha) { c["G!D253"] = V.Erro; }
        // Geral!D252 Ac (m²)
        try { c["G!D252"] = (v("G!D59") * 1e-06); } catch (ErroPlanilha) { c["G!D252"] = V.Erro; }
        // Geral!D313 Ac (m²)
        try { c["G!D313"] = v("G!D252"); } catch (ErroPlanilha) { c["G!D313"] = V.Erro; }
        // Geral!D314 Acapa (m²)
        try { c["G!D314"] = (v("G!D253") - v("G!D313")); } catch (ErroPlanilha) { c["G!D314"] = V.Erro; }
        // Geral!D257 y1
        try { c["G!D257"] = v("C!D114"); } catch (ErroPlanilha) { c["G!D257"] = V.Erro; }
        // Geral!D267
        try { c["G!D267"] = ((((v("G!D265") - (((((((v("G!D314") * 6.0) / 5.0) + v("G!D252"))) * 25.0) * _pot(v("G!B267"), 2.0)) / 8.0))) * (((8.0 / v("G!D257")) / _pot(v("G!B267"), 2.0)))) / ((v("G!D35") / 1000.0))); } catch (ErroPlanilha) { c["G!D267"] = V.Erro; }
        // Calculo de Flechas!D24
        try { c["F!D24"] = v("G!D267"); } catch (ErroPlanilha) { c["F!D24"] = V.Erro; }
        // Geral!D74 gc (laje)
        try { c["G!D74"] = v("C!D67"); } catch (ErroPlanilha) { c["G!D74"] = V.Erro; }
        // Geral!D75 fctk,d  (kN/m²)
        try { c["G!D75"] = ((v("G!D27") / v("G!D74")) * 1000.0); } catch (ErroPlanilha) { c["G!D75"] = V.Erro; }
        // Geral!D76 tRd (kN/m²)
        try { c["G!D76"] = ((0.25 * v("G!D75"))); } catch (ErroPlanilha) { c["G!D76"] = V.Erro; }
        // Geral!D80 kcc' = (1,6 - d')
        try { c["G!D80"] = (1.6 - (v("G!D42") / 1000.0)); } catch (ErroPlanilha) { c["G!D80"] = V.Erro; }
        // Geral!D38 bw,int (mm)
        try { c["G!D38"] = v("C!D75"); } catch (ErroPlanilha) { c["G!D38"] = V.Erro; }
        // Geral!D39 número de nervuras internas
        try { c["G!D39"] = v("C!D76"); } catch (ErroPlanilha) { c["G!D39"] = V.Erro; }
        // Geral!D40 bw,ext (mm)
        try { c["G!D40"] = v("C!D77"); } catch (ErroPlanilha) { c["G!D40"] = V.Erro; }
        // Geral!D43 Sbw (mm)
        try { c["G!D43"] = ((v("G!D38") * v("G!D39")) + (v("G!D40") * 2.0)); } catch (ErroPlanilha) { c["G!D43"] = V.Erro; }
        // Geral!D71 r (com capa)
        try { c["G!D71"] = ((v("G!D49")) / ((v("G!D42") * v("G!D43")))); } catch (ErroPlanilha) { c["G!D71"] = V.Erro; }
        // Geral!D54 Np,00 (kN)
        try { c["G!D54"] = ((((v("G!D48") * v("G!D47")) + (v("G!D46") * v("G!D45")))) * ((1.0 - (v("G!D51") / 100.0)))); } catch (ErroPlanilha) { c["G!D54"] = V.Erro; }
        // Geral!D77 scp (kN/m²)
        try { c["G!D77"] = (((v("G!D54")) / (v("G!D59"))) * 1000000.0); } catch (ErroPlanilha) { c["G!D77"] = V.Erro; }
        // Geral!D82 VRd,cc (kN / peça)
        try { c["G!D82"] = (((((((v("G!D76") * v("G!D80")) * ((1.2 + (40.0 * v("G!D71"))))) * v("G!D43")) / 1000.0) * v("G!D42")) / 1000.0) + (((((0.15 * v("G!D77")) * v("G!D43")) / 1000.0) * v("G!D42")) / 1000.0)); } catch (ErroPlanilha) { c["G!D82"] = V.Erro; }
        // Geral!D67 As,alv (mm²)
        try { c["G!D67"] = (((v("G!D66") * _pot(12.7, 2.0)) * 3.1415) / 4.0); } catch (ErroPlanilha) { c["G!D67"] = V.Erro; }
        // Geral!D63 falv (mm)
        try { c["G!D63"] = v("C!D84"); } catch (ErroPlanilha) { c["G!D63"] = V.Erro; }
        // Geral!D68 Alvéolos Preenchidos
        try { c["G!D68"] = v("C!D74"); } catch (ErroPlanilha) { c["G!D68"] = V.Erro; }
        // Geral!D33 Ec,alv (kN/mm2)
        try { c["G!D33"] = ((5600.0 * (_pot(v("G!D25"), ((1.0 / 2.0))))) / 1000.0); } catch (ErroPlanilha) { c["G!D33"] = V.Erro; }
        // Geral!D44 Sb´w = (Sbw + 0,5*n*balv*Ec/Ep) (mm)
        try { c["G!D44"] = (v("G!D43") + (((0.5 * v("G!D63")) * v("G!D68")) * ((v("G!D33") / v("G!D31"))))); } catch (ErroPlanilha) { c["G!D44"] = V.Erro; }
        // Geral!D73 r´ (2 Alvéolos - Obra)
        try { c["G!D73"] = ((((v("G!D49")) + v("G!D67"))) / ((v("G!D44") * v("G!D42")))); } catch (ErroPlanilha) { c["G!D73"] = V.Erro; }
        // Geral!D84 VRd,cc,2AO (kN / peça)
        try { c["G!D84"] = (((((((v("G!D76") * v("G!D80")) * ((1.2 + (40.0 * v("G!D73"))))) * v("G!D44")) / 1000.0) * v("G!D42")) / 1000.0) + (((((0.12 * v("G!D77")) * v("G!D43")) / 1000.0) * v("G!D42")) / 1000.0)); } catch (ErroPlanilha) { c["G!D84"] = V.Erro; }
        // Geral!D128 VRd,sc (kN) / peça
        try { c["G!D128"] = _max(v("G!D82"), v("G!D84")); } catch (ErroPlanilha) { c["G!D128"] = V.Erro; }
        // Geral!D105 Acapa (m²)
        try { c["G!D105"] = (((v("G!D35") * v("G!D37"))) / 1000000.0); } catch (ErroPlanilha) { c["G!D105"] = V.Erro; }
        // Geral!D119 Acapa (m²)
        try { c["G!D119"] = v("G!D105"); } catch (ErroPlanilha) { c["G!D119"] = V.Erro; }
        // Geral!D130
        try { c["G!D130"] = (((((v("G!D128")) - ((((((v("G!D119") * 1.4) + (v("G!D118") * 1.3))) * 25.0) * v("G!B130")) / 2.0))) * (((2.0 / v("G!B130")) / 1.4))) / ((v("G!D35") / 1000.0))); } catch (ErroPlanilha) { c["G!D130"] = V.Erro; }
        // Calculo de Flechas!E24
        try { c["F!E24"] = v("G!D130"); } catch (ErroPlanilha) { c["F!E24"] = V.Erro; }
        // Calculo de Flechas!F24
        try { c["F!F24"] = _min(v("F!C24"), v("F!D24"), v("F!E24")); } catch (ErroPlanilha) { c["F!F24"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D146 Sobrecarga Crítica - q + g3 (kN/m2)
        try { c["C!D146"] = v("F!F24"); } catch (ErroPlanilha) { c["C!D146"] = V.Erro; }
        // Calculo de Flechas!B25
        try { c["F!B25"] = v("F!B24"); } catch (ErroPlanilha) { c["F!B25"] = V.Erro; }
        // Calculo de Flechas!G25
        try { c["F!G25"] = (((((((-v("F!D30")) * ((v("F!D32") / 1000.0))) * _pot((v("F!B25")), 2.0)) / 8.0) / v("F!D35")) * 1000.0) + (((((5.0 * v("F!D36")) * _pot(v("F!B25"), 4.0)) / 384.0) / v("F!D35")) * 1000.0)); } catch (ErroPlanilha) { c["F!G25"] = V.Erro; }
        // Calculo de Flechas!D42 jp
        try { c["F!D42"] = v("C!D131"); } catch (ErroPlanilha) { c["F!D42"] = V.Erro; }
        // Calculo de Flechas!D29 Np,i,Res (transit) (kN)
        try { c["F!D29"] = (v("F!D30") * 1.05); } catch (ErroPlanilha) { c["F!D29"] = V.Erro; }
        // Calculo de Flechas!D31 Np,final,Res (transit) (kN)
        try { c["F!D31"] = (v("F!D29") * ((1.0 - (v("G!D51") / 100.0)))); } catch (ErroPlanilha) { c["F!D31"] = V.Erro; }
        // Calculo de Flechas!D37 Ec,laje (28 dias) (kN/m2)
        try { c["F!D37"] = (v("G!D31") * 1000000.0); } catch (ErroPlanilha) { c["F!D37"] = V.Erro; }
        // Calculo de Flechas!D38 EI_Laje (28 dias) (kN.m2)
        try { c["F!D38"] = (v("F!D37") * v("F!D34")); } catch (ErroPlanilha) { c["F!D38"] = V.Erro; }
        // Calculo de Flechas!D43 jg1
        try { c["F!D43"] = v("C!D132"); } catch (ErroPlanilha) { c["F!D43"] = V.Erro; }
        // Calculo de Flechas!D44 jg2
        try { c["F!D44"] = v("C!D133"); } catch (ErroPlanilha) { c["F!D44"] = V.Erro; }
        // Calculo de Flechas!D41 g2 (kN/m2)
        try { c["F!D41"] = (0.07 * 25.0); } catch (ErroPlanilha) { c["F!D41"] = V.Erro; }
        // Calculo de Flechas!D39 Ic,hom (m4)
        try { c["F!D39"] = (v("G!D243") / 1000000000000.0); } catch (ErroPlanilha) { c["F!D39"] = V.Erro; }
        // Calculo de Flechas!D40 EI scomp (kN.m2)
        try { c["F!D40"] = (v("F!D39") * v("F!D37")); } catch (ErroPlanilha) { c["F!D40"] = V.Erro; }
        // Calculo de Flechas!D45 j(g3 + q)
        try { c["F!D45"] = v("C!D134"); } catch (ErroPlanilha) { c["F!D45"] = V.Erro; }
        // Calculo de Flechas!C25
        try { c["F!C25"] = v("C!D32"); } catch (ErroPlanilha) { c["F!C25"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D33 [q + g3]Mr (kN/m2)
        try { c["C!D33"] = v("C!D115"); } catch (ErroPlanilha) { c["C!D33"] = V.Erro; }
        // Calculo de Flechas!D25
        try { c["F!D25"] = v("C!D33"); } catch (ErroPlanilha) { c["F!D25"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D60 fctk,inf (MPa) - 28 dias
        try { c["C!D60"] = (((0.3 * _pot((v("C!D55")), ((2.0 / 3.0))))) * 0.7); } catch (ErroPlanilha) { c["C!D60"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D79 dtot = d + hcapa (mm)
        try { c["C!D79"] = ((v("C!D70") - v("C!D72")) + v("C!D73")); } catch (ErroPlanilha) { c["C!D79"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D78 Sbw (mm)
        try { c["C!D78"] = ((v("C!D75") * v("C!D76")) + (v("C!D77") * 2.0)); } catch (ErroPlanilha) { c["C!D78"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D89 Vc,1 (kN / peça)
        try { c["C!D89"] = (((((((((1000.0 * v("C!D60")) * 0.25) / v("C!D67")) * ((1.6 - ((v("C!D79") / 1000.0))))) * ((1.2 + (40.0 * ((v("C!D43") / ((v("C!D79") * v("C!D78"))))))))) * v("C!D78")) / 1000.0) * v("C!D79")) / 1000.0); } catch (ErroPlanilha) { c["C!D89"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D47 Npi (kN)
        try { c["C!D47"] = (((v("C!D41") * v("C!D40")) + (v("C!D37") * v("C!D38")))); } catch (ErroPlanilha) { c["C!D47"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D49 Np,00 (kN)
        try { c["C!D49"] = (v("C!D47") * ((1.0 - 0.2))); } catch (ErroPlanilha) { c["C!D49"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D90 Vp,1 (kN / peça)
        try { c["C!D90"] = (((0.15 * ((v("C!D49") / v("C!D80")))) * v("C!D78")) * v("C!D79")); } catch (ErroPlanilha) { c["C!D90"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D91 VRd (kN / peça)
        try { c["C!D91"] = (v("C!D89") + v("C!D90")); } catch (ErroPlanilha) { c["C!D91"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!G34 [q + g3]crít (kN/m2)
        try { c["C!G34"] = ((((v("C!G32") - v("C!G33"))) / v("C!D25")) * ((v("C!D71") / 1000.0))); } catch (ErroPlanilha) { c["C!G34"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D93 Sem Preenchimento [q + g3]VRd (kN/m2)
        try { c["C!D93"] = (((((v("C!D91") + v("C!G34")) - (((((((v("C!D85") * 1.3) + (1.25 * 1.4))) * v("C!D71")) / 1000.0) * v("C!D25")) / 2.0))) * (((2.0 / v("C!D25")) / 1.4))) / ((v("C!D71") / 1000.0))); } catch (ErroPlanilha) { c["C!D93"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D31 [q + g3]VRd (kN/m2)
        try { c["C!D31"] = v("C!D93"); } catch (ErroPlanilha) { c["C!D31"] = V.Erro; }
        // Calculo de Flechas!E25
        try { c["F!E25"] = v("C!D31"); } catch (ErroPlanilha) { c["F!E25"] = V.Erro; }
        // Calculo de Flechas!F25
        try { c["F!F25"] = _min(v("F!C25"), v("F!D25"), v("F!E25")); } catch (ErroPlanilha) { c["F!F25"] = V.Erro; }
        // Calculo de Flechas!D46 y1
        try { c["F!D46"] = ((v("C!D135") * ((v("C!D28") + (v("C!D29") / 0.4)))) / (v("C!D30"))); } catch (ErroPlanilha) { c["F!D46"] = V.Erro; }
        // Calculo de Flechas!C5 aM,A
        try { c["F!C5"] = v("C!D26"); } catch (ErroPlanilha) { c["F!C5"] = V.Erro; }
        // Calculo de Flechas!C7 aM,B
        try { c["F!C7"] = v("C!D27"); } catch (ErroPlanilha) { c["F!C7"] = V.Erro; }
        // Calculo de Flechas!C9 aR,med
        try { c["F!C9"] = ((((v("F!C5") + v("F!C7"))) / 2.0) * 0.85); } catch (ErroPlanilha) { c["F!C9"] = V.Erro; }
        // Calculo de Flechas!C16 Beta,R (flecha)
        try { c["F!C16"] = (((2.0 - (1.4 * v("F!C9")))) / ((2.0 + v("F!C9")))); } catch (ErroPlanilha) { c["F!C16"] = V.Erro; }
        // Calculo de Flechas!H25
        try { c["F!H25"] = (v("F!G25") + ((((((((((((v("F!D42")) * ((-v("F!D31")))) * ((v("F!D32") / 1000.0))) * _pot((v("F!B25")), 2.0)) / 8.0) / v("F!D38")) * 1000.0) + (((((((v("F!D43")) * 5.0) * v("F!D36")) * _pot(v("F!B25"), 4.0)) / 384.0) / v("F!D38")) * 1000.0)) + (((((((v("F!D44")) * 5.0) * v("F!D41")) * _pot(v("F!B25"), 4.0)) / 384.0) / v("F!D40")) * 1000.0)) + ((((((((v("F!D45")) * 5.0) * v("F!F25")) * v("F!D46")) * _pot(v("F!B25"), 4.0)) / 384.0) / v("F!D40")) * 1000.0))) * v("F!C16"))); } catch (ErroPlanilha) { c["F!H25"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D147 Flecha Final (mm)
        try { c["C!D147"] = v("F!H25"); } catch (ErroPlanilha) { c["C!D147"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D148 Limite para Flecha Final (mm)
        try { c["C!D148"] = ((v("C!D25") / 300.0) * 1000.0); } catch (ErroPlanilha) { c["C!D148"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D149 Esbeltez da Laje llaje = L /(hlaje + hcapa)
        try { c["C!D149"] = ((v("C!D141") * 1000.0) / ((v("C!D70") + v("C!D73")))); } catch (ErroPlanilha) { c["C!D149"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D34 [q + g3]crít (kN/m2)
        try { c["C!D34"] = _min(v("C!D31"), v("C!D32"), v("C!D33")); } catch (ErroPlanilha) { c["C!D34"] = V.Erro; }
        // Geral!D72 r´ (2 alvéolos - Fábrica)
        try { c["G!D72"] = ((((v("G!D49")) + v("G!D67"))) / ((v("G!D44") * v("G!D42")))); } catch (ErroPlanilha) { c["G!D72"] = V.Erro; }
        // Geral!D78 s´cp (kN/m²)
        try { c["G!D78"] = (((v("G!D54")) / (v("G!D59"))) * 1000000.0); } catch (ErroPlanilha) { c["G!D78"] = V.Erro; }
        // Geral!F64 Aalv (mm²)
        try { c["G!F64"] = (lp == "LP20" ? (V)(((_pot(150.0, 2.0) * Math.PI) / 4.0)) : (V)(((_pot(180.0, 2.0) * Math.PI) / 4.0))); } catch (ErroPlanilha) { c["G!F64"] = V.Erro; }
        // Geral!D64 Aalv (mm²)
        try { c["G!D64"] = v("G!F64"); } catch (ErroPlanilha) { c["G!D64"] = V.Erro; }
        // Geral!D83 VRd,cc,2AF (kN / peça)
        try { c["G!D83"] = ((((((((v("G!D76") * v("G!D80")) * ((1.2 + (40.0 * v("G!D72"))))) * v("G!D44")) / 1000.0) * v("G!D42")) / 1000.0) + (((((0.12 * v("G!D78")) * v("G!D44")) / 1000.0) * v("G!D42")) / 1000.0)) - (((v("G!D64") / 1000000.0) * 25.0) * 2.0)); } catch (ErroPlanilha) { c["G!D83"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D92 VRd (kN / peça)
        try { c["C!D92"] = v("G!D83"); } catch (ErroPlanilha) { c["C!D92"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D94 Com preenchimento de alvéolos [q + g3]VRd (kN/m2)
        try { c["C!D94"] = (_vf(_ig(v("C!D74"), 0.0)) ? (V)("") : (V)((((((v("C!D92") + v("C!G34")) - (((((((v("C!D85") * 1.3) + (1.25 * 1.4))) * v("C!D71")) / 1000.0) * v("C!D25")) / 2.0))) * (((2.0 / v("C!D25")) / 1.4))) / ((v("C!D71") / 1000.0))))); } catch (ErroPlanilha) { c["C!D94"] = V.Erro; }
        // Geral!D144 Pi (kN/cabo)
        try { c["G!D144"] = v("G!D48"); } catch (ErroPlanilha) { c["G!D144"] = V.Erro; }
        // Geral!D146 cordoalhas inferiores / nervura
        try { c["G!D146"] = v("C!D101"); } catch (ErroPlanilha) { c["G!D146"] = V.Erro; }
        // Geral!D153 P0,Result. (kN/nervura)
        try { c["G!D153"] = (v("G!D144") * v("G!D146")); } catch (ErroPlanilha) { c["G!D153"] = V.Erro; }
        // Geral!D142 bw,int (mm)
        try { c["G!D142"] = v("C!D75"); } catch (ErroPlanilha) { c["G!D142"] = V.Erro; }
        // Geral!D154 ep,Result. (mm)
        try { c["G!D154"] = v("G!D143"); } catch (ErroPlanilha) { c["G!D154"] = V.Erro; }
        // Geral!D65 Ialv (mm4)
        try { c["G!D65"] = (lp == "LP20" ? (V)(82785714.28571428) : (V)((v("G!D61") / 6.0))); } catch (ErroPlanilha) { c["G!D65"] = V.Erro; }
        // Geral!D162 Ialv (mm4)
        try { c["G!D162"] = v("G!D65"); } catch (ErroPlanilha) { c["G!D162"] = V.Erro; }
        // Geral!D163 Inerv,int (mm4)
        try { c["G!D163"] = v("G!D162"); } catch (ErroPlanilha) { c["G!D163"] = V.Erro; }
        // Geral!D165 Wnerv (mm3)
        try { c["G!D165"] = (v("G!D163") / ((v("G!D159") - v("G!D158")))); } catch (ErroPlanilha) { c["G!D165"] = V.Erro; }
        // Geral!D160 bnerv (mm)
        try { c["G!D160"] = (v("G!D38") + v("G!D63")); } catch (ErroPlanilha) { c["G!D160"] = V.Erro; }
        // Geral!D161 Aalv (mm)
        try { c["G!D161"] = v("G!D64"); } catch (ErroPlanilha) { c["G!D161"] = V.Erro; }
        // Geral!D164 Ac,nerv (mm²)
        try { c["G!D164"] = (((v("G!D160")) * v("G!D159")) - v("G!D161")); } catch (ErroPlanilha) { c["G!D164"] = V.Erro; }
        // Geral!D166 K = Wnerv/Ac
        try { c["G!D166"] = (v("G!D165") / v("G!D164")); } catch (ErroPlanilha) { c["G!D166"] = V.Erro; }
        // Geral!D167 ae
        try { c["G!D167"] = (((v("G!D143") - v("G!D166"))) / v("G!D159")); } catch (ErroPlanilha) { c["G!D167"] = V.Erro; }
        // Geral!D155 Lpt1
        try { c["G!D155"] = (60.0 * v("G!D145")); } catch (ErroPlanilha) { c["G!D155"] = V.Erro; }
        // Geral!D138 ssp (kN/mm2)
        try { c["G!D138"] = (((v("G!D153") / ((v("G!D142") * v("G!D154")))) * (((15.0 * _pot(v("G!D167"), 2.3)) + 0.07))) / ((1.0 + ((_pot(((v("G!D155") / v("G!D154"))), 1.5)) * (((1.3 * v("G!D167")) + 0.1)))))); } catch (ErroPlanilha) { c["G!D138"] = V.Erro; }
        // Geral!D137 ssp (MPa)
        try { c["G!D137"] = (v("G!D138") * 1000.0); } catch (ErroPlanilha) { c["G!D137"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!D97 ssp (MPa)
        try { c["C!D97"] = v("G!D137"); } catch (ErroPlanilha) { c["C!D97"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!E103 sx,sup (MPa)
        try { c["C!E103"] = (_vf(_gt(v("C!D103"), v("C!D104"))) ? (V)("OK") : (V)("Coordoalhas Superiores")); } catch (ErroPlanilha) { c["C!E103"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!E115 q + g3 (kN/m2)
        try { c["C!E115"] = (_vf(_gt(v("C!D115"), v("C!D30"))) ? (V)("OK") : (V)("Não Passou")); } catch (ErroPlanilha) { c["C!E115"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!E124 q + g3 (kN/m2)
        try { c["C!E124"] = (_vf(_gt(v("C!D124"), (v("C!D30") * 0.98))) ? (V)("OK") : (V)("Não Passou")); } catch (ErroPlanilha) { c["C!E124"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!E142 Contra-Flecha Inicial (mm) no tempo t0
        try { c["C!E142"] = (_vf(_gt(v("C!D142"), v("C!D145"))) ? (V)("OK") : (V)("Não Passou")); } catch (ErroPlanilha) { c["C!E142"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!E143 Contra-Flecha com Estocagem de 30 dias (mm)
        try { c["C!E143"] = (_vf(_gt(v("C!D143"), v("C!D145"))) ? (V)("OK") : (V)("Não Atende - Reduzir Tempo Estoque")); } catch (ErroPlanilha) { c["C!E143"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!E144 Contra-Flecha com Estocagem de 15 dias (mm)
        try { c["C!E144"] = (_vf(_gt(v("C!D144"), v("C!D145"))) ? (V)("OK") : (V)("Não Atende - Ver Cordoalha Superior")); } catch (ErroPlanilha) { c["C!E144"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!E147 Flecha Final (mm)
        try { c["C!E147"] = (_vf(_lt(v("C!D147"), v("C!D148"))) ? (V)("OK") : (V)("Não Atende")); } catch (ErroPlanilha) { c["C!E147"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!E149 Esbeltez da Laje llaje = L /(hlaje + hcapa)
        try { c["C!E149"] = (_vf(_gt(v("C!D149"), (1.05 * 35.0))) ? (V)("Vibração para Laje Biapoiada") : (V)("Sem problema de vibração para laje biapoiada")); } catch (ErroPlanilha) { c["C!E149"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!E150
        try { c["C!E150"] = (_vf(_gt(v("C!D150"), 40.0)) ? (V)("Vibração com 1 Continuidade") : (V)("Sem vibração para laje com 1 continuidade")); } catch (ErroPlanilha) { c["C!E150"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!E151
        try { c["C!E151"] = (_vf(_gt(v("C!D150"), 45.0)) ? (V)("Vibração com 2 Continuidade") : (V)("Sem vibração para laje com 2 continuidades")); } catch (ErroPlanilha) { c["C!E151"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!E34 [q + g3]crít (kN/m2)
        try { c["C!E34"] = (_vf(_lt(v("C!D34"), (v("C!D30") * 0.98))) ? (V)("Solução não atende") : (V)("Solução Atende ao Projeto")); } catch (ErroPlanilha) { c["C!E34"] = V.Erro; }
        // Geral!D28 fctm,j (1 dia) (MPa)
        try { c["G!D28"] = ((0.3 * _pot((v("G!D23")), ((2.0 / 3.0))))); } catch (ErroPlanilha) { c["G!D28"] = V.Erro; }
        // Geral!D136
        try { c["G!D136"] = (_vf(_lt(v("G!D137"), v("G!D28"))) ? (V)("OK") : (V)("Cord. Sup.")); } catch (ErroPlanilha) { c["G!D136"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!E97 ssp (MPa)
        try { c["C!E97"] = v("G!D136"); } catch (ErroPlanilha) { c["C!E97"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!H27 Coef. Engast. Parcial Direito (g < 85%)
        try { c["C!H27"] = v("C!G27"); } catch (ErroPlanilha) { c["C!H27"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!H28 Sobrecarga Variável
        try { c["C!H28"] = ((v("C!H27") * 2.0) / ((3.0 - v("C!H27")))); } catch (ErroPlanilha) { c["C!H28"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!H29 Sobrecarga Permanente
        try { c["C!H29"] = v("C!G29"); } catch (ErroPlanilha) { c["C!H29"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!H30 Sobrecarga Máxima de Serviço (Combinação Rara)
        try { c["C!H30"] = ((v("C!H29") * 2.0) / ((3.0 - v("C!H29")))); } catch (ErroPlanilha) { c["C!H30"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!H32 Sobrecarga Crítica no ELU - MRd
        try { c["C!H32"] = (((((((3.0 * v("C!H28")) * ((2.0 - v("C!H30")))) / ((4.0 - (v("C!H28") * v("C!H30"))))) * 1.0) / 12.0) * v("C!D30")) * _pot(v("C!D25"), 2.0)); } catch (ErroPlanilha) { c["C!H32"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!F13 MSd,A (EP-%) (kN.m) =
        try { c["C!F13"] = (v("C!H32") * 1.4); } catch (ErroPlanilha) { c["C!F13"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!F14 As,neg,A  (mm2/m) =
        try { c["C!F14"] = ((v("C!F13") * 1000.0) / (((0.95 * 0.435) * (((v("C!D70") + v("C!D73")) - 30.0))))); } catch (ErroPlanilha) { c["C!F14"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!H33 Sobrecarga Crítica no ELS-F - Mr
        try { c["C!H33"] = (((((((3.0 * v("C!H30")) * ((2.0 - v("C!H28")))) / ((4.0 - (v("C!H28") * v("C!H30"))))) * 1.0) / 12.0) * v("C!D30")) * _pot(v("C!D25"), 2.0)); } catch (ErroPlanilha) { c["C!H33"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!F17 MSd,B (EP-%) (kN.m) =
        try { c["C!F17"] = (v("C!H33") * 1.4); } catch (ErroPlanilha) { c["C!F17"] = V.Erro; }
        // Calculadora LAP-H26,5_10x12,7mm!F18 As,neg,B  (mm2/m) =
        try { c["C!F18"] = ((v("C!F17") * 1000.0) / (((0.95 * 0.435) * (((v("C!D70") + v("C!D73")) - 30.0))))); } catch (ErroPlanilha) { c["C!F18"] = V.Erro; }
        return c;
    }
}
