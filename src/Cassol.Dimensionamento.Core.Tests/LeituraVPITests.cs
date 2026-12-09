using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPI;
using Cassol.Dimensionamento.Core.Vigas.VPI.Escrita;
using Cassol.Dimensionamento.Core.Vigas.VPI.Leitura;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>I7a — leitura, entradas, pior caso, resumo e plano de gravação da VP-I (sem Revit).
/// Caso base = VIGA 01 da planilha (I3-90x50, vão 9,5 m, LP20 dos dois lados, vão das lajes 7,8 m, capa 10).</summary>
public class LeituraVPITests
{
    private static string Config(string arq) => Path.Combine(AppContext.BaseDirectory, "config", arq);
    private static readonly PadroesProjeto Obra = PadroesProjeto.CarregarArquivo(Config(PadroesProjeto.NomeArquivo));
    private static readonly PadroesVPI Pi = PadroesVPI.CarregarArquivo(Config(PadroesVPI.NomeArquivo));

    private static readonly LajeLida LE = new() { Id = 1, Marca = "LA01", Modelo = "LP20", VaoLajeCm = 780, SobrecargaTotal = 1000, CapaCm = 10, EstruturaCm = 20 };
    private static readonly LajeLida LD = new() { Id = 2, Marca = "LA02", Modelo = "LP20", VaoLajeCm = 780, SobrecargaTotal = 1000, CapaCm = 10, EstruturaCm = 20 };
    private static readonly LajeLida L32 = new() { Id = 3, Marca = "LA03", Modelo = "LP32", VaoLajeCm = 900, SobrecargaTotal = 700, CapaCm = 10, EstruturaCm = 32 };

    [Fact]
    public void Largura_da_solidarizacao_diferente_do_ba_avisa()   // CA7 (docs/14)
    {
        var v = Viga(1, LE, LD);
        var ok = Assert.Single(AgrupadorVigasI.Agrupar(new[] { v with { SolidarizacaoLargura = v.Ba } }, Obra, Pi));
        Assert.DoesNotContain(ok.Avisos, a => a.Contains("SOLIDARIZAÇÃO-Largura"));
        var ruim = Assert.Single(AgrupadorVigasI.Agrupar(new[] { v with { SolidarizacaoLargura = v.Ba + 5 } }, Obra, Pi));
        Assert.Contains(ruim.Avisos, a => a.Contains("SOLIDARIZAÇÃO-Largura") && a.Contains("ba (alma)"));
    }

    private static VigaLidaI Viga(long id, LajeLida? e, LajeLida? d, double comp = 950) => new()
    {
        Id = id, Marca = "V01", NomeTipo = "I90-50x50cm", Bs = 50, Bw = 50, Ba = 20, H1 = 10, H2 = 8, H3 = 54, H4 = 8, H5 = 10,
        SolidarizacaoAltura = 30, ComprimentoCm = comp, LajeEsquerda = e, LajeDireita = d,
    };

    [Fact]
    public void Telhas_W_apoiadas_preenchem_SC_da_marca_e_os_cenarios()   // 2026-12-09 (pedido do usuário)
    {
        var cw = new Telhas.CargaTelhasW(1.1, 0.7, 0.3, "cobertura: SC-G1/SC-G2/SC-Q = … vindas das telhas W");
        var g = Assert.Single(AgrupadorVigasI.Agrupar(new[] { Viga(1, LE, LD), Viga(2, LE, LD) }, Obra, Pi,
                                                      ids => ids.Contains(2) ? cw : null));
        Assert.Equal((1.1, 0.7, 0.3), (g.EntradaBase!.ScG1, g.EntradaBase.ScG2, g.EntradaBase.ScQ));
        Assert.All(g.Cenarios, c => Assert.Equal((1.1, 0.7, 0.3), (c.Entrada.ScG1, c.Entrada.ScG2, c.Entrada.ScQ)));
        Assert.Contains(cw.Texto, g.Avisos);
        Assert.True(ResumoResultadoI.Informativo(cw.Texto));
        var m = EditorEntradasI.Inicial(g, EntradasObra.De(Obra.Base), Obra);
        Assert.Equal((1.1, 0.7, 0.3), (m.ScG1, m.ScG2, m.ScQ));            // editável na janela
        var sem = Assert.Single(AgrupadorVigasI.Agrupar(new[] { Viga(1, LE, LD) }, Obra, Pi, _ => null));
        Assert.Equal((0.0, 0.0, 0.0), (sem.EntradaBase!.ScG1, sem.EntradaBase.ScG2, sem.EntradaBase.ScQ));
    }

