using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPI;
using Cassol.Dimensionamento.Core.Vigas.VPI.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPT;
using Cassol.Dimensionamento.Core.Vigas.VPT.Leitura;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>SL5 (docs/19): janela T/I sem laje — "0" no combo, zeros aceitos, botão "Sem laje" (capa 0 com os dois lados "0"),
/// avisos e cargas distribuídas da T (SL-c). Só o núcleo (EditorEntradasT/I); a parte WPF é testada no Revit.</summary>
[Collection(ColecaoPesadosR.Nome)]   // roda otimizadores T/I: sem disputar CPU com o teste de tempo da L
public class JanelaSemLajeTests
{
    private static string Config(string arq) => Path.Combine(AppContext.BaseDirectory, "config", arq);
    private static readonly PadroesProjeto Obra = PadroesProjeto.CarregarArquivo(Config(PadroesProjeto.NomeArquivo));
    private static readonly PadroesVPT Pt = PadroesVPT.CarregarArquivo(Config(PadroesVPT.NomeArquivo));
    private static readonly PadroesVPI Pi = PadroesVPI.CarregarArquivo(Config(PadroesVPI.NomeArquivo));
    private static readonly LajeLida LA01 = new() { Id = 1, Marca = "LA01", Modelo = "LP26,5", VaoLajeCm = 720, SobrecargaTotal = 800, CapaCm = 7, EstruturaCm = 26.5 };

    private static VigaLidaT VigaT(LajeLida? e, LajeLida? d) => new()
    {
        Id = 1, Marca = "V02", NomeTipo = "T45-40x25cm", Hp = 45, Bw = 40, H3 = 10, H2 = 10, Hc = 0,
        SolidarizacaoAltura = 25, ComprimentoCm = 800, LajeEsquerda = e, LajeDireita = d,
    };

    private static VigaLidaI VigaI(LajeLida? e, LajeLida? d) => new()
    {
        Id = 1, Marca = "V01", NomeTipo = "I90-40x40cm", Bs = 40, Bw = 40, Ba = 12, H1 = 10, H2 = 8, H3 = 54, H4 = 8, H5 = 10,
        SolidarizacaoAltura = 30, ComprimentoCm = 1200, LajeEsquerda = e, LajeDireita = d,
    };

    [Fact]
    public void Combo_tem_o_zero_primeiro()
    {
        Assert.Equal("0", EditorEntradasT.ModelosLaje[0]);
        Assert.Equal("0", EditorEntradasI.ModelosLaje[0]);
        Assert.Equal("0", EditorEntradasT.SemLaje);
    }

    [Fact]
    public void T_sem_laje_nenhuma_com_botao_sem_laje_e_cargas_digitadas()
    {
        var g = Assert.Single(AgrupadorVigasT.Agrupar(new[] { VigaT(null, null) }, Obra, Pt));
        var obra = EntradasObra.De(Obra.Base);
        var m = EditorEntradasT.Inicial(g, obra, Obra);
        var p = Assert.Single(m.Pares);
        Assert.True(p.Esq.Manual && p.Dir.Manual);
        Assert.Contains(EditorEntradasT.Validar(obra, m), x => x.Contains("0 = sem laje"));

        var s = EditorEntradasT.SemLajeNosLadosManuais(p);
        Assert.Equal(("0", "0", 0.0), (s.Esq.Modelo, s.Dir.Modelo, s.Capa));
        Assert.Equal((0.0, 0.0, 0.0), (s.Esq.VaoLajeCm, s.Esq.Rev, s.Esq.Acd));
        m = m with { Pares = new[] { s }, ScG1 = 1.0, ScG2 = 0.5, ScQ = 1.5 };
        Assert.Empty(EditorEntradasT.Validar(obra, m));

        var g2 = EditorEntradasT.Aplicar(g, obra, m);
        var c = Assert.Single(g2.Cenarios);
        Assert.Equal(("0", "0", 0.0), (c.Entrada.LajeE, c.Entrada.LajeD, c.Entrada.Capa));
        Assert.Equal((1.0, 0.5, 1.5), (c.Entrada.ScG1, c.Entrada.ScG2, c.Entrada.ScQ));
        Assert.Contains(c.Avisos, a => a.Contains("sem laje nos dois lados"));
        Assert.Contains(c.Avisos, a => a.Contains("SC-G1/SC-G2/SC-Q: extensão do plugin"));
        Assert.True(g2.Pronto);

        var rg = DimensionadorGrupoT.Dimensionar(g2);
        var r = Assert.Single(rg.Avaliacoes).Resultado;
        Assert.Equal(TabelasVPT.CapaZero, r.Entrada!.Capa);           // SL-e: capa simbólica no cálculo
        Assert.Contains(OtimizadorVPT.AvisoCapaZero, r.Avisos);
    }

