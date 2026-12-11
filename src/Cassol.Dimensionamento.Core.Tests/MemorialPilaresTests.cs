using System.Globalization;
using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.Memorial;
using Cassol.Dimensionamento.Core.Pilares;
using Cassol.Dimensionamento.Core.Pilares.Cargas;
using Cassol.Dimensionamento.Core.Pilares.Leitura;
using Xunit;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>
/// PI6d (docs/21) — memorial dos pilares = REV.09 preenchida. A planilha (motor da REV.09 com as entradas escritas, volume pelo
/// PROCV) tem que dar o mesmo Fz que o plugin. Com CASSOL_MEMORIAL_PILARES=&lt;pasta&gt;, grava os arquivos + indice.json para
/// tests/validar_memorial_pilares.py recalcular no Excel.
/// </summary>
public class MemorialPilaresTests
{
    private static PilarMemorial Pilar(int id, string marca, int b, int h, double alturaCm, CargasRev09 c, double? rho = 0.0186,
                                       double? condutorCm = null)
    {
        var pp = new PilarNoPortico
        {
            Pilar = new PilarModelo(id, "CASSOL-PREO-Pilar-R", "t", marca, 0, 0, 0, b, h, 1, 0, null, null, alturaCm, condutorCm),
            Nome = $"{marca} #{id}", AlturaLivreCm = alturaCm, BCm = b, HCm = h,
        };
        return new PilarMemorial
        {
            Nome = pp.Nome, Id = id, Pilar = pp, Secao = OtimizadorPilar.Secao(b, h), Cargas = c, MTopo = 0.5, MBase = 7.66,
            Rho = rho, Arranjo = "8 Ø16", AsCm2 = 16.08, Fs = 1.2, Status = "PASSA", Origem = "automático",
        };
    }

    private static CargasRev09 Cargas(bool cobertura = true, double util = 80, double acid = 25, double areaCob = 53.43,
                                      string lp = "LP 20 ", double capa = 5, double sc = 500, double reacao = 37.66, double secaoViga = 0.25,
                                      double succao = 0, string tipoCob = "TEL MET + TER MET")
    {
        var c = new CargasRev09
        {
            Cobertura = new CoberturaEntrada
            {
                Considerar = cobertura, TipoCob = tipoCob, AreaM2 = areaCob, Acidental = acid,
                Utilidades = { new ItemCarga { Nome = "Iluminação e fiação", KgfM2 = util - 10 }, new ItemCarga { Nome = "Rede de sprinkler", KgfM2 = 10 } },
            },
            Lajes = { new LajeEntrada { Descricao = "LA01", Lp = lp, CapaCm = capa, Sc = sc, AreaM2 = 53.43 } },
            Vigas = { new VigaEntrada { Descricao = "L V01", SecaoM2 = secaoViga, CompM = 11.25, Repeticao = 2, ReacaoTf = reacao } },
            AreaSuccaoM2 = succao,
        };
        return c;
    }

    private static List<PilarMemorial> Portico() => new()
    {
        Pilar(1, "P01", 40, 60, 1330, Cargas()),                                                    // catálogo
        Pilar(2, "P02", 45, 65, 795, Cargas(lp: "LP 26,5", capa: 7, sc: 300, secaoViga: 0.31), condutorCm: 15),  // fora do catálogo
        Pilar(3, "P03", 40, 40, 1200, Cargas(cobertura: false, succao: 505)),                       // sem cobertura, sucção mantida
        Pilar(4, "P04", 50, 75, 1200, Cargas(util: 120, acid: 50, areaCob: 625)),                   // utilidades/acidental diferentes
        Pilar(5, "P05", 45, 65, 900, Cargas(cobertura: false), rho: null),                         // seção nova repetida, não arma
    };

    [Fact]
    public void Planilha_da_o_mesmo_Fz_que_o_plugin()
    {
        var arqs = MemorialPilares.Montar(Portico());
        var a = Assert.Single(arqs);
        Assert.Equal(5, a.Entradas.Count);
        foreach (var (fmr, fmn, fmp, fnp) in a.Conferencia)
        {
            Assert.Equal(fmp, fmr, 9);
            Assert.Equal(fnp, fmn, 9);
        }
        Assert.DoesNotContain(a.Observacoes, o => o.Contains("a planilha dá"));
        Assert.Equal(new[] { "45x65", "50x75" }, a.SecoesNovas.Select(s => s.Nome));
        Assert.Equal(2, a.Obra.Lajes.Count);                       // LP20 CP5 SC500 e LP26,5 CP7 SC300
        Assert.Equal(2, a.Obra.Vigas.Count);                       // seções 0,25 e 0,31
        Assert.Null(a.Sobrescritas[0].B5);
        Assert.Equal((null, 0.0), a.Sobrescritas[2]);              // sucção: D5 = 0
        Assert.Equal((120.0, 50.0), a.Sobrescritas[3]);
    }

