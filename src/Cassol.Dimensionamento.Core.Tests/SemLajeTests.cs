using System.Text.Json;
using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.Vigas.VPI;
using Cassol.Dimensionamento.Core.Vigas.VPI.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPT;
using Cassol.Dimensionamento.Core.Vigas.VPT.Leitura;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>SL4 (docs/19-plano-sem-laje.md): viga sem laje (laje "0") nos portes C# da T e da I — paridade com os goldens do
/// Excel (vpt/vpi_sem_laje_casos.json), do motor Python (vpt/vpi_sem_laje_motor_completo.json) e dos otimizadores
/// (otimizador_vpt/vpi_sem_laje.json); capa simbólica da T (SL-e) e cargas distribuídas da T (SL-c).</summary>
[Collection(ColecaoPesadosR.Nome)]   // otimizadores T/I: sem disputar CPU com o teste de tempo da L
public class SemLajeTests
{
    private static readonly JsonArray TExcel = GoldenVPT.Carregar("vpt_sem_laje_casos.json");
    private static readonly JsonArray TMotor = GoldenVPT.Carregar("vpt_sem_laje_motor_completo.json");
    private static readonly JsonArray IExcel = GoldenVPI.Carregar("vpi_sem_laje_casos.json");
    private static readonly JsonArray IMotor = GoldenVPI.Carregar("vpi_sem_laje_motor_completo.json");
    private static readonly JsonArray TOtim = GoldenVPT.Carregar("otimizador_vpt_sem_laje.json");
    private static readonly JsonArray IOtim = GoldenVPI.Carregar("otimizador_vpi_sem_laje.json");

    private static IEnumerable<object[]> Idx(int n) => Enumerable.Range(0, n).Select(i => new object[] { i });
    public static IEnumerable<object[]> ITExcel() => Idx(TExcel.Count);
    public static IEnumerable<object[]> ITMotor() => Idx(TMotor.Count);
    public static IEnumerable<object[]> IIExcel() => Idx(IExcel.Count);
    public static IEnumerable<object[]> IIMotor() => Idx(IMotor.Count);
    public static IEnumerable<object[]> ITOtim() => Idx(TOtim.Count);
    public static IEnumerable<object[]> IIOtim() => Idx(IOtim.Count);

    /// <summary>Compara células numéricas (1e-9) e textos; informativas (±1 ponto do diagrama) só contra o Excel.</summary>
    private static void Comparar(string origem, int caso, double vao, IReadOnlyDictionary<string, double> celulas,
                                 IReadOnlyDictionary<string, string> textos, JsonObject esperado, HashSet<string> informativas)
    {
        foreach (var (k, no) in esperado)
        {
            if (!GoldenVPT.Celula.IsMatch(k) || no is null) continue;
            var el = no.GetValue<JsonElement>();
            if (el.ValueKind == JsonValueKind.String)
            {
                Assert.True(textos.TryGetValue(k, out var t), $"{origem} caso {caso}: texto {k} ausente");
                Assert.Equal(el.GetString(), t);
                continue;
            }
            double v = el.GetDouble();
            Assert.True(celulas.TryGetValue(k, out var atual), $"{origem} caso {caso}: célula {k} ausente");
            if (origem == "excel" && informativas.Contains(k))
            {
                Assert.True(Math.Abs(atual - v) <= 20 * vao / 100 + 1 + 1e-9, $"{origem} caso {caso} {k}: {atual} × {v}");
                continue;
            }
            Assert.True(GoldenVPT.Proximo(atual, v), $"{origem} caso {caso} {k}: C# {atual:R} × {v:R}");
        }
    }

    // ------------------------------------------------------------------ motores
    [Theory, MemberData(nameof(ITExcel))]
    public void T_sem_laje_igual_ao_excel(int caso)
    {
        var e = GoldenVPT.Entrada(TExcel[caso]!["entrada"]!);
        var r = MotorVPT.Calcular(e, completo: true);
        Comparar("excel", caso, e.Vao, r.Celulas!, r.Textos, TExcel[caso]!["excel"]!.AsObject(), GoldenVPT.Informativas);
    }

