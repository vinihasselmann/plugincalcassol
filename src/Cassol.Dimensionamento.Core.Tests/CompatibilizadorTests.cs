using Cassol.Dimensionamento.Core.Compatibilizar;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>"Compatibilizar altura do assento" (docs/14, CA1–CA6 e CA-a…c).</summary>
public class CompatibilizadorTests
{
    private static readonly LajeCA Lp20 = new("LA02", "LP20", 20, 5, 11);
    private static readonly LajeCA Lp265 = new("LA01", "LP26,5", 26.5, 7, 22);
    private static readonly LajeCA Terreno = new("PISO", "Piso térreo", 15, null, 33);

    private static PecaCA L(long id, double assento, LajeCA? esq, LajeCA? dir = null, double h = 75, long tipo = 1) => new()
    {
        Id = id, TipoId = tipo, NomeTipo = "L75-40x50cm-V05", Marca = "V05", Tipologia = TipologiaCA.L,
        AlturaAtualCm = assento, SecaoAlturaCm = h, Esquerda = esq, Direita = dir,
    };

    private static PecaCA T(long id, double sol, LajeCA? esq, LajeCA? dir, long tipo = 2) => new()
    {
        Id = id, TipoId = tipo, NomeTipo = "T45-40x25cm", Marca = "V08", Tipologia = TipologiaCA.T,
        AlturaAtualCm = sol, Esquerda = esq, Direita = dir,
    };

    [Fact]
    public void L_aumenta_assento_mantendo_altura_total()
    {
        var r = Assert.Single(Compatibilizador.Montar(new[] { L(1, 25, Lp265) }, 5));
        Assert.Equal("ASSENTO-Altura", r.Parametro);
        Assert.Equal(33.5, r.Novo);
        Assert.Equal(41.5, r.HinfNovo);          // 75 − 33,5 (CA-a)
        Assert.True(r.Muda);
    }

    [Fact]
    public void Reduz_tambem_quando_sobra_altura()          // CA-c
    {
        var r = Assert.Single(Compatibilizador.Montar(new[] { L(1, 33.5, Lp20) }, 5));
        Assert.Equal(25, r.Novo);
        Assert.True(r.Muda);
    }

    [Fact]
    public void Igual_nao_muda()
    {
        var r = Assert.Single(Compatibilizador.Montar(new[] { L(1, 25, Lp20) }, 5));
        Assert.False(r.Muda);
    }

    [Fact]
    public void T_usa_solidarizacao_e_o_lado_mais_alto()     // CA2, CA5
    {
        var r = Assert.Single(Compatibilizador.Montar(new[] { T(1, 25, Lp20, Lp265) }, 5));
        Assert.Equal("SOLIDARIZAÇÃO-Altura", r.Parametro);
        Assert.Equal(33.5, r.Novo);
        Assert.Null(r.HinfNovo);
        Assert.Contains(r.Avisos, a => a.Contains("dois lados"));
        Assert.Equal(new HashSet<long> { 11, 22 }, r.TiposPiso);
    }

    [Fact]
    public void Pior_caso_entre_as_pecas_do_tipo_com_aviso()
    {
        var r = Assert.Single(Compatibilizador.Montar(new[] { L(1, 25, Lp20), L(2, 25, Lp265), L(3, 25, null) }, 5));
        Assert.Equal(33.5, r.Novo);
        Assert.Equal(new long[] { 1, 2, 3 }, r.Pecas);
        Assert.Contains(r.Avisos, a => a.Contains("pior caso"));
        Assert.Contains(r.Avisos, a => a.Contains("1 peça(s) sem laje"));
    }

    [Fact]
    public void Piso_que_nao_e_LP_nao_conta_e_sem_laje_nao_altera()
    {
        var r = Assert.Single(Compatibilizador.Montar(new[] { L(1, 25, Terreno) }, 5));
        Assert.Null(r.Novo);
        Assert.False(r.Muda);
        Assert.Contains(r.Avisos, a => a.Contains("nenhuma laje LP"));
        Assert.Null(r.LarguraNova);
    }

    [Fact]
    public void Capa_ausente_usa_padrao_e_estrutura_ausente_usa_nominal()
    {
        var r = Assert.Single(Compatibilizador.Montar(new[] { L(1, 25, new LajeCA("LA09", "LP32", null, null)) }, 5));
        Assert.Equal(37, r.Novo);
        Assert.Equal(2, r.Avisos.Count);
    }

    [Fact]
    public void L_assento_que_nao_cabe_na_altura_total_e_erro()
    {
        var r = Assert.Single(Compatibilizador.Montar(new[] { L(1, 25, Lp265, h: 30) }, 5));
        Assert.NotNull(r.Erro);
        Assert.False(r.Muda);
    }

    [Fact]
    public void Um_tipo_por_linha()
    {
        var rs = Compatibilizador.Montar(new[] { L(1, 25, Lp265), T(2, 25, Lp20, null), L(3, 25, Lp265, tipo: 9) }, 5);
        Assert.Equal(3, rs.Count);
        Assert.Equal(TipologiaCA.L, rs[0].Tipologia);
        Assert.Equal(TipologiaCA.T, rs[2].Tipologia);
    }

    [Fact]
    public void T_e_I_ajustam_a_largura_da_solidarizacao_para_a_alma()   // CA7
    {
        var t = T(1, 33.5, Lp265, null) with { LarguraAtualCm = 30, LarguraAlvoCm = 40 };
        var r = Assert.Single(Compatibilizador.Montar(new[] { t }, 5));
        Assert.False(r.MudaAltura);
        Assert.True(r.MudaLargura);
        Assert.True(r.Muda);
        Assert.Equal(40, r.LarguraNova);

        var i = new PecaCA { Id = 2, TipoId = 7, NomeTipo = "I90-50x90cm-V01", Tipologia = TipologiaCA.I, AlturaAtualCm = 25,
                             LarguraAtualCm = 20, LarguraAlvoCm = 20 };      // sem laje: altura não muda; largura já certa
        var ri = Assert.Single(Compatibilizador.Montar(new[] { i }, 5));
        Assert.False(ri.Muda);

        var semParam = T(3, 25, Lp20, null, tipo: 8) with { LarguraAtualCm = null, LarguraAlvoCm = 40 };
        Assert.False(Assert.Single(Compatibilizador.Montar(new[] { semParam }, 5)).MudaLargura);   // tipo sem o parâmetro
    }

    [Fact]
    public void L_nao_tem_largura_de_solidarizacao()
    {
        var r = Assert.Single(Compatibilizador.Montar(new[] { L(1, 25, Lp20) with { LarguraAtualCm = 10, LarguraAlvoCm = 40 } }, 5));
        Assert.False(r.Muda);
    }

    [Theory]
    [InlineData("LP26,5", 26.5)]
    [InlineData("LP20", 20.0)]
    [InlineData("lp15", 15.0)]
    public void Espessura_nominal(string m, double esp) => Assert.Equal(esp, Compatibilizador.EspessuraNominal(m));

    [Fact]
    public void Espessura_nominal_de_nao_LP_e_null() => Assert.Null(Compatibilizador.EspessuraNominal("Piso"));
}
