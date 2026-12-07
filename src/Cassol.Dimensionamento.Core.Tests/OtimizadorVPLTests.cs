using System.Diagnostics;
using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.Catalogo;
using Cassol.Dimensionamento.Core.Vigas.VPI;
using Cassol.Dimensionamento.Core.Vigas.VPL;
using Cassol.Dimensionamento.Core.Vigas.VPT;
using Xunit.Abstractions;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>Porte do otimizador VP-L: paridade com tests/golden/otimizador_casos.json + regras (tests/test_vpl.py).</summary>
public class OtimizadorVPLTests
{
    private static readonly JsonArray Casos = Golden.Carregar("otimizador_casos.json");
    private readonly ITestOutputHelper _saida;
    public OtimizadorVPLTests(ITestOutputHelper saida) => _saida = saida;

    public static IEnumerable<object[]> IndicesGolden() => Enumerable.Range(0, Casos.Count).Select(i => new object[] { i });

    private static int[] Ints(JsonNode n) => n.AsArray().Select(x => x!.GetValue<int>()).ToArray();
    private static double[] Doubles(JsonNode n) => n.AsArray().Select(x => x!.GetValue<double>()).ToArray();
    private static string[] Strings(JsonNode n) => n.AsArray().Select(x => x!.GetValue<string>()).ToArray();

    // ---------------------------------------------------------------- paridade com o golden
    [Theory]
    [MemberData(nameof(IndicesGolden))]
    public void Otimizador_igual_ao_golden(int caso)
    {
        var g = Casos[caso]!;
        var res = OtimizadorVPL.Dimensionar(Golden.Entrada(g["entrada"]!));

        Assert.Equal(g["passou"]!.GetValue<bool>(), res.Passou);
        Assert.Equal(g["modo"]!.GetValue<string>(), res.Modo);
        Assert.Equal(g["mensagem"]!.GetValue<string>(), res.Mensagem);
        Assert.Equal(g["secao_original"]!.GetValue<string>(), res.SecaoOriginal);
        Assert.Equal(Strings(g["secoes_testadas"]!), res.SecoesTestadas);
        Assert.Equal(Strings(g["avisos"]!), res.Avisos);

        var sec = g["secao"]!;
        Assert.NotNull(res.Secao);
        Assert.Equal(sec["nome"]!.GetValue<string>(), res.Secao!.Nome);
        Assert.Equal(sec["tipo"]!.GetValue<string>(), res.Secao.Tipo);
        Assert.Equal((sec["bw"]!.GetValue<double>(), sec["bf"]!.GetValue<double>(), sec["h"]!.GetValue<double>()),
                     (res.Secao.Bw, res.Secao.Bf, res.Secao.H));

        var lay = g["layout"]!;
        Assert.Equal(Ints(lay["cord"]!), res.Layout!.Cord);
        Assert.Equal(Ints(lay["barras"]!), res.Layout.Barras);
        Assert.Equal(Doubles(lay["phi_barras"]!), res.Layout.PhiBarras);

        foreach (var k in new[] { "C143", "H140", "TX_passiva", "TX_prot" })
        {
            double esperado = g[k]!.GetValue<double>(), atual = res.Calc![k];
            Assert.True(Golden.Proximo(atual, esperado), $"{k}: C# {atual:R} × Python {esperado:R}");
        }

        // a entrada final (solução) também deve ser a mesma do Python
        var sol = Golden.Entrada(g["solucao"]!);
        Assert.Equal(sol.Cord, res.Entrada!.Cord);
        Assert.Equal(sol.Barras, res.Entrada.Barras);
        Assert.Equal((sol.CordSup, sol.BarraSup, sol.H, sol.Bw, sol.Bf),
                     (res.Entrada.CordSup, res.Entrada.BarraSup, res.Entrada.H, res.Entrada.Bw, res.Entrada.Bf));
    }