    [Theory, MemberData(nameof(ITMotor))]
    public void T_sem_laje_igual_ao_motor_python(int caso)
    {
        var g = TMotor[caso]!;
        var e = GoldenVPT.Entrada(g["entrada"]!);
        var r = MotorVPT.Calcular(e, completo: true);
        var motor = g["motor"]!.AsObject();
        Comparar("motor", caso, e.Vao, r.Celulas!, r.Textos, motor, GoldenVPT.Informativas);
        foreach (var (k, v) in motor["checks"]!.AsObject())
            Assert.Equal(v!.GetValue<bool>(), r.Checks[k]);
    }

    [Theory, MemberData(nameof(IIExcel))]
    public void I_sem_laje_igual_ao_excel(int caso)
    {
        var e = GoldenVPI.Entrada(IExcel[caso]!["entrada"]!);
        var r = MotorVPI.Calcular(e, completo: true);
        Comparar("excel", caso, e.Vao, r.Celulas!, r.Textos, IExcel[caso]!["excel"]!.AsObject(), GoldenVPI.Informativas);
    }

    [Theory, MemberData(nameof(IIMotor))]
    public void I_sem_laje_igual_ao_motor_python(int caso)
    {
        var g = IMotor[caso]!;
        var e = GoldenVPI.Entrada(g["entrada"]!);
        var r = MotorVPI.Calcular(e, completo: true);
        var motor = g["motor"]!.AsObject();
        Comparar("motor", caso, e.Vao, r.Celulas!, r.Textos, motor, GoldenVPI.Informativas);
        foreach (var (k, v) in motor["checks"]!.AsObject())
            Assert.Equal(v!.GetValue<bool>(), r.Checks[k]);
    }

    // ------------------------------------------------------------------ otimizadores
    private static string[] Strings(JsonNode n) => n.AsArray().Select(x => x!.GetValue<string>()).ToArray();

    [Theory, MemberData(nameof(ITOtim))]
    public void Otimizador_T_sem_laje_igual_ao_golden(int caso)
    {
        var g = TOtim[caso]!;
        var res = OtimizadorVPT.Dimensionar(GoldenVPT.Entrada(g["entrada"]!));
        Assert.Equal(g["passou"]!.GetValue<bool>(), res.Passou);
        Assert.Equal(g["modo"]!.GetValue<string>(), res.Modo);
        Assert.Equal(g["secao"]?.GetValue<string>(), res.Secao?.Nome);
        Assert.Equal(g["mensagem"]!.GetValue<string>(), res.Mensagem);
        Assert.Equal(Strings(g["secoes_testadas"]!), res.SecoesTestadas);
        Assert.Equal(Strings(g["avisos"]!), res.Avisos);
        Assert.Equal(g["capa_calculo"]!.GetValue<double>(), res.Entrada!.Capa);
        var lay = g["layout"]!.AsObject();
        Assert.Equal(lay["cord"]!.AsArray().Select(x => x!.GetValue<int>()), res.Layout!.Cord);
        Assert.Equal(lay["barras"]!.AsArray().Select(x => x!.GetValue<int>()), res.Layout.Barras);
        Assert.Equal(lay["phi_barras"]!.AsArray().Select(x => x!.GetValue<double>()), res.Layout.PhiBarras);
        var r = res.Calc!;
        var valores = new Dictionary<string, double>
        {
            ["Msd"] = r.Msd, ["MRU"] = r.MRU, ["Vsd"] = r.Vsd, ["VRd2"] = r.VRd2, ["C228"] = r.C228,
            ["H223"] = r.H223, ["TX_passiva"] = r.TxPassiva, ["TX_prot"] = r.TxProt, ["MRU_Msd"] = r.MruMsd,
        };
        foreach (var (k, v) in g["calc"]!.AsObject())
            Assert.True(GoldenVPT.Proximo(valores[k], v!.GetValue<double>()), $"{k}: {valores[k]:R} × {v}");
    }

