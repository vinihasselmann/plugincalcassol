using Cassol.Dimensionamento.Core.Memorial;
using Cassol.Dimensionamento.Core.Vigas.Apoios;
using Cassol.Dimensionamento.Core.Vigas.VPI;
using Cassol.Dimensionamento.Core.Vigas.VPL;
using Cassol.Dimensionamento.Core.Vigas.VPR;
using Cassol.Dimensionamento.Core.Vigas.VPT;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>Vigas apoiadas em vigas (2026-12-07, só informativo): detecção geométrica, reação característica, texto e resumo.</summary>
public class ApoiosVigasTests
{
    // R ao longo de x (0 → 900 cm), topo em z = 300, base 225, largura 20
    private static readonly PecaGeo R = new(1, "R", "V02", new P3(0, 0, 300), new P3(900, 0, 300), 20, 225, 300);

    private static PecaGeo L(long id, P3 a, P3 b, double z0 = 235, double z1 = 300) => new(id, "L", "V01", a, b, 40, z0, z1);

    [Fact]
    public void Viga_perpendicular_com_a_ponta_sobre_a_R_e_detectada_com_x_a_partir_do_inicio_da_R()
    {
        var l = L(2, new P3(450, 5, 300), new P3(450, 790, 300));
        var a = Assert.Single(ApoiosVigas.Detectar(new[] { R, l }));
        Assert.Equal((2L, true, 1L), (a.IdApoiada, a.NoInicio, a.IdApoio));
        Assert.Equal(4.5, a.XM, 9);
    }

    [Fact]
    public void Ponta_que_termina_no_fim_do_eixo_da_apoiada_e_detectada_com_NoInicio_false()
    {
        var l = L(2, new P3(300, 790, 300), new P3(300, -8, 300));
        var a = Assert.Single(ApoiosVigas.Detectar(new[] { R, l }));
        Assert.False(a.NoInicio);
        Assert.Equal(3.0, a.XM, 9);
    }

    [Theory]
    [InlineData(10, 0, 300)]     // perto do início da R → nó de pilar, não carga
    [InlineData(890, 0, 300)]    // perto do fim
    [InlineData(450, 60, 300)]   // longe do eixo (> 10 + 30 cm)
    [InlineData(450, 0, 650)]    // em outra cota
    public void Fora_das_tolerancias_nao_e_apoio(double x, double y, double z)
    {
        var l = L(2, new P3(x, y, z), new P3(x, 800, z), z - 65, z);
        Assert.Empty(ApoiosVigas.Detectar(new[] { R, l }));
    }

    [Fact]
    public void Viga_paralela_em_continuacao_nao_e_apoio()
    {
        var r2 = R with { Id = 3, Inicio = new P3(900, 0, 300), Fim = new P3(1800, 0, 300) };
        Assert.Empty(ApoiosVigas.Detectar(new[] { R, r2 }));
    }

    [Fact]
    public void Reacao_distribuida_e_pontuais_por_extremidade()
    {
        var c = new CargasViga(1, 0.5, 2, 8, new[] { (2.0, 2.0, 0.0, 1.0) });
        var ini = ApoiosVigas.ReacaoNoApoio(c, true);
        var fim = ApoiosVigas.ReacaoNoApoio(c, false);
        Assert.Equal(4 + 2 * 6.0 / 8, ini.G1, 12);
        Assert.Equal(2, ini.G2, 12);
        Assert.Equal(8 + 1 * 6.0 / 8, ini.Q, 12);
        Assert.Equal(4 + 2 * 2.0 / 8, fim.G1, 12);
        Assert.Equal(8 + 1 * 2.0 / 8, fim.Q, 12);
    }

    // Sem pontuais e sem engaste, 1,3·G1 + 1,4·(G2 + Q) da reação = Vsd do motor: confere o mapeamento das células de carga.
    [Fact]
    public void L_reacao_de_calculo_igual_ao_Vsd_do_motor()
    {
        var e = new EntradaVPL();
        Assert.Equal(MotorVPL.Calcular(e).Vsd, ApoiosVigas.ReacaoNoApoio(ApoiosVigas.Cargas(e), true).Calculo, 9);
    }

    [Fact]
    public void R_reacao_de_calculo_igual_ao_Vsd_do_motor()
    {
        var e = new EntradaVPR { Capa = 5 };
        Assert.Equal(MotorVPR.Calcular(e).Vsd, ApoiosVigas.ReacaoNoApoio(ApoiosVigas.Cargas(e), true).Calculo, 9);
    }

    [Fact]
    public void T_reacao_de_calculo_igual_ao_Vsd_do_motor()
    {
        var e = new EntradaVPT();
        Assert.Equal(0, e.EngE + e.EngD);
        Assert.Equal(MotorVPT.Calcular(e).Vsd, ApoiosVigas.ReacaoNoApoio(ApoiosVigas.Cargas(e), true).Calculo, 9);
    }

    [Fact]
    public void I_reacao_de_calculo_igual_ao_Vsd_do_motor()
    {
        var e = new EntradaVPI();
        Assert.Equal(0, e.EngE + e.EngD);
        Assert.Equal(MotorVPI.Calcular(e).Vsd, ApoiosVigas.ReacaoNoApoio(ApoiosVigas.Cargas(e), true).Calculo, 9);
    }

    [Fact]
    public void Texto_por_marca_de_apoio_com_contagem_de_pecas()
    {
        var r2 = R with { Id = 5 };   // 2ª peça da marca V02 (mesma posição só para o teste)
        var l = L(2, new P3(450, 5, 300), new P3(450, 790, 300));
        var cargas = new CargasViga(1, 0.5, 2, 8, Array.Empty<(double, double, double, double)>());
        var obra = new ApoiosObra(new[]
        {
            new MarcaApoios("R", "V02", new long[] { 1, 5, 6 }, Array.Empty<CargasViga>()),
            new MarcaApoios("L", "V01", new long[] { 2 }, new[] { cargas, cargas with { Q = 3 } }),   // pior cenário: Q = 3
        }, ApoiosVigas.Detectar(new[] { R, r2, l }));
        var linha = Assert.Single(obra.Linhas("R", "V02"));
        Assert.Equal("V01: X=4,50 m; G1=4,00 tf; G2=2,00 tf; Q=12,00 tf — 1 de 3 peças", linha);
        Assert.Empty(obra.Linhas("L", "V01"));
        // cargas finais (seção dimensionada) substituem as da leitura
        var fin = obra.Linhas("R", "V02", (t, m) => t == "L" && m == "V01" ? new[] { cargas } : null);
        Assert.StartsWith("V01: X=4,50 m; G1=4,00 tf; G2=2,00 tf; Q=8,00 tf", Assert.Single(fin));
    }

    [Fact]
    public void Resumo_tem_coluna_de_vigas_apoiadas()
    {
        var info = new InfoMemorial { Marca = "V02", VigasApoiadas = new[] { "V01: X=4,50 m; G1=1,00 tf; G2=2,00 tf; Q=3,00 tf", "V07: X=2,00 m; G1=…" } };
        var x = Memoriais.Resumo("obra", new[] { new Memoriais.LinhaResumo(TipologiaMemorial.R, info, "V02 - R.xlsx") }, "1", DateTime.Now);
        using var p = PlanilhaXlsx.Abrir(x);
        Assert.StartsWith("Vigas apoiadas", p.Ler("Resumo", "N1"));
        Assert.Equal("V01: X=4,50 m; G1=1,00 tf; G2=2,00 tf; Q=3,00 tf | V07: X=2,00 m; G1=…", p.Ler("Resumo", "N2"));
    }
}
