using Cassol.Dimensionamento.Core.LajeAlveolar;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>Plano de gravação das lajes LP (J7b, RJ5/RJ6, decisões J17–J19).</summary>
public class PlanoGravacaoLPTests
{
    private static readonly TipoPisoLP La02 = new(4253865, "LA02-LP20 SC=1000", 7, 12.7, 780, 1000, "LP20");
    private static readonly TipoPisoLP La03 = new(6674737, "LA03-LP20 SC=500", 5, 12.7, 780, 500, "LP20");

    private static List<GravacaoTipoLP> Plano(ResultadoMarcaLP r, IReadOnlyList<TipoPisoLP> tipos, bool gravar = true,
                                              bool aceitar = false, bool vao = false, bool alveolos = false, bool continuidade = false) =>
        PlanoGravacaoLP.Montar(new[] { new MarcaParaGravar(r, tipos, gravar, aceitar, alveolos, continuidade) }, vao);

    [Fact]
    public void Passa_grava_cabos_em_todos_os_tipos_da_marca_e_vao_so_se_pedido()
    {
        var r = OtimizadorLP.DimensionarMarca("LA02", "LP20", 1000, 5, new[] { 7.9 });
        var outro = new TipoPisoLP(99, "LA02-LP20 SC=1000 2", null, null, null, 1000, "LP20");
        var sem = Plano(r, new[] { La02, outro, La02 });
        Assert.Equal(2, sem.Count);                                  // tipos distintos
        Assert.All(sem, g => Assert.Equal((7, 12.7, (double?)null), (g.NCabos, g.DiametroMm, g.VaoCm)));
        Assert.False(sem[0].Muda);                                   // já tinha 7 × 12,7 e SC 1000
        Assert.True(sem[1].Muda);

        var com = Plano(r, new[] { La02 }, vao: true);
        Assert.Equal(790, com[0].VaoCm);
        Assert.True(com[0].Muda);                                    // 780 → 790
    }

    [Fact]
    public void Desmarcado_nao_grava()
    {
        var r = OtimizadorLP.DimensionarMarca("LA02", "LP20", 1000, 5, new[] { 7.9 });
        Assert.Empty(Plano(r, new[] { La02 }, gravar: false));
    }

    [Fact]
    public void Nao_passa_sem_troca_nao_grava_nada()
    {
        var r = OtimizadorLP.DimensionarMarca("LA01", "LP26,5", 2000, 7, new[] { 7.9 });
        Assert.False(r.Passou);
        Assert.Empty(Plano(r, new[] { La02 }, vao: true));
    }

    [Fact]
    public void Troca_aceita_altera_o_tipo_com_a_LP_e_os_cabos_da_sugestao_e_a_SC_editada()
    {
        // caso do teste do usuário (2026-12-04): LA03 com SC 1500 → LP20 não passa → sugere LP32 9 × 12,7
        var r = OtimizadorLP.DimensionarMarca("LA03", "LP20", 1500, 5, new[] { 8.0 });
        Assert.Equal(("LP32", 9, 12.7), (r.SugestaoLp, r.SugestaoNCabos, r.SugestaoDiametro));
        var g = Assert.Single(Plano(r, new[] { La03 }, gravar: false, aceitar: true));
        Assert.True(g.TrocaLp && g.Muda);
        Assert.Equal(("LP32", 32.0, 9, 12.7), (g.LpNova, g.EspessuraNovaCm!.Value, g.NCabos, g.DiametroMm));
        Assert.Equal((1500.0, 500.0), (g.Sc!.Value, g.ScAntes!.Value));    // J19: SC editada vai junto
        Assert.Equal("LP20", g.LpAntes);
    }

    [Fact]
    public void So_a_SC_editada_ja_e_mudanca()
    {
        var r = OtimizadorLP.DimensionarMarca("LA03", "LP20", 600, 5, new[] { 8.0 });   // passa com 5 × 12,7 (iguais)
        var g = Assert.Single(Plano(r, new[] { La03 }));
        Assert.Equal((5, 12.7), (g.NCabos, g.DiametroMm));
        Assert.True(g.Muda);                                                            // SC 500 → 600
    }

    private static readonly TipoPisoLP La01 = new(1, "LA01-LP26.5 SC=2000", 10, 12.7, 780, 2000, "LP26,5", Pisos: new long[] { 11, 12 });

