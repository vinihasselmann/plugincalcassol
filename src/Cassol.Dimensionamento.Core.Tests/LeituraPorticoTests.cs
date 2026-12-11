using Cassol.Dimensionamento.Core.Pilares;
using Cassol.Dimensionamento.Core.Pilares.Leitura;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>PI6a — pilares cortados pelo plano, seção no plano, altura livre, faixa de vento e bw das vigas (sem Revit).</summary>
public class LeituraPorticoTests
{
    // malha 3 pórticos (y = 0, 900, 1800 cm) × 3 eixos (x = 0, 2446, 4892 cm); pilar 50 (mão = X) × 60 (face = Y), como no
    // modelo 30.362 (SEÇÃO-Largura 50 ao longo de X); peça 1540, engastamento 140 → livre 1400
    private static PilarModelo P(long id, double x, double y, double maoX = 1, double maoY = 0, string marca = "P01",
        double? cp = 1540, double? eng = 140, double? comp = 1400) =>
        new(id, "CASSOL-PREO-Pilar-R", "R-50x60cm-P01", marca, x, y, 0, 50, 60, maoX, maoY, cp, eng, comp);

    private static List<PilarModelo> Malha(double yMeio = 900) =>
        new[] { 0.0, yMeio, 1800.0 }.SelectMany((y, j) => new[] { 0.0, 2446, 4892 }.Select((x, i) => P(10 * j + i, x, y))).ToList();

    private static readonly PlanoCorte CorteX = new(-100, 900, 1, 0);      // corte ao longo de X passando por y = 900

    [Fact]
    public void Pega_so_o_portico_cortado_em_ordem()
    {
        var r = LeitorPortico.Ler(CorteX, Malha(), Array.Empty<VigaModelo>());
        Assert.Equal(new long[] { 10, 11, 12 }, r.Pilares.Select(p => p.Pilar.Id));
        Assert.Equal(new[] { 0.0, 2446, 4892 }, r.Pilares.Select(p => p.PosicaoCm));
        Assert.Equal(new[] { "P01#1", "P01#2", "P01#3" }, r.Pilares.Select(p => p.Nome));
    }

    [Fact]
    public void Corte_que_passa_raspando_a_secao()
    {
        // pilar 60 na direção Y (face): corte a 29 cm do centro pega; a 31 não
        Assert.Equal(3, LeitorPortico.Ler(CorteX with { OrigemY = 929 }, Malha(), Array.Empty<VigaModelo>()).Pilares.Count);
        Assert.Empty(LeitorPortico.Ler(CorteX with { OrigemY = 931 }, Malha(), Array.Empty<VigaModelo>()).Pilares);
    }

    [Fact]
    public void Secao_no_plano_pela_orientacao()
    {
        var rx = LeitorPortico.Ler(CorteX, Malha(), Array.Empty<VigaModelo>());
        Assert.All(rx.Pilares, p => { Assert.Equal(50, p.HCm); Assert.Equal(60, p.BCm); Assert.Empty(p.Avisos); Assert.True(p.LarguraNoPlano); });
        Assert.Equal("60x50", rx.Pilares[0].Secao.Nome);
        // corte ao longo de Y (x = 2446): a Altura (60) fica no plano
        var ry = LeitorPortico.Ler(new PlanoCorte(2446, -100, 0, 1), Malha(), Array.Empty<VigaModelo>());
        Assert.Equal(3, ry.Pilares.Count);
        Assert.All(ry.Pilares, p => { Assert.Equal(60, p.HCm); Assert.Equal(50, p.BCm); Assert.False(p.LarguraNoPlano); });
        // pilar girado 90° (mão = Y) no corte X: a Altura vai para o plano
        var girado = new List<PilarModelo> { P(1, 0, 0, 0, 1), P(2, 1000, 0, 0, -1) };
        var rg = LeitorPortico.Ler(new PlanoCorte(0, 0, 1, 0), girado, Array.Empty<VigaModelo>());
        Assert.All(rg.Pilares, p => Assert.Equal(60, p.HCm));
        // girado 30°: aviso
        var c30 = Math.Cos(Math.PI / 6); var s30 = Math.Sin(Math.PI / 6);
        var r30 = LeitorPortico.Ler(new PlanoCorte(0, 0, 1, 0), new List<PilarModelo> { P(1, 0, 0, c30, s30) }, Array.Empty<VigaModelo>());
        Assert.Contains(r30.Pilares[0].Avisos, a => a.Contains("girada 30"));
    }

