using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.Pilares;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>Pórtico plano (PI5) × engine/portico.py (tests/golden/portico_casos.json) e soluções fechadas.</summary>
public class PorticoTests
{
    private static readonly JsonArray Casos = JsonNode.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "golden", "portico_casos.json")))!.AsArray();

    public static IEnumerable<object[]> Ids() => Casos.Select(c => new object[] { (string)c!["id"]! });

    private static bool Perto(double a, double e) => Math.Abs(a - e) <= Math.Max(1e-9 * Math.Abs(e), 1e-9);

    private static EntradaPortico Entrada(JsonNode n) => new()
    {
        Pilares = n["pilares"]!.AsArray().Select(p => new PilarPortico((string)p!["nome"]!, (double)p["x"]!, (double)p["altura"]!,
            (double)p["b"]!, (double)p["h"]!, (double)p["y_base"]!, (double)p["carga_topo"]!, (double)p["momento_topo"]!, (double?)p["faixa_vento"])).ToList(),
        FaixaVento = (double)n["faixa_vento"]!, PressaoVento = (double)n["pressao_vento"]!,
        CoefBarlavento = (double)n["coef_barlavento"]!, CoefSotavento = (double)n["coef_sotavento"]!,
        E = (double)n["E"]!, AViga = (double)n["a_viga"]!, IViga = (double)n["i_viga"]!,
        VentoInicio = (bool?)n["vento_inicio"] ?? true, VentoFim = (bool?)n["vento_fim"] ?? true,
    };

    private static void Igual(JsonNode esp, EsforcosPilar m, string ctx)
    {
        Assert.Equal((string)esp["nome"]!, m.Nome);
        Assert.Equal((string)esp["caso"]!, m.Caso);
        Assert.True(Perto(m.N, (double)esp["N"]!), $"{ctx} N {m.N:R}");
        Assert.True(Perto(m.MBase, (double)esp["M_base"]!), $"{ctx} M_base {m.MBase:R}");
        Assert.True(Perto(m.MTopo, (double)esp["M_topo"]!), $"{ctx} M_topo {m.MTopo:R}");
        Assert.True(Perto(m.VBase, (double)esp["V_base"]!), $"{ctx} V_base {m.VBase:R}");
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void Igual_ao_Python(string id)
    {
        var c = Casos.First(x => (string)x!["id"]! == id)!;
        var r = PorticoCassol.Calcular(Entrada(c["entrada"]!));
        Assert.True(Perto(r.QVento.Barlavento, (double)c["q_vento"]![0]!));
        Assert.True(Perto(r.QVento.Sotavento, (double)c["q_vento"]![1]!));
        foreach (var (caso, lista) in c["casos"]!.AsObject())
            for (int k = 0; k < lista!.AsArray().Count; k++) Igual(lista[k]!, r.Casos[caso][k], $"{id} {caso} {k}");
        var pior = c["pior"]!.AsArray();
        for (int k = 0; k < pior.Count; k++) Igual(pior[k]!, r.Pior[k], $"{id} pior {k}");
    }

    [Fact]
    public void Portico_0X_igual_a_planilha()
    {
        var r = PorticoCassol.Calcular(EntradaPortico.Portico0X());
        Assert.Equal(37.47, r.Pior[0].MBase, 2);
        Assert.Equal(22.73, r.Pior[1].MBase, 2);
        Assert.Equal(37.47, Math.Abs(r.Pior[2].MBase), 2);
        Assert.Equal(4.94424, r.QVento.Barlavento, 12);
        Assert.Equal(2.82528, r.QVento.Sotavento, 12);
    }

    [Fact]
    public void Balanco_carga_uniforme()
    {
        double L = 6.0, E = 2e8, A = 0.1, I = 0.002, q = 10.0;
        var nos = new[] { new NoPortico(0, 0, true, true, true), new NoPortico(0, L) };
        var r = SolverPortico.Resolver(nos, new[] { new BarraPortico(0, 1, E, A, I) }, null, new[] { new CargaBarra(0, Qx: q) });
        Assert.Equal(q * L * L / 2, Math.Abs(r.Extremidades[0][2]), 9);
        Assert.Equal(q * Math.Pow(L, 4) / (8 * E * I), r.Deslocamentos[1][0], 12);
    }

    [Fact]
    public void Engastada_com_rotula_igual_a_apoiada()
    {
        double L = 6.0, E = 2e8, A = 0.1, I = 0.002, q = -10.0;
        var nos = new[] { new NoPortico(0, 0, true, true, true), new NoPortico(L, 0, true, true, true) };
        var r = SolverPortico.Resolver(nos, new[] { new BarraPortico(0, 1, E, A, I, RotulaJ: true) }, null,
            new[] { new CargaBarra(0, Qy: q) });
        Assert.Equal(-q * L * L / 8, r.Extremidades[0][2], 9); // anti-horário na barra
        Assert.Equal(0.0, r.Extremidades[0][5], 9);
    }

    [Fact]
    public void Equilibrio_global()
    {
        var e = EntradaPortico.Portico0X();
        e.Pilares[1] = e.Pilares[1] with { CargaTopo = 50.0, MomentoTopo = 3.0 };
        var r = PorticoCassol.Calcular(e);
        double somaV = r.Casos[ResultadoPorticoCassol.VentoIda].Sum(p => p.N);
        Assert.Equal(50.0, somaV, 9); // N_i agindo na barra (para cima) = compressão total
    }
}
