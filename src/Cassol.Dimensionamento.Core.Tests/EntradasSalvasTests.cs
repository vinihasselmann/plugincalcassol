using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.Persistencia;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPI;
using Cassol.Dimensionamento.Core.Vigas.VPI.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPJ;
using Cassol.Dimensionamento.Core.Vigas.VPJ.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPR.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPT.Leitura;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>P1 (2026-12-09): entradas salvas no projeto — só o que mudou em relação ao modelo; o salvo prevalece, o resto
/// segue o modelo; itens de lista só voltam se ainda forem o mesmo item.</summary>
public class EntradasSalvasTests
{
    private static string J<T>(T v) => DiffJson.ParaObjeto(v).ToJsonString();

    private static EntradasMarcaI MarcaI(double vao = 1000) => new()
    {
        Marca = "V01", VaoCm = vao, ScG1 = 0.1,
        Pares = new[]
        {
            new EntradasParI { Rotulo = "LA01 | LA02", NPecas = 3, Capa = 5, Esq = new() { Rotulo = "LA01", Modelo = "LP20", VaoLajeCm = 750, Rev = 150, Acd = 500 },
                               Dir = new() { Rotulo = "LA02", Modelo = "LP20", VaoLajeCm = 800, Rev = 150, Acd = 500 } },
        },
    };

    [Fact]
    public void Diferenca_guarda_so_o_que_mudou_e_volta_sobre_o_modelo_novo()
    {
        var modelo = MarcaI();
        var digitado = modelo with
        {
            ScQ = 0.25, Pontuais = new[] { new CargaPontualI(2, 1, 0, 0.5), new CargaPontualI() },
            Pares = new[] { modelo.Pares[0] with { Capa = 7, Dir = modelo.Pares[0].Dir with { Acd = 300 } } },
        };
        var diff = DiffJson.DiferencaDe(modelo, digitado);
        Assert.Equal(new[] { "ScQ", "Pontuais", "Pares" }, diff.Select(kv => kv.Key).ToArray());
        Assert.False(diff.ContainsKey("VaoCm"));

        // modelo mudou o vão (1000 → 1200): o vão segue o modelo, o digitado prevalece
        var campos = new List<string>(); var avisos = new List<string>();
        var r = DiffJson.AplicarEm(MarcaI(1200), diff, campos, avisos);
        Assert.Equal(1200, r.VaoCm);
        Assert.Equal((0.25, 7.0, 300.0, 500.0, 2.0), (r.ScQ, r.Pares[0].Capa, r.Pares[0].Dir.Acd, r.Pares[0].Esq.Acd, r.Pontuais[0].X));
        Assert.Empty(avisos);
        Assert.Contains("ScQ", campos);
        Assert.Contains("Pares[1].Capa", campos);
        Assert.Contains("Pares[1].Dir.Acd", campos);
    }

    [Fact]
    public void P2_valor_salvo_prevalece_sobre_o_automatico_das_telhas_W()
    {
        // sessão 1: W deu SC-G1/Q = 0,8/0,3 (automático); o projetista digitou Q = 0,5
        var auto1 = MarcaI() with { ScG1 = 0.8, ScQ = 0.3 };
        var diff = DiffJson.DiferencaDe(auto1, auto1 with { ScQ = 0.5 });
        Assert.Equal(new[] { "ScQ" }, diff.Select(kv => kv.Key).ToArray());
        // sessão 2: a W mudou no modelo (G1/Q automáticos = 0,9/0,4) → G1 segue a W, Q fica o digitado
        var r = DiffJson.AplicarEm(MarcaI() with { ScG1 = 0.9, ScQ = 0.4 }, diff, new(), new());
        Assert.Equal((0.9, 0.5), (r.ScG1, r.ScQ));
    }

