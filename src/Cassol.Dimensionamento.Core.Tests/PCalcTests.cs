using System.Collections;
using System.Diagnostics;
using System.Reflection;
using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.Pilares.PCalc;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>Porte C# do P-Calc × golden do próprio programa (tests/golden/pcalc_casos.json, PI2a) — tolerância 1e-9.</summary>
public class PCalcTests
{
    private static readonly JsonArray Casos = (JsonNode.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "golden", "pcalc_casos.json")))!["casos"]!).AsArray();

    public static IEnumerable<object[]> Verificacoes() =>
        Casos.Where(c => (string)c!["modo"]! == "verificar").Select(c => new object[] { (string)c!["id"]! });

    public static IEnumerable<object[]> Dimensionamentos() =>
        Casos.Where(c => (string)c!["modo"]! == "dimensionar").Select(c => new object[] { (string)c!["id"]! });

    private static JsonNode Caso(string id) => Casos.First(c => (string)c!["id"]! == id)!;

    internal static DadosPCalc Dados(JsonNode ent)
    {
        var cfg = new ConfigPCalc();
        foreach (var (k, v) in ent["config"]!.AsObject())
        {
            var f = typeof(ConfigPCalc).GetField(k, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
            if (f == null) continue;
            object valor = f.FieldType == typeof(int) ? (object)v!.GetValue<int>()
                : f.FieldType == typeof(double) ? v!.GetValue<double>()
                : f.FieldType == typeof(bool) ? v!.GetValue<bool>()
                : f.FieldType == typeof(double[]) ? v!.AsArray().Select(x => x!.GetValue<double>()).ToArray()
                : f.FieldType == typeof(bool[]) ? v!.AsArray().Select(x => x!.GetValue<bool>()).ToArray()
                : throw new InvalidOperationException(k);
            f.SetValue(cfg, valor);
        }
        var s = ent["secao"]!;
        var sec = new SecaoPCalc
        {
            TipoVinculacao = s["vinculacao"]!.GetValue<int>(), TipoSecao = (string)s["tipoSecao"]!,
            Hx = (double)s["hx"]!, Hy = (double)s["hy"]!, Xm = (double)s["xm"]!, Ym = (double)s["ym"]!,
            Ix = (double)s["ix"]!, Iy = (double)s["iy"]!, L = (double)s["l"]!, AreaAc = (double)s["areaAc"]!,
            LambdaMax = (long)s["lambdaMax"]!, LambdaX = (long)s["lambdaX"]!, LambdaY = (long)s["lambdaY"]!,
        };
        var barras = ent["barras"]?.AsArray().Select(b => b!.AsArray().Select(x => x!.GetValue<double>()).ToArray())
                     ?? Enumerable.Empty<double[]>();
        var esf = ent["esforcos"]!.AsArray().Select(e => e!.AsArray().Select(x => x!.GetValue<double>()).ToArray());
        return new DadosPCalc(cfg, sec, barras, esf);
    }

    internal static void Comparar(JsonNode? esperado, object? atual, string caminho)
    {
        if (esperado == null)
        {
            Assert.True(atual == null, $"{caminho}: esperado null, veio {atual}");
            return;
        }
        if (esperado is JsonArray arr)
        {
            Assert.True(atual is IEnumerable and not string, $"{caminho}: esperado lista, veio {atual}");
            var lista = ((IEnumerable)atual!).Cast<object?>().ToList();
            Assert.True(arr.Count == lista.Count, $"{caminho}: tamanho {lista.Count} × {arr.Count}");
            for (int i = 0; i < arr.Count; i++) Comparar(arr[i], lista[i], $"{caminho}[{i}]");
            return;
        }
        var v = esperado.AsValue();
        if (v.TryGetValue<string>(out var str))
        {
            Assert.True(str == atual as string, $"{caminho}: {atual} × {str}");
            return;
        }
        if (v.TryGetValue<bool>(out var bo))
        {
            Assert.True(atual is bool ab && ab == bo, $"{caminho}: {atual} × {bo}");
            return;
        }
        double e = v.GetValue<double>();
        double a = Convert.ToDouble(atual);
        Assert.True(Math.Abs(a - e) <= Math.Max(1e-9 * Math.Abs(e), 1e-12), $"{caminho}: {a:R} × {e:R}");
    }

    [Theory]
    [MemberData(nameof(Verificacoes))]
    public void Verificacao_igual_ao_PCalc(string id)
    {
        var caso = Caso(id);
        var d = MotorPCalc.Verificar(Dados(caso["entradas"]!));
        var r = d.Resultados;
        var meu = new Dictionary<string, object?>
        {
            ["nsd"] = r.Nsd, ["msxd"] = r.Msxd, ["msyd"] = r.Msyd, ["msxd2"] = r.Msxd2, ["msyd2"] = r.Msyd2,
            ["fs"] = r.Fs, ["teta"] = r.Teta, ["momentoMin"] = r.MomentoMin, ["fsMin"] = r.FsMin,
            ["combFsMin"] = r.CombFsMin, ["eiSecX1"] = r.EiSecX1, ["eiSecX2"] = r.EiSecX2, ["eiSecY1"] = r.EiSecY1,
            ["eiSecY2"] = r.EiSecY2, ["curvasMr"] = r.CurvasMr,
            ["erros"] = Enumerable.Range(0, d.Esforcos.Count)
                .Select(i => new[] { d.Erros.Nrd[i], d.Erros.Ord2[i], d.Erros.Ord2MMin[i] }).ToList(),
        };
        foreach (var (chave, esperado) in caso["saida"]!.AsObject()) Comparar(esperado, meu[chave], chave);
    }

    [Theory]
    [MemberData(nameof(Dimensionamentos))]
    public void Dimensionamento_igual_ao_PCalc(string id)
    {
        var caso = Caso(id);
        var d = MotorPCalc.Dimensionar(Dados(caso["entradas"]!));
        Assert.Equal(caso["saida"]!["iCustoMin"]!.GetValue<int>(), d.Resultados.ICustoMin);
        var opcoes = caso["saida"]!["opcoes"]!.AsArray();
        for (int i = 0; i < opcoes.Count; i++)
        {
            var o = d.Resultados.ResultadoAs![i];
            var meu = new Dictionary<string, object?>
            {
                ["barras"] = o.Barras, ["fi"] = o.Fi, ["nLadoX"] = o.NLadoX, ["nLadoY"] = o.NLadoY, ["dl"] = o.Dl,
                ["obs"] = o.Obs,
            };
            foreach (var (chave, esperado) in opcoes[i]!.AsObject()) Comparar(esperado, meu[chave], $"opcoes[{i}].{chave}");
        }
    }

    [Fact]
    public void Secao_igual_a_tela_geometria()
    {
        foreach (var c in Casos.Where(c => (string)c!["modo"]! == "verificar" && (string)c!["id"]! != "P1-arquivo"))
        {
            var s = c!["entradas"]!["secao"]!;
            var m = SecaoPCalc.Retangular((double)s["hx"]!, (double)s["hy"]!, (int)s["vinculacao"]!, (double)s["l"]!);
            Assert.Equal((double)s["ix"]!, m.Ix);
            Assert.Equal((double)s["iy"]!, m.Iy);
            Assert.Equal((double)s["areaAc"]!, m.AreaAc);
            Assert.Equal((double)s["l"]!, m.L);
            Assert.Equal((long)s["lambdaX"]!, m.LambdaX);
            Assert.Equal((long)s["lambdaY"]!, m.LambdaY);
            Assert.Equal((long)s["lambdaMax"]!, m.LambdaMax);
        }
    }

    [Fact]
    public void Armacao_da_tela_igual_ao_P1()
    {
        var c = Caso("P1-arquivo");
        var barras = SecaoPCalc.Retangular(60, 60, 1, 1518).ArmacaoTela(5, 5, 5.0, 2.5);
        Comparar(c["entradas"]!["barras"], barras, "barras");
    }

    [Fact]
    public void P1_FS_129()
    {
        var d = MotorPCalc.Verificar(Dados(Caso("P1-arquivo")["entradas"]!));
        Assert.Equal(1.29, d.Resultados.FsMin);
    }

    [Fact]
    public void Formatar_como_o_Java()
    {
        Assert.Equal("3045.3", FormatoPCalc.Formatar(3045.25, 1));
        Assert.Equal("5600", FormatoPCalc.Formatar(5600.0, 1));
        Assert.Equal("0", FormatoPCalc.Formatar(-0.01, 1));
    }
}
