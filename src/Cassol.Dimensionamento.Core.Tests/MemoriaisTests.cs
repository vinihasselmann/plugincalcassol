using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.LajeAlveolar;
using Cassol.Dimensionamento.Core.Memorial;
using Cassol.Dimensionamento.Core.Telhas;
using Cassol.Dimensionamento.Core.Vigas.VPI;
using Cassol.Dimensionamento.Core.Vigas.VPJ;
using Cassol.Dimensionamento.Core.Vigas.VPL;
using Cassol.Dimensionamento.Core.Vigas.VPR;
using Cassol.Dimensionamento.Core.Vigas.VPT;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>
/// Memoriais (docs/15, ME1/ME2): a planilha-modelo preenchida tem exatamente as entradas dos goldens; nenhuma célula de
/// entrada tem fórmula; aba "Plugin"; recálculo ao abrir. Com a variável de ambiente CASSOL_MEMORIAL_SAIDA, grava os
/// memoriais de TODOS os casos dos goldens + indice.json para tests/validar_memorial.py recalcular no Excel e comparar.
/// </summary>
[Collection(ColecaoPesadosR.Nome)]   // pesado (planilhas T/I de 18 MB): sem disputar CPU com o teste de tempo da L
public class MemoriaisTests
{
    private static readonly InfoMemorial Info = new() { Obra = "teste", Marca = "V01", NPecas = 3, Secao = "L70-40x50", Versao = "0.0.0" };

    private static IEnumerable<(TipologiaMemorial T, int I, List<CelulaEntrada> C, byte[] Xlsx, JsonNode Caso)> Casos(int max = int.MaxValue)
    {
        foreach (var (arq, t) in new[] { ("vpl_casos.json", TipologiaMemorial.L), ("vpr_casos.json", TipologiaMemorial.R),
                                         ("vpt_casos.json", TipologiaMemorial.T), ("vpi_casos.json", TipologiaMemorial.I),
                                         ("lp_casos.json", TipologiaMemorial.LP), ("vpj_casos.json", TipologiaMemorial.J),
                                         // SL6 (docs/19): sem laje — laje "0" vai como número 0 (texto dava #N/D)
                                         ("vpt_sem_laje_casos.json", TipologiaMemorial.T), ("vpi_sem_laje_casos.json", TipologiaMemorial.I),
                                         ("telha_w_casos.json", TipologiaMemorial.W) })   // W4 (2026-12-09)
        {
            var casos = Golden.Carregar(arq);
            for (int i = 0; i < Math.Min(max, casos.Count); i++)
            {
                var e = casos[i]!["entrada"]!;
                (List<CelulaEntrada> c, byte[] x) = t switch
                {
                    TipologiaMemorial.L => G(Memoriais.Celulas(e.Deserialize<EntradaVPL>(Golden.Opcoes)!), en => Memoriais.Gerar(e.Deserialize<EntradaVPL>(Golden.Opcoes)!, Info)),
                    TipologiaMemorial.R => G(Memoriais.Celulas(e.Deserialize<EntradaVPR>(Golden.Opcoes)!), en => Memoriais.Gerar(e.Deserialize<EntradaVPR>(Golden.Opcoes)!, Info)),
                    TipologiaMemorial.T => G(Memoriais.Celulas(e.Deserialize<EntradaVPT>(Golden.Opcoes)!), en => Memoriais.Gerar(e.Deserialize<EntradaVPT>(Golden.Opcoes)!, Info)),
                    TipologiaMemorial.J => G(Memoriais.Celulas(e.Deserialize<EntradaVPJ>(Golden.Opcoes)!), en => Memoriais.Gerar(e.Deserialize<EntradaVPJ>(Golden.Opcoes)!, Info)),
                    TipologiaMemorial.I => G(Memoriais.Celulas(e.Deserialize<EntradaVPI>(Golden.Opcoes)!), en => Memoriais.Gerar(e.Deserialize<EntradaVPI>(Golden.Opcoes)!, Info)),
                    TipologiaMemorial.W => G(Memoriais.Celulas(e.Deserialize<EntradaW>(Golden.Opcoes)!), en => Memoriais.Gerar(e.Deserialize<EntradaW>(Golden.Opcoes)!, Info)),
                    _ => G(Memoriais.Celulas(e.Deserialize<EntradaLP>(Golden.Opcoes)!), en => Memoriais.Gerar(e.Deserialize<EntradaLP>(Golden.Opcoes)!, Info)),
                };
                yield return (t, i, c, x, casos[i]!);
            }
        }
        static (List<CelulaEntrada>, byte[]) G(List<CelulaEntrada> c, Func<List<CelulaEntrada>, byte[]> f) => (c, f(c));
    }

