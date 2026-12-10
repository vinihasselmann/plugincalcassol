using Cassol.Dimensionamento.Core.Persistencia;
using Cassol.Dimensionamento.Core.Vigas.Escrita;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.Manual;
using Cassol.Dimensionamento.Core.Vigas.VPL;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>AM-V3 (docs/22): gravação da solução manual — passa = plano do automático; não passa = grava com aviso (AM1);
/// a solução vai para o projeto e volta igual (AM4).</summary>
public class GravacaoManualTests
{
    private static PadroesProjeto Padroes() =>
        PadroesProjeto.CarregarArquivo(Path.Combine(AppContext.BaseDirectory, "config", PadroesProjeto.NomeArquivo));

    private static readonly LajeLida LA02 = new() { Marca = "LA02", Modelo = "LP20", VaoLajeCm = 780, SobrecargaTotal = 1000, CapaCm = 5, EstruturaCm = 20, Id = 2 };
    private static int _id = 5000;
    private static VigaLida V(double comp) => new()
    {
        Id = _id++, Marca = "V05", NomeTipo = "L90-40x65cm-V05", H = 90, Bw = 40, Hsup = 25, AssentoLargura = 20, ComprimentoCm = comp, LajeDireita = LA02,
    };

    private static GrupoViga Grupo() => Assert.Single(AgrupadorVigas.Agrupar(Enumerable.Range(0, 4).Select(_ => V(947.46)).ToList(), Padroes()));

    [Fact]
    public void Manual_igual_ao_automatico_grava_o_mesmo_plano_com_rotulo_MANUAL()
    {
        var g = Grupo();
        var cfg = new ConfigOtimizador();
        var auto = DimensionadorGrupo.Dimensionar(g, cfg);
        var r = auto.Escolhido!.Resultado;
        var sec = GrupoManual.SecoesL(g, cfg).First(s => s.Nome == r.Secao!.Nome);
        var sai = GrupoManual.L(g, sec, ArmaduraManual.De(r.Layout!.Cord, r.Layout.Barras, r.Layout.PhiBarras), cfg);
        Assert.True(sai.Avaliacao.Passa);
        var a = GravacaoManual.PlanoL(g, sai.Grupo!)!;
        var esperado = PlanoGravacao.Montar(g, auto)!;
        Assert.Equal(esperado with { SecaoDepois = esperado.SecaoDepois + GravacaoManual.Rotulo, Instancias = a.Instancias,
                                     Incompativeis = a.Incompativeis, TiposAtuais = a.TiposAtuais }, a);
    }

    [Fact]
    public void Manual_que_nao_passa_grava_com_aviso_e_o_resultado_exibido_continua_nao_passa()
    {
        var g = Grupo();
        var cfg = new ConfigOtimizador();
        var sec = GrupoManual.SecoesL(g, cfg).First(s => s.Nome == "L65/40x40");
        var sai = GrupoManual.L(g, sec, ArmaduraManual.De(new[] { 0, 0, 0 }, new[] { 2, 0, 0 }, new[] { 10.0, 10.0, 10.0 }), cfg);
        Assert.True(sai.Avaliacao.Valida);
        Assert.False(sai.Avaliacao.Passa);
        Assert.Null(PlanoGravacao.Montar(g, sai.Grupo!));   // o plano das tipologias não muda: só grava o que passa

        var a = GravacaoManual.PlanoL(g, sai.Grupo!)!;
        Assert.NotNull(a);
        Assert.EndsWith(GravacaoManual.RotuloNaoPassa, a.SecaoDepois);
        Assert.Equal(PlanoGravacao.ArredondarCA(sai.Avaliacao.TaxaPassiva!.Value), a.TaxaCA);
        Assert.False(sai.Grupo!.Escolhido!.Resultado.Passou);   // a cópia "aprovada" não vaza para a janela
    }

    [Fact]
    public void Solucao_gravada_no_projeto_volta_igual()
    {
        var s = new SolucaoManual("L65/40x40", 40, 65, ArmaduraManual.De(new[] { 4, 2, 0 }, new[] { 2, 0, 0 }, new[] { 12.5, 10, 10 }));
        var d = new DocEntradasSalvas();
        d.DefinirMarca(GravacaoManual.Grupo("L"), "V05", GravacaoManual.ParaJson(s));
        var lido = DocEntradasSalvas.DeJson(d.ParaJson());
        var s2 = GravacaoManual.DeJson(lido.Marca("manual:L", "V05"))!;
        Assert.Equal((s.Secao, s.Bw, s.H), (s2.Secao, s2.Bw, s2.H));
        Assert.Equal(s.Armadura.Cord, s2.Armadura.Cord);
        Assert.Equal(s.Armadura.Barras, s2.Armadura.Barras);
        Assert.Equal(s.Armadura.PhiBarras, s2.Armadura.PhiBarras);
        Assert.Null(GravacaoManual.DeJson(new System.Text.Json.Nodes.JsonObject { ["Secao"] = "x" }));
    }
}
