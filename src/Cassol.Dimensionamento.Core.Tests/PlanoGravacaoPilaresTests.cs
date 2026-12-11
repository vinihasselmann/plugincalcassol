using Cassol.Dimensionamento.Core.Pilares.Escrita;
using Xunit;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>PI6c (docs/21) — plano de gravação dos pilares (TAXA-CA no tipo, troca de seção = tipo novo).</summary>
public class PlanoGravacaoPilaresTests
{
    private const string Fam = "CASSOL-PREO-Pilar-R";

    private static PilarGravar P(long id, string tipo, string marca, double larg, double alt, double b, double h, double taxa,
                                 bool passa = true, bool manual = false, bool larguraNoPlano = false, double? condutor = null) => new()
    {
        Id = id, Nome = $"{marca}#{id}", Familia = condutor is null ? Fam : Fam + "+PL", TipoAtual = tipo, Marca = marca,
        LarguraCm = larg, AlturaCm = alt, LarguraNoPlano = larguraNoPlano, CondutorMm = condutor,
        BFinalCm = b, HFinalCm = h, Taxa = taxa, Passa = passa, Manual = manual,
    };

    private static Dictionary<string, TipoPilarModelo> Tipos(params (string Tipo, int N, double? Taxa)[] t) =>
        t.ToDictionary(x => PlanoGravacaoPilares.Chave(Fam, x.Tipo), x => new TipoPilarModelo(x.N, x.Taxa));

    [Fact]
    public void Nome_do_tipo_no_padrao_do_Renumerar()
    {
        Assert.Equal("R-50x60cm-P02", PlanoGravacaoPilares.NomeTipo(50, 60, "P02"));
        Assert.Equal("R-50x50cm Ø150mm-P02", PlanoGravacaoPilares.NomeTipo(50, 50, "P02", 150));
        Assert.Equal("R-40x40cm", PlanoGravacaoPilares.NomeTipo(40, 40, " "));
    }

    [Fact]
    public void Mesma_secao_grava_a_maior_taxa_no_tipo_atual()
    {
        // Altura no plano (LarguraNoPlano = false): b = Largura 50, h = Altura 60
        var plano = PlanoGravacaoPilares.Montar(new[]
        {
            P(1, "R-50x60cm-P02", "P02", 50, 60, 50, 60, 170),
            P(2, "R-50x60cm-P02", "P02", 50, 60, 50, 60, 200),
        }, Tipos(("R-50x60cm-P02", 2, 230)));
        var a = Assert.Single(plano.Alteracoes);
        Assert.False(a.TrocaSecao);
        Assert.Equal("R-50x60cm-P02", a.TipoDestino);
        Assert.Equal(200, a.TaxaCA);          // todas as peças do tipo estão no pórtico → pode reduzir (230 → 200)
        Assert.Equal(230, a.TaxaAntes);
        Assert.Equal(new long[] { 1, 2 }, a.Instancias);
    }

    [Fact]
    public void Tipo_com_pecas_fora_do_portico_nao_reduz_a_taxa()
    {
        var plano = PlanoGravacaoPilares.Montar(new[] { P(1, "R-50x60cm-P02", "P02", 50, 60, 50, 60, 170) },
                                                Tipos(("R-50x60cm-P02", 96, 230)));
        var a = Assert.Single(plano.Alteracoes);
        Assert.Equal(230, a.TaxaCA);
        Assert.Equal(170, a.TaxaCalculada);
        Assert.Contains(a.Avisos, x => x.Contains("95 peça(s) fora deste pórtico"));

        var sobe = PlanoGravacaoPilares.Montar(new[] { P(1, "R-50x60cm-P02", "P02", 50, 60, 50, 60, 250) },
                                               Tipos(("R-50x60cm-P02", 96, 230)));
        Assert.Equal(250, sobe.Alteracoes[0].TaxaCA);
    }

