using System.Text.Json;
using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.Vigas.Manual;
using Cassol.Dimensionamento.Core.Vigas.VPI;
using Cassol.Dimensionamento.Core.Vigas.VPJ;
using Cassol.Dimensionamento.Core.Vigas.VPL;
using Cassol.Dimensionamento.Core.Vigas.VPR;
using Cassol.Dimensionamento.Core.Vigas.VPT;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>
/// Ajuste manual das vigas (docs/22, AM-V0). Teste-chave: digitar EXATAMENTE a solução do otimizador (golden) dá o mesmo
/// cálculo e o mesmo passa/não passa — em todas as tipologias. Mais: regras de detalhamento obrigatórias (AM2), manual que não
/// passa (AM1) e listas de seção (AM3).
/// </summary>
public class AjusteManualTests
{
    private static ArmaduraManual Arm(JsonNode lay) => ArmaduraManual.De(
        lay["cord"]!.AsArray().Select(x => x!.GetValue<int>()).ToArray(),
        lay["barras"]!.AsArray().Select(x => x!.GetValue<int>()).ToArray(),
        lay["phi_barras"]!.AsArray().Select(x => x!.GetValue<double>()).ToArray());

    private static IEnumerable<object[]> Indices(string arq) =>
        Enumerable.Range(0, Golden.Carregar(arq).Count).Select(i => new object[] { arq, i });

    // ------------------------------------------------------------------ paridade com os goldens dos otimizadores

    public static IEnumerable<object[]> CasosL() => Indices("otimizador_casos.json");

    [Theory, MemberData(nameof(CasosL))]
    public void L_solucao_do_otimizador_digitada_da_o_mesmo_resultado(string arq, int i)
    {
        var g = Golden.Carregar(arq)[i]!;
        var s = g["secao"]!;
        var sec = new SecaoL(s["nome"]!.GetValue<string>(), s["bw"]!.GetValue<double>(), s["bf"]!.GetValue<double>(),
                             s["h"]!.GetValue<double>(), s["tipo"]!.GetValue<string>());
        var e = Golden.Entrada(g["entrada"]!);
        var av = ManualVPL.Avaliar(e, sec, Arm(g["layout"]!));
        Assert.True(av.Valida, string.Join("; ", av.ErrosDetalhamento));
        var r = av.Resultado!;
        Assert.Equal(g["passou"]!.GetValue<bool>(), r.Passou);
        Assert.Equal(r.Passou, av.Passa);
        Assert.Equal(g["secao_original"]!.GetValue<string>(), r.SecaoOriginal);
        foreach (var k in new[] { "C143", "H140", "TX_passiva", "TX_prot" })
            Assert.True(Golden.Proximo(r.Calc![k], g[k]!.GetValue<double>()), $"{k}: {r.Calc![k]:R} × {g[k]}");
        var sol = Golden.Entrada(g["solucao"]!);
        Assert.Equal(sol.Cord, r.Entrada!.Cord);
        Assert.Equal(sol.Barras, r.Entrada.Barras);
        Assert.Equal((sol.CordSup, sol.BarraSup, sol.H, sol.Bw, sol.Bf), (r.Entrada.CordSup, r.Entrada.BarraSup, r.Entrada.H, r.Entrada.Bw, r.Entrada.Bf));
        Assert.StartsWith(ManualVPL.Marca, r.Mensagem);
        // a lista de seções (AM3) contém a seção escolhida pelo otimizador
        Assert.Contains(ManualVPL.Secoes(e), x => x.Nome == sec.Nome && x.H == sec.H && x.Bw == sec.Bw);
    }

    public static IEnumerable<object[]> CasosT() =>
        Indices("otimizador_vpt_casos.json").Concat(Indices("otimizador_vpt_sem_laje.json"))
            .Where(c => Golden.Carregar((string)c[0])[(int)c[1]]!["layout"] is JsonObject);

