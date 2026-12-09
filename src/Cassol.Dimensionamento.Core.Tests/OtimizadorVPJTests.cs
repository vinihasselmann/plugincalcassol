using System.Text.Json;
using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.Vigas.VPJ;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>Otimizador da calha J (fase CL4): paridade com tests/golden/otimizador_vpj_casos.json (Python) + regras RCL5–RCL7.</summary>
[Collection(ColecaoPesadosR.Nome)]
public class OtimizadorVPJTests
{
    private static readonly JsonArray G = Golden.Carregar("otimizador_vpj_casos.json");
    public static IEnumerable<object[]> Casos() => Enumerable.Range(0, G.Count).Select(i => new object[] { i });

    [Theory]
    [MemberData(nameof(Casos))]
    public void Otimizador_J_igual_ao_Python(int i)
    {
        var g = G[i]!;
        var e = g["entrada"].Deserialize<EntradaVPJ>(Golden.Opcoes)!;
        var cfg = g["config"].Deserialize<ConfigOtimizadorJ>(Golden.Opcoes)!;
        var r = OtimizadorVPJ.Dimensionar(e, cfg);
        string rot = g["rotulo"]!.GetValue<string>();
        Assert.Equal(g["passou"]!.GetValue<bool>(), r.Passou);
        Assert.Equal(g["modo"]!.GetValue<string>(), r.Modo);
        Assert.Equal(g["secao"]?.GetValue<string>(), r.Secao?.TipoRevit);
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
        else Assert.Null(r.Layout);
    }

    [Fact]
    public void Layouts_iguais_aos_do_Python_em_quantidade()
    {
        foreach (var (bw, tot) in new[] { (30, 5015), (40, 18750), (60, 112955) })
            Assert.Equal(tot, OtimizadorVPJ.Layouts(bw).Count);
    }

    [Fact]
    public void Sequencia_canal_fixo_largura_depois_altura_e_nomes()
    {
        var s = OtimizadorVPJ.SequenciaSecoes(new EntradaVPJ());
        Assert.Equal(new SecaoJ(40, 45, 45), s[0]);
        Assert.Equal(s.OrderBy(x => x.Bw).ThenBy(x => x.H).ToList(), s);
        Assert.Equal("J55-40x45cm", new SecaoJ(40, 45, 55).TipoRevit);
        Assert.All(OtimizadorVPJ.SequenciaSecoes(new EntradaVPJ { H = 80, HMaior = 90 }), x => Assert.Equal(x.H + 10, x.HMaior));
    }
}
