using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPT;
using Cassol.Dimensionamento.Core.Vigas.VPT.Escrita;
using Cassol.Dimensionamento.Core.Vigas.VPT.Leitura;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>T7a — leitura, entradas, pior caso, resumo e plano de gravação da VP-T (sem Revit).
/// Caso base = vigas T do rvt-exemplo (V02, T45-40x25cm, LP26,5 capa 7 à esquerda e LP20 capa 5 à direita).</summary>
public class LeituraVPTTests
{
    private static string Config(string arq) => Path.Combine(AppContext.BaseDirectory, "config", arq);
    private static readonly PadroesProjeto Obra = PadroesProjeto.CarregarArquivo(Config(PadroesProjeto.NomeArquivo));
    private static readonly PadroesVPT Pt = PadroesVPT.CarregarArquivo(Config(PadroesVPT.NomeArquivo));

    private static readonly LajeLida LA01 = new() { Id = 1, Marca = "LA01", Modelo = "LP26,5", VaoLajeCm = 720, SobrecargaTotal = 800, CapaCm = 7, EstruturaCm = 26.5 };
    private static readonly LajeLida LA00 = new() { Id = 2, Marca = "LA00", Modelo = "LP20", VaoLajeCm = 750, SobrecargaTotal = 400, CapaCm = 5, EstruturaCm = 20 };

    [Fact]
    public void P2_telhas_W_apoiadas_preenchem_SC_da_marca_e_os_cenarios()   // 2026-12-09
    {
        var cw = new Telhas.CargaTelhasW(1.1, 0.7, 0.3, "cobertura: SC-G1/SC-G2/SC-Q = … vindas das telhas W");
        var g = Assert.Single(AgrupadorVigasT.Agrupar(new[] { Viga(1, LA01, LA00), Viga(2, LA01, LA00) }, Obra, Pt,
                                                      ids => ids.Contains(2) ? cw : null));
        Assert.Equal((1.1, 0.7, 0.3), (g.EntradaBase!.ScG1, g.EntradaBase.ScG2, g.EntradaBase.ScQ));
        Assert.All(g.Cenarios, c => Assert.Equal((1.1, 0.7, 0.3), (c.Entrada.ScG1, c.Entrada.ScG2, c.Entrada.ScQ)));
        Assert.Contains(cw.Texto, g.Avisos);
        Assert.True(ResumoResultadoT.Informativo(cw.Texto));
        var m = EditorEntradasT.Inicial(g, EntradasObra.De(Obra.Base), Obra);
        Assert.Equal((1.1, 0.7, 0.3), (m.ScG1, m.ScG2, m.ScQ));            // editável na janela
        var sem = Assert.Single(AgrupadorVigasT.Agrupar(new[] { Viga(1, LA01, LA00) }, Obra, Pt, _ => null));
        Assert.Equal((0.0, 0.0, 0.0), (sem.EntradaBase!.ScG1, sem.EntradaBase.ScG2, sem.EntradaBase.ScQ));
    }

    private static VigaLidaT Viga(long id, LajeLida? e, LajeLida? d, double comp = 622.46) => new()
    {
        Id = id, Marca = "V02", NomeTipo = "T45-40x25cm", Hp = 45, Bw = 40, H3 = 10, H2 = 10, Hc = 0,
        SolidarizacaoAltura = 25, ComprimentoCm = comp, LajeEsquerda = e, LajeDireita = d,
    };

    [Fact]
    public void Largura_da_solidarizacao_diferente_do_bw_avisa()   // CA7 (docs/14)
    {
        var ok = Assert.Single(AgrupadorVigasT.Agrupar(new[] { Viga(1, LA01, LA00) with { SolidarizacaoLargura = 40 } }, Obra, Pt));
        Assert.DoesNotContain(ok.Avisos, a => a.Contains("SOLIDARIZAÇÃO-Largura"));
        var ruim = Assert.Single(AgrupadorVigasT.Agrupar(new[] { Viga(1, LA01, LA00) with { SolidarizacaoLargura = 30 } }, Obra, Pt));
        Assert.Contains(ruim.Avisos, a => a.Contains("SOLIDARIZAÇÃO-Largura 30 ≠ bw 40"));
        Assert.True(ruim.Pronto);
    }

    [Fact]
    public void Padroes_da_T_lidos_do_arquivo()
    {
        Assert.Equal(3, Pt.Fixos.Cob);          // planilha T (a L usa 2,5)
        Assert.Equal(40, Pt.Fixos.BCapa);       // T11
        Assert.Equal(0, Pt.Fixos.Hc);           // T12
        var b = Pt.Base(Obra);
        Assert.Equal(Obra.Base.Caa, b.Caa);
        Assert.Equal(Obra.Base.Fck, b.Fck);
        Assert.Equal(Obra.Rev, b.RevE);
    }

    [Fact]
    public void Modelo_exemplo_um_grupo_um_par_de_lajes()
    {
        var vigas = new[] { Viga(1, LA01, LA00), Viga(2, LA01, LA00), Viga(3, LA00, LA01) };   // lado invertido = mesmo par
        var g = Assert.Single(AgrupadorVigasT.Agrupar(vigas, Obra, Pt));
        Assert.Equal("V02", g.Marca);
        Assert.True(g.Pronto);
        var c = Assert.Single(g.Cenarios);
        Assert.Equal(3, c.NPecas);
        Assert.Equal("LA00 | LA01", c.Rotulo);
        var e = c.Entrada;
        Assert.Equal(("LP20", "LP26,5"), (e.LajeE, e.LajeD));
        Assert.Equal((7.5, 7.2), (e.VaoLajeE, e.VaoLajeD));
        Assert.Equal((200.0, 600.0), (e.AcdE, e.AcdD));          // sobrecarga − rev 200
        Assert.Equal(7, e.Capa);                                   // maior capa
        Assert.Equal((40.0, 25.0, 10.0, 10.0, 0.0), (e.Bw, e.H1, e.H2, e.H3, e.Hc));
        Assert.Equal(6.225, e.Vao, 9);                             // moda com resolução de 0,1 cm (como a L)
        Assert.Contains(c.Avisos, a => a.StartsWith("capas diferentes"));
        Assert.Contains(c.Avisos, a => a.StartsWith("SOLIDARIZAÇÃO-Altura 25"));   // 26,5 + 7 = 33,5
    }

