// CÓPIA da VP-L (Core/Vigas/VPL/TabelasVPL.cs) para a viga R — fase R3, 2026-12-03. A L não pode mudar (usuário):
// duplicata independente, porte de engine/vpr_engine.py. Diferenças: nomes (VPR/…R), linha "0" das lajes, padrões da R.
namespace Cassol.Dimensionamento.Core.Vigas.VPR;

/// <summary>Tabelas auxiliares da planilha VP-L (porte de engine/vpl_engine.py).</summary>
public static class TabelasVPR
{
    /// <summary>O37:Q43 — tipo de laje → (PP kgf/m², espessura cm).</summary>
    public static readonly IReadOnlyDictionary<string, (double PesoProprio, double Espessura)> Lajes =
        new Dictionary<string, (double, double)>
        {
            ["0"] = (0, 0),          // O37:P37 — sem laje (R)
            ["LP15"] = (250, 15),
            ["LP20"] = (290, 20),
            ["LP26,5"] = (340, 27),
            ["LP32"] = (420, 32),
            ["LP40"] = (490, 40),
            ["LP50"] = (650, 50),
        };

    /// <summary>M96:N98 — Ø cordoalha (mm) → área (cm²).</summary>
    public static readonly IReadOnlyDictionary<double, double> Cordoalhas =
        new Dictionary<double, double> { [9.5] = 0.555, [12.7] = 0.99, [15.2] = 1.4 };

    /// <summary>O148:O154 — Ø barra (mm).</summary>
    public static readonly IReadOnlyList<double> Barras = new double[] { 0, 10, 12.5, 16, 20, 25, 32 };

    /// <summary>Q234:R261 — taxa passiva arredondada (kg/m³) → custo (R$/m³).</summary>
    public static readonly IReadOnlyList<(double Taxa, double Custo)> CustoCA = new (double, double)[]
    {
        (40, 1659.864), (60, 1804.368), (70, 1876.656), (80, 1948.885),
        (90, 2021.161), (100, 2093.402), (110, 2165.654), (120, 2237.93),
        (130, 2310.206), (140, 2382.424), (150, 2454.7), (160, 2526.975),
        (170, 2599.251), (180, 2671.469), (190, 2743.745), (200, 2816.02),
        (210, 2888.262), (220, 2961.679), (230, 3032.766), (240, 3105.031),
        (250, 3177.294), (260, 3248.464), (270, 3321.824), (280, 3394.064),
        (290, 3466.328), (300, 3538.593), (310, 3610.228), (320, 3683.074),
    };

    /// <summary>B81 → (ψ0, ψ1, ψ2)  (C82, E82, G82).</summary>
    public static readonly IReadOnlyDictionary<string, (double Psi0, double Psi1, double Psi2)> Usos =
        new Dictionary<string, (double, double, double)>
        {
            ["residencial"] = (0.5, 0.4, 0.3),  // sem predominância de equipamentos/pessoas
            ["comercial"] = (0.7, 0.6, 0.4),    // com predominância (padrão da planilha)
            ["garagem"] = (0.8, 0.7, 0.6),      // bibliotecas, arquivos, oficinas e garagens
        };

    /// <summary>Valor que a planilha exige quando não há cordoalhas (evita divisão por zero).</summary>
    public const double CordZero = 0.0001;

    /// <summary>Área de uma barra (cm²) pelo Ø em mm.</summary>
    public static double AreaBarra(double phiMm) => Math.PI * Math.Pow(phiMm / 10.0, 2) / 4.0;

    /// <summary>VLOOKUP com correspondência aproximada (último valor ≤ chave); null se nenhum.</summary>
    public static double? VlookupAprox(IReadOnlyList<(double Taxa, double Custo)> tabela, double chave)
    {
        double? res = null;
        foreach (var (k, v) in tabela)
        {
            if (k <= chave) res = v;
            else break;
        }
        return res;
    }

    // Chave inexistente = KeyError no Python (NÃO é capturado pelo otimizador, ao contrário de
    // ValueError/ZeroDivisionError) → KeyNotFoundException aqui.
    internal static (double PesoProprio, double Espessura) Laje(string laje) =>
        Lajes.TryGetValue(laje, out var v) ? v : throw new KeyNotFoundException($"Laje desconhecida: {laje}");

    internal static double AreaCordoalha(double phi) =>
        Cordoalhas.TryGetValue(phi, out var v) ? v : throw new KeyNotFoundException($"Ø de cordoalha inválido: {phi}");

    internal static (double Psi0, double Psi1, double Psi2) Uso(string uso) =>
        Usos.TryGetValue(uso, out var v) ? v : throw new KeyNotFoundException($"Uso desconhecido: {uso}");
}
