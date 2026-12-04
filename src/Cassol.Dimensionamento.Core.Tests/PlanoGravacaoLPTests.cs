using Cassol.Dimensionamento.Core.LajeAlveolar;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>Plano de gravação das lajes LP (J7b, RJ5/RJ6, decisões J17–J19).</summary>
public class PlanoGravacaoLPTests
{
    private static readonly TipoPisoLP La02 = new(4253865, "LA02-LP20 SC=1000", 7, 12.7, 780, 1000, "LP20");
    private static readonly TipoPisoLP La03 = new(6674737, "LA03-LP20 SC=500", 5, 12.7, 780, 500, "LP20");

    private static List<GravacaoTipoLP> Plano(ResultadoMarcaLP r, IReadOnlyList<TipoPisoLP> tipos, bool gravar = true,
                                              bool aceitar = false, bool vao = false) =>
        PlanoGravacaoLP.Montar(new[] { new MarcaParaGravar(r, tipos, gravar, aceitar) }, vao);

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
}