    [Fact]
    public void Casos_dos_goldens_geram_memorial_com_as_entradas()
    {
        int n = 0;
        foreach (var (t, i, celulas, xlsx, _) in Casos(max: 4))   // todos os 200 casos: Exportar_para_validacao_no_Excel
        {
            using var p = PlanilhaXlsx.Abrir(xlsx);
            string aba = Memoriais.Aba(t);
            Assert.Contains(Memoriais.AbaPlugin, p.Abas);
            foreach (var c in celulas)
            {
                var v = p.Ler(aba, c.Celula);
                if (c.Texto is not null) Assert.Equal(c.Texto, v);
                else Assert.Equal(c.Numero!.Value, double.Parse(v!, CultureInfo.InvariantCulture));
            }
            n++;
        }
        Assert.Equal(36, n);   // 9 goldens × 4 (SL6: + vpt/vpi_sem_laje; W4: + telha_w)
    }

    [Fact]
    public void Recalcula_ao_abrir_e_preserva_as_formulas()
    {
        var x = Memoriais.Gerar(new EntradaVPL(), Info);
        using var z = new ZipArchive(new MemoryStream(x));
        using (var s = new StreamReader(z.GetEntry("xl/workbook.xml")!.Open()))
            Assert.Contains("fullCalcOnLoad=\"1\"", s.ReadToEnd());
        using var p = PlanilhaXlsx.Abrir(x);
        Assert.True(p.TemFormula("VP-L", "C159"));          // Msd continua fórmula
        Assert.Equal("teste", p.Ler(Memoriais.AbaPlugin, "B4"));
    }

    [Fact]
    public void Laje_pela_calculadora_NBR_preenche_a_planilha_PREENCHIM_CONT()
    {
        // Usuário 2026-12-08: precisa da calculadora → memorial = planilha do Marcelo (PREENCHIM+CONT), como a simples.
        // A planilha fica fora do git: no build sem ela o teste não tem o que conferir.
        if (!Memoriais.TemModeloNbr("LP26,5")) return;
        var a = OtimizadorLP.DimensionarMarca("LA01", "LP26,5", 2500, 8, new[] { 7.8 }, g3: 500, fckCapa: 35).Alveolos!;
        var x = Memoriais.GerarNbr(a.Nbr!, Info);
        if (Environment.GetEnvironmentVariable("CASSOL_MEMORIAL_NBR") is { Length: > 0 } destino) File.WriteAllBytes(destino, x);
        using var p = PlanilhaXlsx.Abrir(x);
        string aba = p.Abas.First(n => n.StartsWith("Calculadora"));
        Assert.Equal("7.8", p.Ler(aba, "D23"));
        Assert.Equal("80", p.Ler(aba, "D73"));
        Assert.Equal("20", p.Ler(aba, "D28"));
        Assert.Equal("5", p.Ler(aba, "D29"));
        Assert.Equal("10", p.Ler(aba, "D40"));
        Assert.Equal("2", p.Ler(aba, "D74"));
        Assert.Equal("35", p.Ler(aba, "D57"));
        Assert.True(p.TemFormula(aba, "D34"));
        Assert.Equal("teste", p.Ler(Memoriais.AbaPlugin, "B4"));
    }