    [Fact]
    public void Paralelo_e_sequencial_dao_o_mesmo_resultado()
    {
        foreach (int caso in new[] { 0, 12, 19 })
        {
            var e = Golden.Entrada(Casos[caso]!["entrada"]!);
            var a = OtimizadorVPL.Dimensionar(e, new ConfigOtimizador { Paralelo = true });
            var b = OtimizadorVPL.Dimensionar(e, new ConfigOtimizador { Paralelo = false });
            Assert.Equal((a.Passou, a.Secao, a.Mensagem), (b.Passou, b.Secao, b.Mensagem));
            Assert.Equal(a.Layout!.Cord, b.Layout!.Cord);
            Assert.Equal(a.Layout.Barras, b.Layout.Barras);
            Assert.Equal(a.Layout.PhiBarras, b.Layout.PhiBarras);
        }
    }

    // ---------------------------------------------------------------- regras (espelha tests/test_vpl.py)
    [Fact]
    public void Layouts_respeitam_as_regras_do_app()
    {
        foreach (var (bw, lim) in OtimizadorVPL.MaxCamada)
        {
            int[] l = { lim.C1, lim.C2, lim.C3 };
            var vistos = new HashSet<string>();
            foreach (var L in OtimizadorVPL.Layouts(bw))
            {
                Assert.True(OtimizadorVPL.LayoutValido(L.Cord, L.Barras));
                var tot = Enumerable.Range(0, 3).Select(i => L.Cord[i] + L.Barras[i]).ToArray();
                Assert.All(Enumerable.Range(0, 3), i => Assert.True(tot[i] <= l[i]));
                Assert.True(L.Barras[0] >= 2);
                Assert.All(L.Barras, nb => Assert.Equal(0, nb % 2));
                Assert.DoesNotContain(1, L.Cord);
                if (tot[1] > 0) Assert.Equal(l[0], tot[0]);
                if (tot[2] > 0) Assert.Equal(l[1], tot[1]);
                var chave = string.Join(",", L.Cord) + "|" + string.Join(",",
                    Enumerable.Range(0, 3).Select(i => $"{L.Barras[i]}:{(L.Barras[i] > 0 ? L.PhiBarras[i] : 0)}"));
                Assert.True(vistos.Add(chave), $"layout repetido: {chave}");
            }
        }
        Assert.Equal(18750, OtimizadorVPL.Layouts(40).Count);   // mesmo espaço de busca do app
    }

    [Fact]
    public void Sequencia_da_menor_para_a_maior_e_catalogo_ate_L85()
    {
        var (seq, avisos) = OtimizadorVPL.SequenciaSecoes(new EntradaVPL { Laje = "LP26,5", Bw = 40, Bf = 20, H = 72 });
        Assert.Empty(avisos);
        Assert.Equal(new[] { "L72/40x40", "L82/50x40" }, seq.Where(s => s.Tipo != "estendida").Select(s => s.Nome));
        Assert.Equal(new[] { "L87/55x40", "L92/60x40" }, seq.Skip(2).Take(2).Select(s => s.Nome));
        Assert.Equal("estendida", seq[3].Tipo);
    }

    [Fact]
    public void Secao_modelada_fora_do_catalogo_entra_na_sequencia()
    {
        var (seq, avisos) = OtimizadorVPL.SequenciaSecoes(new EntradaVPL { Laje = "LP20", Bw = 40, Bf = 20, H = 70 });
        Assert.Equal(new[] { "L65/40x40", "L70/45x40", "L75/50x40", "L85/60x40" },
                     seq.Where(s => s.Tipo != "estendida").Select(s => s.Nome));
        Assert.Equal("modelada", seq[1].Tipo);
        Assert.Single(avisos);
    }

    [Fact]
    public void Capa_do_modelo_define_a_altura()
    {
        var (seq, avisos) = OtimizadorVPL.SequenciaSecoes(new EntradaVPL { Laje = "LP26,5", Capa = 7, Bw = 40, Bf = 20, H = 74 });
        Assert.Empty(avisos);
        Assert.Equal(new[] { "L74/40x40", "L84/50x40", "L89/55x40", "L94/60x40" }, seq.Take(4).Select(s => s.Nome));
    }