    [Fact]
    public void Padroes_da_I_lidos_do_arquivo()
    {
        Assert.Equal(2.5, Pi.Fixos.Cob);           // planilha I
        Assert.Equal(40, Pi.Fixos.BCapa);          // RI9 (a VIGA 01 usa 170)
        Assert.Equal(0.55, Pi.Fixos.FatPs);
        Assert.Equal(1.3, Pi.Fixos.AlfaSec);
        Assert.Equal((0.0, 0.0, 0.0), (Pi.Fixos.ScG1, Pi.Fixos.ScG2, Pi.Fixos.ScQ));
        Assert.Equal(50, Pi.Limites.ProtendidaMax);   // I14
        var b = Pi.Base(Obra);
        Assert.Equal(Obra.Base.Caa, b.Caa);
        Assert.Equal(Obra.Base.Fck, b.Fck);
        Assert.Equal(Obra.Rev, b.RevE);
    }

    [Fact]
    public void Teto_da_I_e_50_salvo_se_o_usuario_mudar()
    {
        Assert.Equal(50, Pi.LimitesEfetivos(Obra).ProtendidaMax);     // padroes_projeto (travado) diz 40 — vence padroes_vpi
        var comUsuario = Obra.ComLimitesUsuario("{\"I\": {\"passiva_max\": 190, \"passiva_max_sem_protensao\": 150, \"protendida_max\": 45}}");
        Assert.Equal(45, Pi.LimitesEfetivos(comUsuario).ProtendidaMax);
        var soL = Obra.ComLimitesUsuario("{\"L\": {\"passiva_max\": 190, \"passiva_max_sem_protensao\": 150, \"protendida_max\": 35}}");
        Assert.Equal(50, Pi.LimitesEfetivos(soL).ProtendidaMax);
    }

    [Fact]
    public void Viga01_um_grupo_um_par_de_lajes()
    {
        var vigas = new[] { Viga(1, LE, LD), Viga(2, LD, LE), Viga(3, LE, LD) };   // lado invertido = mesmo par
        var g = Assert.Single(AgrupadorVigasI.Agrupar(vigas, Obra, Pi));
        Assert.Equal("V01", g.Marca);
        Assert.True(g.Pronto);
        Assert.Null(g.Bloqueio);
        Assert.DoesNotContain(g.Avisos, a => a.Contains("fora do catálogo"));   // = I3-90x50
        var c = Assert.Single(g.Cenarios);
        Assert.Equal(3, c.NPecas);
        Assert.Equal("LA01 | LA02", c.Rotulo);
        var e = c.Entrada;
        Assert.Equal(("LP20", "LP20"), (e.LajeE, e.LajeD));
        Assert.Equal((7.8, 7.8), (e.VaoLajeE, e.VaoLajeD));
        Assert.Equal((800.0, 800.0), (e.AcdE, e.AcdD));          // sobrecarga 1000 − rev 200
        Assert.Equal(10, e.Capa);
        Assert.Equal(9.5, e.Vao, 9);
        Assert.Equal((50.0, 50.0, 20.0), (e.Bs, e.Bw, e.Ba));
        Assert.Equal((10.0, 8.0, 54.0, 8.0, 10.0), (e.H1, e.H2, e.H3, e.H4, e.H5));
        Assert.Equal(40, e.BCapa);
        Assert.Equal("I3-90x50", OtimizadorVPI.SecaoDaEntrada(e).Nome);
        Assert.DoesNotContain(c.Avisos, a => a.StartsWith("SOLIDARIZAÇÃO"));   // 20 + 10 = 30
    }

