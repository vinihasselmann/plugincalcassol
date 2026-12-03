using System.Text.Json;
using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.Vigas.VPR;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>
/// Motor da R (Core/Vigas/VPR — cópia do MotorVPL com a linha "0" das lajes, fase R3 2026-12-03): 40 casos R recalculados
/// no Excel na planilha da L (tests/golden/vpr_casos.json) — células do Excel e todas as saídas do Python, tolerância 1e-9.
/// </summary>
public class MotorVPRTests
{
    private static readonly JsonArray G = Golden.Carregar("vpr_casos.json");
    public static IEnumerable<object[]> Casos() => Enumerable.Range(0, G.Count).Select(i => new object[] { i });

    internal static EntradaVPR Entrada(JsonNode no) => no.Deserialize<EntradaVPR>(Golden.Opcoes)!;

    [Theory]
    [MemberData(nameof(Casos))]
    public void Motor_R_igual_ao_Excel_e_ao_Python(int i)
    {
        var g = G[i]!;
        var r = MotorVPR.Calcular(Entrada(g["entrada"]!));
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
    public void V11_da_planilha_a_mao_capa_5()
    {
        var r = MotorVPR.Calcular(new EntradaVPR { Capa = 5 });
        Assert.True(Golden.Proximo(r.TxPassiva, 116.1292969046394));
        Assert.True(Golden.Proximo(r.MRU, 2.8920117152329574));
        Assert.True(Golden.Proximo(r.Msd, 1.1368540625));
    }

    [Fact]
    public void Padroes_da_R()
    {
        var e = new EntradaVPR();
        Assert.Equal((20.0, 20.0, 50.0, 0.0, "0", 0.0, 0.0), (e.Bw, e.Bf, e.H, e.Capa, e.Laje, e.VaoLaje, e.HPar));
        Assert.Equal(new[] { 0, 0.01, 0 }, e.Cord.Select(c => c.N));
        Assert.Equal((0.0, 0.0), TabelasVPR.Lajes["0"]);
    }
}