    [Fact]
    public void Alveolos_aceitos_gravam_cabos_da_solucao_e_os_3_parametros()
    {
        // JA5 / RA5: LA01 (LP26,5 SC 2000 capa 7 vão 7,90) não passa na cortante → 10 × 12,7 + 2 alvéolos (fábrica)
        var r = OtimizadorLP.DimensionarMarca("LA01", "LP26,5", 2000, 7, new[] { 7.9 });
        Assert.False(r.Passou);
        var a = r.Alveolos!;
        var g = Assert.Single(Plano(r, new[] { La01 }, gravar: false, alveolos: true));
        Assert.True(g.ComAlveolos && g.MudaAlveolos && g.Muda);
        Assert.False(g.TrocaLp);
        Assert.Equal((a.NCabos, a.Diametro), (g.NCabos, g.DiametroMm));
        Assert.Equal((2, 26.5), (g.NAlveolos!.Value, g.TipoAlveolosCm!.Value));     // tipo = espessura da LP
        Assert.Equal(PlanoGravacaoLP.ComprimentoGravadoCm(a.Comprimento), g.CompAlveolosCm!.Value);
        Assert.True(g.CompAlveolosCm >= a.Comprimento * 100 && g.CompAlveolosCm - a.Comprimento * 100 < 1);
        // JA5: os pisos passam para o tipo próprio com alvéolos
        Assert.Equal($"LA01-LP26.5+2AP{g.CompAlveolosCm}cm", g.NomeDestino);
        Assert.True(g.TrocaTipo);
        Assert.False(g.VoltarSemAlveolos);
        Assert.Equal(new long[] { 11, 12 }, g.Pisos);
    }

    [Fact]
    public void Solucao_NBR_sem_preencher_grava_so_os_cabos_no_tipo_normal()
    {
        // JC5: a calculadora NBR pode passar sem alvéolos (ex.: com continuidade) → nada de tipo "+0AP"
        var r = OtimizadorLP.DimensionarMarca("LA01", "LP26,5", 2000, 7, new[] { 7.9 });
        r.Alveolos = r.Alveolos! with { NAlveolos = 0 };
        var g = Assert.Single(Plano(r, new[] { La01 }, gravar: false, alveolos: true));
        Assert.False(g.ComAlveolos || g.TrocaTipo);
        Assert.Null(g.NomeDestino);
        Assert.Equal((r.Alveolos.NCabos, r.Alveolos.Diametro), (g.NCabos, g.DiametroMm));
        // pisos que estavam num tipo com alvéolos voltam ao tipo normal
        var t = La01 with { Nome = "LA01-LP26.5+2AP69cm", NAlveolosAtual = 2, CompAlveolosAtualCm = 69, TipoAlveolosAtualCm = 26.5 };
        var g2 = Assert.Single(Plano(r, new[] { t }, gravar: false, alveolos: true));
        Assert.True(g2.VoltarSemAlveolos && g2.TrocaTipo);
        Assert.Equal("LA01-LP26.5 SC=2000", g2.NomeDestino);
    }

    [Fact]
    public void Solucao_NBR_com_continuidade_grava_TAXA_CA()
    {
        // JC5 (usuário 2026-12-08: "sim, grave") — TAXA-CA = 0,2 × As⁻ (kg/m²) dos dois apoios
        var r = OtimizadorLP.DimensionarMarca("LA01", "LP26,5", 3500, 7, new[] { 7.9 }, 0.5, 0.5);
        var a = r.Alveolos!;
        Assert.True(a.Nbr!.TaxaCa > 0);
        var g = Assert.Single(Plano(r, new[] { La01 }, gravar: false, alveolos: true));
        Assert.Equal(a.Nbr.TaxaCa, g.TaxaCa);
        Assert.True(g.MudaTaxaCa && g.Muda);
        // já gravada igual → não muda por causa da taxa
        var t = La01 with { TaxaCaAtual = a.Nbr.TaxaCa };
        Assert.False(Assert.Single(Plano(r, new[] { t }, gravar: false, alveolos: true)).MudaTaxaCa);
        // sem continuidade → taxa 0 (não grava se já está vazia)
        var r0 = OtimizadorLP.DimensionarMarca("LA01", "LP26,5", 2500, 7, new[] { 7.9 });
        var g0 = Assert.Single(Plano(r0, new[] { La01 }, gravar: false, alveolos: true));
        Assert.Equal(0, g0.TaxaCa);
        Assert.False(g0.MudaTaxaCa);
    }

    [Fact]
    public void Continuidade_simples_aceita_grava_cabos_e_TAXA_CA()
    {
        // JK2: LP32 SC 800 vão 13 falha só por momento → continuidade P1 (automático) resolve
        var r = OtimizadorLP.DimensionarMarca("LA32", "LP32", 800, 5, new[] { 13.0 });
        var k = r.Continuidade!;
        var t = new TipoPisoLP(5, "LA32-LP32 SC=800", null, null, null, 800, "LP32", Pisos: new long[] { 51 });
        var g = Assert.Single(Plano(r, new[] { t }, gravar: false, continuidade: true));
        Assert.Equal((k.NCabos, k.Diametro, Math.Round(k.TaxaCa, 2)), (g.NCabos, g.DiametroMm, g.TaxaCa!.Value));
        Assert.True(g.MudaTaxaCa && g.Muda && !g.ComAlveolos && !g.TrocaLp && g.NomeDestino is null);
        Assert.Empty(Plano(r, new[] { t }, gravar: false));                                   // não aceita → nada
        // pisos num tipo com alvéolos voltam para o tipo normal
        var ap = t with { Nome = "LA32-LP32+2AP80cm", NAlveolosAtual = 2, CompAlveolosAtualCm = 80, TipoAlveolosAtualCm = 32 };
        Assert.True(Assert.Single(Plano(r, new[] { ap }, gravar: false, continuidade: true)).VoltarSemAlveolos);
        // troca de LP aceita junto → vale a troca (J15)
        Assert.True(Assert.Single(Plano(r, new[] { t }, gravar: false, aceitar: true, continuidade: true)).TrocaLp);
    }

