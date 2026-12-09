namespace Cassol.Dimensionamento.Core.Vigas.VPT;

/// <summary>Tabelas internas da planilha VP-T (porte de engine/vpt_engine.py). Independente da VP-L.</summary>
public static class TabelasVPT
{
    /// <summary>N67:Q72 — LP → (PP kgf/m², espessura cm, apoio cm). LP26,5 = 370 (VP-L usa 340 — T18).</summary>
    public static readonly IReadOnlyDictionary<string, (double PP, double Esp, double Apoio)> Lajes =
        new Dictionary<string, (double, double, double)>
        {
            ["0"] = (0, 0, 0),            // N66:Q66 — sem laje (SL1, docs/19)
            ["LP15"] = (250, 15, 8),
            ["LP20"] = (290, 20, 10),
            ["LP26,5"] = (370, 27, 14),
            ["LP32"] = (420, 32, 16),
            ["LP40"] = (490, 40, 20),
            ["LP50"] = (650, 50, 25),
        };

    /// <summary>M153:N155 — Ø cordoalha (mm) → área (cm²).</summary>
    public static readonly IReadOnlyDictionary<double, double> Cordoalhas =
        new Dictionary<double, double> { [9.5] = 0.555, [12.7] = 0.99, [15.2] = 1.4 };

    /// <summary>N348:O375 — taxa passiva arredondada → custo R$/m³ (VLOOKUP aproximado).</summary>
    public static readonly (double Taxa, double Custo)[] CustoCA =
    {
        (40, 1659.864), (60, 1804.368), (70, 1876.656), (80, 1948.885), (90, 2021.161), (100, 2093.402),
        (110, 2165.654), (120, 2237.93), (130, 2310.206), (140, 2382.424), (150, 2454.7), (160, 2526.975),
        (170, 2599.251), (180, 2671.469), (190, 2743.745), (200, 2816.02), (210, 2888.262), (220, 2961.679),
        (230, 3032.766), (240, 3105.031), (250, 3177.294), (260, 3248.464), (270, 3321.824), (280, 3394.064),
        (290, 3466.328), (300, 3538.593), (310, 3610.228), (320, 3683.074),
    };

    /// <summary>E129 ψ1 / G129 ψ2 por uso.</summary>
    public static readonly IReadOnlyDictionary<string, (double Psi1, double Psi2)> Psi =
        new Dictionary<string, (double, double)>
        {
            ["residencial"] = (0.4, 0.3),
            ["comercial"] = (0.6, 0.4),
            ["garagem"] = (0.7, 0.6),
        };

    /// <summary>Valor no lugar de "0 cordoalhas" (evita #DIV/0!), como na VP-L.</summary>
    public const double CordZero = 0.0001;

    /// <summary>SL-e (usuário 2026-12-09): capa simbólica da T sem laje dos dois lados (capa 0 → a.cap = 0 → #DIV/0! na
    /// planilha). O otimizador usa este valor no lugar de 0; a janela mostra 0. docs/19.</summary>
    public const double CapaZero = 0.001;

    /// <summary>Colunas V…DR dos diagramas.</summary>
    public const int NPontos = 101;

    /// <summary>P249:P255 = PI()*(Ø/10)^2/4.</summary>
    public static double AreaBarra(double phi) => Math.PI * Math.Pow(phi / 10, 2) / 4;
}