    [Theory, MemberData(nameof(IIOtim))]
    public void Otimizador_I_sem_laje_igual_ao_golden(int caso)
    {
        var g = IOtim[caso]!;
        var res = OtimizadorVPI.Dimensionar(GoldenVPI.Entrada(g["entrada"]!));
        Assert.Equal(g["passou"]!.GetValue<bool>(), res.Passou);
        Assert.Equal(g["modo"]!.GetValue<string>(), res.Modo);
        Assert.Equal(g["secao"]?.GetValue<string>(), res.Secao?.Nome);
        Assert.Equal(g["mensagem"]!.GetValue<string>(), res.Mensagem);
        Assert.Equal(Strings(g["secoes_testadas"]!), res.SecoesTestadas);
        Assert.Equal(Strings(g["avisos"]!), res.Avisos);
        Assert.Equal(g["capa_calculo"]!.GetValue<double>(), res.Entrada!.Capa);
        var lay = g["layout"]!.AsObject();
        Assert.Equal(lay["cord"]!.AsArray().Select(x => x!.GetValue<int>()), res.Layout!.Cord);
        Assert.Equal(lay["barras"]!.AsArray().Select(x => x!.GetValue<int>()), res.Layout.Barras);
        Assert.Equal(lay["phi_barras"]!.AsArray().Select(x => x!.GetValue<double>()), res.Layout.PhiBarras);
        var r = res.Calc!;
        var valores = new Dictionary<string, double>
        {
            ["Msd"] = r.Msd, ["MRU"] = r.MRU, ["Vsd"] = r.Vsd, ["VRd2"] = r.VRd2, ["C221"] = r.C221,
            ["TX_passiva"] = r.TxPassiva, ["TX_prot"] = r.TxProt, ["MRU_Msd"] = r.MruMsd,
        };
        foreach (var (k, v) in g["calc"]!.AsObject())
            Assert.True(GoldenVPI.Proximo(valores[k], v!.GetValue<double>()), $"{k}: {valores[k]:R} × {v}");
    }

    // ------------------------------------------------------------------ regras
    private static EntradaVPT TSemLaje(double capa = 5) => new()
    {
        LajeE = "0", VaoLajeE = 0, RevE = 0, AcdE = 0, LajeD = "0", VaoLajeD = 0, RevD = 0, AcdD = 0, Capa = capa,
    };

    [Fact]
    public void Tabelas_tem_a_linha_zero_da_planilha_e_o_combo_tambem()
    {
        Assert.Equal((0.0, 0.0, 0.0), TabelasVPT.Lajes["0"]);
        Assert.Equal((0.0, 0.0, 0.0), TabelasVPI.Lajes["0"]);
        Assert.Equal("0", TabelasVPT.Lajes.Keys.First());
        Assert.Contains("0", EditorEntradasT.ModelosLaje);        // SL5: o combo ganhou o "0" (sem laje)
        Assert.Contains("0", EditorEntradasI.ModelosLaje);
    }

    [Fact]
    public void T_capa_simbolica_so_sem_laje_dos_dois_lados_e_capa_zero()
    {
        Assert.Equal(0.001, TabelasVPT.CapaZero);
        var r = MotorVPT.Calcular(TSemLaje(TabelasVPT.CapaZero), completo: true);
        Assert.True(double.IsFinite(r.Msd) && double.IsFinite(r.C228));
        var res = OtimizadorVPT.Dimensionar(new EntradaVPT
        {
            Vao = 6.0, Bw = 40, H1 = 25, H3 = 10, Capa = 0, LajeE = "LP20", VaoLajeE = 6.0,
            LajeD = "0", VaoLajeD = 0, RevD = 0, AcdD = 0,
        });
        Assert.Equal(0, res.Entrada!.Capa);
        Assert.DoesNotContain(OtimizadorVPT.AvisoCapaZero, res.Avisos);
    }

    [Fact]
    public void T_cargas_distribuidas_mesma_convencao_da_I()
    {
        var b = TSemLaje();
        var r0 = MotorVPT.Calcular(b, completo: true).Celulas!;
        var r = MotorVPT.Calcular(b with { ScG1 = 1.0, ScG2 = 0.5, ScQ = 1.5 }, completo: true).Celulas!;
        Assert.True(GoldenVPT.Proximo(r["C121"], r0["C121"] + 1.0, 1e-15));
        Assert.Equal(r0["C122"], r["C122"]);
        Assert.True(GoldenVPT.Proximo(r["C123"], r0["C123"] + 0.5, 1e-15));
        Assert.True(GoldenVPT.Proximo(r["C125"], r0["C125"] + 1.5, 1e-15));
    }
}
