using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.LajeAlveolar;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>Etapa JA4: porte do motor da cortante (lp_cortante_engine.py) e dos alvéolos (lp_alveolos.py) — paridade com os
/// goldens tests/golden/lp_cortante_casos.json (Excel 16, 40 casos × 6 abas) e otimizador_lp_casos.json (campo "alveolos").</summary>
public class CortanteLPTests
{
    private static readonly JsonArray GC = Golden.Carregar("lp_cortante_casos.json");
    private static readonly JsonArray GO = Golden.Carregar("otimizador_lp_casos.json");

    public static IEnumerable<object[]> Pares() =>
        Enumerable.Range(0, GC.Count).SelectMany(i => GC[i]!["entradas"]!.AsObject().Select(kv => new object[] { i, kv.Key }));

    private static EntradaCortanteLP Entrada(JsonNode n) => new(
        n["lp"]!.GetValue<string>(), n["capa"]!.GetValue<double>(), n["n_fio7"]!.GetValue<int>(), n["n_95"]!.GetValue<int>(),
        n["n_127"]!.GetValue<int>(), n["fpi"]!.GetValue<double>(), n["n_alv"]!.GetValue<int>(), n["fck_alv"]!.GetValue<double>(),
        n["q"]?.GetValue<double>(), n["vao"]?.GetValue<double>());

    [Theory]
    [MemberData(nameof(Pares))]
    public void Igual_ao_Excel(int caso, string lp)
    {
        var g = GC[caso]!;
        var r = MotorCortanteLP.Calcular(Entrada(g["entradas"]![lp]!));
        foreach (var (var, xv) in g["excel"]![lp]!.AsObject())
        {
            if (xv is null || xv.GetValueKind() == System.Text.Json.JsonValueKind.String) { Assert.Null(r[var]); continue; }
            double x = xv.GetValue<double>(), m = r[var]!.Value;
            // bit a bit, exceto 1 ULP em fctm com fck 45 (pow do Excel ≠ pow do C — 1,7e-16, como no Python)
            Assert.True(x == m || Math.Abs(x - m) <= 1e-15 * Math.Abs(x), $"caso {caso} {lp} {var}: excel {x:R} motor {m:R}");
        }
    }

    [Fact]
    public void Golden_tem_40_casos_e_as_6_abas()
    {
        Assert.Equal(40, GC.Count);
        Assert.All(GC, c => Assert.Equal(MotorCortanteLP.Secoes.Keys.OrderBy(k => k), c!["entradas"]!.AsObject().Select(kv => kv.Key).OrderBy(k => k)));
    }

