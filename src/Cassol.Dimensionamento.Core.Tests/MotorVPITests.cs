using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Cassol.Dimensionamento.Core.Vigas.VPI;
using Xunit.Abstractions;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>Leitura dos golden da VP-I (separado dos da VP-L e VP-T).</summary>
internal static class GoldenVPI
{
    private static readonly JsonSerializerOptions Opcoes = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    public static JsonArray Carregar(string arquivo) =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "golden", arquivo)))!.AsArray();

    public static EntradaVPI Entrada(JsonNode no) =>
        no.Deserialize<EntradaVPI>(Opcoes) ?? throw new InvalidOperationException("entrada nula");

    public static bool Proximo(double atual, double esperado, double rel = 1e-9, double abs = 1e-9) =>
        Math.Abs(atual - esperado) <= Math.Max(rel * Math.Abs(esperado), abs);

    public static readonly Regex Celula = new(@"^[A-Z]{1,2}\d+$", RegexOptions.Compiled);

    /// <summary>DT109/H52/H51 (informativos): ±1 ponto do diagrama, como DT118/H47 na T.</summary>
    public static readonly HashSet<string> Informativas = new() { "DT109", "H52", "H51" };
}

/// <summary>Porte do motor VP-I: paridade com tests/golden/vpi_motor_completo.json (motor Python) e
/// vpi_casos.json (Excel 16), tolerância relativa 1e-9 (CLAUDE.md).</summary>
public class MotorVPITests
{
    private static readonly JsonArray Completo = GoldenVPI.Carregar("vpi_motor_completo.json");
    private static readonly JsonArray Excel = GoldenVPI.Carregar("vpi_casos.json");
    private readonly ITestOutputHelper _saida;
    public MotorVPITests(ITestOutputHelper saida) => _saida = saida;

    public static IEnumerable<object[]> Indices(int n) => Enumerable.Range(0, n).Select(i => new object[] { i });
    public static IEnumerable<object[]> IndicesCompleto() => Indices(Completo.Count);
    public static IEnumerable<object[]> IndicesExcel() => Indices(Excel.Count);

    private static int Comparar(string origem, int caso, ResultadoVPI r, JsonObject esperado, ref double pior, double vao)
    {
        int n = 0;
        foreach (var (k, no) in esperado)
        {
            if (!GoldenVPI.Celula.IsMatch(k) || no is null) continue;
            var el = no.GetValue<JsonElement>();
            n++;
            if (el.ValueKind == JsonValueKind.String)
            {
                Assert.True(r.Textos.TryGetValue(k, out var t), $"{origem} caso {caso}: texto {k} ausente");
                Assert.Equal(el.GetString(), t);
                continue;
            }
            double v = el.GetDouble();
            Assert.True(r.Celulas!.TryGetValue(k, out var atual), $"{origem} caso {caso}: célula {k} ausente");
            if (GoldenVPI.Informativas.Contains(k) && origem == "excel")
            {
                Assert.True(Math.Abs(atual - v) <= 20 * vao / 100 + 1 + 1e-9, $"{origem} caso {caso} {k}: {atual} × {v}");
                continue;
            }
            Assert.True(GoldenVPI.Proximo(atual, v), $"{origem} caso {caso} {k}: C# {atual:R} × {v:R}");
            if (Math.Abs(v) > 1e-6) pior = Math.Max(pior, Math.Abs(atual - v) / Math.Abs(v));
        }
        return n;
    }

    [Theory]
    [MemberData(nameof(IndicesCompleto))]
    public void Motor_igual_ao_motor_python(int caso)
    {
        var g = Completo[caso]!;
        var e = GoldenVPI.Entrada(g["entrada"]!);
        var r = MotorVPI.Calcular(e, completo: true);
        double pior = 0;
        var motor = g["motor"]!.AsObject();
        int n = Comparar("motor", caso, r, motor, ref pior, e.Vao);
        Assert.True(n > 240);
        foreach (var (k, v) in motor["checks"]!.AsObject())
            Assert.Equal(v!.GetValue<bool>(), r.Checks[k]);
        _saida.WriteLine($"caso {caso}: {n} células, maior erro relativo × Python {pior:E2}");
    }

    [Theory]
    [MemberData(nameof(IndicesExcel))]
    public void Motor_igual_ao_excel(int caso)
    {
        var g = Excel[caso]!;
        var e = GoldenVPI.Entrada(g["entrada"]!);
        var r = MotorVPI.Calcular(e, completo: true);
        double pior = 0;
        Comparar("excel", caso, r, g["excel"]!.AsObject(), ref pior, e.Vao);
        _saida.WriteLine($"caso {caso}: maior erro relativo × Excel {pior:E2}");
    }

    [Fact]
    public void Viga01_caso_real()
    {
        var r = MotorVPI.Calcular(new EntradaVPI(), completo: true);
        Assert.Equal(120, r.H);
        Assert.Equal(90, r.Hv);
        Assert.Equal(2640, r.Ac);
        Assert.True(GoldenVPI.Proximo(r.MruMsd, 1.1254963172183152, 1e-12));
        Assert.True(GoldenVPI.Proximo(r.TxPassiva, 141.60094792378857, 1e-12));
        Assert.True(GoldenVPI.Proximo(r.TxProt, 35.54545454545455, 1e-12));
        Assert.True(GoldenVPI.Proximo(r.C221, -18.648568163888307, 1e-12));
        Assert.Equal("Excede", r.Textos["E221"]);
        Assert.EndsWith("domínio II de ruptura", r.Textos["B295"]);
        Assert.Equal(221, r.BCapaMax);                  // H52 do caso real
    }

    [Fact]
    public void Regra_do_excel_na_subtracao()
    {
        double a = 163.23639696000018;
        double Mais(double x, long k) => BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(x) + k);
        Assert.Equal(0.0, MotorVPI.SubExcel(a, Mais(a, 7)));
        Assert.NotEqual(0.0, MotorVPI.SubExcel(a, Mais(a, 8)));
    }

    [Fact]
    public void Catalogo_I_embutido_alimenta_o_motor()
    {
        var cat = OtimizadorVPI.CatalogoI;
        Assert.Equal(38, cat.Count);
        Assert.Equal(new[] { "FORMA 1", "FORMA 3", "FORMA 4", "FORMA 6" }, cat.Select(s => s.Forma).Distinct().OrderBy(x => x));
        foreach (var s in cat)
        {
            var r = MotorVPI.Calcular(new EntradaVPI { Bs = s.Bs, Bw = s.Bw, Ba = s.Ba, H1 = s.H1, H2 = s.H2, H3 = s.H3,
                                                      H4 = s.H4, H5 = s.H5, BCapa = 40 });
            Assert.True(Math.Abs(r.Ac / 1e4 - s.Area) < 1e-4, s.Nome);
            Assert.Equal(s.H, r.Hv);
        }
    }
}