    [Fact]
    public void Pontuais_da_T_viram_observacao()
    {
        var e = new EntradaVPT { Pontuais = new[] { new CargaPontualT { X = 3, G1 = 2, Q = 1 }, new CargaPontualT() } };
        using var p = PlanilhaXlsx.Abrir(Memoriais.Gerar(e, Info));
        var textos = Enumerable.Range(1, 40).Select(l => p.Ler(Memoriais.AbaPlugin, $"B{l}") ?? "").ToList();
        Assert.Contains(textos, t => t.Contains("NÃO representadas"));
        using var q = PlanilhaXlsx.Abrir(Memoriais.Gerar(new EntradaVPT(), Info));
        Assert.DoesNotContain(Enumerable.Range(1, 40).Select(l => q.Ler(Memoriais.AbaPlugin, $"B{l}") ?? ""), t => t.Contains("NÃO representadas"));
    }

    [Fact]
    public void Resumo_uma_linha_por_marca()
    {
        var x = Memoriais.Resumo("obra", new[]
        {
            new Memoriais.LinhaResumo(TipologiaMemorial.L, Info with { TaxaCA = 120.456, Resultado = "PASSA" }, "V01 - L.xlsx"),
            new Memoriais.LinhaResumo(TipologiaMemorial.LP, Info with { Marca = "LA01" }, "LA01 - LP.xlsx"),
        }, "1.2.3", new DateTime(2026, 12, 4));
        using var p = PlanilhaXlsx.Abrir(x);
        Assert.Equal("Marca", p.Ler("Resumo", "A1"));
        Assert.Equal("V01", p.Ler("Resumo", "A2"));
        Assert.Equal("120.46", p.Ler("Resumo", "J2"));
        Assert.Equal("LP", p.Ler("Resumo", "B3"));
    }

