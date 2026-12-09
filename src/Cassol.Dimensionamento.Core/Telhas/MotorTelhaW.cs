namespace Cassol.Dimensionamento.Core.Telhas;

/// <summary>Entradas da planilha "REAÇÃO - TERÇAS W" (porte de engine/telha_w.py — fase W1, docs/20).</summary>
public sealed record EntradaW
{
    public double Vao { get; init; } = 22.5;          // C3 m (vão da terça W)
    public string Tipo { get; init; } = "W53E";       // tabela G23:M25
    public double? PesoW { get; init; }               // C5 kgf/m² (null = tabela do tipo)
    public double TelhaMet { get; init; } = 0.015;    // C7 kgf/m²
    public double Iluminacao { get; init; } = 8;      // C8
    public double Dutos { get; init; } = 20;          // C9
    public double Sprinkler { get; init; } = 10;      // C10
    public double Forro { get; init; } = 20;          // C11
    public double Acidental { get; init; } = 25;      // C13
}

/// <summary>Células calculadas (tf/m por metro de viga de apoio). C16:C20 = 1 lado; C23:C27 = 2 lados.</summary>
public sealed record ReacaoW(double C3, double C5, double C6, double C16, double C17, double C18, double C20,
                             double C23, double C24, double C25, double C27, double? VaoMax)
{
    public bool Passa => VaoMax is double m && C3 <= m;
    /// <summary>Por lado: (g1 peso próprio W + telha, g2 sobrecarga permanente, q acidental) — para SC-G1/SC-G2/SC-Q (P2).</summary>
    public (double G1, double G2, double Q) PorLado => (C16, C17, C18);
}

public sealed record ResultadoW(bool Passou, string TipoOriginal, string? Tipo, EntradaW Entrada, ReacaoW? Calc, string Mensagem);

/// <summary>Telha W: reação nas vigas de apoio (RW1) + escolha do tipo pelo vão máximo (RW2). A planilha não dimensiona a W.</summary>
public static class MotorTelhaW
{
    /// <summary>G23:M25 — tipo → (peso kgf/m², vão máximo m), do mais leve para o mais pesado.</summary>
    public static readonly IReadOnlyList<(string Tipo, double Peso, double VaoMax)> Tipos = new[]
    {
        ("W37", 160.0, 20.0), ("W53", 195.0, 21.0), ("W53E", 210.0, 25.0),
    };

    public static (double Peso, double VaoMax)? Tabela(string tipo)
    {
        foreach (var t in Tipos) if (t.Tipo == tipo) return (t.Peso, t.VaoMax);
        return null;
    }

    public static double Peso(EntradaW e) => e.PesoW ?? Tabela(e.Tipo)?.Peso ?? throw new ArgumentException($"tipo W \"{e.Tipo}\" desconhecido");

    public static ReacaoW Calcular(EntradaW e)
    {
        double C3 = e.Vao, C5 = Peso(e);
        double C6 = C5 * 1.25 / 3;
        double C16 = (e.TelhaMet + C6) * C3 / 2000;
        double C17 = (e.Iluminacao + e.Dutos + e.Sprinkler + e.Forro) * C3 / 2000;
        double C18 = e.Acidental * C3 / 2000;
        double C20 = C16 + C17 + C18;
        double C23 = C16 * 2, C24 = C17 * 2, C25 = C18 * 2;
        double C27 = C23 + C24 + C25;
        return new ReacaoW(C3, C5, C6, C16, C17, C18, C20, C23, C24, C25, C27, Tabela(e.Tipo)?.VaoMax);
    }

    /// <summary>RW2: o tipo modelado fica se atende; senão o mais leve que atende (o peso digitado só vale para o original).</summary>
    public static ResultadoW Dimensionar(EntradaW e)
    {
        var tab = Tabela(e.Tipo);
        if (tab is { } t0 && e.Vao <= t0.VaoMax) return new ResultadoW(true, e.Tipo, e.Tipo, e, Calcular(e), "");
        foreach (var t in Tipos)
            if (e.Vao <= t.VaoMax)
            {
                var e2 = e with { Tipo = t.Tipo, PesoW = null };
                string msg = tab is { } to
                    ? $"vão {G(e.Vao)} m > máximo do {e.Tipo} ({G(to.VaoMax)} m) → trocar para {t.Tipo}"
                    : $"tipo '{e.Tipo}' desconhecido → {t.Tipo}";
                return new ResultadoW(true, e.Tipo, t.Tipo, e2, Calcular(e2), msg);
            }
        double max = Tipos.Max(x => x.VaoMax);
        return new ResultadoW(false, e.Tipo, null, e, tab is null ? null : Calcular(e),
                              $"vão {G(e.Vao)} m maior que o de todas as telhas W (máx. {G(max)} m)");
    }

    private static string G(double v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
}
