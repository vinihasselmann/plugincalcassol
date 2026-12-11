using Cassol.Dimensionamento.Core.Pilares;
using Cassol.Dimensionamento.Core.Pilares.Cargas;
using Cassol.Dimensionamento.Core.Pilares.Leitura;
using Xunit;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>PI4c (docs/21, RP5 = opção A, usuário 2026-12-11) — a REV.09 do pilar montada do modelo.</summary>
public class CargasRev09Tests
{
    [Fact]
    public void Lp_do_modelo_na_tabela_da_REV09()
    {
        Assert.Equal("LP 20 ", CargasRev09Modelo.ChaveLp("LP20"));      // com o espaço final do catálogo (SP4)
        Assert.Equal("LP 26,5", CargasRev09Modelo.ChaveLp("LP26,5"));
        Assert.Equal("LP 15", CargasRev09Modelo.ChaveLp("LP15"));
        Assert.Null(CargasRev09Modelo.ChaveLp("LP99"));
    }

    [Fact]
    public void Recorte_do_contorno_pelo_retangulo()
    {
        var plano = new PlanoCorte(0, 0, 1, 0);
        var quadrado = new List<(double, double)> { (0, 0), (1000, 0), (1000, 1000), (0, 1000) };
        Assert.Equal(100.0, CargasRev09Modelo.AreaRecortada(quadrado, plano, (-500, 1500, -500, 1500)), 9);
        Assert.Equal(25.0, CargasRev09Modelo.AreaRecortada(quadrado, plano, (500, 1500, -500, 500)), 9);
        Assert.Equal(0.0, CargasRev09Modelo.AreaRecortada(quadrado, plano, (2000, 3000, 0, 100)), 9);
        // corte na direção Y: s = y, n = −x
        var py = new PlanoCorte(0, 0, 0, 1);
        Assert.Equal(25.0, CargasRev09Modelo.AreaRecortada(quadrado, py, (0, 500, -500, 0)), 9);
    }

    [Fact]
    public void Entradas_do_P1_da_30360_dao_a_REV09()
    {
        // P1 da REV.09 da 30.360 (referencias/obra-30360) sem o arrimo: 40x60, 13,30 m, TEL MET + TER MET 53,43 m², LP20 CP5
        // SC500 53,43 m², viga 0,25 m² × 11,25 m × 2 + 37,66 → H2 = 92,44435 − 3,6225, H3 = 28,05075
        var c = new CargasRev09
        {
            Cobertura = new CoberturaEntrada { Considerar = true, AreaM2 = 53.43, Utilidades = { new ItemCarga { Nome = "utilidades", KgfM2 = 80 } } },
            Lajes = { new LajeEntrada { Lp = "LP 20 ", CapaCm = 5, Sc = 500, AreaM2 = 53.43 } },
            Vigas = { new VigaEntrada { SecaoM2 = 0.25, CompM = 11.25, Repeticao = 2, ReacaoTf = 37.66 } },
        };
        var pp = new PilarNoPortico
        {
            Pilar = new PilarModelo(1, "CASSOL-PREO-Pilar-R", "t", "P02", 0, 0, 0, 40, 60, 1, 0, null, null, 1330),
            AlturaLivreCm = 1330,
        };
        var f = CargasRev09Modelo.Calcular(c, pp, OtimizadorPilar.Secao(40, 60));
        Assert.Equal(7.98, f.PesoProprio, 9);
        Assert.Equal(92.44435 - 3.6225, f.Permanente, 9);
        Assert.Equal(28.05075, f.Acidental, 9);
        Assert.Equal((92.44435 - 3.6225 + 28.05075) * 1.1, f.FzMax, 9);
        Assert.Equal(92.44435 - 3.6225 - 53.43 * 0.08, f.FzMin, 9);

        // utilidades em itens (fiação + sprinkler + forro) = a soma
        var c2 = c.Copia();
        c2.Cobertura.Utilidades = new() { new() { Nome = "fiação", KgfM2 = 30 }, new() { Nome = "sprinkler", KgfM2 = 35 }, new() { Nome = "forro", KgfM2 = 15 } };
        Assert.Equal(f.FzMax, CargasRev09Modelo.Calcular(c2, pp, OtimizadorPilar.Secao(40, 60)).FzMax, 9);

        // cobertura desmarcada: sai a carga, a sucção da área continua no Fz mín
        var c3 = c.Copia();
        c3.Cobertura.Considerar = false;
        c3.AreaSuccaoM2 = 53.43;
        var f3 = CargasRev09Modelo.Calcular(c3, pp, OtimizadorPilar.Secao(40, 60));
        Assert.Equal(92.44435 - 3.6225 - 5.61015, f3.Permanente, 9);
        Assert.Equal(f3.Permanente - 53.43 * 0.08, f3.FzMin, 9);
    }

