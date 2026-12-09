using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.Pilares;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>Otimizador dos pilares (PI5) × engine/pilar_otimizador.py (tests/golden/pilar_otimizador_casos.json).</summary>
public class OtimizadorPilarTests
{
    private static readonly JsonArray Casos = JsonNode.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "golden", "pilar_otimizador_casos.json")))!.AsArray();

    public static IEnumerable<object[]> Ids() => Casos.Select(c => new object[] { (string)c!["id"]! });

    private static SecaoPilar Sec(JsonNode n) => new((string)n["nome"]!, (double)n["b"]!, (double)n["h"]!);

    private static object Sec(SecaoPilar s) => new Dictionary<string, object?> { ["nome"] = s.Nome, ["b"] = s.B, ["h"] = s.H };

    private static object Pilar(ResultadoPilar r) => new Dictionary<string, object?>
    {
        ["nome"] = r.Nome,
        ["esforcos"] = r.Esforcos,
        ["tentativas"] = r.Tentativas.Select(t => new Dictionary<string, object?>
        {
            ["secao"] = Sec(t.Secao), ["arma"] = t.Arma, ["motivo"] = t.Motivo, ["fi"] = t.Fi, ["nLadoX"] = t.NLadoX,
            ["nLadoY"] = t.NLadoY, ["nBarras"] = t.NBarras, ["areaAs"] = t.AreaAs, ["rho"] = t.Rho, ["taxa"] = t.Taxa,
            ["fsMin"] = t.FsMin, ["obs"] = t.Obs,
            ["opcoes"] = t.Opcoes.Select(o => new Dictionary<string, object?> { ["fi"] = o.Fi, ["obs"] = o.Obs, ["area"] = o.Area }).ToList(),
        }).ToList(),
    };

    /// <summary>Compara dicionário/lista montado do resultado C# com o nó do golden.</summary>
    private static void Comparar(JsonNode? esperado, object? atual, string caminho)
    {
        if (esperado is JsonObject obj)
        {
            var dic = Assert.IsType<Dictionary<string, object?>>(atual);
            foreach (var (k, v) in obj) Comparar(v, dic[k], $"{caminho}.{k}");
            return;
        }
        if (esperado is JsonArray arr && atual is System.Collections.IEnumerable en && atual is not string)
        {
            var lista = en.Cast<object?>().ToList();
            Assert.True(arr.Count == lista.Count, $"{caminho}: tamanho {lista.Count} × {arr.Count}");
            for (int i = 0; i < arr.Count; i++) Comparar(arr[i], lista[i], $"{caminho}[{i}]");
            return;
        }
        PCalcTests.Comparar(esperado, atual, caminho);
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void Igual_ao_Python(string id)
    {
        var c = Casos.First(x => (string)x!["id"]! == id)!;
        var e = c["entrada"]!;
        if ((string)c["tipo"]! == "pilar")
        {
            var esf = OtimizadorPilar.EsforcosPCalc((double)e["fz_max"]!, (double)e["fz_min"]!, (double)e["m_topo"]!, (double)e["m_base"]!);
            var r = OtimizadorPilar.Otimizar(id, Sec(e["secao"]!), (double)e["altura_tramo"]!, esf);
            Comparar(c["saida"], Pilar(r), id);
            return;
        }
        var (lev, obra) = LevantamentoPilarTests.Entradas(e);
        var ent = EntradaPortico.Portico0X();
        var pilares = ent.Pilares.Select(_ => new PilarDoPortico(Sec(e["secao_inicial"]!), lev)).ToList();
        var rp = OtimizadorPilar.DimensionarPortico(ent, pilares, obra);
        var meu = new Dictionary<string, object?>
        {
            ["iteracoes"] = rp.Iteracoes,
            ["secoes"] = rp.Secoes.Select(Sec).ToList(),
            ["fz"] = rp.Fz.Select(f => new[] { f.FzMax, f.FzMin }).ToList(),
            ["pilares"] = rp.Pilares.Select(Pilar).ToList(),
        };
        Comparar(c["saida"], meu, id);
    }

    [Fact]
    public void Esforcos_como_digitados_no_PCalc()
    {
        var esf = OtimizadorPilar.EsforcosPCalc(157.16404, 129.3314, 0.0, 37.47230514236717);
        Assert.Equal(new[] { -157.16, 0.0, 0.0, 37.47, 3.75 }, esf[0]);
        Assert.Equal(new[] { -129.33, 0.0, 0.0, 37.47, 3.75 }, esf[1]);
    }

    [Fact]
    public void Candidatas_nunca_reduzem()
    {
        var atual = new SecaoPilar("50x60", 0.5, 0.6);
        var c = OtimizadorPilar.Candidatas(atual);
        Assert.Equal(atual, c[0]);
        Assert.All(c, s => Assert.True(s.B >= 0.5 - 1e-9 && s.H >= 0.6 - 1e-9));
        Assert.Equal("50x70", c[1].Nome);
        Assert.DoesNotContain(c, s => s.Nome.StartsWith("H") || s.Nome == "60x74");
    }
}