    [Fact]
    public void I_de_borda_projetista_informa_o_outro_lado()
    {
        var g = Assert.Single(AgrupadorVigasI.Agrupar(new[] { Viga(1, LE, null) }, Obra, Pi));
        Assert.False(g.Pronto);
        Assert.True(Assert.Single(g.Cenarios).Incompleto);
        Assert.Contains("laje só de um lado", ResumoResultadoI.MotivoNaoPronto(g));

        var obra = EntradasObra.De(Obra.Base);
        var m = EditorEntradasI.Inicial(g, obra, Obra);
        var p = Assert.Single(m.Pares);
        Assert.True(p.Dir.Manual);
        Assert.Contains(EditorEntradasI.Validar(obra, m), x => x.Contains("escolha a laje do lado direita"));

        m = m with { Pares = new[] { EditorEntradasI.CopiarOutroLado(p) } };
        Assert.Empty(EditorEntradasI.Validar(obra, m));
        var g2 = EditorEntradasI.Aplicar(g, obra, m);
        Assert.True(g2.Pronto);
        Assert.Contains(Assert.Single(g2.Cenarios).Avisos, a => a.Contains("informada à mão"));
    }

    [Fact]
    public void Cargas_extras_e_engaste_da_janela_entram_no_calculo()
    {
        var g = Assert.Single(AgrupadorVigasI.Agrupar(new[] { Viga(1, LE, LD) }, Obra, Pi));
        var obra = EntradasObra.De(Obra.Base);
        var m = EditorEntradasI.Inicial(g, obra, Obra) with { ScG1 = 0.5, ScG2 = 0.3, ScQ = 0.8, EngE = 1 };
        Assert.Empty(EditorEntradasI.Validar(obra, m));
        var e = Assert.Single(EditorEntradasI.Aplicar(g, obra, m).Cenarios).Entrada;
        Assert.Equal((0.5, 0.3, 0.8, 1.0), (e.ScG1, e.ScG2, e.ScQ, e.EngE));
        Assert.Contains(EditorEntradasI.Validar(obra, m with { ScQ = -1 }), x => x.Contains("cargas distribuídas"));
    }

    [Fact]
    public void Forma_7_bloqueada_nao_dimensiona()
    {
        var v = Viga(1, LE, LD) with { NomeTipo = "I17-80x40", MotivoBloqueio = "forma 7 (mesa com cavidade)" };
        var g = Assert.Single(AgrupadorVigasI.Agrupar(new[] { v }, Obra, Pi));
        Assert.False(g.Pronto);
        Assert.Null(g.EntradaBase);
        Assert.Contains("forma 7", ResumoResultadoI.MotivoNaoPronto(g));
        var rg = DimensionadorGrupoI.Dimensionar(g);
        Assert.Null(rg.Escolhido);
        Assert.Null(PlanoGravacaoI.Montar(g, rg));
        Assert.Equal(StatusLinha.Erro, ResumoResultadoI.De(g, rg).Status);
    }

    [Fact]
    public void Topo_mais_largo_ou_fora_do_catalogo_gera_aviso()
    {
        var v = Viga(1, LE, LD) with { Bs = 75, Ba = 25, H5 = 9.5 };    // estilo forma 2/5
        var g = Assert.Single(AgrupadorVigasI.Agrupar(new[] { v }, Obra, Pi));
        Assert.Contains(g.Avisos, a => a.Contains("mesa superior (75) mais larga"));
        Assert.Contains(g.Avisos, a => a.Contains("fora do catálogo I"));
        Assert.True(g.Pronto);
    }