    [Fact]
    public void T_de_borda_projetista_informa_o_outro_lado()
    {
        var g = Assert.Single(AgrupadorVigasT.Agrupar(new[] { Viga(1, LA01, null) }, Obra, Pt));
        Assert.False(g.Pronto);
        Assert.True(Assert.Single(g.Cenarios).Incompleto);
        Assert.Contains("laje só de um lado", ResumoResultadoT.MotivoNaoPronto(g));
        Assert.Contains(g.Avisos, a => a.Contains("T com laje só de um lado"));

        var obra = EntradasObra.De(Obra.Base);
        var m = EditorEntradasT.Inicial(g, obra, Obra);
        var p = Assert.Single(m.Pares);
        Assert.True(p.Dir.Manual);
        Assert.Contains(EditorEntradasT.Validar(obra, m), x => x.Contains("escolha a laje do lado direita"));

        m = m with { Pares = new[] { EditorEntradasT.CopiarOutroLado(p) } };
        Assert.Empty(EditorEntradasT.Validar(obra, m));
        var g2 = EditorEntradasT.Aplicar(g, obra, m);
        Assert.True(g2.Pronto);
        var c = Assert.Single(g2.Cenarios);
        Assert.Equal(("LP26,5", "LP26,5"), (c.Entrada.LajeE, c.Entrada.LajeD));
        Assert.Contains(c.Avisos, a => a.Contains("informada à mão"));
    }

    [Fact]
    public void Pares_diferentes_viram_cenarios_e_vale_o_pior_caso()
    {
        var vigas = new[] { Viga(1, LA01, LA00), Viga(2, LA01, LA01), Viga(3, LA01, LA01) };
        var g = Assert.Single(AgrupadorVigasT.Agrupar(vigas, Obra, Pt));
        Assert.Equal(2, g.Cenarios.Count);
        Assert.Equal("LA01 | LA01", g.Cenarios[0].Rotulo);   // mais peças primeiro
        var rg = DimensionadorGrupoT.Dimensionar(g);
        Assert.Equal(2, rg.Avaliacoes.Count);
        Assert.NotNull(rg.Escolhido);
        Assert.Contains(rg.Avisos, a => a.StartsWith("pior caso:"));
        Assert.All(rg.Avaliacoes, a => Assert.True(DimensionadorGrupoT.CompararExigencia(rg.Escolhido!.Resultado, a.Resultado) <= 0));
    }

    [Fact]
    public void Modelo_exemplo_dimensiona_resume_e_planeja_gravacao()
    {
        var g = Assert.Single(AgrupadorVigasT.Agrupar(new[] { Viga(1, LA01, LA00), Viga(2, LA01, LA00) }, Obra, Pt));
        var cfg = DimensionadorGrupoT.ComLimites(new ConfigOtimizadorT(), Obra.Limites("T"));
        var rg = DimensionadorGrupoT.Dimensionar(g, cfg);
        var linha = ResumoResultadoT.De(g, rg, cfg);
        Assert.NotEqual(StatusLinha.Erro, linha.Status);
        Assert.NotEmpty(linha.CelulasPlanilha);
        var plano = PlanoGravacaoT.Montar(g, rg);
        if (linha.Status == StatusLinha.Passa)
        {
            Assert.NotNull(plano);
            Assert.Equal(new long[] { 1, 2 }, plano!.Instancias);
            Assert.Equal(0, plano.TaxaCA % 5);
            Assert.Equal(Math.Floor(plano.TaxaCP), plano.TaxaCP);
            if (plano.TrocaSecao) Assert.StartsWith("T", plano.NomeTipoNovo);
        }
        else Assert.Null(plano);
    }

    [Fact]
    public void Nome_do_tipo_T_no_padrao_da_familia()
    {
        Assert.Equal("T45-40x25cm-V02", PlanoGravacaoT.NomeTipo(45, 40, 25, "V02"));
        Assert.Equal("T60-40x35cm", PlanoGravacaoT.NomeTipo(60, 40, 35, "0"));
    }

    [Fact]
    public void Tetos_da_tipologia_T_aplicados()
    {
        var lim = new LimitesTaxa { PassivaMax = 180, PassivaMaxSemProtensao = 150, ProtendidaMax = 35 };
        var cfg = DimensionadorGrupoT.ComLimites(new ConfigOtimizadorT(), lim);
        Assert.Equal((180.0, 150.0, 35.0), (cfg.TaxaPassivaMax, cfg.TaxaPassivaMaxSemProtensao, cfg.TaxaProtendidaMax));
    }

    [Fact]
    public void Mesa_e_extensao_fora_do_padrao_geram_aviso()
    {
        var v = Viga(1, LA01, LA00) with { H2 = 12, Hc = 5 };
        var g = Assert.Single(AgrupadorVigasT.Agrupar(new[] { v }, Obra, Pt));
        Assert.Contains(g.Avisos, a => a.Contains("mísula"));
        Assert.Contains(g.Avisos, a => a.Contains("EXTENSÃO DA ALMA"));
        Assert.Equal(0, g.EntradaBase!.Hc);
    }
}