    [Theory, MemberData(nameof(CasosT))]
    public void T_solucao_do_otimizador_digitada_da_o_mesmo_resultado(string arq, int i)
    {
        var g = Golden.Carregar(arq)[i]!;
        var e = GoldenVPT.Entrada(g["entrada"]!);
        var sec = ManualVPT.Secoes(e).Single(s => s.Nome == g["secao"]!.GetValue<string>() && s.Bw == e.Bw);
        var av = ManualVPT.Avaliar(e, sec, Arm(g["layout"]!));
        Assert.True(av.Valida, string.Join("; ", av.ErrosDetalhamento));
        var r = av.Resultado!;
        Assert.Equal(g["passou"]!.GetValue<bool>(), r.Passou);
        Assert.Equal(g["secao_original"]!.GetValue<string>(), r.SecaoOriginal);
        var c = r.Calc!;
        var v = new Dictionary<string, double>
        {
            ["Msd"] = c.Msd, ["MRU"] = c.MRU, ["Vsd"] = c.Vsd, ["VRd2"] = c.VRd2, ["C228"] = c.C228, ["H223"] = c.H223,
            ["TX_passiva"] = c.TxPassiva, ["TX_prot"] = c.TxProt, ["MRU_Msd"] = c.MruMsd,
        };
        foreach (var (k, x) in g["calc"]!.AsObject())
            Assert.True(GoldenVPT.Proximo(v[k], x!.GetValue<double>()), $"{k}: {v[k]:R} × {x}");
    }

    public static IEnumerable<object[]> CasosI() =>
        Indices("otimizador_vpi_casos.json").Concat(Indices("otimizador_vpi_sem_laje.json"))
            .Where(c => Golden.Carregar((string)c[0])[(int)c[1]]!["layout"] is JsonObject);

    [Theory, MemberData(nameof(CasosI))]
    public void I_solucao_do_otimizador_digitada_da_o_mesmo_resultado(string arq, int i)
    {
        var g = Golden.Carregar(arq)[i]!;
        var e = GoldenVPI.Entrada(g["entrada"]!);
        var sec = ManualVPI.Secoes(e).Single(s => s.Nome == g["secao"]!.GetValue<string>() && s.Bw == e.Bw);
        var av = ManualVPI.Avaliar(e, sec, Arm(g["layout"]!));
        Assert.True(av.Valida, string.Join("; ", av.ErrosDetalhamento));
        var r = av.Resultado!;
        Assert.Equal(g["passou"]!.GetValue<bool>(), r.Passou);
        Assert.Equal(g["secao_original"]!.GetValue<string>(), r.SecaoOriginal);
        var c = r.Calc!;
        var v = new Dictionary<string, double>
        {
            ["Msd"] = c.Msd, ["MRU"] = c.MRU, ["Vsd"] = c.Vsd, ["VRd2"] = c.VRd2, ["C221"] = c.C221,
            ["TX_passiva"] = c.TxPassiva, ["TX_prot"] = c.TxProt, ["MRU_Msd"] = c.MruMsd,
        };
        foreach (var (k, x) in g["calc"]!.AsObject())
            Assert.True(GoldenVPI.Proximo(v[k], x!.GetValue<double>()), $"{k}: {v[k]:R} × {x}");
    }

    public static IEnumerable<object[]> CasosR() => Indices("otimizador_vpr_casos.json")
        .Where(c => Golden.Carregar((string)c[0])[(int)c[1]]!["layout"] is JsonObject);

