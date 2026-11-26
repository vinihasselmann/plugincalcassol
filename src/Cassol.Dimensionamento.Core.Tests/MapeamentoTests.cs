using Cassol.Dimensionamento.Core.Mapeamento;

namespace Cassol.Dimensionamento.Core.Tests;

public class MapeamentoTests
{
    private static MapeamentoParametros Real() =>
        MapeamentoParametros.CarregarArquivo(Path.Combine(AppContext.BaseDirectory, "config", MapeamentoParametros.NomeArquivo));

    [Fact]
    public void Le_o_mapeamento_real_do_projeto()
    {
        var m = Real();
        Assert.Equal("CASSOL-PREO-Viga-L", m.FamiliaVPL);
        Assert.Equal("SEÇÃO-Altura", m.Campo("viga", "h")!.Parametro);
        Assert.Equal("tipo", m.Campo("viga", "h")!.Nivel);
        Assert.Equal("PEÇA-Comprimento", m.Campo("viga", "vao")!.Parametro);
        Assert.Equal("instancia", m.Campo("viga", "vao")!.Nivel);
        Assert.Equal("TAXA-CA", m.Campo("viga", "taxa_passiva")!.Parametro);
        Assert.Equal("ALL_MODEL_TYPE_MARK", m.Campo("viga", "marca_tipo")!.BuiltIn);
        Assert.Equal("LAJE-Vão", m.Campo("laje", "vao_laje")!.Parametro);
        Assert.Equal("Modelo", m.Campo("laje", "laje")!.Parametro);
        // bf cita dois parâmetros (SEÇÃO-Largura − ASSENTO-Largura)
        Assert.Contains(m.Itens, i => i.Campo == "bf" && i.Parametro == "ASSENTO-Largura");
        // itens sem parâmetro (capa pelas camadas, uso pela janela) não entram
        Assert.DoesNotContain(m.Itens, i => i.Campo is "capa" or "uso" or "espessura_laje");
    }

    [Theory]
    [InlineData(new[] { "LA01", "LA01", "LA00" }, "LA01", false, "")]
    [InlineData(new[] { "LA01", "LA00" }, null, true, "LA00, LA01")]
    [InlineData(new string[0], null, false, "")]
    [InlineData(new[] { "LA02", "LA02", "LA02", "LA02", "LA02" }, "LA02", false, "")]
    public void Votacao_por_maioria_com_empate_ambiguo(string[] amostras, string? vencedor, bool ambiguo, string detalhe)
    {
        var r = Votacao.EscolherMaioria(amostras);
        Assert.Equal(new ResultadoVotacao(vencedor, ambiguo, detalhe), r);
    }
}