    [Fact]
    public void Pares_diferentes_viram_cenarios_e_vale_o_pior_caso()
    {
        var vigas = new[] { Viga(1, LE, LD), Viga(2, L32, L32), Viga(3, LE, LD) };
        var g = Assert.Single(AgrupadorVigasI.Agrupar(vigas, Obra, Pi));
        Assert.Equal(2, g.Cenarios.Count);
        Assert.Equal("LA01 | LA02", g.Cenarios[0].Rotulo);   // mais peças primeiro
        Assert.Contains(g.Avisos, a => a.Contains("pares de lajes diferentes"));
        var rg = DimensionadorGrupoI.Dimensionar(g);
        Assert.Equal(2, rg.Avaliacoes.Count);
        Assert.NotNull(rg.Escolhido);
        Assert.Contains(rg.Avisos, a => a.StartsWith("pior caso:"));
        Assert.All(rg.Avaliacoes, a => Assert.True(DimensionadorGrupoI.CompararExigencia(rg.Escolhido!.Resultado, a.Resultado) <= 0));
    }

    [Fact]
    public void Viga01_dimensiona_resume_e_planeja_gravacao()
    {
        var g = Assert.Single(AgrupadorVigasI.Agrupar(new[] { Viga(1, LE, LD), Viga(2, LE, LD) }, Obra, Pi));
        var cfg = DimensionadorGrupoI.ComLimites(new ConfigOtimizadorI(), Pi.LimitesEfetivos(Obra));
        Assert.Equal(50, cfg.TaxaProtendidaMax);
        var rg = DimensionadorGrupoI.Dimensionar(g, cfg);
        var linha = ResumoResultadoI.De(g, rg, cfg);
        Assert.NotEqual(StatusLinha.Erro, linha.Status);
        Assert.NotEmpty(linha.CelulasPlanilha);
        var plano = PlanoGravacaoI.Montar(g, rg);
        if (linha.Status == StatusLinha.Passa)
        {
            Assert.InRange(linha.C221!.Value, -10, 10);
            Assert.NotNull(plano);
            Assert.Equal(new long[] { 1, 2 }, plano!.Instancias);
            Assert.Equal(0, plano.TaxaCA % 5);
            Assert.Equal(Math.Floor(plano.TaxaCP), plano.TaxaCP);
            Assert.Equal(plano.Hp, plano.H1 + plano.H2 + plano.H3 + plano.H4 + plano.H5);
            if (plano.TrocaSecao) Assert.EndsWith("cm-V01", plano.NomeTipoNovo);
        }
        else Assert.Null(plano);
    }

    [Theory]
    [InlineData("I1-80x50", "I80-50x80cm-V01")]
    [InlineData("I3-90x50", "I90-50x90cm-V01")]
    [InlineData("I4-100x50", "I100-50x100cm-V01")]          // mesmo h e b da I3: a família dá o nome simples à I4…
    [InlineData("I3-100x50", "I100-50x100cm_MS20cm-V01")]   // …e _MS{h5} à I3 (varredura do modelo 30.352-01)
    [InlineData("I6-120x50", "I120-50x120cm-V01")]
    [InlineData("I4-120x50", "I120-50x120cm_MS30cm-V01")]
    [InlineData("I4-125x40", "I125-40x125cm_MS35cm-V01")]
    public void Nome_do_tipo_I_como_na_familia(string secao, string esperado)
    {
        var s = OtimizadorVPI.CatalogoI.First(x => x.Nome == secao);
        Assert.Equal(esperado, PlanoGravacaoI.NomeTipo(s, "V01"));
    }

    [Fact]
    public void Nome_do_tipo_sem_marca_e_fora_do_catalogo()
    {
        var s = OtimizadorVPI.CatalogoI.First(x => x.Nome == "I1-80x50");
        Assert.Equal("I80-50x80cm", PlanoGravacaoI.NomeTipo(s, "0"));
        var mod = OtimizadorVPI.SecaoDaEntrada(new EntradaVPI { Ba = 12, H5 = 15 });
        Assert.Equal("I95-50x95cm-V09", PlanoGravacaoI.NomeTipo(mod, "V09"));
    }

    [Fact]
    public void Todas_as_secoes_do_catalogo_tem_tipo_da_familia()
    {
        Assert.All(OtimizadorVPI.CatalogoI, s => Assert.StartsWith($"I{s.H:0}-{s.Bw:0}x{s.H:0}cm", s.TipoRevit));
        Assert.Equal(38, OtimizadorVPI.CatalogoI.Select(s => s.TipoRevit).Distinct().Count());
    }
}