    private static PilarModelo P(long id, double x, double y, double comp = 1400) =>
        new(id, "CASSOL-PREO-Pilar-R", "t", "P01", x, y, 0, 40, 40, 1, 0, null, null, comp);

    [Fact]
    public void Montar_pelo_modelo_cobertura_lajes_e_vigas()
    {
        // linha y = 0 com pilares a cada 10 m (x 0…3000); pórticos vizinhos a ±8 m (y = ±800); mezanino em x 0…1000 a 6 m
        var todos = new List<PilarModelo>();
        foreach (var y in new[] { -800.0, 0, 800 })
            foreach (var x in new[] { 0.0, 1000, 2000, 3000 }) todos.Add(P(todos.Count + 1, x, y));
        var plano = new PlanoCorte(-100, 0, 1, 0);
        var viga = new VigaModelo(99, "CASSOL-PREO-Viga-L", "t", "V01", 40, 1000, 20, 580, 1000, 780, 580, 0.25, 8.0);
        var l = LeitorPortico.Ler(plano, todos, new[] { viga });
        int k = l.Pilares.FindIndex(p => p.Pilar.X == 1000);
        var laje = new LajeModelo(50, "LP20", "LA01", "LP20", 5, 500, 600,
            new List<(double, double)> { (0, -800), (1000, -800), (1000, 800), (0, 800) });
        var c = CargasRev09Modelo.Montar(l, k, todos, new[] { laje },
            id => id == 99 ? new VigaRev09("L V01", 0.25, 8.0, 30.0) : null, new CoberturaPilares());

        // cobertura: chega ao topo, viga só a 5,8 m → considerada; área 10 × 8 = 80 m²
        Assert.True(c.Cobertura.Considerar);
        Assert.Equal(80.0, c.Cobertura.AreaM2, 6);
        Assert.Equal(80.0, c.AreaSuccaoM2, 6);
        // laje: retângulo x 500…1500 × y −400…400 recortado pelo piso (x ≤ 1000) = 5 × 8 = 40 m²
        var lj = Assert.Single(c.Lajes);
        Assert.Equal("LP 20 ", lj.Lp);
        Assert.Equal(40.0, lj.AreaM2, 6);
        Assert.Equal(500, lj.Sc);
        var v = Assert.Single(c.Vigas);
        Assert.Equal(30.0, v.ReacaoTf);
        Assert.Equal(0.25, v.SecaoM2);

        // round trip (gravado no projeto)
        var j = CargasRev09.DeJson(c.ParaJson())!;
        Assert.Equal(c.Lajes[0].AreaM2, j.Lajes[0].AreaM2);
        Assert.Equal(c.Cobertura.Utilidades[0].KgfM2, j.Cobertura.Utilidades[0].KgfM2);
    }

    [Fact]
    public void Vsd_e_a_maior_reacao_de_calculo()
    {
        var cen = new List<Cassol.Dimensionamento.Core.Vigas.Apoios.CargasViga>
        {
            new(1.0, 2.0, 1.0, 10.0, Array.Empty<(double, double, double, double)>()),
            new(1.0, 2.0, 2.0, 10.0, new List<(double, double, double, double)> { (2.0, 0, 0, 5.0) }),
        };
        // 2º cenário, ponta inicial: g1 5, g2 10, q 10 + 5·0,8 = 14 → 1,3·5 + 1,4·24 = 40,1
        Assert.Equal(40.1, CargasRev09Modelo.Vsd(cen), 9);
    }
}
