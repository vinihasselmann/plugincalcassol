using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.Pilares;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>Porte C# da REV.09 × Excel (tests/golden/pilar_levantamento_casos.json, 40 casos — PI3).</summary>
public class LevantamentoPilarTests
{
    private static readonly JsonArray Casos = JsonNode.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "golden", "pilar_levantamento_casos.json")))!.AsArray();

    public static IEnumerable<object[]> Indices() => Enumerable.Range(0, Casos.Count).Select(i => new object[] { i });

    private static object? V(JsonNode? n) => BasesPilares.Valor(n);

    private static object?[] Lista(JsonNode? n) => n!.AsArray().Select(V).ToArray();

    internal static (EntradaPilar, ObraPilares) Entradas(JsonNode c)
    {
        var o = c["obra"]!;
        var obra = new ObraPilares
        {
            Utilidades = (double)o["utilidades"]!, Acidental = (double)o["acidental"]!, VaoTercas = (double)o["vao_tercas"]!,
            TipoTelha = (string)o["tipo_telha"]!,
            Lajes = o["lajes"]!.AsArray().Select(l => new LajeObra
            {
                Numero = V(l!["numero"]), Lp = V(l["lp"]), Cp = V(l["cp"]), Sobrecarga = V(l["sobrecarga"]),
            }).ToList(),
            Vigas = o["vigas"]!.AsArray().Select(v => (V(v![0]), V(v[1]))).ToList(),
            Arrimos = o["arrimos"]!.AsArray().Select(a => new ArrimoObra
            {
                Numero = V(a!["numero"]), Lp = V(a["lp"]), SecaoPm = V(a["secao_pm"]),
            }).ToList(),
        };
        var p = c["pilar"]!;
        var e = new EntradaPilar
        {
            Numero = V(p["numero"]), Secao = V(p["secao"]), Altura = V(p["altura"]), TipoCob = V(p["tipo_cob"]),
            AreaCob = V(p["area_cob"]), Condutor150 = V(p["condutor150"]), Condutor200 = V(p["condutor200"]),
            Condutor250 = V(p["condutor250"]), AlpendreArea = V(p["alpendre_area"]), AlpendreUtil = V(p["alpendre_util"]),
            Lajes = p["lajes"]!.AsArray().Select(x => (V(x![0]), V(x[1]))).ToList(),
            Vigas = p["vigas"]!.AsArray().Select(x => (V(x![0]), V(x[1]), V(x[2]), V(x[3]))).ToList(),
            Arrimos = p["arrimos"]!.AsArray().Select(x => (V(x![0]), V(x[1]))).ToList(),
            Escada = Lista(p["escada"]), Fechamento = Lista(p["fechamento"]),
            AlturaTramo = V(p["altura_tramo"]), MomentoTopo = V(p["momento_topo"]), MomentoBase = V(p["momento_base"]),
            Pcalc = V(p["pcalc"]),
        };
        return (e, obra);
    }

    [Theory]
    [MemberData(nameof(Indices))]
    public void Igual_ao_Excel(int i)
    {
        var c = Casos[i]!;
        var (p, obra) = Entradas(c);
        var m = LevantamentoPilar.Calcular(p, obra);
        foreach (var (k, xv) in c["excel"]!.AsObject())
        {
            double meu = m[k];
            if (xv == null)
            {
                Assert.True(double.IsNaN(meu) || meu == 0.0, $"{k}: {meu} × vazio/#DIV/0!");
                continue;
            }
            double e = xv.GetValue<double>();
            Assert.True(Math.Abs(meu - e) <= Math.Max(1e-12 * Math.Abs(e), 1e-12), $"caso {i}, {k}: {meu:R} × {e:R}");
        }
    }

    [Fact]
    public void P1_da_obra_de_referencia()
    {
        var (p, obra) = Entradas(Casos[0]!);
        var m = LevantamentoPilar.Calcular(p, obra);
        Assert.Equal(157.16404, m.FzMax, 9);
        Assert.Equal(129.3314, m.FzMin, 9);
        Assert.Equal(230, m.Taxa);
    }

    [Theory]
    [InlineData(0.0262, 230)]
    [InlineData(0.0224, 200)]
    [InlineData(0.000625, 30)]
    [InlineData(0.0275, 240)]
    [InlineData(0.0056, 60)]
    public void TaxaCA(double rho, double taxa) => Assert.Equal(taxa, LevantamentoPilar.TaxaCA(rho));

    [Fact]
    public void SumIfs_como_o_Excel()
    {
        var valores = new object?[] { 10.0, 20.0, 40.0, 80.0, 160.0 };
        var crit = new object?[] { 1.0, "1", null, "LP 20 ", "lp 20" };
        Assert.Equal(30, FuncoesExcel.SumIfs(valores, crit, 1.0));
        Assert.Equal(160, FuncoesExcel.SumIfs(valores, crit, "LP 20"));
        Assert.Equal(0, FuncoesExcel.SumIfs(valores, crit, null));
    }
}
