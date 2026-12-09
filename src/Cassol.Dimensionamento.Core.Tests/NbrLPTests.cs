using System.Text.Json;
using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.LajeAlveolar;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>Etapa JC4: porte C# da calculadora NBR (MotorNbrLP, gerado da mesma tradução de lp_nbr_engine.py) — paridade com o
/// golden tests/golden/lp_nbr_casos.json (80 casos recalculados no Excel, 268 células cada; inclui a LA01 SC 2500 do Marcelo).</summary>
public class NbrLPTests
{
    private static readonly JsonArray G = Golden.Carregar("lp_nbr_casos.json");

    public static IEnumerable<object[]> Casos() => Enumerable.Range(0, G.Count).Select(i => new object[] { i });

    private static Dictionary<string, V> Calcular(JsonNode g) =>
        MotorNbrLP.CalcularCelulas(g["lp"]!.GetValue<string>(),
            g["entrada"]!.AsObject().Where(kv => kv.Value is not null)        // célula vazia = 0 (como o Python)
                .ToDictionary(kv => kv.Key, kv => kv.Value!.GetValue<double>()));

    [Theory]
    [MemberData(nameof(Casos))]
    public void Igual_ao_golden_do_Excel(int caso)
    {
        var g = G[caso]!;
        var c = Calcular(g);
        foreach (var (k, xv) in g["saida"]!.AsObject())
        {
            var m = c[k];
            if (xv!.GetValueKind() == JsonValueKind.String)
            {
                string s = xv.GetValue<string>();
                if (s == "#ERRO") Assert.True(m.EhErro, $"caso {caso} {k}: esperado erro, motor {m}");
                else Assert.Equal(s, m.Texto);
                continue;
            }
            if (xv.GetValueKind() is JsonValueKind.True or JsonValueKind.False)
            {
                Assert.Equal(xv.GetValue<bool>() ? 1.0 : 0.0, m.N);
                continue;
            }
            double x = xv.GetValue<double>(), y = m.NumeroOuNaN;
            Assert.True(x == y, $"caso {caso} {k}: golden {x:R} motor {y:R}");          // bit a bit com o Python
        }
    }

    [Fact]
    public void Golden_tem_40_casos_por_LP()
    {
        Assert.Equal(40, G.Count(g => g!["lp"]!.GetValue<string>() == "LP26,5"));
        Assert.Equal(40, G.Count(g => g!["lp"]!.GetValue<string>() == "LP20"));
    }

    [Fact]
    public void So_LP20_e_LP26_5() => Assert.Throws<KeyNotFoundException>(() => MotorNbrLP.CalcularCelulas("LP32"));

    [Fact]
    public void G3_e_fck_capa_informados_pelo_usuario_chegam_na_calculadora()
    {
        // Usuário 2026-12-08: padrões g3 200 kgf/m² e fck capa 40 MPa; se o usuário mudar, vale o valor informado.
        var pad = OtimizadorLP.DimensionarMarca("LA01", "LP26,5", 2500, 8, new[] { 7.8 }).Alveolos!.Nbr!;
        Assert.Equal(2.0, pad.G3, 12);
        Assert.Equal(23.0, pad.Q, 12);
        var a = OtimizadorLP.DimensionarMarca("LA01", "LP26,5", 2500, 8, new[] { 7.8 }, g3: 500, fckCapa: 35).Alveolos!;
        Assert.Equal(("10 x 12,7mm", 2), (a.Escolha, a.NAlveolos));                  // = planilha do Marcelo
        Assert.Equal(5.0, a.Nbr!.G3, 12);
        Assert.Equal(27.83017376574645, a.Nbr.Critica, 9);
        Assert.Equal(35, a.Nbr.Entradas["C!D57"]);
    }

    [Fact]
    public void TaxaCa_soma_os_dois_apoios_e_zero_sem_continuidade()
    {
        var sem = NbrLP.Verificar("LP26,5", "10 x 12,7mm", 7.9, 7, 3500, 3);
        Assert.Equal(0, sem.TaxaCa);
        var com = NbrLP.Verificar("LP26,5", "10 x 12,7mm", 7.9, 7, 3500, 3, 0.5, 0.5);
        Assert.True(com.Passou);
        Assert.Equal(Math.Round(0.2 * (com.AsNegA + com.AsNegB) / 100, 2), com.TaxaCa);
        Assert.InRange(com.TaxaCa, 0.1, 10);                                            // kg/m² plausível
    }

    [Fact]
    public void Continuidade_automatica_acha_o_menor_gama()
    {
        var a = OtimizadorLP.DimensionarMarca("LA01", "LP26,5", 2500, 7, new[] { 7.9 }, autoContinuidade: true).Alveolos!;
        Assert.Equal(("10 x 12,7mm", 2, 0.0), (a.Escolha, a.NAlveolos, a.Nbr!.GamaA));   // sem continuidade = Marcelo
        a = OtimizadorLP.DimensionarMarca("LA01", "LP26,5", 3000, 7, new[] { 7.9 }, autoContinuidade: true).Alveolos!;
        double g = a.Nbr!.GamaA;
        Assert.True(g > 0 && a.Nbr.GamaB == g && a.Nbr.Passou);
        Assert.Contains("continuidade", a.Texto);
        Assert.All(NbrLP.GamasAuto.Where(x => x < g),
                   x => Assert.Null(OtimizadorLP.DimensionarMarca("LA01", "LP26,5", 3000, 7, new[] { 7.9 }, x, x).Alveolos));
    }
}