    [Fact]
    public void L_estendida_de_5_em_5_ate_120()
    {
        var cfg = new ConfigOtimizador();
        var (seq, _) = OtimizadorVPL.SequenciaSecoes(new EntradaVPL { Laje = "LP20", Bw = 40, Bf = 20, H = 65 }, cfg: cfg);
        Assert.Equal(new[] { "L65/40x40", "L75/50x40", "L85/60x40", "L90/65x40" }, seq.Take(4).Select(s => s.Nome));
        Assert.True(seq[^1].H <= cfg.LHMax);
        Assert.All(seq.Skip(2).Zip(seq.Skip(3)), p => Assert.Equal(5, p.Second.H - p.First.H));
        var (sem, _) = OtimizadorVPL.SequenciaSecoes(new EntradaVPL { Laje = "LP20", Bw = 40, Bf = 20, H = 65 },
                                                     cfg: new ConfigOtimizador { LPassoExtra = 0 });
        Assert.Equal(new[] { "L65/40x40", "L75/50x40", "L85/60x40" }, sem.Select(s => s.Nome));
    }

    [Fact]
    public void Pode_reduzir_secao()
    {
        var res = OtimizadorVPL.Dimensionar(new EntradaVPL { Vao = 5.12, Laje = "LP20", Bw = 40, Bf = 20, H = 85, Acd = 300, VaoLaje = 5.3 });
        Assert.True(res.Passou);
        Assert.StartsWith("reduzir seção para", res.Mensagem);
    }

    // 2026-12-07: trava de capa 5/7/10 removida (L, T e I) — qualquer capa ≥ 0 é dimensionada
    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(7.5)]
    [InlineData(8)]
    [InlineData(12)]
    [InlineData(15)]
    public void Capa_livre(double capa)
    {
        Assert.True(OtimizadorVPL.Dimensionar(new EntradaVPL { Capa = capa, Bw = 40, Bf = 20, H = 65, Laje = "LP20" }).Passou);
        Assert.True(OtimizadorVPT.Dimensionar(new EntradaVPT { Capa = capa }).Passou);
        Assert.True(OtimizadorVPI.Dimensionar(new EntradaVPI { Capa = capa }).Passou);
    }

    [Fact]
    public void Capa_negativa_invalida()
    {
        var res = OtimizadorVPL.Dimensionar(new EntradaVPL { Capa = -1, Bw = 40, Bf = 20, H = 65, Laje = "LP20" });
        Assert.False(res.Passou);
        Assert.Contains("Capa", res.Mensagem);
    }

    [Fact]
    public void Catalogo_embutido_e_o_do_engine()
    {
        var cat = CatalogoSecoes.Padrao;
        Assert.Equal(12, cat.LFixa.Count);
        Assert.All(cat.LFixa, s => Assert.Equal(s.Area, (s.Bw * s.Hinf + s.Bf * s.Hsup) / 1e4, 6));
    }

    [Fact]
    public void Tuplas_comparam_como_no_Python()
    {
        Assert.True(OtimizadorVPL.CompararTuplas(new[] { 1.0, 2 }, new[] { 1.0, 3 }) < 0);
        Assert.True(OtimizadorVPL.CompararTuplas(new[] { 1.0, 2 }, new[] { 1.0, 2, 0 }) < 0);   // prefixo menor vence
        Assert.Equal(0, OtimizadorVPL.CompararTuplas(new[] { 1.0, double.PositiveInfinity }, new[] { 1.0, double.PositiveInfinity }));
    }

    // ---------------------------------------------------------------- desempenho
    [Fact]
    public void Pior_caso_do_golden_roda_em_menos_de_1_s()
    {
        OtimizadorVPL.Dimensionar(Golden.Entrada(Casos[0]!["entrada"]!));   // aquecimento (JIT)
        double pior = 0;
        string qual = "";
        for (int i = 0; i < Casos.Count; i++)
        {
            var e = Golden.Entrada(Casos[i]!["entrada"]!);
            var sw = Stopwatch.StartNew();
            var res = OtimizadorVPL.Dimensionar(e);
            sw.Stop();
            if (sw.Elapsed.TotalSeconds > pior) { pior = sw.Elapsed.TotalSeconds; qual = $"caso {i} ({res.SecoesTestadas.Count} seções)"; }
        }
        _saida.WriteLine($"Pior tempo: {pior:F3} s — {qual}");
        Assert.True(pior < 1.0, $"pior caso {qual} levou {pior:F3} s");
    }
}
