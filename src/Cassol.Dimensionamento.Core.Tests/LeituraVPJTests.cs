using Cassol.Dimensionamento.Core.Telhas;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPJ;
using Cassol.Dimensionamento.Core.Vigas.VPJ.Escrita;
using Cassol.Dimensionamento.Core.Vigas.VPJ.Leitura;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>Pilha Core da calha J (CL5): agrupamento com a cobertura (terças W apoiadas), entradas editáveis (canal, lajes, SC),
/// dimensionamento da marca e plano de gravação (tipo novo quando a seção ou o canal mudam). J1 (2026-12-09): a W detectada vira
/// SC-G1/SC-G2/SC-Q pela planilha REAÇÃO (MotorTelhaW); J2: lajes lidas do modelo (pior caso da marca).</summary>
[Collection(ColecaoPesadosR.Nome)]
public class LeituraVPJTests
{
    private static string Config(string arq) => Path.Combine(AppContext.BaseDirectory, "config", arq);
    private static readonly PadroesProjeto Obra = PadroesProjeto.CarregarArquivo(Config(PadroesProjeto.NomeArquivo));
    private static readonly EntradasObra O = EntradasObra.De(Obra.Base);

    private static TercaLida W(long id, int lado, double pos, double vao = 2434, string telha = "W53E") =>
        new() { Id = id, Telha = telha, VaoCm = vao, LarguraCm = 125, Lado = lado, PosicaoCm = pos };

    private static VigaLidaJ V(long id, double comp, params TercaLida[] tercas) => new()
    {
        Id = id, Marca = "V01", NomeTipo = "J60-40x60cm-V01", Bw = 40, HMenor = 60, HMaior = 60,
        CanalTopo = 24, CanalFundo = 22, AlturaFundo = 42, ComprimentoCm = comp, Tercas = tercas,
    };

    private static GrupoVigaJ V01() => Assert.Single(AgrupadorVigasJ.Agrupar(new[]
    {
        V(1, 1099, W(11, 1, 50), W(12, 1, 350), W(13, 1, 650), W(14, 1, 950)),
        V(2, 1099, W(21, 1, 50), W(22, 1, 350), W(23, 1, 650), W(24, 1, 950)),
    }, Obra));

    [Fact]
    public void Telha_vem_do_prefixo_do_nome_do_tipo_da_W()
    {
        Assert.Equal("W53E", PadroesVPJ.TelhaDoTipo("W53E-125x53cm_TERÇA 02"));
        Assert.Equal("W37", PadroesVPJ.TelhaDoTipo("W37-125x37cm"));
        Assert.Equal("W53", PadroesVPJ.TelhaDoTipo("W53-125x53cm-T01"));
    }

    [Fact]
    public void Espacamento_e_a_mediana_das_distancias()
    {
        Assert.Equal(3.0, AgrupadorVigasJ.Espacamento(new double[] { 950, 50, 350, 650 }));
        Assert.Equal(2.5, AgrupadorVigasJ.Espacamento(new double[] { 0, 200, 500, 750 }));   // 200, 250, 300 → 250
        Assert.Null(AgrupadorVigasJ.Espacamento(new double[] { 100 }));
    }

    [Fact]
    public void Agrupa_com_canal_e_cobertura_do_modelo()
    {
        var g = V01();
        Assert.Equal(1099, g.VaoCm);
        var c = g.Cobertura!;
        Assert.Equal(("W53E", 2434.0, 1, 1.25, 3.0, 8), (c.Telha, c.VaoTercaCm, c.Lados, c.LarguraWm, c.EspacamentoM, c.NTercas));
        var e = g.EntradaBase!;
        Assert.Equal((40.0, 60.0, 60.0, 24.0, 22.0, 18.0), (e.Bw, e.H, e.HMaior, e.CanalTopo, e.CanalFundo, e.CanalProf));
        var w = MotorTelhaW.Calcular(new EntradaW { Vao = 24.34, Tipo = "W53E" });
        Assert.Equal((w.C16, w.C17, w.C18, 10.99), (e.ScG1, e.ScG2, e.ScQ, e.Vao));
        Assert.Equal(("0", 0.0, "0", 0.0), (e.LajeE, e.VaoLajeE, e.LajeD, e.VaoLajeD));
        Assert.Contains(g.Avisos, a => a.StartsWith("cobertura: SC-G1/SC-G2/SC-Q"));
        Assert.True(g.Pronto);
        Assert.Equal(PadroesVPJ.Limites(Obra), Obra.Limites("J"));
    }

    private static LajeLida LP(string marca, string modelo, double vaoCm, double? sc = 650, double? capa = 6) =>
        new() { Marca = marca, Modelo = modelo, VaoLajeCm = vaoCm, SobrecargaTotal = sc, CapaCm = capa,
                EstruturaCm = AgrupadorVigas.EspessuraNominal(modelo) };

