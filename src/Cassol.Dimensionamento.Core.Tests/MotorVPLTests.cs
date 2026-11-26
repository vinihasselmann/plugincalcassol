using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.Vigas.VPL;
using Xunit.Abstractions;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>Porte do motor VP-L: deve reproduzir os golden com tolerância relativa 1e-9.</summary>
public class MotorVPLTests
{
    private static readonly JsonArray Excel = Golden.Carregar("vpl_casos.json");
    private static readonly JsonArray Completo = Golden.Carregar("vpl_motor_completo.json");

    public static IEnumerable<object[]> CasosExcel() => Enumerable.Range(0, Excel.Count).Select(i => new object[] { i });
    public static IEnumerable<object[]> CasosCompletos() => Enumerable.Range(0, Completo.Count).Select(i => new object[] { i });

    /// <summary>Verdade do Excel (40 casos recalculados no LibreOffice): 18 grandezas por caso.</summary>
    [Theory]
    [MemberData(nameof(CasosExcel))]
    public void Motor_igual_ao_Excel(int caso)
    {
        var g = Excel[caso]!;
        var r = MotorVPL.Calcular(Golden.Entrada(g["entrada"]!));
        var celulas = g["excel_celulas"]!.AsObject();
        var erros = new List<string>();
        foreach (var (chave, no) in g["excel"]!.AsObject())
        {
            double esperado = no!.GetValue<double>();
            double atual = chave == "custo" ? r.Custo ?? double.NaN : r[chave];
            if (!Golden.Proximo(atual, esperado))
                erros.Add($"{chave} ({celulas[chave]}): C# {atual:R} × Excel {esperado:R}");
        }
        Assert.True(erros.Count == 0, $"caso {caso}:\n" + string.Join("\n", erros));
    }

    /// <summary>Todas as saídas do motor Python (62 grandezas + checks + domínio + custo).</summary>
    [Theory]
    [MemberData(nameof(CasosCompletos))]
    public void Motor_igual_ao_Python_em_todas_as_grandezas(int caso)
    {
        var g = Completo[caso]!;
        var r = MotorVPL.Calcular(Golden.Entrada(g["entrada"]!));
        var erros = new List<string>();
        foreach (var (chave, no) in g["valores"]!.AsObject())
        {
            if (chave is "custo" or "dominio") continue;
            if (!r.Valores.TryGetValue(chave, out var atual))
            {
                erros.Add($"{chave}: ausente no C#");
                continue;
            }
            double esperado = no!.GetValue<double>();
            if (!Golden.Proximo(atual, esperado))
                erros.Add($"{chave}: C# {atual:R} × Python {esperado:R}");
        }
        Assert.Equal(g["valores"]!.AsObject().Count(kv => kv.Key is not ("custo" or "dominio")), r.Valores.Count);

        var custo = g["custo"]?.GetValue<double>();
        if (custo is null) Assert.Null(r.Custo);
        else if (r.Custo is null || !Golden.Proximo(r.Custo.Value, custo.Value)) erros.Add($"custo: C# {r.Custo} × Python {custo}");

        Assert.Equal(g["dominio"]?.GetValue<int>(), r.Dominio);
        foreach (var (chave, no) in g["checks"]!.AsObject())
            if (r.Checks[chave] != no!.GetValue<bool>()) erros.Add($"check {chave}: C# {r.Checks[chave]} × Python {no}");

        Assert.True(erros.Count == 0, $"{g["origem"]}:\n" + string.Join("\n", erros));
    }

    /// <summary>Relatório: maior erro relativo do porte (contra Excel e contra Python).</summary>
    [Fact]
    public void Erro_relativo_maximo_do_porte()
    {
        static double Rel(double a, double e) => Math.Abs(a - e) / Math.Max(Math.Abs(e), 1e-300);
        double maxExcel = 0, maxPython = 0;
        string piorExcel = "", piorPython = "";
        foreach (var g in Excel)
        {
            var r = MotorVPL.Calcular(Golden.Entrada(g!["entrada"]!));
            foreach (var (k, no) in g["excel"]!.AsObject())
            {
                double e = no!.GetValue<double>(), a = k == "custo" ? r.Custo!.Value : r[k];
                if (Math.Abs(e) > 1e-9 && Rel(a, e) > maxExcel) { maxExcel = Rel(a, e); piorExcel = k; }
            }
        }
        foreach (var g in Completo)
        {
            var r = MotorVPL.Calcular(Golden.Entrada(g!["entrada"]!));
            foreach (var (k, no) in g["valores"]!.AsObject())
            {
                if (k is "custo" or "dominio") continue;
                double e = no!.GetValue<double>(), a = r[k];
                if (Math.Abs(e) > 1e-9 && Rel(a, e) > maxPython) { maxPython = Rel(a, e); piorPython = k; }
            }
        }
        _saida.WriteLine($"Erro relativo máximo: Excel {maxExcel:E2} ({piorExcel}); Python {maxPython:E2} ({piorPython})");
        Assert.True(maxExcel <= 1e-9 && maxPython <= 1e-9);
    }

    private readonly ITestOutputHelper _saida;
    public MotorVPLTests(ITestOutputHelper saida) => _saida = saida;

    [Fact]
    public void Padroes_iguais_aos_da_planilha()
    {
        var e = new EntradaVPL();
        Assert.Equal(("II", 9.61, 40.0, 15.0, 70.0, "LP20"), (e.Caa, e.Vao, e.Bw, e.Bf, e.H, e.Laje));
        Assert.Equal(new[] { 6.0, 0, 0 }, e.Cord.Select(c => c.N));
        Assert.Equal(new[] { 8.0, 13, 0 }, e.Barras.Select(b => b.Ys));
    }

    [Fact]
    public void CAA_invalida_lanca_excecao()
    {
        Assert.Throws<ArgumentException>(() => MotorVPL.Calcular(new EntradaVPL { Caa = "V" }));
    }

    [Fact]
    public void Sem_cordoalha_divide_por_zero_como_a_planilha()
    {
        // a planilha exige 0,0001 cordoalha (CORD_ZERO); com 0 o Python lança ZeroDivisionError
        var e = new EntradaVPL { Cord = new[] { new CamadaCord(0, 12.7), new CamadaCord(0, 12.7), new CamadaCord(0, 12.7) } };
        Assert.Throws<DivideByZeroException>(() => MotorVPL.Calcular(e));
        var ok = e with { Cord = new[] { new CamadaCord(TabelasVPL.CordZero, 12.7), new CamadaCord(0, 12.7), new CamadaCord(0, 12.7) } };
        Assert.NotNull(MotorVPL.Calcular(ok));
    }
}
