using Cassol.Dimensionamento.Core.LajeAlveolar;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>Continuidade simples da laje LP (JK2): ContinuidadeLP = bloco N:V da planilha simples = golden do Excel
/// (tests/golden/lp_continuidade_casos.json, 40 casos × 48 células; #NUM! = null) e busca do menor P1.</summary>
public class ContinuidadeLPTests
{
    private static readonly System.Text.Json.Nodes.JsonArray G = Golden.Carregar("lp_continuidade_casos.json");
    public static IEnumerable<object[]> Casos() => Enumerable.Range(0, G.Count).Select(i => new object[] { i });

    [Theory]
    [MemberData(nameof(Casos))]
    public void Igual_ao_Excel(int i)
    {
        var g = G[i]!;
        var e = g["entrada"]!;
        var r = ContinuidadeLP.Calcular(new EntradaLP(e["sc"]!.GetValue<double>(), e["vao"]!.GetValue<double>(), e["capa"]!.GetValue<double>()),
                                        e["p1"]!.GetValue<double>(), e["fck_capa"]!.GetValue<double>());
        foreach (var (k, xv) in g["excel"]!.AsObject())
        {
            if (xv is null) { Assert.True(r[k] is null, $"{g["nome"]} {k}: esperado erro (#NUM!), motor {r[k]}"); continue; }
            double x = xv.GetValue<double>();
            Assert.True(r[k] is double m && Math.Abs(m - x) <= 1e-12 * Math.Max(1, Math.Abs(x)), $"{g["nome"]} {k}: excel {x:R} motor {r[k]:R}");
        }
    }

    [Fact]
    public void Exemplo_docs17_e_SJ14()
    {
        var x = ContinuidadeLP.CalcularLinha("LP26,5", new EntradaLP(2000, 7.8, 5), 3000);
        Assert.Equal((10213.0, 17694.0, 3.57, 0.71), (Math.Round(x.N), Math.Round(x.P!.Value), Math.Round(x.Q!.Value, 2), Math.Round(x.R, 2)));
        Assert.Null(ContinuidadeLP.CalcularLinha("LP15", new EntradaLP(2000, 7.8, 5), 8000).Q);
    }

    [Fact]
    public void Automatico_menor_P1_e_digitado_vale()
    {
        var e = new EntradaLP(800, 13.0, 5, TabelaCapa: true);
        var s = ContinuidadeLP.Resolver("LP32", e)!;
        Assert.True(s.Automatico && s.M <= s.MMax && s.V <= s.VMax);
        Assert.Null(ContinuidadeLP.Verificar("LP32", e, s.P1 - ContinuidadeLP.P1Passo));
        Assert.Equal(3000, ContinuidadeLP.Resolver("LP32", e, 3000)!.P1);
        Assert.Null(ContinuidadeLP.Resolver("LP32", e, 500));
        Assert.Null(OtimizadorLP.DimensionarMarca("LA01", "LP26,5", 2000, 7, new[] { 7.8 }).Continuidade);   // cortante: não resolve
    }
}
