using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.LajeAlveolar;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>
/// Laje LP (etapa J6): MotorLP = engine/lp_engine.py bit a bit (tests/golden/lp_casos.json — 40 casos do Excel 16) e
/// OtimizadorLP = engine/lp_otimizador.py (tests/golden/otimizador_lp_casos.json — 20 casos).
/// </summary>
public class LajeLPTests
{
    private static readonly JsonArray GM = Golden.Carregar("lp_casos.json");
    private static readonly JsonArray GO = Golden.Carregar("otimizador_lp_casos.json");
    public static IEnumerable<object[]> CasosMotor() => Enumerable.Range(0, GM.Count).Select(i => new object[] { i });
    public static IEnumerable<object[]> CasosOtim() => Enumerable.Range(0, GO.Count).Select(i => new object[] { i });

    private static EntradaLP Entrada(JsonNode e) =>
        new(e["sc"]!.GetValue<double>(), e["vao"]!.GetValue<double>(), e["capa"]!.GetValue<double>());

    [Theory]
    [MemberData(nameof(CasosMotor))]
    public void Motor_igual_ao_Excel_e_ao_Python(int i)
    {
        var g = GM[i]!;
        string nome = g["nome"]!.GetValue<string>();
        var r = MotorLP.Calcular(Entrada(g["entrada"]!));
        foreach (var t in MotorLP.Tabelas.Values)
        {
            var x = r[t.Nome];
            var ex = g["excel"]!;
            Assert.True(ex[t.Saida]!.GetValue<string>() == x.Escolha, $"{nome} {t.Saida}: {x.Escolha}");
            Assert.True(ex[$"F{t.Linha}"]!.GetValue<double>() == x.Q, $"{nome} F{t.Linha}");     // bit a bit
            Assert.True(ex[$"H{t.Linha}"]!.GetValue<double>() == x.Msd, $"{nome} H{t.Linha}: {x.Msd:R}");
            Assert.True(ex[$"I{t.Linha}"]!.GetValue<double>() == x.Vsd, $"{nome} I{t.Linha}");

            var py = g["motor"]![t.Nome]!;
            Assert.Equal(py["g_capa"]!.GetValue<double>(), x.GCapa);
            Assert.Equal(py["passou"]!.GetValue<bool>(), x.Passou);
            Assert.Equal(py["n_cabos"]?.GetValue<int>(), x.NCabos);
            Assert.Equal(py["diametro"]?.GetValue<double>(), x.Diametro);
            var checks = py["checks"]!.AsObject().ToDictionary(k => k.Key, k => k.Value!.GetValue<bool>());
            Assert.Equal(checks, x.Checks);
        }
    }