    [Fact]
    public void Altura_livre_peca_menos_engastamento()
    {
        var r = LeitorPortico.Ler(CorteX, Malha(), Array.Empty<VigaModelo>());
        Assert.All(r.Pilares, p => Assert.Equal(1400, p.AlturaLivreCm));
        var semEng = LeitorPortico.Ler(new PlanoCorte(0, 0, 1, 0), new List<PilarModelo> { P(1, 0, 0, eng: null, comp: null) },
            Array.Empty<VigaModelo>());
        Assert.Equal(1420, semEng.Pilares[0].AlturaLivreCm);        // 1540 − 120 (padrão)
        Assert.Contains(semEng.Pilares[0].Avisos, a => a.Contains("120"));
        var soComp = LeitorPortico.Ler(new PlanoCorte(0, 0, 1, 0), new List<PilarModelo> { P(1, 0, 0, cp: null, comp: 1300) },
            Array.Empty<VigaModelo>());
        Assert.Equal(1300, soComp.Pilares[0].AlturaLivreCm);
    }

    [Fact]
    public void Faixa_de_vento_maior_distancia_aos_vizinhos()
    {
        var r = LeitorPortico.Ler(CorteX with { OrigemY = 700 }, Malha(700), Array.Empty<VigaModelo>());
        Assert.All(r.Pilares, p => { Assert.Equal(700, p.VizinhoAntesCm); Assert.Equal(1100, p.VizinhoDepoisCm); Assert.Equal(1100, p.FaixaVentoCm); });
        Assert.Equal(11.0, r.FaixaVentoM);
        // pórtico de ponta: só um vizinho
        var ponta = LeitorPortico.Ler(CorteX with { OrigemY = 0 }, Malha(), Array.Empty<VigaModelo>());
        Assert.All(ponta.Pilares, p => Assert.Equal(900, p.FaixaVentoCm));
        // pórtico isolado: aviso
        var so = LeitorPortico.Ler(CorteX with { OrigemY = 0 }, Malha().Where(p => p.Y == 0).ToList(), Array.Empty<VigaModelo>());
        Assert.Null(so.FaixaVentoM);
        Assert.All(so.Pilares, p => Assert.Contains(p.Avisos, a => a.Contains("faixa de vento")));
    }

    [Fact]
    public void Vigas_apoiadas_dao_o_bw_minimo()
    {
        var vigas = new List<VigaModelo>
        {
            // L bw 40 entre os pilares do eixo x = 0 (y 0 → 900), ponta a 40 cm da face (consolo), z abaixo do topo
            new(1, "CASSOL-PREO-Viga-L", "L65-40x40cm", "V01", 40, 0, 40, 1300, 0, 860, 1300),
            // T bw 30 chegando no do meio
            new(2, "CASSOL-PREO-Viga-T", "T60-30x45cm", "V02", 30, 2446, 1800, 1300, 2446, 940, 1300),
            // W apoiada no topo — não conta
            new(3, "CASSOL-PREO-Viga-W", "W53", "W1", 125, 0, 900, 1400, 2446, 900, 1400),
            // viga longe (ponta a 2 m) — não conta
            new(4, "CASSOL-PREO-Viga-R", "R60-50x60cm", "V03", 50, 4892, 1100, 1300, 4892, 1800, 1300),
        };
        var r = LeitorPortico.Ler(CorteX, Malha(), vigas);
        Assert.Equal(new[] { 1L }, r.Pilares[0].Vigas.Select(v => v.Id));
        Assert.Equal(40, r.Pilares[0].BwVigasCm);
        Assert.Equal(30, r.Pilares[1].BwVigasCm);
        Assert.Equal(0, r.Pilares[2].BwVigasCm);
        Assert.Equal("40x40", OtimizadorPilar.Candidatas(r.Pilares[0].Regra())[0].Nome);
        Assert.Equal("30x40", OtimizadorPilar.Candidatas(r.Pilares[1].Regra())[0].Nome);
        Assert.Equal("30x40", OtimizadorPilar.Candidatas(r.Pilares[2].Regra())[0].Nome);      // PQ25: mínimo 30x40
    }

    [Fact]
    public void Portico_do_plugin_a_partir_da_leitura()
    {
        var r = LeitorPortico.Ler(CorteX, Malha(), Array.Empty<VigaModelo>());
        var e = r.ParaPortico();
        Assert.Equal(9.0, e.FaixaVento);
        Assert.Equal(new[] { 0.0, 24.46, 48.92 }, e.Pilares.Select(p => p.X));
        Assert.All(e.Pilares, p => { Assert.Equal(14.0, p.Altura); Assert.Equal(0.6, p.B); Assert.Equal(0.5, p.H); });
        var rp = PorticoCassol.Calcular(e);
        Assert.Equal(3, rp.Pior.Count);
        Assert.True(Math.Abs(rp.Pior[0].MBase) > 0);
    }

