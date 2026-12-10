using Cassol.Dimensionamento.Core.LajeAlveolar;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>Vão geométrico da laje LP (J7a): geometria sintética no padrão do mercado do 30.352-01 (eixos a 800 cm,
/// solidarização de 20 cm na altura da laje → peça de 780 cm; piso desenhado até o eixo das vigas da borda).</summary>
public class VaoGeometricoTests
{
    private static List<P2> Ret(double x0, double y0, double x1, double y1) =>
        new() { new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1) };

    /// <summary>Vigas no sentido y (eixos xs), pegada de largura w, de y0 a y1.</summary>
    private static List<PegadaViga> Vigas(IEnumerable<double> xs, double w, double y0, double y1) =>
        xs.Select((x, i) => new PegadaViga(100 + i, new[] { Ret(x - w / 2, y0, x + w / 2, y1) })).ToList();

    private static readonly double[] Eixos = { 0, 800, 1600, 2400, 3200, 4000, 4800, 5600, 6400, 7007.6, 7501.3 };

    [Fact]
    public void Mercado_sintetico_da_780()
    {
        var piso = new[] { Ret(0, 0, 7501.3, 5040) };
        var m = VaoGeometrico.Medir(piso, Vigas(Eixos, 20, -100, 5140));
        Assert.Equal(780, m.VaoCm!.Value, 6);
        Assert.Equal(0, m.DirecaoGraus, 6);                 // vigas em y → vão em x
        Assert.Equal(780, m.Histograma[0].Cm);
        Assert.Contains(m.Histograma, h => h.Cm == 588);    // 7007,6 − 6400 − 20 = 587,6 → 588
        Assert.Contains(m.Histograma, h => h.Cm == 474);    // 7501,3 − 7007,6 − 20 = 473,7 → 474
        Assert.Equal(0, m.TrechosIgnorados);
        Assert.Equal(11, m.VigasApoio);
    }

    [Fact]
    public void Girado_30_graus_da_o_mesmo_vao()
    {
        double a = 30 * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a);
        P2 R(P2 p) => new(p.X * c - p.Y * s, p.X * s + p.Y * c);
        var piso = new[] { Ret(0, 0, 7501.3, 5040).Select(R).ToList() };
        var vigas = Vigas(Eixos, 20, -100, 5140).Select(v => new PegadaViga(v.Id, v.Poligonos.Select(p => (IReadOnlyList<P2>)p.Select(R).ToList()).ToList())).ToList();
        var m = VaoGeometrico.Medir(piso, vigas);
        Assert.Equal(780, m.VaoCm!.Value, 6);
        Assert.Equal(30, m.DirecaoGraus, 6);
    }

    [Fact]
    public void Piso_ate_a_face_da_viga_conta_como_apoio()
    {
        // piso de 10 a 1590: começa na face da viga 0 (10) e termina na face da viga 1600 (1590)
        var m = VaoGeometrico.Medir(new[] { Ret(10, 0, 1590, 1000) }, Vigas(new double[] { 0, 800, 1600 }, 20, -50, 1050));
        Assert.Equal(780, m.VaoCm!.Value, 6);
        Assert.Equal(0, m.TrechosIgnorados);
    }

    [Fact]
    public void Borda_sem_viga_e_ignorada()
    {
        // vigas em 0 e 800; o piso continua até 1500 sem viga (parede/borda) → o trecho 810..1500 é ignorado
        var m = VaoGeometrico.Medir(new[] { Ret(0, 0, 1500, 1000) }, Vigas(new double[] { 0, 800 }, 20, -50, 1050));
        Assert.Equal(780, m.VaoCm!.Value, 6);
        Assert.True(m.TrechosIgnorados > 0);
    }

    [Fact]
    public void Furo_no_piso_interrompe_so_as_linhas_que_passam_nele()
    {
        var piso = new[] { Ret(0, 0, 1600, 1000), Ret(300, 400, 500, 600) };     // furo (regra par-ímpar)
        var m = VaoGeometrico.Medir(piso, Vigas(new double[] { 0, 800, 1600 }, 20, -50, 1050));
        Assert.Equal(780, m.VaoCm!.Value, 6);
        Assert.True(m.TrechosIgnorados > 0);                // trechos que batem no furo
    }

    [Fact]
    public void Vao_maior_em_parte_do_piso_vale_o_maior()
    {
        // vigas de 0 a 1000 em y; entre y 0..500 há uma viga no meio (x=500); acima dela o vão é inteiro (980)
        var vigas = new List<PegadaViga>
        {
            new(1, new[] { Ret(-10, -50, 10, 1050) }), new(2, new[] { Ret(990, -50, 1010, 1050) }),
            new(3, new[] { Ret(490, -50, 510, 500) }),
        };
        var m = VaoGeometrico.Medir(new[] { Ret(0, 0, 1000, 1000) }, vigas);
        Assert.Equal(980, m.VaoCm!.Value, 6);
        Assert.Contains(m.Histograma, h => h.Cm == 480);
    }

    [Fact]
    public void Vigas_de_outra_direcao_nao_sao_apoio()
    {
        var vigas = Vigas(new double[] { 0, 800, 1600 }, 20, -50, 1050);
        vigas.Add(new PegadaViga(9, new[] { Ret(-50, -10, 1650, 10) }));       // viga de borda no sentido x
        var m = VaoGeometrico.Medir(new[] { Ret(0, 0, 1600, 1000) }, vigas);
        Assert.Equal(780, m.VaoCm!.Value, 6);
        Assert.Equal(3, m.VigasApoio);
        Assert.Equal(1, m.VigasOutraDirecao);
    }

    [Fact]
    public void Viga_interrompida_no_pilar_nao_gera_vao_gigante()
    {
        // viga do meio (x=800) em duas peças com folga de 40 cm em y 480..520 (pilar): 1–2 linhas passam pela folga e
        // dariam 1580 — trecho isolado, descartado (caso real: LA01 4780 ×1, LA03 5580 ×2 no 30.352-01)
        var vigas = new List<PegadaViga>
        {
            new(1, new[] { Ret(-10, -50, 10, 1050) }), new(3, new[] { Ret(1590, -50, 1610, 1050) }),
            new(21, new[] { Ret(790, -50, 810, 480) }), new(22, new[] { Ret(790, 520, 810, 1050) }),
        };
        var m = VaoGeometrico.Medir(new[] { Ret(0, 0, 1600, 1000) }, vigas);
        Assert.Equal(780, m.VaoCm!.Value, 6);
        Assert.True(m.TrechosIsolados > 0);
        Assert.DoesNotContain(m.Histograma, h => h.Cm > 780);
    }

    [Fact]
    public void Sem_vigas_nao_ha_vao()
    {
        var m = VaoGeometrico.Medir(new[] { Ret(0, 0, 1000, 1000) }, Array.Empty<PegadaViga>());
        Assert.Null(m.VaoCm);
        Assert.NotEmpty(m.Avisos);
    }

    /// <summary>30.360 (2026-12-10): faixa de 960 cm entre duas linhas de vigas + dente de 741 cm na ponta, com a linha central
    /// interrompida num trecho de 480 cm → o maior trecho atravessa o piso inteiro (≈ 1 700). O vão continua o máximo (RJ2),
    /// mas vem marcado "fora do padrão" com o trecho e as vigas.</summary>
    [Fact]
    public void Viga_faltando_na_linha_central_alerta_fora_do_padrao()
    {
        var piso = new[] { new List<P2> { new(0, 0), new(20000, 0), new(20000, 960), new(1500, 960), new(1500, 1701),
                                          new(500, 1701), new(500, 960), new(0, 960) } };
        var vigas = new List<PegadaViga>
        {
            new(1, new[] { Ret(-100, -20, 20100, 0) }),            // borda de baixo
            new(2, new[] { Ret(-100, 950, 520, 970) }),            // linha central até x 520
            new(3, new[] { Ret(1000, 950, 20100, 970) }),          // linha central a partir de x 1000 (vazio 520..1000)
            new(4, new[] { Ret(400, 1701, 1600, 1721) }),          // borda de cima do dente
        };
        var m = VaoGeometrico.Medir(piso, vigas);
        Assert.Equal(1701, m.VaoCm!.Value, 6);
        Assert.Equal(950, m.VaoPredominanteCm);
        Assert.True(m.VaoForaDoPadrao);
        Assert.Equal((1L, 4L), (m.TrechoMaximo!.VigaInicio, m.TrechoMaximo.VigaFim));
        Assert.InRange(m.TrechoMaximo.Meio!.Value.X, 520, 1000);       // meio do trecho no vazio da linha central
        Assert.Equal(850.5, m.TrechoMaximo.Meio!.Value.Y, 6);
        Assert.InRange(m.LarguraForaDoPadraoCm, 400, 500);
        Assert.Contains(m.Avisos, a => a.Contains("fora") || a.Contains("faltando"));
    }

    [Fact]
    public void Vaos_normais_nao_alertam()
    {
        var m = VaoGeometrico.Medir(new[] { Ret(0, 0, 7501.3, 5040) }, Vigas(Eixos, 20, -100, 5140));
        Assert.False(m.VaoForaDoPadrao);
        Assert.Equal(780, m.VaoPredominanteCm);
        Assert.NotNull(m.TrechoMaximo!.Meio);
    }
}