    [Fact]
    public void Alveolos_ja_gravados_iguais_nao_mudam()
    {
        var r = OtimizadorLP.DimensionarMarca("LA01", "LP26,5", 2000, 7, new[] { 7.9 });
        var a = r.Alveolos!;
        var cm = PlanoGravacaoLP.ComprimentoGravadoCm(a.Comprimento);
        var t = La01 with { Nome = $"LA01-LP26.5+2AP{cm}cm", NCabosAtual = a.NCabos, DiametroAtualMm = a.Diametro, NAlveolosAtual = a.NAlveolos,
                            CompAlveolosAtualCm = PlanoGravacaoLP.ComprimentoGravadoCm(a.Comprimento), TipoAlveolosAtualCm = 26.5 };
        var g = Assert.Single(Plano(r, new[] { t }, gravar: false, alveolos: true));
        Assert.False(g.Muda);
    }

    [Fact]
    public void Troca_e_alveolos_juntos_vale_a_troca()
    {
        var r = OtimizadorLP.DimensionarMarca("LA01", "LP26,5", 2000, 7, new[] { 7.9 });
        Assert.NotNull(r.SugestaoLp);
        var g = Assert.Single(Plano(r, new[] { La01 }, gravar: false, aceitar: true, alveolos: true));
        Assert.True(g.TrocaLp);
        Assert.False(g.ComAlveolos);
    }

    [Fact]
    public void Passa_nao_grava_alveolos_mesmo_com_a_caixa()
    {
        var r = OtimizadorLP.DimensionarMarca("LA02", "LP20", 1000, 5, new[] { 7.9 });
        Assert.Null(r.Alveolos);
        Assert.All(Plano(r, new[] { La02 }, alveolos: true), g => Assert.False(g.ComAlveolos));
    }

    [Theory]
    [InlineData(0.6812, 69)]
    [InlineData(0.68, 68)]
    [InlineData(0.15, 15)]
    public void Comprimento_em_cm_arredonda_para_cima(double m, double esperado) =>
        Assert.Equal(esperado, PlanoGravacaoLP.ComprimentoGravadoCm(m), 12);

    [Fact]
    public void Pisos_em_tipo_com_alveolos_voltam_ao_tipo_normal_quando_passa()
    {
        // LA01 num tipo com alvéolos; SC reduzida a 500 → passa sem alvéolos → volta para "LA01-LP26.5 SC=500"
        var r = OtimizadorLP.DimensionarMarca("LA01", "LP26,5", 500, 7, new[] { 7.9 });
        Assert.True(r.Passou);
        var t = La01 with { Nome = "LA01-LP26.5+2AP69cm", NAlveolosAtual = 2, CompAlveolosAtualCm = 69, TipoAlveolosAtualCm = 26.5 };
        var g = Assert.Single(Plano(r, new[] { t }));
        Assert.True(g.VoltarSemAlveolos && g.TrocaTipo && g.Muda);
        Assert.Equal("LA01-LP26.5 SC=500", g.NomeDestino);
        Assert.False(g.ComAlveolos);
    }

    [Fact]
    public void Troca_de_LP_saindo_de_tipo_com_alveolos_volta_ao_tipo_normal_da_LP_nova()
    {
        var r = OtimizadorLP.DimensionarMarca("LA01", "LP26,5", 2000, 7, new[] { 7.9 });
        var t = La01 with { Nome = "LA01-LP26.5+2AP69cm", NAlveolosAtual = 2, CompAlveolosAtualCm = 69, TipoAlveolosAtualCm = 26.5 };
        var g = Assert.Single(Plano(r, new[] { t }, gravar: false, aceitar: true));
        Assert.True(g.VoltarSemAlveolos && g.TrocaLp);
        Assert.Equal($"LA01-LP{Cassol.Dimensionamento.Core.Renumerar.Renumerador.Fmt(g.EspessuraNovaCm!.Value)} SC=2000", g.NomeDestino);
    }

    [Fact]
    public void Tipo_sem_alveolos_continua_gravando_no_proprio_tipo()
    {
        var r = OtimizadorLP.DimensionarMarca("LA02", "LP20", 1000, 5, new[] { 7.9 });
        var g = Assert.Single(Plano(r, new[] { La02 }));
        Assert.Null(g.NomeDestino);
        Assert.False(g.TrocaTipo || g.VoltarSemAlveolos);
    }
}