    [Theory]
    [MemberData(nameof(CasosOtim))]
    public void Otimizador_igual_ao_Python(int i)
    {
        var g = GO[i]!;
        var e = g["entrada"]!;
        var s = g["saida"]!;
        var r = OtimizadorLP.DimensionarMarca(e["marca"]!.GetValue<string>(), e["modelo"]!.GetValue<string>(),
            e["sc"]!.GetValue<double>(), e["capa"]!.GetValue<double>(),
            e["vaos"]!.AsArray().Select(v => v!.GetValue<double>()).ToList(),
            e["gama_a"]?.GetValue<double>() ?? 0, e["gama_b"]?.GetValue<double>() ?? 0,
                fckCapa: e["fck_capa"]?.GetValue<double>(), autoContinuidade: e["auto_continuidade"]?.GetValue<bool>() ?? false,
                p1: e["p1"]?.GetValue<double>());
        Assert.Equal(s["lp"]!.GetValue<string>(), r.Lp);
        Assert.Equal(s["vao"]!.GetValue<double>(), r.Vao);
        Assert.Equal(s["passou"]!.GetValue<bool>(), r.Passou);
        Assert.Equal(s["escolha"]!.GetValue<string>(), r.Escolha);
        Assert.Equal(s["n_cabos"]?.GetValue<int>(), r.NCabos);
        Assert.Equal(s["diametro"]?.GetValue<double>(), r.Diametro);
        Assert.Equal(s["q"]!.GetValue<double>(), r.Q);
        Assert.Equal(s["msd"]!.GetValue<double>(), r.Msd);
        Assert.Equal(s["vsd"]!.GetValue<double>(), r.Vsd);
        Assert.Equal(s["motivos"]!.AsArray().Select(x => x!.GetValue<string>()), r.Motivos);
        Assert.Equal(s["sugestao_lp"]?.GetValue<string>(), r.SugestaoLp);
        Assert.Equal(s["sugestao_escolha"]?.GetValue<string>(), r.SugestaoEscolha);
        Assert.Equal(s["sugestao_n_cabos"]?.GetValue<int>(), r.SugestaoNCabos);
        Assert.Equal(s["sugestao_diametro"]?.GetValue<double>(), r.SugestaoDiametro);
        Assert.Equal(s["assento_atual"]!.GetValue<double>(), r.AssentoAtual);
        Assert.Equal(s["assento_sugerido"]?.GetValue<double>(), r.AssentoSugerido);
        Assert.Equal(s["avisos"]!.AsArray().Select(x => x!.GetValue<string>()), r.Avisos);
        Assert.Equal(s["vaos"]!.AsArray().Select(x => x!.GetValue<double>()), r.Vaos);
        Assert.Equal(s["mensagem"]!.GetValue<string>(), r.Mensagem);
        var k = s["continuidade"];                                                   // JK2
        if (k is null) Assert.Null(r.Continuidade);
        else
        {
            var c = r.Continuidade!;
            Assert.Equal(k["escolha"]!.GetValue<string>(), c.Escolha);
            Assert.Equal(k["p1"]!.GetValue<double>(), c.P1);
            Assert.Equal(k["automatico"]!.GetValue<bool>(), c.Automatico);
            Assert.Equal(k["v"]!.GetValue<double>(), c.V, 1e-9);
            Assert.Equal(k["m"]!.GetValue<double>(), c.M, 1e-9);
            Assert.Equal(k["as_neg"]!.GetValue<double>(), c.AsNeg, 1e-12);
            Assert.Equal(k["taxa_ca"]!.GetValue<double>(), c.TaxaCa, 1e-12);
            Assert.Equal(k["texto"]!.GetValue<string>(), c.Texto);
        }
    }

    [Fact]
    public void Goldens_tem_40_e_43_casos() { Assert.Equal(40, GM.Count); Assert.Equal(43, GO.Count); }

    [Theory]
    [InlineData("11 x 12,7mm", 11, 12.7)]
    [InlineData("7 x 9,5mm", 7, 9.5)]
    public void Cabos_do_texto(string txt, int n, double d) => Assert.Equal((n, d), MotorLP.Cabos(txt));

    [Fact]
    public void Nao_passa_nao_tem_cabos_e_LP_normaliza()
    {
        Assert.Null(MotorLP.Cabos(MotorLP.NaoPassa));
        Assert.Equal("LP26,5", MotorLP.NormalizarLp(" lp26.5 "));
        Assert.Equal(26.5, OtimizadorLP.Espessura("LP26.5"));
        Assert.Throws<KeyNotFoundException>(() => OtimizadorLP.DimensionarMarca("X", "LP99", 0, 5, new[] { 5.0 }));
        Assert.Throws<ArgumentException>(() => OtimizadorLP.DimensionarMarca("X", "LP20", 0, 5, Array.Empty<double>()));
    }

    [Fact]
    public void Pisos_do_modelo_30352()
    {
        Assert.Equal((5, 12.7), (OtimizadorLP.DimensionarMarca("LA03", "LP20", 500, 5, new[] { 7.8 }).NCabos,
                                 OtimizadorLP.DimensionarMarca("LA03", "LP20", 500, 5, new[] { 7.8 }).Diametro));
        var la02 = OtimizadorLP.DimensionarMarca("LA02", "LP20", 1000, 5, new[] { 7.8, 5.876 });
        Assert.True(la02.Passou && la02.NCabos == 7);
        var la01 = OtimizadorLP.DimensionarMarca("LA01", "LP26.5", 2000, 7, new[] { 7.8 });
        Assert.False(la01.Passou);
        Assert.Equal("LP32", la01.SugestaoLp);
        Assert.Equal(39, la01.AssentoSugerido);
    }

    [Theory]
    [InlineData(0.5, "0")]
    [InlineData(1.5, "2")]
    [InlineData(10023.0, "10023")]
    [InlineData(2.5, "2")]
    public void F0_como_o_Python(double x, string esperado) => Assert.Equal(esperado, OtimizadorLP.F0(x));
}
