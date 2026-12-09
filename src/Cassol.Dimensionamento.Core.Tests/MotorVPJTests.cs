using System.Text.Json;
using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.Vigas.VPJ;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>
/// Motor da calha J (Core/Vigas/VPJ — cópia do MotorVPL com as linhas "J:", fase CL4 2026-12-08): 40 casos J/U recalculados
/// no Excel na planilha nova VP-J (tests/golden/vpj_casos.json) — células do Excel e todas as saídas do Python, tolerância 1e-9.
/// </summary>
public class MotorVPJTests
{
    private static readonly JsonArray G = Golden.Carregar("vpj_casos.json");
    public static IEnumerable<object[]> Casos() => Enumerable.Range(0, G.Count).Select(i => new object[] { i });

    internal static EntradaVPJ Entrada(JsonNode no) => no.Deserialize<EntradaVPJ>(Golden.Opcoes)!;

    [Theory]
    [MemberData(nameof(Casos))]
    public void Motor_J_igual_ao_Excel_e_ao_Python(int i)
    {
        var g = G[i]!;
        var r = MotorVPJ.Calcular(Entrada(g["entrada"]!));
        var erros = new List<string>();
        foreach (var (k, no) in g["excel"]!.AsObject())
        {
            double e = no!.GetValue<double>(), a = k == "custo" ? r.Custo ?? double.NaN : r[k];
            if (!Golden.Proximo(a, e)) erros.Add($"Excel {k}: C# {a:R} × {e:R}");
        }
        int n = 0;
        foreach (var (k, no) in g["motor"]!.AsObject())
        {
            if (k is "checks" or "dominio" or "custo" || no is null) continue;
            if (no.GetValue<JsonElement>().ValueKind != JsonValueKind.Number) continue;
            Assert.True(r.Valores.TryGetValue(k, out var a), $"{k} ausente no C#");
            if (!Golden.Proximo(a, no.GetValue<double>())) erros.Add($"Python {k}: C# {a:R} × {no}");
            n++;
        }
        Assert.Equal(r.Valores.Count, n);
        foreach (var (k, no) in g["motor"]!["checks"]!.AsObject())
            if (r.Checks[k] != no!.GetValue<bool>()) erros.Add($"check {k}");
        Assert.True(erros.Count == 0, $"caso {i}:\n" + string.Join("\n", erros));
    }

    [Fact]
    public void J60_40x60_padrao_igual_a_planilha()
    {
        // J1 (2026-12-09): padrão da planilha VP-J = LP20 vão 7,5 só à esquerda, capa das lajes 5 (valores salvos pelo Excel)
        var r = MotorVPJ.Calcular(new EntradaVPJ());
        Assert.True(Golden.Proximo(r["bf"], 17) && Golden.Proximo(r.Ac, 1986));
        Assert.True(Golden.Proximo(r["g1"], 1.584) && Golden.Proximo(r["g2"], 1.3125) && Golden.Proximo(r["q"], 1.1664));
        Assert.True(Golden.Proximo(r.Msd, 83.48411097075) && Golden.Proximo(r.MRU, 63.74989197188995));
        Assert.True(Golden.Proximo(r.TxPassiva, 115.74973481082058) && Golden.Proximo(r.TxProt, 23.389123867069486));
    }

    [Fact]
    public void Lajes_e_padroes()
    {
        Assert.Equal((0.0, 0.0), TabelasVPJ.Lajes["0"]);
        Assert.Equal((340.0, 27.0), TabelasVPJ.Lajes["LP26,5"]);
        var e = new EntradaVPJ();
        Assert.Equal((40.0, 60.0, 60.0, "LP20", 7.5, "0", 5.0), (e.Bw, e.H, e.HMaior, e.LajeE, e.VaoLajeE, e.LajeD, e.CapaLaje));
        Assert.Throws<KeyNotFoundException>(() => MotorVPJ.Calcular(e with { LajeD = "LP99" }));
        var r = MotorVPJ.Calcular(e);
        Assert.Equal((290.0, 0.0, 150.0), (r["pp_e"], r["pp_d"], r["cap"]));
    }
}