    [Fact]
    public void Secao_nova_vira_tipo_novo_com_largura_e_altura_do_modelo()
    {
        // Largura no plano: h = Largura. Resultado b 40 × h 60 → Largura 60, Altura 40
        var plano = PlanoGravacaoPilares.Montar(new[]
        {
            P(1, "R-40x40cm-P03", "P03", 40, 40, 40, 60, 210, larguraNoPlano: true),
            P(2, "R-40x40cm-P03", "P03", 40, 40, 40, 40, 180, larguraNoPlano: true),
        }, Tipos(("R-40x40cm-P03", 99, 170)));
        Assert.Equal(2, plano.Alteracoes.Count);
        var mantem = plano.Alteracoes.Single(a => !a.TrocaSecao);
        var nova = plano.Alteracoes.Single(a => a.TrocaSecao);
        Assert.Equal("R-60x40cm-P03", nova.TipoDestino);
        Assert.Equal(60, nova.LarguraCm);
        Assert.Equal(40, nova.AlturaCm);
        Assert.Equal("40x40", nova.SecaoAntes);
        Assert.Equal("60x40", nova.SecaoDepois);
        Assert.Equal(210, nova.TaxaCA);                     // tipo novo, sem peças fora
        Assert.Equal(new long[] { 1 }, nova.Instancias);
        Assert.Contains(nova.Avisos, x => x.Contains("continuam no tipo R-40x40cm-P03"));
        Assert.Equal(180, mantem.TaxaCalculada);
        Assert.Equal(180, mantem.TaxaCA);                   // 99 − 1 (saiu) − 1 (fica) = 97 fora, atual 170 < 180 → sobe
        Assert.Contains(mantem.Avisos, x => x.Contains("97 peça(s) fora"));
    }

    [Fact]
    public void Pilar_R_PL_leva_o_diametro_no_nome()
    {
        var p = P(1, "R-50x50cm Ø150mm-P02", "P02", 50, 50, 50, 60, 200, condutor: 150);
        var plano = PlanoGravacaoPilares.Montar(new[] { p }, new Dictionary<string, TipoPilarModelo>());
        Assert.Equal("R-50x60cm Ø150mm-P02", plano.Alteracoes[0].TipoDestino);
        Assert.Equal(Fam + "+PL", plano.Alteracoes[0].Familia);
    }

    [Fact]
    public void Nao_passa_automatico_fica_fora_e_manual_grava_com_aviso()
    {
        var plano = PlanoGravacaoPilares.Montar(new[]
        {
            P(1, "R-40x40cm-P03", "P03", 40, 40, 40, 40, 300, passa: false),
            P(2, "R-40x50cm-P01", "P01", 40, 50, 40, 50, 260, passa: false, manual: true),
            new PilarGravar { Id = 3, Nome = "P05#1", Familia = Fam, TipoAtual = "R-40x40cm-P05", Marca = "P05", LarguraCm = 40, AlturaCm = 40 },
        }, Tipos());
        Assert.Equal(2, plano.Fora.Count);
        var a = Assert.Single(plano.Alteracoes);
        Assert.True(a.NaoPassa);
        Assert.True(a.Manual);
        Assert.Contains(a.Avisos, x => x.Contains("NÃO PASSA"));
    }

    [Fact]
    public void Tipo_de_destino_existente_e_reaproveitado()
    {
        var plano = PlanoGravacaoPilares.Montar(new[] { P(1, "R-40x40cm-P03", "P03", 40, 40, 40, 50, 190) },
                                                Tipos(("R-40x40cm-P03", 1, 170), ("R-40x50cm-P03", 3, 220)));
        var a = Assert.Single(plano.Alteracoes);
        Assert.Equal("R-40x50cm-P03", a.TipoDestino);
        Assert.Equal(220, a.TaxaCA);                       // 3 peças fora com 220 > 190
        Assert.Contains(a.Avisos, x => x.Contains("já existe"));
    }

    [Fact]
    public void Linha_do_log()
    {
        var plano = PlanoGravacaoPilares.Montar(new[] { P(1, "R-50x60cm-P02", "P02", 50, 60, 50, 60, 170) }, Tipos(("R-50x60cm-P02", 1, 230)));
        var l = PlanoGravacaoPilares.LinhaCsv(new DateTime(2026, 12, 11, 10, 0, 0), "corte A", plano.Alteracoes[0], false, Array.Empty<string>());
        Assert.StartsWith("2026-12-11 10:00:00;corte A;P02;P02#1;1;R-50x60cm-P02;R-50x60cm-P02;não;50x60;50x60;230;170;170;automático;", l);
    }
}
