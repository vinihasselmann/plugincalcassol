using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Cassol.Dimensionamento.Core.Vigas.VPI;
using Cassol.Dimensionamento.Core.Vigas.VPT;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>M2 (2026-12-03) — cargas pontuais nas vigas T e I (extensão nossa): paridade com
/// tests/golden/pontuais_ti.json (motor Python, todas as saídas, e otimizador) — tolerância 1e-9.</summary>
[Collection(ColecaoPesadosR.Nome)]   // pesado (faixa RI2 −10…+10, 2026-12-09): sem disputar CPU com o teste de tempo da L
public class PontuaisTITests
{
    private static readonly JsonObject G = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "golden", "pontuais_ti.json")))!.AsObject();
    private static readonly JsonSerializerOptions Op = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
    private static readonly Regex Celula = new(@"^[A-Z]{1,2}\d+$|^PONT_R[ED]$", RegexOptions.Compiled);

    public static IEnumerable<object[]> Idx(string k) => Enumerable.Range(0, G[k]!.AsArray().Count).Select(i => new object[] { i });
    public static IEnumerable<object[]> IdxMotorT() => Idx("motor_t");
    public static IEnumerable<object[]> IdxMotorI() => Idx("motor_i");

    private static void Comparar(JsonObject esperado, IReadOnlyDictionary<string, double> cel, IReadOnlyDictionary<string, string> txt,
                                 IReadOnlyDictionary<string, bool> checks, string rot)
    {
        int n = 0;
        foreach (var (k, no) in esperado)
        {
            if (!Celula.IsMatch(k) || no is null) continue;
            var el = no.GetValue<JsonElement>();
            if (el.ValueKind == JsonValueKind.String) { Assert.Equal(el.GetString(), txt[k]); continue; }
            double v = el.GetDouble();
            Assert.True(cel.TryGetValue(k, out var a), $"{rot}: célula {k} ausente");
            Assert.True(GoldenVPI.Proximo(a, v), $"{rot} {k}: C# {a:R} × {v:R}");
            n++;
        }
        Assert.True(n > 200);
        Assert.True(cel.ContainsKey("PONT_RE"));
        foreach (var (k, v) in esperado["checks"]!.AsObject()) Assert.Equal(v!.GetValue<bool>(), checks[k]);
    }

    [Theory]
    [MemberData(nameof(IdxMotorT))]
    public void Motor_T_com_pontuais_igual_ao_python(int i)
    {
        var g = G["motor_t"]![i]!;
        var e = g["entrada"].Deserialize<EntradaVPT>(Op)!;
        Assert.Contains(e.Pontuais, p => p.Ativa);
        var r = MotorVPT.Calcular(e, completo: true);
        Comparar(g["motor"]!.AsObject(), r.Celulas!, r.Textos, r.Checks, $"T {i}");
    }

    [Theory]
    [MemberData(nameof(IdxMotorI))]
    public void Motor_I_com_pontuais_igual_ao_python(int i)
    {
        var g = G["motor_i"]![i]!;
        var e = g["entrada"].Deserialize<EntradaVPI>(Op)!;
        Assert.Contains(e.Pontuais, p => p.Ativa);
        var r = MotorVPI.Calcular(e, completo: true);
        Comparar(g["motor"]!.AsObject(), r.Celulas!, r.Textos, r.Checks, $"I {i}");
    }

    private static void Otim(JsonNode g, bool passou, string modo, string? secao, string msg, IEnumerable<string> testadas,
                             int[]? cord, int[]? barras, double[]? phis, Dictionary<string, double>? calc)
    {
        Assert.Equal(g["passou"]!.GetValue<bool>(), passou);
        Assert.Equal(g["modo"]!.GetValue<string>(), modo);
        Assert.Equal(g["secao"]?.GetValue<string>(), secao);
        Assert.Equal(g["mensagem"]!.GetValue<string>(), msg);
        Assert.Equal(g["secoes_testadas"]!.AsArray().Select(x => x!.GetValue<string>()), testadas);
        if (g["layout"] is JsonObject lay)
        {
            Assert.Equal(lay["cord"]!.AsArray().Select(x => x!.GetValue<int>()), cord!);
            Assert.Equal(lay["barras"]!.AsArray().Select(x => x!.GetValue<int>()), barras!);
            Assert.Equal(lay["phi_barras"]!.AsArray().Select(x => x!.GetValue<double>()), phis!);
            foreach (var (k, v) in g["calc"]!.AsObject())
                Assert.True(GoldenVPI.Proximo(calc![k], v!.GetValue<double>()), $"{k}: {calc[k]:R} × {v}");
        }
    }

    [Fact]
    public void Otimizador_T_com_pontuais_igual_ao_python()
    {
        foreach (var g in G["otimizador_t"]!.AsArray())
        {
            var r = OtimizadorVPT.Dimensionar(g!["entrada"].Deserialize<EntradaVPT>(Op)!);
            var c = r.Calc;
            Otim(g, r.Passou, r.Modo, r.Secao?.Nome, r.Mensagem, r.SecoesTestadas, r.Layout?.Cord, r.Layout?.Barras, r.Layout?.PhiBarras,
                 c is null ? null : new() { ["Msd"] = c.Msd, ["MRU"] = c.MRU, ["Vsd"] = c.Vsd, ["VRd2"] = c.VRd2, ["TX_passiva"] = c.TxPassiva, ["TX_prot"] = c.TxProt });
        }
    }

    [Fact]
    public void Otimizador_I_com_pontuais_igual_ao_python()
    {
        foreach (var g in G["otimizador_i"]!.AsArray())
        {
            var r = OtimizadorVPI.Dimensionar(g!["entrada"].Deserialize<EntradaVPI>(Op)!);
            var c = r.Calc;
            Otim(g, r.Passou, r.Modo, r.Secao?.Nome, r.Mensagem, r.SecoesTestadas, r.Layout?.Cord, r.Layout?.Barras, r.Layout?.PhiBarras,
                 c is null ? null : new() { ["Msd"] = c.Msd, ["MRU"] = c.MRU, ["Vsd"] = c.Vsd, ["VRd2"] = c.VRd2, ["TX_passiva"] = c.TxPassiva, ["TX_prot"] = c.TxProt });
        }
    }

    [Fact]
    public void Carga_no_meio_do_vao_T_e_I()
    {
        var eT = new EntradaVPT();
        var rT0 = MotorVPT.Calcular(eT);
        var rT = MotorVPT.Calcular(eT with { Pontuais = new[] { new CargaPontualT(eT.Vao / 2, 2, 1, 3), new CargaPontualT() } });
        double Pd = 1.3 * 2 + 1.4 * (1 + 3);
        Assert.True(GoldenVPI.Proximo(rT.Msd - rT0.Msd, Pd * eT.Vao / 4));
        Assert.True(GoldenVPI.Proximo(rT.Vsd - rT0.Vsd, Pd / 2));
        var eI = new EntradaVPI();
        var rI0 = MotorVPI.Calcular(eI);
        var rI = MotorVPI.Calcular(eI with { Pontuais = new[] { new CargaPontualI(eI.Vao / 2, 2, 1, 3), new CargaPontualI() } });
        Assert.True(GoldenVPI.Proximo(rI.Msd - rI0.Msd, Pd * eI.Vao / 4));
        Assert.True(GoldenVPI.Proximo(rI.Vsd - rI0.Vsd, Pd / 2));
    }
}