    [Theory, MemberData(nameof(CasosR))]
    public void R_solucao_do_otimizador_digitada_da_o_mesmo_resultado(string arq, int i)
    {
        var g = Golden.Carregar(arq)[i]!;
        var e = g["entrada"].Deserialize<EntradaVPR>(Golden.Opcoes)!;
        var nome = g["secao"]!.GetValue<string>();                         // "R{bw}x{h}"
        var p = nome[1..].Split('x');
        var sec = new SecaoR(double.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture),
                             double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture));
        var av = ManualVPR.Avaliar(e, sec, Arm(g["layout"]!));
        Assert.True(av.Valida, string.Join("; ", av.ErrosDetalhamento));
        var r = av.Resultado!;
        Assert.Equal(g["passou"]!.GetValue<bool>(), r.Passou);
        Assert.Equal(g["modo"]!.GetValue<string>(), r.Modo);
        Assert.Equal(g["secao_original"]!.GetValue<string>(), r.SecaoOriginal);
        foreach (var (k, x) in g["calc"]!.AsObject())
        {
            double a = k switch { "TX_passiva" => r.Calc!.TxPassiva, "TX_prot" => r.Calc!.TxProt, _ => r.Calc![k] };
            Assert.True(Golden.Proximo(a, x!.GetValue<double>()), $"{k}: {a:R} × {x}");
        }
    }

    public static IEnumerable<object[]> CasosJ() => Indices("otimizador_vpj_casos.json")
        .Where(c => Golden.Carregar((string)c[0])[(int)c[1]]!["layout"] is JsonObject);

    [Theory, MemberData(nameof(CasosJ))]
    public void J_solucao_do_otimizador_digitada_da_o_mesmo_resultado(string arq, int i)
    {
        var g = Golden.Carregar(arq)[i]!;
        var e = g["entrada"].Deserialize<EntradaVPJ>(Golden.Opcoes)!;
        var cfg = g["config"].Deserialize<ConfigOtimizadorJ>(Golden.Opcoes)!;
        var tipo = g["secao"]!.GetValue<string>();                          // "J{hmaior}-{bw}x{h}cm"
        var p = tipo[(tipo.IndexOf('-') + 1)..^2].Split('x');
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var sec = ManualVPJ.Secao(e, double.Parse(p[0], inv), double.Parse(p[1], inv));
        Assert.Equal(tipo, sec.TipoRevit);
        var av = ManualVPJ.Avaliar(e, sec, Arm(g["layout"]!), cfg);
        Assert.True(av.Valida, string.Join("; ", av.ErrosDetalhamento));
        var r = av.Resultado!;
        Assert.Equal(g["passou"]!.GetValue<bool>(), r.Passou);
        Assert.Equal(g["secao_original"]!.GetValue<string>(), r.SecaoOriginal);
        foreach (var (k, x) in g["calc"]!.AsObject())
        {
            double a = k switch { "TX_passiva" => r.Calc!.TxPassiva, "TX_prot" => r.Calc!.TxProt, _ => r.Calc![k] };
            Assert.True(Golden.Proximo(a, x!.GetValue<double>()), $"{k}: {a:R} × {x}");
        }
    }

    // ------------------------------------------------------------------ AM2: regras de detalhamento obrigatórias

    private static (EntradaVPL E, SecaoL S) CasoL0()
    {
        var g = Golden.Carregar("otimizador_casos.json")[0]!;
        var s = g["secao"]!;
        return (Golden.Entrada(g["entrada"]!), new SecaoL(s["nome"]!.GetValue<string>(), s["bw"]!.GetValue<double>(),
                s["bf"]!.GetValue<double>(), s["h"]!.GetValue<double>(), s["tipo"]!.GetValue<string>()));
    }

    [Theory]
    [InlineData(new[] { 1, 0, 0 }, new[] { 2, 0, 0 }, 16.0, "nunca 1 cordoalha")]
    [InlineData(new[] { 0, 0, 0 }, new[] { 3, 0, 0 }, 16.0, "número par")]
    [InlineData(new[] { 0, 0, 0 }, new[] { 0, 0, 0 }, 16.0, "pelo menos 2 barras")]
    [InlineData(new[] { 2, 0, 0 }, new[] { 2, 2, 0 }, 16.0, "camada 1 completa")]
    [InlineData(new[] { 0, 2, 0 }, new[] { 8, 0, 0 }, 16.0, "exige cordoalha na camada 1")]
    [InlineData(new[] { 0, 0, 0 }, new[] { 10, 0, 0 }, 16.0, "limite 8")]
    [InlineData(new[] { 0, 0, 0 }, new[] { 2, 0, 0 }, 8.0, "bitolas permitidas")]
    [InlineData(new[] { 3, 0, 0 }, new[] { 2, 0, 0 }, 16.0, "cordoalhas em número par")]
    public void Regras_de_detalhamento_sao_obrigatorias(int[] cord, int[] barras, double phi, string trecho)
    {
        var (e, s) = CasoL0();                                                // bw 40 → 8/9/8
        var av = ManualVPL.Avaliar(e, s, ArmaduraManual.De(cord, barras, new[] { phi, phi, phi }));
        Assert.False(av.Valida);
        Assert.Null(av.Resultado);
        Assert.Contains(av.ErrosDetalhamento, x => x.Contains(trecho));
    }

    [Fact]
    public void R_estreita_nao_aceita_protensao()
    {
        var g = Golden.Carregar("otimizador_vpr_casos.json")[0]!;
        var e = g["entrada"].Deserialize<EntradaVPR>(Golden.Opcoes)!;
        var av = ManualVPR.Avaliar(e, new SecaoR(20, 60), ArmaduraManual.De(new[] { 2, 0, 0 }, new[] { 0, 0, 0 }, new[] { 16.0, 16, 16 }));
        Assert.Contains(av.ErrosDetalhamento, x => x.Contains("protensão só com bw ≥ 25"));
        var av2 = ManualVPR.Avaliar(e, new SecaoR(22, 60), ArmaduraManual.De(new[] { 0, 0, 0 }, new[] { 2, 0, 0 }, new[] { 16.0, 16, 16 }));
        Assert.Contains(av2.ErrosDetalhamento, x => x.Contains("sem limites de camada"));
    }

    // ------------------------------------------------------------------ AM1: manual que não passa grava com aviso

    [Fact]
    public void Manual_que_nao_passa_calcula_e_vem_marcado()
    {
        var (e, s) = CasoL0();
        var av = ManualVPL.Avaliar(e, s, ArmaduraManual.De(new[] { 0, 0, 0 }, new[] { 2, 0, 0 }, new[] { 10.0, 10, 10 }));
        Assert.True(av.Valida);
        Assert.False(av.Passa);
        Assert.False(av.Resultado!.Passou);
        Assert.NotEmpty(av.Motivos);
        Assert.Contains(av.Resultado.Avisos, a => a.StartsWith("MANUAL — NÃO PASSA"));
        Assert.EndsWith("NÃO PASSA", av.Resultado.Mensagem);
        Assert.Equal(av.Resultado.Calc!.TxPassiva, av.TaxaPassiva);
    }

    [Fact]
    public void R_maior_com_mais_armadura_recalcula_as_taxas()
    {
        // exemplo do usuário: a R que o plugin deu, trocada por uma mais larga com mais protensão e passiva
        var g = Golden.Carregar("otimizador_vpr_casos.json").First(x => x!["modo"]!.GetValue<string>() == "CP")!;
        var e = g["entrada"].Deserialize<EntradaVPR>(Golden.Opcoes)!;
        var p = g["secao"]!.GetValue<string>()[1..].Split('x');
        double bw = double.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture), h = double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture);
        var base0 = ManualVPR.Avaliar(e, new SecaoR(bw, h), Arm(g["layout"]!));
        var maior = ManualVPR.Avaliar(e, new SecaoR(bw + 5, h), ArmaduraManual.De(new[] { 4, 0, 0 }, new[] { 2, 0, 0 }, new[] { 16.0, 16, 16 }));
        Assert.True(maior.Valida, string.Join("; ", maior.ErrosDetalhamento));
        Assert.NotEqual(base0.TaxaProtendida, maior.TaxaProtendida);
        Assert.NotEqual(base0.TaxaPassiva, maior.TaxaPassiva);
        Assert.Equal($"R{bw + 5}x{h}", maior.Resultado!.Secao!.Nome);
    }

    // ------------------------------------------------------------------ AM3: listas de seção

    [Fact]
    public void Listas_de_secao_incluem_o_catalogo_das_outras_larguras()
    {
        var (e, _) = CasoL0();
        var l = ManualVPL.Secoes(e with { Laje = "LP20" });  // catálogo L só tem bw 40: L65/L75/L85 (LP20) + L estendida
        Assert.True(l.Count(s => s.Tipo == "fixa") > 1);
        Assert.Contains(l, s => s.Tipo == "estendida");
        Assert.Equal(l.OrderBy(s => s.Bw).ThenBy(s => s.H), l);

        var t = GoldenVPT.Entrada(Golden.Carregar("otimizador_vpt_casos.json")[0]!["entrada"]!);
        Assert.True(ManualVPT.Secoes(t).Select(s => s.Bw).Distinct().Count() > 1);
        var i = GoldenVPI.Entrada(Golden.Carregar("otimizador_vpi_casos.json")[0]!["entrada"]!);
        Assert.True(ManualVPI.Secoes(i).Select(s => s.Bw).Distinct().Count() > 1);
    }
}