    [Fact]
    public void J2_lajes_do_modelo_entram_nas_entradas_com_pior_caso_da_marca()
    {
        var a = LP("LA01", "LP20", 750);
        var b = LP("LA02", "LP26,5", 900, sc: 800, capa: 7);
        var g = Assert.Single(AgrupadorVigasJ.Agrupar(new[]
        {
            V(1, 1099) with { LajeEsquerda = a, StatusPisos = "OK" },                       // só um lado
            V(2, 1099) with { LajeEsquerda = a, LajeDireita = b, StatusPisos = "OK" },      // pior: os dois lados
            V(3, 1099) with { LajeEsquerda = new() { Marca = "X", Modelo = "Laje maciça" }, StatusPisos = "OK" },
        }, Obra));
        var e = g.EntradaBase!;
        Assert.Equal(("LP20", 7.5, "LP26,5", 9.0, 7.0), (e.LajeE, e.VaoLajeE, e.LajeD, e.VaoLajeD, e.CapaLaje));
        Assert.Equal((Obra.Rev, 650 - Obra.Rev, Obra.Rev, 800 - Obra.Rev), (e.RevE, e.AcdE, e.RevD, e.AcdD));
        Assert.Equal((a, b), g.Lajes);
        Assert.Contains(g.Avisos, x => x.StartsWith("marca apoia 2 pares"));
        Assert.Contains(g.Avisos, x => x.Contains("não é LP"));
        Assert.Contains(g.Avisos, x => x.StartsWith("capas diferentes"));
        Assert.Contains(g.Avisos, x => x.StartsWith("lajes lidas do modelo:") && ResumoResultadoJ.Informativo(x));
        var m = EditorEntradasJ.Inicial(g, O, Obra);
        Assert.Equal(("LP20", 750.0, "LP26,5", 900.0, 7.0), (m.LajeE, m.VaoLajeECm, m.LajeD, m.VaoLajeDCm, m.CapaLaje));
    }

    [Fact]
    public void J2_sem_laje_detectada_fica_0_com_aviso_informativo()
    {
        var g = V01();
        Assert.Equal((null, null), g.Lajes);
        var av = Assert.Single(g.Avisos, x => x.StartsWith("nenhuma laje LP detectada"));
        Assert.True(ResumoResultadoJ.Informativo(av));
    }

    [Fact]
    public void Dois_lados_tipos_diferentes_e_sem_terca()
    {
        var g = Assert.Single(AgrupadorVigasJ.Agrupar(new[]
        {
            V(1, 1099, W(11, 1, 50), W(12, -1, 50, 2000, "W37"), W(13, 1, 350)),
        }, Obra));
        Assert.Equal((2, 2434.0, "W53E"), (g.Cobertura!.Lados, g.Cobertura.VaoTercaCm, g.Cobertura.Telha));
        var w = MotorTelhaW.Calcular(new EntradaW { Vao = 24.34, Tipo = "W53E" });
        Assert.Equal((w.C23, w.C24, w.C25), (g.EntradaBase!.ScG1, g.EntradaBase.ScG2, g.EntradaBase.ScQ));   // 2 lados
        Assert.Contains(g.Avisos, a => a.StartsWith("terças W de vãos diferentes"));
        Assert.Contains(g.Avisos, a => a.StartsWith("terças W de tipos diferentes"));

        var s = Assert.Single(AgrupadorVigasJ.Agrupar(new[] { V(1, 1099) }, Obra));
        Assert.Null(s.Cobertura);
        Assert.True(s.Pronto);                                     // sem W: só canal/água (+ lajes/SC digitadas)
        Assert.Equal((0.0, 0.0, 0.0), (s.EntradaBase!.ScG1, s.EntradaBase.ScG2, s.EntradaBase.ScQ));
        var m = EditorEntradasJ.Inicial(s, O, Obra);
        Assert.Empty(EditorEntradasJ.Validar(O, m, s));
    }

    [Fact]
    public void Canal_incompleto_nao_monta_entrada()
    {
        var g = Assert.Single(AgrupadorVigasJ.Agrupar(new[] { V(1, 1099) with { AlturaFundo = null } }, Obra));
        Assert.Null(g.EntradaBase);
        Assert.Contains(g.Avisos, a => a.Contains("CALHA-Altura do Fundo"));
        Assert.NotNull(ResumoResultadoJ.MotivoNaoPronto(g));
    }

