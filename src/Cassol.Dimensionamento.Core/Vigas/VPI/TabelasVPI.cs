namespace Cassol.Dimensionamento.Core.Vigas.VPI;

/// <summary>Tabelas internas da planilha VP-I (porte de engine/vpi_engine.py). Iguais às da VP-T, mas copiadas
/// (VP-L e VP-T intocáveis — nada é compartilhado).</summary>
public static class TabelasVPI
{
    /// <summary>N63:Q68 — LP → (PP kgf/m², espessura cm, apoio cm).</summary>
    public static readonly IReadOnlyDictionary<string, (double PP, double Esp, double Apoio)> Lajes =
        new Dictionary<string, (double, double, double)>
        {
            ["0"] = (0, 0, 0),            // N62:Q62 — sem laje (SL1, docs/19)
            ["LP15"] = (250, 15, 8),
            ["LP20"] = (290, 20, 10),
            ["LP26,5"] = (370, 27, 14),
            ["LP32"] = (420, 32, 16),
            ["LP40"] = (490, 40, 20),
            ["LP50"] = (650, 50, 25),
        };

    /// <summary>M147:N149 — Ø cordoalha (mm) → área (cm²).</summary>
    public static readonly IReadOnlyDictionary<double, double> Cordoalhas =
        new Dictionary<double, double> { [9.5] = 0.555, [12.7] = 0.99, [15.2] = 1.4 };

    /// <summary>E122 ψ1 / G122 ψ2 por uso.</summary>
    public static readonly IReadOnlyDictionary<string, (double Psi1, double Psi2)> Psi =
        new Dictionary<string, (double, double)>
        {
            ["residencial"] = (0.4, 0.3),
            ["comercial"] = (0.6, 0.4),
            ["garagem"] = (0.7, 0.6),
        };

    /// <summary>Valor no lugar de "0 cordoalhas" (evita #DIV/0!), como na VP-L/VP-T.</summary>
    public const double CordZero = 0.0001;

    /// <summary>Colunas V…DR dos diagramas.</summary>
    public const int NPontos = 101;

    /// <summary>P242:P248 = PI()*(Ø/10)^2/4.</summary>
    public static double AreaBarra(double phi) => Math.PI * Math.Pow(phi / 10, 2) / 4;
}
