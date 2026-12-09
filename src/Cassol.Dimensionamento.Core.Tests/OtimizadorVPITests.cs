using System.Diagnostics;
using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.Vigas.VPI;
using Xunit.Abstractions;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>Porte do otimizador VP-I: paridade com tests/golden/otimizador_vpi_casos.json (23 casos) + regras.</summary>
[Collection(ColecaoPesadosR.Nome)]   // pesado (faixa RI2 −10…+10, 2026-12-09): sem disputar CPU com o teste de tempo da L
public class OtimizadorVPITests
{
    private static readonly JsonArray Casos = GoldenVPI.Carregar("otimizador_vpi_casos.json");
    private readonly ITestOutputHelper _saida;
    public OtimizadorVPITests(ITestOutputHelper saida) => _saida = saida;

    public static IEnumerable<object[]> IndicesGolden() => Enumerable.Range(0, Casos.Count).Select(i => new object[] { i });

    private static string[] Strings(JsonNode n) => n.AsArray().Select(x => x!.GetValue<string>()).ToArray();

    [Theory]
    [MemberData(nameof(IndicesGolden))]
    public void Otimizador_igual_ao_golden(int caso)
    {
        var g = Casos[caso]!;
        var sw = Stopwatch.StartNew();
        var res = OtimizadorVPI.Dimensionar(GoldenVPI.Entrada(g["entrada"]!));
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
                ["Msd"] = r.Msd, ["MRU"] = r.MRU, ["Vsd"] = r.Vsd, ["VRd2"] = r.VRd2, ["C221"] = r.C221,
                ["TX_passiva"] = r.TxPassiva, ["TX_prot"] = r.TxProt, ["MRU_Msd"] = r.MruMsd,
            };
            foreach (var (k, v) in c)
                Assert.True(GoldenVPI.Proximo(valores[k], v!.GetValue<double>()), $"{k}: {valores[k]:R} × {v}");
        }
        if (res.Passou)
        {
            Assert.True(OtimizadorVPI.Aprovado(res.Calc!, res.Layout!, new ConfigOtimizadorI()));
            Assert.InRange(res.Calc!.C221, -10, 10);
        }
    }

    [Fact]
    public void Quantidade_de_layouts_igual_ao_python()
    {
        Assert.Equal(18750, OtimizadorVPI.Layouts(40).Count);
        Assert.Equal(50780, OtimizadorVPI.Layouts(50).Count);
        Assert.Equal(50780, OtimizadorVPI.Layouts(55).Count);
    }

    [Theory]
    [InlineData(40)]
    [InlineData(50)]
    [InlineData(55)]
    public void Regras_de_camada(int b)
    {
        var (m1, m2, m3) = OtimizadorVPI.MaxCamada[b];
        int[] m = { m1, m2, m3 };
        foreach (var L in OtimizadorVPI.Layouts(b))
        {
            Assert.True(OtimizadorVPI.LayoutValido(L.Cord, L.Barras));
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
    public void Sequencia_mesmo_b_qualquer_forma()
    {
        var (seq, avisos) = OtimizadorVPI.SequenciaSecoes(new EntradaVPI());
        Assert.Empty(avisos);
        Assert.Equal(19, seq.Count);
        Assert.All(seq, s => Assert.Equal(50, s.Bw));
        Assert.Equal(new[] { "I1-65x50", "I1-70x50", "I1-75x50", "I1-80x50", "I3-90x50", "I3-95x50" }, seq.Take(6).Select(s => s.Nome));
        var nomes = seq.Select(s => s.Nome).ToList();
        Assert.True(nomes.IndexOf("I4-100x50") < nomes.IndexOf("I3-100x50"));
        Assert.Equal("I3-90x50", OtimizadorVPI.SecaoDaEntrada(new EntradaVPI()).Nome);
    }

    [Fact]
    public void Montagem_superior_cordoalhas_e_bcapa()
    {
        var cfg = new ConfigOtimizadorI();
        var sec = OtimizadorVPI.SequenciaSecoes(new EntradaVPI()).Secoes[0];
        var com = OtimizadorVPI.Layouts(50).First(L => L.NCord > 0);
        var e = OtimizadorVPI.Montar(new EntradaVPI(), sec, com, cfg);
        Assert.Equal((2.0, 9.5), (e.CordSup.N, e.CordSup.Phi));      // RI6
        Assert.Equal((2.0, 10.0), (e.BarraSup.N, e.BarraSup.Phi));   // RI6
        Assert.All(e.Cord, c => Assert.Equal(12.7, c.Phi));          // RI5
        Assert.Equal(new[] { 5.0, 12.0, 18.0 }, e.Barras.Select(b => b.Ys));
        Assert.Equal(new EntradaVPI().BCapa, e.BCapa);               // M1: b.capa vem da marca
        Assert.Equal(120, OtimizadorVPI.Montar(new EntradaVPI { BCapa = 120 }, sec, com, cfg).BCapa);
        Assert.Equal(50, cfg.TaxaProtendidaMax);                     // I14
    }
}
