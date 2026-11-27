using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Cassol.Dimensionamento.Core.Vigas.VPT;
using Xunit.Abstractions;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>Leitura dos golden da VP-T (separado do Golden.cs da VP-L).</summary>
internal static class GoldenVPT
{
    private static readonly JsonSerializerOptions Opcoes = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    public static JsonArray Carregar(string arquivo) =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "golden", arquivo)))!.AsArray();

    public static EntradaVPT Entrada(JsonNode no) =>
        no.Deserialize<EntradaVPT>(Opcoes) ?? throw new InvalidOperationException("entrada nula");

    public static bool Proximo(double atual, double esperado, double rel = 1e-9, double abs = 1e-9) =>
        Math.Abs(atual - esperado) <= Math.Max(rel * Math.Abs(esperado), abs);

    public static readonly Regex Celula = new(@"^[A-Z]{1,2}\d+$", RegexOptions.Compiled);

    /// <summary>DT118/H47 (informativos): ±1 ponto do diagrama (docs/02-planilha-VPT.md §Motor e validação).</summary>
    public static readonly HashSet<string> Informativas = new() { "DT118", "H47" };
}

/// <summary>Porte do motor VP-T: paridade com tests/golden/vpt_motor_completo.json (motor Python) e
/// vpt_casos.json (Excel 16), tolerância relativa 1e-9 (CLAUDE.md).</summary>
public class MotorVPTTests
{
    private static readonly JsonArray Completo = GoldenVPT.Carregar("vpt_motor_completo.json");
    private static readonly JsonArray Excel = GoldenVPT.Carregar("vpt_casos.json");
    private readonly ITestOutputHelper _saida;
    public MotorVPTTests(ITestOutputHelper saida) => _saida = saida;

    public static IEnumerable<object[]> Indices(int n) => Enumerable.Range(0, n).Select(i => new object[] { i });
    public static IEnumerable<object[]> IndicesCompleto() => Indices(Completo.Count);
    public static IEnumerable<object[]> IndicesExcel() => Indices(Excel.Count);

    private static void Comparar(string origem, int caso, EntradaVPT e, ResultadoVPT r, JsonObject esperado, ref double pior)
    {
        foreach (var (k, no) in esperado)
        {
            if (!GoldenVPT.Celula.IsMatch(k) || no is null) continue;
            var el = no.GetValue<JsonElement>();
            if (el.ValueKind == JsonValueKind.String)
            {
                Assert.True(r.Textos.TryGetValue(k, out var t), $"{origem} caso {caso}: texto {k} ausente");
                Assert.Equal(el.GetString(), t);
                continue;
            }
            double v = el.GetDouble();
            Assert.True(r.Celulas!.TryGetValue(k, out var atual), $"{origem} caso {caso}: célula {k} ausente");
            if (GoldenVPT.Informativas.Contains(k))
            {
                Assert.True(Math.Abs(atual - v) <= 20 * e.Vao / 100 + 1 + 1e-9, $"{origem} caso {caso} {k}: {atual} × {v}");
                continue;
            }
            Assert.True(GoldenVPT.Proximo(atual, v), $"{origem} caso {caso} {k}: C# {atual:R} × {v:R}");
            if (Math.Abs(v) > 1e-6) pior = Math.Max(pior, Math.Abs(atual - v) / Math.Abs(v));
        }
    }

    [Theory]
    [MemberData(nameof(IndicesCompleto))]
    public void Motor_igual_ao_motor_python(int caso)
    {
        var g = Completo[caso]!;
        var e = GoldenVPT.Entrada(g["entrada"]!);
        var r = MotorVPT.Calcular(e, completo: true);
        double pior = 0;
        var motor = g["motor"]!.AsObject();
        Comparar("motor", caso, e, r, motor, ref pior);
        foreach (var (k, v) in motor["checks"]!.AsObject())
            Assert.Equal(v!.GetValue<bool>(), r.Checks[k]);
        _saida.WriteLine($"caso {caso}: maior erro relativo × Python {pior:E2}");
    }

    [Theory]
    [MemberData(nameof(IndicesExcel))]
    public void Motor_igual_ao_excel(int caso)
    {
        var g = Excel[caso]!;
        var e = GoldenVPT.Entrada(g["entrada"]!);
        var r = MotorVPT.Calcular(e, completo: true);
        double pior = 0;
        Comparar("excel", caso, e, r, g["excel"]!.AsObject(), ref pior);
        _saida.WriteLine($"caso {caso}: maior erro relativo × Excel {pior:E2}");
    }

    [Fact]
    public void Exemplo_da_planilha()
    {
        var r = MotorVPT.Calcular(new EntradaVPT(), completo: true);
        Assert.Equal(82, r.H);
        Assert.Equal(50, r.Hv);
        Assert.True(GoldenVPT.Proximo(r.Msd, 135.844629375, 1e-12));
        Assert.True(GoldenVPT.Proximo(r.MRU, 135.75979568826094, 1e-12));
        Assert.True(GoldenVPT.Proximo(r.TxPassiva, 114.9832891896596, 1e-12));
        Assert.True(GoldenVPT.Proximo(r.TxProt, 24.88435714285714, 1e-12));
        Assert.Equal(235, r.Celulas!["H47"]);
        Assert.Equal("Redimensionar", r.Textos["B310"]);
        Assert.False(r.Checks["elu_flexao"]);
        Assert.Equal(0, new EntradaVPT().Cord[2].N);   // modelo da planilha: camada 3 vazia
    }

    [Fact]
    public void Regra_do_excel_na_subtracao()
    {
        double a = 163.23639696000018;
        double Mais(double x, long k) => BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(x) + k);
        Assert.Equal(0.0, MotorVPT.SubExcel(a, Mais(a, 7)));
        Assert.NotEqual(0.0, MotorVPT.SubExcel(a, Mais(a, 8)));
        Assert.Equal(2.0, MotorVPT.SubExcel(5.0, 3.0));
    }

    [Fact]
    public void LP265_da_viga_T_usa_370()
    {
        Assert.Equal((370.0, 27.0, 14.0), TabelasVPT.Lajes["LP26,5"]);
    }
}