    [Fact]
    public void Entradas_validam_e_aplicam()
    {
        var g = V01();
        var m = EditorEntradasJ.Inicial(g, O, Obra);
        Assert.Equal((24.0, 22.0, 18.0, "0", "0", 5.0), (m.CanalTopo, m.CanalFundo, m.CanalProf, m.LajeE, m.LajeD, m.CapaLaje));
        Assert.Contains("0", EditorEntradasJ.ModelosLaje);
        Assert.Empty(EditorEntradasJ.Validar(O, m, g));
        Assert.Contains(EditorEntradasJ.Validar(O, m with { CanalTopo = 40 }, g), x => x.Contains("largura do topo"));
        Assert.Contains(EditorEntradasJ.Validar(O, m with { CanalProf = 60 }, g), x => x.Contains("profundidade"));
        Assert.Contains(EditorEntradasJ.Validar(O, m with { LajeD = "LP99" }, g), x => x.Contains("laje direita"));
        Assert.Contains(EditorEntradasJ.Validar(O, m with { VaoLajeECm = -1 }, g), x => x.Contains("laje esquerda"));
        Assert.Contains(EditorEntradasJ.Validar(O, m with { ScQ = -0.1 }, g), x => x.Contains("SC-G1/SC-G2/SC-Q"));
        var e = EditorEntradasJ.Aplicar(g, O, m with { LajeE = "LP26,5", VaoLajeECm = 800, RevE = 150, AcdE = 500, CapaLaje = 7,
                                                       ScG1 = 0.3, ParedeLigada = false, HPar = 3 }).EntradaBase!;
        Assert.Equal(("LP26,5", 8.0, 150.0, 500.0, 7.0, 0.3, 0.0), (e.LajeE, e.VaoLajeE, e.RevE, e.AcdE, e.CapaLaje, e.ScG1, e.HPar));
    }

    [Fact]
    public void Dimensiona_e_planeja_a_gravacao()
    {
        var g = V01();
        var rg = DimensionadorGrupoJ.Dimensionar(g, DimensionadorGrupoJ.ComLimites(new ConfigOtimizadorJ(), PadroesVPJ.Limites(Obra)));
        var r = rg.Resultado!;
        Assert.True(r.Passou, r.Mensagem);
        Assert.Equal("J60-40x60cm", r.SecaoOriginal);
        var resumo = ResumoResultadoJ.De(g, rg);
        Assert.Equal(StatusLinha.Passa, resumo.Status);
        Assert.NotEmpty(resumo.CelulasPlanilha);

        var a = PlanoGravacaoJ.Montar(g, rg)!;
        Assert.Equal(new long[] { 1, 2 }, a.Instancias);
        Assert.Equal(r.Secao!.TipoRevit != r.SecaoOriginal, a.TrocaSecao);
        Assert.Equal(a.HMenor - 18, a.AlturaFundo);              // a profundidade do canal se mantém
        Assert.True(a.TaxaCA > 0);

        // canal editado na janela → tipo novo mesmo com a mesma seção (RCL5)
        var m = EditorEntradasJ.Inicial(g, O, Obra) with { CanalTopo = 26, CanalFundo = 24, CanalProf = 20 };
        var g2 = EditorEntradasJ.Aplicar(g, O, m);
        var rg2 = DimensionadorGrupoJ.Dimensionar(g2, DimensionadorGrupoJ.ComLimites(new ConfigOtimizadorJ(), PadroesVPJ.Limites(Obra)));
        var a2 = PlanoGravacaoJ.Montar(g2, rg2)!;
        Assert.True(a2.TrocaSecao);
        Assert.Equal((26.0, 24.0, a2.HMenor - 20), (a2.CanalTopo, a2.CanalFundo, a2.AlturaFundo));
        Assert.Equal(rg2.Resultado!.Secao!.TipoRevit + "-V01", a2.NomeTipoNovo);
    }

    // ---------- U1 (2026-12-09): viga U = pilha da J com o canal em degrau como trapézio equivalente ----------

    private static VigaLidaJ U(long id, double comp) => new()
    {
        Id = id, Marca = "V07", NomeTipo = "U60-40x60cm", Familia = "U", Bw = 40, HMenor = 60, HMaior = 60,
        CanalTopo = 24, LarguraMeio = 20, CanalFundo = 10, ProfBorda = 15, AlturaFundo = 42, ComprimentoCm = comp,
    };

    [Fact]
    public void U1_canal_equivalente_tem_mesma_area_e_profundidade()
    {
        var (fe, area) = PadroesVPJ.CanalEquivalenteU(24, 20, 10, 18, 15);
        Assert.Equal(375, area, 9);                              // (24+20)/2·15 + (20+10)/2·3
        Assert.Equal(2 * 375.0 / 18 - 24, fe, 9);                // 17,667
        Assert.Equal(area, (24 + fe) / 2 * 18, 9);
    }