    [Fact]
    public void Selecao_de_pilares_sem_vista_de_corte()
    {
        var todos = Malha();
        var plano = PlanoCorte.PorDoisPontos(0, 0, 0, 1800);    // eixo x = 0, ao longo de Y
        var r = LeitorPortico.Ler(plano, todos, Array.Empty<VigaModelo>(), somente: new long[] { 0, 10, 20 });
        Assert.Equal(new long[] { 0, 10, 20 }, r.Pilares.Select(p => p.Pilar.Id));
        Assert.All(r.Pilares, p => Assert.Equal(60, p.HCm));
        Assert.Equal(new[] { 0.0, 900, 1800 }, r.Pilares.Select(p => p.PosicaoCm));
    }

    [Fact]
    public void Linha_inteira_por_padrao_PQ24()
    {
        // seleção de 2 pilares do meio da linha y = 900 → o pórtico pega os 4 da linha (inclusive fora da seleção)
        var todos = Malha().Concat(new[] { P(98, 7338, 0), P(99, 7338, 900), P(97, 7338, 1800) }).ToList();
        var r = LeitorPortico.Ler(PlanoCorte.PorDoisPontos(2446, 900, 4892, 900), todos, Array.Empty<VigaModelo>(),
            somente: new long[] { 11, 12 });
        Assert.Equal(new long[] { 10, 11, 12, 99 }, r.Pilares.Select(p => p.Pilar.Id));
        Assert.True(r.VentoInicio && r.VentoFim);
        // região de corte da vista não limita mais
        var v = LeitorPortico.Ler(CorteX with { XMin = 2000, XMax = 3000 }, Malha(), Array.Empty<VigaModelo>());
        Assert.Equal(3, v.Pilares.Count);
        var antigo = LeitorPortico.Ler(CorteX with { XMin = 2000, XMax = 3000 }, Malha(), Array.Empty<VigaModelo>(),
            new OpcoesLeituraPortico { LinhaInteira = false });
        Assert.Single(antigo.Pilares);
    }

    [Fact]
    public void Distancia_ao_retangulo()
    {
        var p = P(1, 0, 0);
        Assert.Equal(0, LeitorPortico.DistanciaAoRetangulo(p, 20, 25));
        Assert.Equal(10, LeitorPortico.DistanciaAoRetangulo(p, 35, 0), 9);
        Assert.Equal(10, LeitorPortico.DistanciaAoRetangulo(p, 0, -40), 9);
    }

    [Fact]
    public void Fachada_so_nos_extremos_da_linha_do_modelo()
    {
        // linha de 4 pilares em y = 900 (x = 0, 2446, 4892, 7338); o pórtico selecionado pega só os 3 últimos
        var todos = Malha().Concat(new[] { P(98, 7338, 0), P(99, 7338, 900), P(97, 7338, 1800) }).ToList();
        var r = LeitorPortico.Ler(PlanoCorte.PorDoisPontos(2446, 900, 7338, 900), todos, Array.Empty<VigaModelo>(),
            new OpcoesLeituraPortico { LinhaInteira = false }, somente: new long[] { 11, 12, 99 });
        Assert.Equal(new long[] { 11, 12, 99 }, r.Pilares.Select(p => p.Pilar.Id));
        Assert.False(r.VentoInicio);                       // o 11 tem o 10 antes dele na linha → interno
        Assert.True(r.VentoFim);                           // o 99 é o último da linha → fachada
        Assert.Equal(2446, r.Pilares[0].AoLongoAntesCm);
        var e = r.ParaPortico();
        Assert.False(e.VentoInicio);
        Assert.True(e.VentoFim);
        Assert.Equal(9.0, e.Pilares[^1].FaixaVento);        // faixa própria (pórticos a 9 m)
        // ligar o vento no 1º muda o resultado (sem ele, o 1º não recebe carga de vento)
        var rp = PorticoCassol.Calcular(e);
        var e2 = r.ParaPortico();
        e2.VentoInicio = true;
        var r2 = PorticoCassol.Calcular(e2);
        Assert.NotEqual(rp.Casos["vento →"][0].VBase, r2.Casos["vento →"][0].VBase);
    }

}