    [Fact]
    public void T_de_borda_com_um_lado_sem_laje_nao_zera_a_capa()
    {
        var g = Assert.Single(AgrupadorVigasT.Agrupar(new[] { VigaT(LA01, null) }, Obra, Pt));
        var obra = EntradasObra.De(Obra.Base);
        var m = EditorEntradasT.Inicial(g, obra, Obra);
        var s = EditorEntradasT.SemLajeNosLadosManuais(Assert.Single(m.Pares));
        Assert.Equal(("LP26,5", "0"), (s.Esq.Modelo, s.Dir.Modelo));
        Assert.Equal(7, s.Capa);
        var c = Assert.Single(EditorEntradasT.Aplicar(g, obra, m with { Pares = new[] { s } }).Cenarios);
        Assert.Contains(c.Avisos, a => a.Contains("lado direita sem laje"));
        Assert.DoesNotContain(c.Avisos, a => a.Contains("informada à mão"));
    }

    [Fact]
    public void Zeros_aceitos_e_negativos_nao()
    {
        var g = Assert.Single(AgrupadorVigasT.Agrupar(new[] { VigaT(LA01, null) }, Obra, Pt));
        var obra = EntradasObra.De(Obra.Base);
        var m = EditorEntradasT.Inicial(g, obra, Obra);
        var p = EditorEntradasT.CopiarOutroLado(Assert.Single(m.Pares));
        var zero = p with { Dir = p.Dir with { VaoLajeCm = 0, Rev = 0, Acd = 0 } };
        Assert.Empty(EditorEntradasT.Validar(obra, m with { Pares = new[] { zero } }));
        var c = Assert.Single(EditorEntradasT.Aplicar(g, obra, m with { Pares = new[] { zero } }).Cenarios);
        Assert.Contains(c.Avisos, a => a.Contains("com vão 0"));
        var neg = p with { Dir = p.Dir with { VaoLajeCm = -1 } };
        Assert.Contains(EditorEntradasT.Validar(obra, m with { Pares = new[] { neg } }), x => x.Contains("vão da laje negativo"));
        Assert.Contains(EditorEntradasT.Validar(obra, m with { ScG1 = -1 }), x => x.Contains("não podem ser negativas"));
    }

    [Fact]
    public void I_sem_laje_caso_do_usuario_calha_trocada_por_I()
    {
        var g = Assert.Single(AgrupadorVigasI.Agrupar(new[] { VigaI(null, null) }, Obra, Pi));
        var obra = EntradasObra.De(Obra.Base);
        var m = EditorEntradasI.Inicial(g, obra, Obra);
        var s = EditorEntradasI.SemLajeNosLadosManuais(Assert.Single(m.Pares));
        Assert.Equal(("0", "0", 0.0), (s.Esq.Modelo, s.Dir.Modelo, s.Capa));
        m = m with { Pares = new[] { s }, ScG1 = 1.2, ScG2 = 0.4, ScQ = 1.5 };
        Assert.Empty(EditorEntradasI.Validar(obra, m));
        var g2 = EditorEntradasI.Aplicar(g, obra, m);
        var c = Assert.Single(g2.Cenarios);
        Assert.Equal(("0", "0", 0.0), (c.Entrada.LajeE, c.Entrada.LajeD, c.Entrada.Capa));
        Assert.Contains(c.Avisos, a => a.Contains("sem laje nos dois lados"));
        var r = Assert.Single(DimensionadorGrupoI.Dimensionar(g2).Avaliacoes).Resultado;
        Assert.True(r.Passou, string.Join("; ", r.Avisos));
        Assert.Equal(0, r.Entrada!.Capa);                              // a I calcula com capa 0 de verdade
    }
}
