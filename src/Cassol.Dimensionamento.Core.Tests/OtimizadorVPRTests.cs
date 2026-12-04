using System.Text.Json;
using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.Vigas.VPR;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>Otimizador da R (fase R3): paridade com tests/golden/otimizador_vpr_casos.json (Python) + regras RR1–RR8.</summary>
[Collection(ColecaoPesadosR.Nome)]
public class OtimizadorVPRTests
{
    private static readonly JsonArray G = Golden.Carregar("otimizador_vpr_casos.json");
    public static IEnumerable<object[]> Casos() => Enumerable.Range(0, G.Count).Select(i => new object[] { i });

    [Theory]
    [MemberData(nameof(Casos))]
    public void Otimizador_R_igual_ao_Python(int i)
    {
        var g = G[i]!;
        var e = g["entrada"].Deserialize<EntradaVPR>(Golden.Opcoes)!;
        var r = OtimizadorVPR.Dimensionar(e, hAlvo: g["h_alvo"]?.GetValue<double>());
        string rot = g["rotulo"]!.GetValue<string>();
        Assert.Equal(g["passou"]!.GetValue<bool>(), r.Passou);
        Assert.Equal(g["modo"]!.GetValue<string>(), r.Modo);
        Assert.Equal(g["secao"]?.GetValue<string>(), r.Secao?.Nome);
        Assert.Equal(g["secao_estrutural"]?.GetValue<string>(), r.SecaoEstrutural?.Nome);
        Assert.Equal(g["secao_original"]!.GetValue<string>(), r.SecaoOriginal);
        Assert.Equal(g["mensagem"]!.GetValue<string>(), r.Mensagem);
        Assert.Equal(g["avisos"]!.AsArray().Select(x => x!.GetValue<string>()), r.Avisos);
        Assert.Equal(g["secoes_testadas"]!.AsArray().Select(x => x!.GetValue<string>()), r.SecoesTestadas);
        if (g["layout"] is JsonObject lay)
        {
            Assert.Equal(lay["cord"]!.AsArray().Select(x => x!.GetValue<int>()), r.Layout!.Cord);
            Assert.Equal(lay["barras"]!.AsArray().Select(x => x!.GetValue<int>()), r.Layout.Barras);
            Assert.Equal(lay["phi_barras"]!.AsArray().Select(x => x!.GetValue<double>()), r.Layout.PhiBarras);
            foreach (var (k, v) in g["calc"]!.AsObject())
            {
                double a = k switch { "TX_passiva" => r.Calc!.TxPassiva, "TX_prot" => r.Calc!.TxProt, _ => r.Calc![k] };
                Assert.True(Golden.Proximo(a, v!.GetValue<double>()), $"{rot} {k}: {a:R} × {v}");
            }
        }
    }

    [Fact]
    public void Layouts_iguais_aos_do_Python_em_quantidade_e_protensao_so_com_bw_25()
    {
        var esperado = new Dictionary<int, (int Total, int Ca)> { [15] = (155, 155), [20] = (155, 155), [25] = (725, 60), [30] = (5015, 90), [40] = (18750, 120) };
        foreach (var (bw, (tot, ca)) in esperado)
        {
            var l = OtimizadorVPR.Layouts(bw);
            Assert.Equal(tot, l.Count);
            Assert.Equal(ca, l.Count(x => x.NCord == 0));
        }
    }

    [Fact]
    public void Sequencia_e_nomes()
    {
        var s = OtimizadorVPR.SequenciaSecoes(new ConfigOtimizadorR());
        Assert.Equal(new SecaoR(20, 30), s[0]);   // bw mínimo da R = 20 (2026-12-03)
        Assert.Equal("R20x50", new SecaoR(20, 50).Nome);
        Assert.Equal("R50-20x50cm", new SecaoR(20, 50).TipoRevit);
        Assert.Equal(7 * 19, s.Count);
    }

    [Fact]
    public void Sem_protensao_usa_001_na_camada_2()
    {
        var L = OtimizadorVPR.Layouts(20)[0];
        var e = OtimizadorVPR.Montar(new EntradaVPR(), new SecaoR(20, 50), L, new ConfigOtimizadorR());
        Assert.Equal(new[] { 0, 0.01, 0 }, e.Cord.Select(c => c.N));
        Assert.Equal(e.Bw, e.Bf);
    }
}