    [Fact]
    public void U1_agrupa_U_com_fundo_equivalente_e_canal_travado()
    {
        var g = Assert.Single(AgrupadorVigasJ.Agrupar(new[] { U(1, 800), U(2, 800) }, Obra));
        Assert.True(g.EhU);
        var e = g.EntradaBase!;
        Assert.Equal((40.0, 60.0, 60.0, 24.0, 18.0), (e.Bw, e.H, e.HMaior, e.CanalTopo, e.CanalProf));
        Assert.Equal(2 * 375.0 / 18 - 24, e.CanalFundo, 9);
        Assert.Contains(g.Avisos, a => a.StartsWith("viga U: canal em degrau"));

        // canal editável (2026-12-09): a janela mostra o degrau real; o cálculo usa o trapézio equivalente
        var m = EditorEntradasJ.Inicial(g, O, Obra);
        Assert.Equal((24.0, 20.0, 10.0, 18.0, 15.0), (m.CanalTopo, m.CanalMeio, m.CanalFundo, m.CanalProf, m.CanalProfBorda));
        Assert.Empty(EditorEntradasJ.Validar(O, m, g));
        Assert.Equal(e.CanalFundo, EditorEntradasJ.Aplicar(g, O, m).EntradaBase!.CanalFundo, 9);
        Assert.Contains(EditorEntradasJ.Validar(O, m with { CanalProfBorda = 18 }, g), x => x.StartsWith("viga U:"));
        Assert.Contains(EditorEntradasJ.Validar(O, m with { CanalMeio = 0 }, g), x => x.StartsWith("viga U:"));
        var m2 = m with { CanalTopo = 26, CanalMeio = 22, CanalFundo = 12, CanalProf = 20, CanalProfBorda = 16 };
        var g2e = EditorEntradasJ.Aplicar(g, O, m2);
        Assert.Equal(PadroesVPJ.CanalEquivalenteU(26, 22, 12, 20, 16).FundoEq, g2e.EntradaBase!.CanalFundo, 9);
        Assert.Equal(new CanalDegrauU(22, 12, 16), g2e.DegrauU);

        // falta a largura do meio → não monta a entrada
        var g2 = Assert.Single(AgrupadorVigasJ.Agrupar(new[] { U(3, 800) with { LarguraMeio = null } }, Obra));
        Assert.Null(g2.EntradaBase);
        Assert.Contains(g2.Avisos, a => a.Contains("CALHA-Largura do Meio"));
    }

    [Fact]
    public void U1_plano_de_gravacao_usa_nome_U_e_grava_o_degrau()
    {
        Assert.Equal("U65-40x65cm-V07", PlanoGravacaoJ.NomeTipo(new SecaoJ(40, 65, 65), "V07", ehU: true));
        var g = Assert.Single(AgrupadorVigasJ.Agrupar(new[]
        {
            U(1, 1099) with { Tercas = new[] { W(11, 1, 50), W(12, 1, 350), W(13, 1, 650), W(14, 1, 950) } },
            U(2, 1099) with { Tercas = new[] { W(21, 1, 50), W(22, 1, 350), W(23, 1, 650), W(24, 1, 950) } },
        }, Obra));
        var rg = DimensionadorGrupoJ.Dimensionar(g, DimensionadorGrupoJ.ComLimites(new ConfigOtimizadorJ(), PadroesVPJ.Limites(Obra)));
        Assert.True(rg.Resultado!.Passou, rg.Resultado.Mensagem);
        var a = PlanoGravacaoJ.Montar(g, rg)!;
        Assert.True(a.EhU);
        Assert.StartsWith("U", a.SecaoAntes);
        Assert.StartsWith("U", a.SecaoDepois);
        if (a.TrocaSecao) Assert.StartsWith("U", a.NomeTipoNovo);
        Assert.Equal(a.SecaoAntes != a.SecaoDepois, a.TrocaSecao);   // o fundo equivalente não conta como "canal editado"
        Assert.Equal((24.0, 20.0, 10.0, 18.0, 15.0), (a.CanalTopo, a.CanalMeio, a.CanalFundo, a.CanalProf, a.CanalProfBorda));

        // degrau editado → tipo novo U com o canal novo
        var m = EditorEntradasJ.Inicial(g, O, Obra) with { CanalMeio = 18, CanalFundo = 12 };
        var g2 = EditorEntradasJ.Aplicar(g, O, m);
        var rg2 = DimensionadorGrupoJ.Dimensionar(g2, DimensionadorGrupoJ.ComLimites(new ConfigOtimizadorJ(), PadroesVPJ.Limites(Obra)));
        var a2 = PlanoGravacaoJ.Montar(g2, rg2)!;
        Assert.True(a2.TrocaSecao);
        Assert.StartsWith("U", a2.NomeTipoNovo);
        Assert.EndsWith("-V07", a2.NomeTipoNovo);
        Assert.Equal((18.0, 12.0, 15.0), (a2.CanalMeio, a2.CanalFundo, a2.CanalProfBorda));
    }
}