    [Fact]
    public void Celulas_escritas_na_REV09()
    {
        var arqs = MemorialPilares.Montar(Portico());
        var bytes = MemorialPilares.Gerar(arqs[0], new InfoPortico("30.360", "Corte BB", "0.0.0", DateTime.Now));
        using var x = PlanilhaXlsx.Abrir(bytes);
        Assert.Equal("P01 #1", x.Ler("P1", "C1"));
        Assert.Equal("40x60", x.Ler("P1", "B2"));
        Assert.Equal("45x65", x.Ler("P2", "B2"));
        Assert.Equal("1", x.Ler("P2", "K3"));                      // condutor Ø150
        Assert.Equal("2", x.Ler("P2", "B11"));                     // 2ª laje da tabela comum
        Assert.Null(x.Ler("P3", "B4"));                            // sem cobertura
        Assert.Equal("505", x.Ler("P3", "D4"));                    // área da sucção
        Assert.False(x.TemFormula("P3", "D5"));
        Assert.True(x.TemFormula("P1", "B5"));                     // utilidades da obra (fórmula mantida)
        Assert.Equal("120", x.Ler("P4", "B5"));
        Assert.Null(x.Ler("P6", "B2"));                            // abas que sobram vazias
        Assert.Null(x.Ler("P6", "D19"));
        Assert.Equal("0", x.Ler(MemorialPilares.AbaResumo, "J7"));
        Assert.Equal("0.0186", x.Ler(MemorialPilares.AbaResumo, "J3"));
        Assert.Equal("LP 26,5", x.Ler(MemorialPilares.AbaObra, "B3"));
        Assert.Null(x.Ler(MemorialPilares.AbaObra, "A4"));
        Assert.Equal("80", x.Ler(MemorialPilares.AbaObra, "P2"));   // 70 + 10 (itens da 1ª cobertura considerada)
        Assert.Equal("45x65", x.Ler(MemorialPilares.AbaBases, "H44"));
        Assert.Equal("50x75", x.Ler(MemorialPilares.AbaBases, "H45"));
        Assert.Contains(Memoriais.AbaPlugin, x.Abas);
    }

    [Fact]
    public void Mais_de_25_pilares_em_dois_arquivos()
    {
        var p = Enumerable.Range(1, 30).Select(i => Pilar(i, $"P{i:00}", 40, 60, 1000, Cargas())).ToList();
        var arqs = MemorialPilares.Montar(p);
        Assert.Equal(new[] { 25, 5 }, arqs.Select(a => a.Entradas.Count));
        Assert.Equal("PILARES - LEVANTAMENTO DE ESFORÇOS - Corte BB (2 de 2).xlsx", MemorialPilares.NomeArquivo("Corte BB", 2, 2));
    }

    /// <summary>Exporta para a validação no Excel (só com CASSOL_MEMORIAL_PILARES).</summary>
    [Fact]
    public void Exportar_para_validacao_no_Excel()
    {
        var saida = Environment.GetEnvironmentVariable("CASSOL_MEMORIAL_PILARES");
        if (string.IsNullOrEmpty(saida)) return;
        Directory.CreateDirectory(saida);
        var indice = new JsonArray();
        var casos = new List<List<PilarMemorial>> { Portico() };
        var r = new Random(611);
        string[] lps = { "LP 15", "LP 20 ", "LP 26,5", "LP 32", "LP 40", "LP 50" };
        string[] cobs = { "TEL MET + TER MET", "TELHA W 37", "TELHA W 53E", "TEL FIB CANALETA" };
        for (int n = 0; n < 7; n++)
        {
            var l = new List<PilarMemorial>();
            int np = r.Next(1, 9);
            for (int i = 0; i < np; i++)
            {
                var c = Cargas(cobertura: r.NextDouble() < 0.7, util: r.Next(0, 13) * 10, acid: r.Next(1, 4) * 25,
                               areaCob: Math.Round(r.NextDouble() * 600, 2), lp: lps[r.Next(lps.Length)], capa: r.Next(4, 11),
                               sc: r.Next(1, 11) * 100, reacao: Math.Round(r.NextDouble() * 60, 2), secaoViga: Math.Round(0.1 + r.NextDouble() * 0.4, 4),
                               succao: r.NextDouble() < 0.5 ? Math.Round(r.NextDouble() * 400, 2) : 0, tipoCob: cobs[r.Next(cobs.Length)]);
                if (r.NextDouble() < 0.5) c.Lajes.Add(new LajeEntrada { Lp = lps[r.Next(lps.Length)], CapaCm = 5, Sc = 500, AreaM2 = Math.Round(r.NextDouble() * 80, 2) });
                if (r.NextDouble() < 0.5) c.Vigas.Add(new VigaEntrada { SecaoM2 = 0.25, CompM = 9.5, Repeticao = 1, ReacaoTf = 12.3 });
                l.Add(Pilar(i + 1, $"P{i + 1:00}", 30 + 5 * r.Next(0, 9), 30 + 5 * r.Next(0, 13), 300 + r.Next(0, 1300), c,
                            rho: Math.Round(0.004 + r.NextDouble() * 0.036, 4), condutorCm: r.NextDouble() < 0.3 ? new[] { 15.0, 20, 25 }[r.Next(3)] : null));
            }
            casos.Add(l);
        }
        for (int k = 0; k < casos.Count; k++)
        {
            var arqs = MemorialPilares.Montar(casos[k]);
            for (int f = 0; f < arqs.Count; f++)
            {
                string nome = $"pilares_{k:00}_{f}.xlsx";
                File.WriteAllBytes(Path.Combine(saida, nome), MemorialPilares.Gerar(arqs[f], new InfoPortico("teste", $"caso {k}", "0.0.0", DateTime.Now)));
                var abas = new JsonArray();
                for (int i = 0; i < arqs[f].Entradas.Count; i++)
                {
                    var c = arqs[f].Conferencia[i];
                    var rho = arqs[f].Pilares[i].Rho ?? 0.0;
                    abas.Add(new JsonObject { ["aba"] = $"P{i + 1}", ["H7"] = c.FzMaxPlugin, ["H8"] = c.FzMinPlugin, ["taxa"] = LevantamentoPilar.TaxaCA(rho) });
                }
                indice.Add(new JsonObject { ["arquivo"] = nome, ["abas"] = abas });
            }
        }
        File.WriteAllText(Path.Combine(saida, "indice.json"), indice.ToJsonString());
    }
}