    [Fact]
    public void Geracao_e_rapida_mesmo_na_planilha_T_de_18_MB()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 5; i++) Memoriais.Gerar(new EntradaVPT(), Info);
        double s = sw.Elapsed.TotalSeconds / 5;
        Assert.True(s < 3, $"{s:0.00} s por memorial T");   // folga larga (carga da máquina); típico bem abaixo
    }

    [Fact]
    public void Textos_de_armadura()
    {
        Assert.Equal("6Ø12,7 + 3Ø12,7 · sup. 2Ø9,5",
            Memoriais.TextoAtiva(new[] { (6.0, 12.7), (3.0, 12.7), (0.0001, 12.7) }, (2, 9.5)));
        Assert.Equal("sem protensão", Memoriais.TextoAtiva(new[] { (0.0, 12.7), (0.01, 12.7) }, (0, 9.5)));
        Assert.Equal("2Ø16 (ys 5) + 2Ø12,5 (ys 12) · sup. 2Ø10",
            Memoriais.TextoPassiva(new[] { (5.0, 2.0, 16.0), (12.0, 2.0, 12.5), (0.0, 0.0, 0.0) }, (2, 10)));
        Assert.Equal("VIGA 01 - VPI 50X90.xlsx", Memoriais.NomeArquivoViga("V01", TipologiaMemorial.I, 50, 90));
        Assert.Equal("VIGA 05 - VPL 40X70.xlsx", Memoriais.NomeArquivoViga("V05", TipologiaMemorial.L, 40, 70));
        Assert.Equal("VIGA 100 - VPT 40X65,5.xlsx", Memoriais.NomeArquivoViga("V100", TipologiaMemorial.T, 40, 65.5));
        Assert.Equal("VIGA 10 - VPR 20X50.xlsx", Memoriais.NomeArquivoViga("V10", TipologiaMemorial.R, 20, 50));
        Assert.Equal("LAJE 01 - LP26,5 SC2000 LMÁX=07,80M.xlsx", Memoriais.NomeArquivoLaje("LA01", "LP26,5", 2000, 7.8));
        Assert.Equal("LAJE 12 - LP20 SC500 LMÁX=10,25M.xlsx", Memoriais.NomeArquivoLaje("LA12", "LP20", 500, 10.25));
        Assert.Equal("ABC", Memoriais.NumeroMarca("ABC"));
    }

    /// <summary>Exporta para a validação no Excel (só com CASSOL_MEMORIAL_SAIDA).</summary>
    [Fact]
    public void Exportar_para_validacao_no_Excel()
    {
        var saida = Environment.GetEnvironmentVariable("CASSOL_MEMORIAL_SAIDA");
        if (string.IsNullOrEmpty(saida)) return;
        Directory.CreateDirectory(saida);
        var indice = new JsonArray();
        var seq = new Dictionary<TipologiaMemorial, int>();   // numeração contínua por tipologia (T normal + T sem laje)
        foreach (var (t, _, _, xlsx, caso) in Casos())
        {
            seq[t] = seq.GetValueOrDefault(t) + 1;
            string nome = $"{t}_{seq[t] - 1:000}.xlsx";
            File.WriteAllBytes(Path.Combine(saida, nome), xlsx);
            var esperado = new JsonObject();
            var celulas = caso["excel_celulas"]?.AsObject();
            foreach (var (k, v) in caso["excel"]!.AsObject())
                esperado[celulas is null ? k : (string)celulas[k]!] = v?.DeepClone();
            indice.Add(new JsonObject { ["arquivo"] = nome, ["aba"] = Memoriais.Aba(t), ["esperado"] = esperado });
        }
        File.WriteAllText(Path.Combine(saida, "indice.json"), indice.ToJsonString());
    }

    [Fact]
    public void T_sem_laje_grava_zero_numerico_e_observa_cargas_SC_e_capa_simbolica()   // SL6 (docs/19)
    {
        var e = new EntradaVPT
        {
            LajeE = "0", VaoLajeE = 0, RevE = 0, AcdE = 0, LajeD = "0", VaoLajeD = 0, RevD = 0, AcdD = 0,
            Capa = TabelasVPT.CapaZero, ScG1 = 1.0, ScG2 = 0.5, ScQ = 1.5,
        };
        var c = Memoriais.Celulas(e);
        Assert.Contains(c, x => x.Celula == "C67" && x.Numero == 0 && x.Texto is null);   // número 0 (texto dava #N/D)
        Assert.Contains(c, x => x.Celula == "C68" && x.Numero == 0 && x.Texto is null);
        Assert.Contains("SC-G1 1", Memoriais.CargasDistribuidasT(e));
        Assert.Contains("capa zero", Memoriais.CapaSimbolicaT(e));
        Assert.Null(Memoriais.CargasDistribuidasT(new EntradaVPT()));
        Assert.Null(Memoriais.CapaSimbolicaT(new EntradaVPT()));
        using var p = PlanilhaXlsx.Abrir(Memoriais.Gerar(e, Info));
        Assert.Equal("0", p.Ler(Memoriais.Aba(TipologiaMemorial.T), "C67"));
        var i = Memoriais.Celulas(new EntradaVPI { LajeE = "0", LajeD = "LP20" });
        Assert.Contains(i, x => x.Celula == "C63" && x.Numero == 0 && x.Texto is null);
        Assert.Contains(i, x => x.Celula == "C64" && x.Texto == "LP20");
    }

    [Fact]
    public void Calha_J_grava_lajes_dos_dois_lados_capa_e_SC_sem_mexer_em_formulas()
    {
        // J1 (2026-12-09): a cobertura W saiu da J; laje "0" vai como número 0 (texto dá #N/D no PROCV, como na T/I)
        var e = new EntradaVPJ { LajeE = "0", VaoLajeE = 0, LajeD = "LP26,5", VaoLajeD = 8, CapaLaje = 7, ScG1 = 0.3, ScG2 = 0.2, ScQ = 0.1 };
        var c = Memoriais.Celulas(e);
        Assert.Contains(c, x => x.Celula == "C39" && x.Numero == 0 && x.Texto is null);
        Assert.Contains(c, x => x.Celula == "C41" && x.Texto == "LP26,5");
        using var p = PlanilhaXlsx.Abrir(Memoriais.Gerar(e, Info));
        Assert.Equal(("7", "0.3", "0.2", "0.1"), (p.Ler("VP-J", "K43"), p.Ler("VP-J", "K44"), p.Ler("VP-J", "K45"), p.Ler("VP-J", "K46")));
        Assert.True(p.TemFormula("VP-J", "C30") && p.TemFormula("VP-J", "D41") && p.TemFormula("VP-J", "E41"));
        Assert.Equal("VIGA 01 - VPJ 40X80.xlsx", Memoriais.NomeArquivoViga("V01", TipologiaMemorial.J, 40, 80));
    }

    [Fact]
    public void Telha_W_preenche_a_planilha_REACAO_e_a_aba_Plugin()   // W4 (2026-12-09)
    {
        var e = new EntradaW { Vao = 24.34, Tipo = "W53E", Acidental = 50 };
        var c = Memoriais.Celulas(e);
        Assert.Contains(c, x => x.Celula == "C5" && x.Numero == 210);          // peso vazio = tabela do tipo
        using var p = PlanilhaXlsx.Abrir(Memoriais.Gerar(e, Info with { Marca = "W02", Secao = "W53E" }));
        Assert.Equal(("24.34", "50"), (p.Ler("Planilha1", "C3"), p.Ler("Planilha1", "C13")));
        Assert.True(p.TemFormula("Planilha1", "C6") && p.TemFormula("Planilha1", "C16") && p.TemFormula("Planilha1", "C27"));
        var textos = Enumerable.Range(1, 20).Select(l => (p.Ler(Memoriais.AbaPlugin, $"A{l}") ?? "") + "|" + (p.Ler(Memoriais.AbaPlugin, $"B{l}") ?? "")).ToList();
        Assert.Contains("Tipo W|W53E", textos);
        var (um, dois) = Memoriais.TextosReacao(MotorTelhaW.Calcular(e));
        Assert.Contains("/", um); Assert.Contains("/", dois);
        Assert.Equal("TERÇA W 02 - W53E VÃO=24,34M.xlsx", Memoriais.NomeArquivoW("W02", "w53e", 24.34));
    }

    [Fact]
    public void Viga_U_usa_a_planilha_VPJ_com_observacao_do_canal_equivalente()   // U1 (2026-12-09)
    {
        var e = new EntradaVPJ { CanalTopo = 24, CanalFundo = 2 * 375.0 / 18 - 24, CanalProf = 18 };
        using var p = PlanilhaXlsx.Abrir(Memoriais.GerarU(e, Info with { Marca = "V07", Secao = "U60-40x60cm" }, "topo 24 → meio 20 em 15 cm → fundo 10, profundidade 18 cm"));
        Assert.Equal("24", p.Ler("VP-J", "K38"));
        var textos = string.Join(" ¶ ", Enumerable.Range(1, 40).Select(l => (p.Ler(Memoriais.AbaPlugin, $"A{l}") ?? "") + "|" + (p.Ler(Memoriais.AbaPlugin, $"B{l}") ?? "")));
        Assert.Contains("Viga U (canal em degrau, planilha VP-J)", textos);
        Assert.Contains("trapézio equivalente", textos);
        Assert.Equal("VIGA 07 - VPU 40X60.xlsx", Memoriais.NomeArquivoViga("V07", TipologiaMemorial.U, 40, 60));
    }

    [Fact]
    public void Laje_com_continuidade_simples_preenche_P1_e_L6()   // JK2
    {
        var c = Memoriais.Celulas(new EntradaLP(800, 13, 5), 1600, 35);
        Assert.Contains(c, x => x.Celula == "P1" && x.Numero == 1600);
        Assert.Contains(c, x => x.Celula == "L6" && x.Numero == 35);
        Assert.Equal(3, Memoriais.Celulas(new EntradaLP(800, 13, 5)).Count);       // sem continuidade: como antes
        Assert.NotEmpty(Memoriais.Gerar(new EntradaLP(800, 13, 5), Info, 1600, 35));
    }
}
