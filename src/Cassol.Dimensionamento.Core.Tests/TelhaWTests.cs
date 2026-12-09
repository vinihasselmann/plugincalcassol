using System.Text.Json;
using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.Telhas;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>W1 (docs/20): porte do motor da telha W × tests/golden/telha_w_casos.json (Excel 16) + regra RW2.</summary>
public class TelhaWTests
{
    private static readonly JsonSerializerOptions Opcoes = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
    private static readonly JsonArray Casos =
        JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "golden", "telha_w_casos.json")))!.AsArray();

    public static IEnumerable<object[]> Indices() => Enumerable.Range(0, Casos.Count).Select(i => new object[] { i });

    [Theory, MemberData(nameof(Indices))]
    public void Igual_ao_excel(int i)
    {
        var e = Casos[i]!["entrada"]!.Deserialize<EntradaW>(Opcoes)!;
        var r = MotorTelhaW.Calcular(e);
        var v = new Dictionary<string, double>
        {
            ["C6"] = r.C6, ["C16"] = r.C16, ["C17"] = r.C17, ["C18"] = r.C18, ["C20"] = r.C20,
            ["C23"] = r.C23, ["C24"] = r.C24, ["C25"] = r.C25, ["C27"] = r.C27,
        };
        foreach (var (k, x) in Casos[i]!["excel"]!.AsObject())
        {
            double esp = x!.GetValue<double>();
            Assert.True(Math.Abs(v[k] - esp) <= Math.Max(1e-12 * Math.Abs(esp), 1e-15), $"caso {i} {k}: {v[k]:R} × {esp:R}");
        }
    }

    [Fact]
    public void Tipo_que_atende_fica_e_o_que_excede_troca_pelo_mais_leve()
    {
        var ok = MotorTelhaW.Dimensionar(new EntradaW { Vao = 18, Tipo = "W53E" });
        Assert.True(ok.Passou); Assert.Equal("W53E", ok.Tipo); Assert.Equal("", ok.Mensagem);
        var troca = MotorTelhaW.Dimensionar(new EntradaW { Vao = 20.5, Tipo = "W37", PesoW = 170 });
        Assert.Equal("W53", troca.Tipo); Assert.Null(troca.Entrada.PesoW); Assert.Equal(195, troca.Calc!.C5);
        Assert.Contains("trocar para W53", troca.Mensagem);
        Assert.Equal("W53E", MotorTelhaW.Dimensionar(new EntradaW { Vao = 24, Tipo = "W37" }).Tipo);
        var nao = MotorTelhaW.Dimensionar(new EntradaW { Vao = 26, Tipo = "W53E" });
        Assert.False(nao.Passou); Assert.Null(nao.Tipo); Assert.Contains("25", nao.Mensagem);
    }

    [Fact]
    public void Reacao_por_lado_vai_para_SC_G1_G2_Q()
    {
        var r = MotorTelhaW.Calcular(new EntradaW { Vao = 17.3, Tipo = "W53" });
        Assert.Equal((r.C16, r.C17, r.C18), r.PorLado);
        Assert.Equal(2 * r.C20, r.C27, 15);
    }
}