    [Fact]
    public void Alveolos_iguais_ao_golden_do_otimizador()
    {
        int com = 0;
        foreach (var g in GO)
        {
            var e = g!["entrada"]!;
            var r = OtimizadorLP.DimensionarMarca(e["marca"]!.GetValue<string>(), e["modelo"]!.GetValue<string>(),
                e["sc"]!.GetValue<double>(), e["capa"]!.GetValue<double>(), e["vaos"]!.AsArray().Select(v => v!.GetValue<double>()).ToList(),
                e["gama_a"]?.GetValue<double>() ?? 0, e["gama_b"]?.GetValue<double>() ?? 0,
                fckCapa: e["fck_capa"]?.GetValue<double>(), autoContinuidade: e["auto_continuidade"]?.GetValue<bool>() ?? false,
                p1: e["p1"]?.GetValue<double>());
            var a = g["saida"]!["alveolos"];
            if (a is null) { Assert.Null(r.Alveolos); continue; }
            com++;
            var x = r.Alveolos!;
            Assert.Equal(a["escolha"]!.GetValue<string>(), x.Escolha);
            Assert.Equal(a["n_cabos"]!.GetValue<int>(), x.NCabos);
            Assert.Equal(a["diametro"]!.GetValue<double>(), x.Diametro);
            Assert.Equal(a["n_alveolos"]!.GetValue<int>(), x.NAlveolos);
            Assert.Equal(a["n_alveolos_max"]!.GetValue<int>(), x.NAlveolosMax);
            Assert.Equal(a["comprimento"]!.GetValue<double>(), x.Comprimento, 12);
            Assert.Equal(a["v"]!.GetValue<double>(), x.V, 9);
            Assert.Equal(a["vrk_sem"]!.GetValue<double>(), x.VrkSem, 9);
            Assert.Equal(a["vrk_fabrica"]!.GetValue<double>(), x.VrkFabrica, 9);
            Assert.Equal(a["tipo"]!.GetValue<string>(), x.Tipo);
            Assert.Equal(a["texto"]!.GetValue<string>(), x.Texto);
            Assert.Equal(a["metodo"]!.GetValue<string>(), x.Metodo);                     // JC4
            var nb = a["nbr"];
            if (nb is null) { Assert.Null(x.Nbr); continue; }
            var y = x.Nbr!;
            Assert.Equal(nb["n_alveolos"]!.GetValue<int>(), y.NAlveolos);
            Assert.Equal(nb["q"]!.GetValue<double>(), y.Q);
            Assert.Equal(nb["g3"]!.GetValue<double>(), y.G3);
            Assert.Equal(nb["vrd_sem"]!.GetValue<double>(), y.VrdSem);
            Assert.Equal(nb["vrd_com"]?.GetValue<double>(), y.VrdCom);
            Assert.Equal(nb["mrd"]!.GetValue<double>(), y.Mrd);
            Assert.Equal(nb["mr"]!.GetValue<double>(), y.Mr);
            Assert.Equal(nb["critica"]!.GetValue<double>(), y.Critica);
            Assert.Equal(nb["as_neg_a"]!.GetValue<double>(), y.AsNegA);
            Assert.Equal(nb["as_neg_b"]!.GetValue<double>(), y.AsNegB);
            Assert.Equal(nb["passou"]!.GetValue<bool>(), y.Passou);
            Assert.Equal(nb["avisos"]!.AsArray().Select(z => z!.GetValue<string>()), y.Avisos);
        }
        Assert.True(com >= 3);
    }

    [Fact]
    public void LA01_resolve_com_2_alveolos()
    {
        // planilha de cortante direto (na LP26,5 o otimizador usa a calculadora NBR — JC4)
        var r = OtimizadorLP.DimensionarMarca("LA01", "LP26.5", 2000, 7, new[] { 7.8 });
        Assert.False(r.Passou);
        Assert.Equal("LP32", r.SugestaoLp);
        var e = new EntradaLP(2000, 7.8, 7, TabelaCapa: true);
        var a = AlveolosLP.Resolver("LP26,5", e, MotorLP.Calcular(e)["LP26,5"]);
        Assert.Equal("10 x 12,7mm + 2 alvéolos preenchidos (fábrica) em 0,68 m em cada apoio", a!.Texto);
        Assert.Equal(NbrLP.Metodo, r.Alveolos!.Metodo);
    }

    [Fact]
    public void LA01_SC2500_passa_com_2_alveolos_pela_calculadora_NBR()
    {
        // pedido do usuário 2026-12-08: planilha do Marcelo (referencias/teste/)
        var r = OtimizadorLP.DimensionarMarca("LA01", "LP26,5", 2500, 7, new[] { 7.9 });
        Assert.False(r.Passou);
        var a = r.Alveolos!;
        Assert.Equal(("10 x 12,7mm", 2), (a.Escolha, a.NAlveolos));
        Assert.True(a.Nbr!.Passou && a.Nbr.Critica >= NbrLP.FatorDecisao * a.Nbr.Solicitante);
    }

    [Fact]
    public void Padroes_JQ12()
    {
        Assert.Equal(10640, MotorCortanteLP.EntradaPadrao("LP20", 5, n127: 7).Fpi);
        Assert.Equal(6327, MotorCortanteLP.EntradaPadrao("LP20", 5, n95: 7).Fpi);
        Assert.Equal(new double[] { 40, 30, 40, 40, 40, 30 },
            new[] { "LP15", "LP20", "LP26,5", "LP32", "LP40", "LP50" }.Select(l => MotorCortanteLP.EntradaPadrao(l, 5).FckAlv));
    }
}
