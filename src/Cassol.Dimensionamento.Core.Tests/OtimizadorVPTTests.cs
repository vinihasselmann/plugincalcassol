using System.Diagnostics;
using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.Vigas.VPT;
using Xunit.Abstractions;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>Porte do otimizador VP-T: paridade com tests/golden/otimizador_vpt_casos.json (20 casos) + regras.</summary>
public class OtimizadorVPTTests
{
    private static readonly JsonArray Casos = GoldenVPT.Carregar("otimizador_vpt_casos.json");
    private readonly ITestOutputHelper _saida;
    public OtimizadorVPTTests(ITestOutputHelper saida) => _saida = saida;

    public static IEnumerable<object[]> IndicesGolden() => Enumerable.Range(0, Casos.Count).Select(i => new object[] { i });

    private static string[] Strings(JsonNode n) => n.AsArray().Select(x => x!.GetValue<string>()).ToArray();

    [Theory]
    [MemberData(nameof(IndicesGolden))]
    public void Otimizador_igual_ao_golden(int caso)
    {
        var g = Casos[caso]!;
        var sw = Stopwatch.StartNew();
        var res = OtimizadorVPT.Dimensionar(GoldenVPT.Entrada(g["entrada"]!));
        sw.Stop();
        _saida.WriteLine($"{g["rotulo"]}: {sw.Elapsed.TotalSeconds:0.000} s (Python {g["segundos"]} s)");

        Assert.Equal(g["passou"]!.GetValue<bool>(), res.Passou);
        Assert.Equal(g["modo"]!.GetValue<string>(), res.Modo);
        Assert.Equal(g["secao"]?.GetValue<string>(), res.Secao?.Nome);
        Assert.Equal(g["secao_original"]!.GetValue<string>(), res.SecaoOriginal);
        Assert.Equal(g["mensagem"]!.GetValue<string>(), res.Mensagem);
        Assert.Equal(Strings(g["secoes_testadas"]!), res.SecoesTestadas);
        Assert.Equal(Strings(g["avisos"]!), res.Avisos);
        if (g["layout"] is JsonObject lay)
        {
            Assert.Equal(lay["cord"]!.AsArray().Select(x => x!.GetValue<int>()), res.Layout!.Cord);
            Assert.Equal(lay["barras"]!.AsArray().Select(x => x!.GetValue<int>()), res.Layout.Barras);
            Assert.Equal(lay["phi_barras"]!.AsArray().Select(x => x!.GetValue<double>()), res.Layout.PhiBarras);
            var c = g["calc"]!.AsObject();
            var r = res.Calc!;
            var valores = new Dictionary<string, double>
            {
                ["Msd"] = r.Msd, ["MRU"] = r.MRU, ["Vsd"] = r.Vsd, ["VRd2"] = r.VRd2, ["C228"] = r.C228,
                ["H223"] = r.H223, ["TX_passiva"] = r.TxPassiva, ["TX_prot"] = r.TxProt, ["MRU_Msd"] = r.MruMsd,
            };
            foreach (var (k, v) in c)
                Assert.True(GoldenVPT.Proximo(valores[k], v!.GetValue<double>()), $"{k}: {valores[k]:R} × {v}");
        }
        if (res.Passou) Assert.True(OtimizadorVPT.Aprovado(res.Calc!, res.Layout!, new ConfigOtimizadorT()));
    }

    [Fact]
    public void Quantidade_de_layouts_igual_ao_python()
    {
        Assert.Equal(18750, OtimizadorVPT.Layouts(40).Count);
        Assert.Equal(725, OtimizadorVPT.Layouts(25).Count);
    }

    [Theory]
    [InlineData(25)]
    [InlineData(30)]
    [InlineData(40)]
    [InlineData(50)]
    public void Regras_de_camada(int bw)
    {
        var (m1, m2, m3) = OtimizadorVPT.MaxCamada[bw];
        int[] m = { m1, m2, m3 };
        foreach (var L in OtimizadorVPT.Layouts(bw))
        {
            Assert.True(OtimizadorVPT.LayoutValido(L.Cord, L.Barras));
            Assert.True(L.Barras[0] >= 2);
            for (int i = 0; i < 3; i++)
            {
                Assert.True(L.Cord[i] + L.Barras[i] <= m[i]);
                Assert.True(L.Cord[i] != 1 && L.Barras[i] % 2 == 0);
            }
            if (L.Estagio >= 2) Assert.Equal(m1, L.Cord[0] + L.Barras[0]);
            if (L.Estagio == 3) Assert.Equal(m2, L.Cord[1] + L.Barras[1]);
        }
    }

    [Fact]
    public void Sequencia_mesmo_bw_menor_para_maior()
    {
        var (seq, avisos) = OtimizadorVPT.SequenciaSecoes(new EntradaVPT { Bw = 40, H1 = 25, H3 = 15 });
        Assert.Empty(avisos);
        Assert.Equal(15, seq.Count);
        Assert.Equal(new[] { "T45/25x40", "T50/25x40", "T55/35x40", "T55/25x40", "T60/35x40" }, seq.Take(5).Select(s => s.Nome));
    }

    [Fact]
    public void Montagem_superior_e_cordoalhas()
    {
        var cfg = new ConfigOtimizadorT();
        var sec = OtimizadorVPT.SequenciaSecoes(new EntradaVPT()).Secoes[0];
        var com = OtimizadorVPT.Layouts(40).First(L => L.NCord > 0);
        var e = OtimizadorVPT.Montar(new EntradaVPT(), sec, com, cfg);
        Assert.Equal((2.0, 9.5), (e.CordSup.N, e.CordSup.Phi));      // T7b
        Assert.Equal((2.0, 12.5), (e.BarraSup.N, e.BarraSup.Phi));   // RT6
        Assert.All(e.Cord, c => Assert.Equal(12.7, c.Phi));          // RT5
    }
}