    [Fact]
    public void Item_de_lista_que_mudou_no_modelo_nao_recebe_o_salvo()
    {
        var modelo = MarcaI();
        var diff = DiffJson.DiferencaDe(modelo, modelo with { Pares = new[] { modelo.Pares[0] with { Capa = 7 } } });
        var outro = modelo with { Pares = new[] { modelo.Pares[0] with { Rotulo = "LA03 | LA04" } } };
        var campos = new List<string>(); var avisos = new List<string>();
        var r = DiffJson.AplicarEm(outro, diff, campos, avisos);
        Assert.Equal(5, r.Pares[0].Capa);
        Assert.Contains(avisos, a => a.Contains("LA03 | LA04"));
        // número de itens diferente → ignora a lista inteira
        var dois = modelo with { Pares = new[] { modelo.Pares[0], modelo.Pares[0] with { Rotulo = "X" } } };
        avisos.Clear();
        Assert.Equal(5, DiffJson.AplicarEm(dois, diff, campos, avisos).Pares[0].Capa);
        Assert.Contains(avisos, a => a.Contains("número de itens"));
    }

    [Fact]
    public void Registros_de_todas_as_tipologias_vao_e_voltam_pelo_json()
    {
        void Ida<T>(T modelo, T digitado)
        {
            var diff = DiffJson.DiferencaDe(modelo, digitado);
            Assert.NotEmpty(diff);
            var doc = new DocEntradasSalvas();
            doc.DefinirMarca("X", "V01", diff);
            var lido = DocEntradasSalvas.DeJson(doc.ParaJson());
            var r = DiffJson.AplicarEm(modelo, lido.Marca("X", "V01")!, new(), new());
            Assert.Equal(J(digitado), J(r));
        }
        var l = new EntradasMarca { Marca = "V01", VaoCm = 900, Lajes = new[] { new EntradasLaje { Rotulo = "LA01", VaoLajeCm = 750 } } };
        Ida(l, l with { HPar = 2.5, Lajes = new[] { l.Lajes[0] with { Acd = 400 } } });
        var t = new EntradasMarcaT { Marca = "V02", VaoCm = 800, Pares = new[] { new EntradasParT { Rotulo = "LA01 | LA01" } } };
        Ida(t, t with { Pares = new[] { t.Pares[0] with { Uso = "garagem" } } });
        Ida(MarcaI(), MarcaI() with { EngE = 0.5 });
        var r = new EntradasMarcaR { Marca = "V11", VaoCm = 600 };
        Ida(r, r with { SobrescreverObra = true, Fck = 40 });
        var j = new EntradasMarcaJ { Marca = "V20", VaoCm = 1100, LajeE = "0" };
        Ida(j, j with { LajeE = "LP26,5", VaoLajeECm = 800, Pontuais = new[] { new CargaPontualJ { X = 3, G1 = 1 }, new CargaPontualJ() } });
    }

    [Fact]
    public void Documento_vazio_invalido_ou_de_versao_futura_vira_vazio()
    {
        Assert.Equal(0, DocEntradasSalvas.DeJson("").NMarcas);
        Assert.Equal(0, DocEntradasSalvas.DeJson("{lixo").NMarcas);
        Assert.Equal(0, DocEntradasSalvas.DeJson("{\"Versao\":99,\"Marcas\":{\"L\":{\"V01\":{\"VaoCm\":1}}}}").NMarcas);
        var d = new DocEntradasSalvas();
        d.DefinirMarca("L", "V01", new JsonObject { ["VaoCm"] = 1 });
        d.DefinirConfig("config:I", new JsonObject { ["FaixaMin"] = "-5" });
        var lido = DocEntradasSalvas.DeJson(d.ParaJson());
        Assert.Equal((1, "-5"), (lido.NMarcas, lido.Config["config:I"]["FaixaMin"]!.GetValue<string>()));
        lido.DefinirMarca("L", "V01", new JsonObject());   // sem diferença → some
        Assert.Equal(0, lido.NMarcas);
    }
}
