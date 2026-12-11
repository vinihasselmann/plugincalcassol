using Cassol.Dimensionamento.Core.Pilares;
using Cassol.Dimensionamento.Core.Pilares.Cargas;
using Cassol.Dimensionamento.Core.Pilares.Leitura;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>PI4b — Fz do pilar pela fonte "plugin" com as regras da REV.09 (H2…H8).</summary>
public class CargasPilarTests
{
    [Fact]
    public void Peso_proprio_igual_a_E2_da_REV09()
    {
        // P1 da REV.09: 50x60, 15,18 m, sem condutor → 0,3·15,18·2,5 = 11,385 (E2 da planilha)
        Assert.Equal(11.385, CargasPilar.PesoProprio(OtimizadorPilar.Secao(50, 60), 15.18), 9);
        // mesmo valor do motor da REV.09 com condutor Ø150 (K3 = 1)
        var lev = new EntradaPilar { Secao = "50x60", Altura = 15.18, Condutor150 = 1.0 };
        var r = LevantamentoPilar.Calcular(lev, new ObraPilares());
        Assert.Equal(r.Celulas["E2"], CargasPilar.PesoProprio(OtimizadorPilar.Secao(50, 60), 15.18, 15), 9);
    }

    [Fact]
    public void Combinacoes_como_a_REV09()
    {
        var f = new FzPilar
        {
            PesoProprio = 10, AreaCoberturaM2 = 100,
            Cargas = { new CargaNoPilar("V1", 20, 5, 8), new CargaNoPilar("V2", 10, 0, 2) },
        };
        Assert.Equal(45, f.Permanente, 9);
        Assert.Equal(10, f.Acidental, 9);
        Assert.Equal(55 * 1.1, f.FzMax, 9);
        Assert.Equal(45 - 8, f.FzMin, 9);
    }

    [Fact]
    public void Momento_de_excentricidade_RP6()
    {
        var f = new FzPilar { Cargas = { new CargaNoPilar("dir", 3, 1, 1, 0.4), new CargaNoPilar("esq", 2, 0, 0, -0.4) } };
        Assert.Equal(-(5 * 0.4) + 2 * 0.4, f.MomentoTopo, 9);
    }

    private static PilarModelo P(long id, double x, double y) =>
        new(id, "CASSOL-PREO-Pilar-R", "t", "P01", x, y, 0, 50, 60, 1, 0, 1540, 140, 1400);

    [Fact]
    public void Area_de_influencia_e_excentricidade()
    {
        var todos = new[] { 0.0, 900, 1800 }.SelectMany((y, j) => new[] { 0.0, 2446, 4892 }.Select((x, i) => P(10 * j + i, x, y))).ToList();
        var l = LeitorPortico.Ler(new PlanoCorte(-100, 900, 1, 0), todos, Array.Empty<VigaModelo>());
        Assert.Equal(12.23 * 9, CargasPilar.AreaInfluencia(l, 0), 9);       // borda: meio vão × (4,5 + 4,5)
        Assert.Equal(24.46 * 9, CargasPilar.AreaInfluencia(l, 1), 9);
        // viga no plano chegando pela direita, eixo terminando a 40 cm do eixo do pilar
        var v = new VigaModelo(1, "CASSOL-PREO-Viga-L", "t", "V1", 40, 2486, 900, 1300, 4852, 900, 1300);
        Assert.True(CargasPilar.PontaNoInicio(todos[4], v));
        Assert.Equal(0.40, CargasPilar.Excentricidade(l.Plano, todos[4], v, true), 9);
        Assert.Equal(-0.40, CargasPilar.Excentricidade(l.Plano, todos[5], v, false), 9);
        // viga perpendicular ao corte: sem excentricidade
        var vp = new VigaModelo(2, "CASSOL-PREO-Viga-L", "t", "V2", 40, 2446, 940, 1300, 2446, 1760, 1300);
        Assert.Equal(0.0, CargasPilar.Excentricidade(l.Plano, todos[4], vp, true));
    }

    [Fact]
    public void Pilar_sem_viga_recebe_a_cobertura_pela_area()
    {
        var todos = new[] { 0.0, 900, 1800 }.SelectMany((y, j) => new[] { 0.0, 2446, 4892 }.Select((x, i) => P(10 * j + i, x, y))).ToList();
        var l = LeitorPortico.Ler(new PlanoCorte(-100, 900, 1, 0), todos, Array.Empty<VigaModelo>());
        var cob = new CoberturaPilares();
        var f = CargasPilar.Montar(l, _ => null, new List<string>(), cob);
        // = REV.09 E4/E5 com a mesma área (PQ23: TEL MET + TER MET 25 kgf/m² + utilidades 80; acidental 25)
        double a = CargasPilar.AreaInfluencia(l, 1);
        Assert.Single(f[1].Cargas);
        Assert.Equal((25 + 80) / 1000.0 * a, f[1].Cargas[0].G1, 9);
        Assert.Equal(25 / 1000.0 * a, f[1].Cargas[0].Q, 9);
        var r = LevantamentoPilar.Calcular(new EntradaPilar { TipoCob = "TEL MET + TER MET", AreaCob = a }, new ObraPilares());
        Assert.Equal(r.Celulas["E4"], f[1].Cargas[0].G1, 12);
        // sem a configuração, nada é somado (comportamento antigo)
        Assert.Empty(CargasPilar.Montar(l, _ => null, new List<string>())[1].Cargas);
    }

    [Fact]
    public void Cobertura_tambem_no_pilar_com_viga_de_mezanino()
    {
        // 30.360 (2026-12-11): P02 apoia as vigas do mezanino a 8 m e vai até a cobertura metálica → cobertura pela área também
        var todos = new[] { 0.0, 900, 1800 }.SelectMany((y, j) => new[] { 0.0, 2446, 4892 }.Select((x, i) => P(10 * j + i, x, y))).ToList();
        var mezanino = new VigaModelo(1, "CASSOL-PREO-Viga-L", "t", "V1", 40, 2446, 940, 680, 2446, 1760, 680);
        var noTopo = new VigaModelo(2, "CASSOL-PREO-Viga-L", "t", "V2", 40, 4892, 940, 1325, 4892, 1760, 1325);
        var l = LeitorPortico.Ler(new PlanoCorte(-100, 900, 1, 0), todos, new[] { mezanino, noTopo });
        Assert.Single(l.Pilares[1].Vigas);
        Assert.Single(l.Pilares[2].Vigas);
        var f = CargasPilar.Montar(l, _ => null, new List<string>(), new CoberturaPilares());
        Assert.Contains(f[0].Cargas, c => c.Origem.Contains("(sem viga)"));
        Assert.Contains(f[1].Cargas, c => c.Origem.Contains("sem viga no topo"));        // viga a 6,8 m, topo a 14 m
        Assert.Empty(f[2].Cargas);                                                      // viga no topo: a cobertura vem por ela

        // pilar só do mezanino (topo bem abaixo dos outros) não recebe a cobertura
        var baixo = todos.Select(p => p.Id == 11 ? p with { ComprimentoPecaCm = 815, ComprimentoCm = 675 } : p).ToList();
        var lb = LeitorPortico.Ler(new PlanoCorte(-100, 900, 1, 0), baixo, Array.Empty<VigaModelo>());
        Assert.False(CargasPilar.ChegaNaCobertura(lb, 1));
        Assert.Empty(CargasPilar.Montar(lb, _ => null, new List<string>(), new CoberturaPilares())[1].Cargas);
    }

    [Fact]
    public void Portico_com_fonte_generica_igual_a_REV09()
    {
        // a sobrecarga genérica com Fz da REV.09 reproduz a de sempre (pórtico 0X, faixa de seções curta)
        var ent = EntradaPortico.Portico0X();
        var regra = new RegraSecoes(60, 60, 5, 400);
        var lev = new EntradaPilar { Secao = "50x60", Altura = 15.18, TipoCob = "TELHA W 53E", AreaCob = 129.0 };
        var obra = new ObraPilares();
        var a = OtimizadorPilar.DimensionarPortico(ent, ent.Pilares.Select(_ => new PilarDoPortico(OtimizadorPilar.Secao(60, 60), lev, regra)).ToList(), obra);
        var b = OtimizadorPilar.DimensionarPortico(ent, ent.Pilares.Select(_ => OtimizadorPilar.Secao(60, 60)).ToList(),
            ent.Pilares.Select(_ => (RegraSecoes?)regra).ToList(),
            (k, s) => { var r = LevantamentoPilar.Calcular(OtimizadorPilar.ComSecao(lev, s), obra); return (r.FzMax, r.FzMin); });
        Assert.Equal(a.Fz, b.Fz);
        Assert.Equal(a.Secoes, b.Secoes);
        Assert.Equal(a.Pilares.Select(p => p.Final?.Taxa), b.Pilares.Select(p => p.Final?.Taxa));
    }
}

/// <summary>RP15 — teto da TAXA-CA dos pilares editável (padrão 250; config/padroes_pilares.json + arquivo do usuário).</summary>
public class LimitesPilaresTests
{
    private static string Raiz => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    [Fact]
    public void Padrao_250_e_config_da_instalacao()
    {
        Assert.Equal(250, OtimizadorPilar.TetoTaxa);
        Assert.Equal(250, new RegraSecoes().TetoTaxa);
        Assert.Equal(250, LimitesPilares.Padrao.TaxaCaMax);
        var cfg = LimitesPilares.Carregar(Path.Combine(Raiz, "config", LimitesPilares.NomeArquivo), null);
        Assert.Equal(250, cfg.TaxaCaMax);
    }

    [Fact]
    public void Usuario_vence_o_padrao_e_ida_e_volta()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cassol-lim-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string pad = Path.Combine(dir, "p.json"), usu = Path.Combine(dir, "u.json");
            File.WriteAllText(pad, "{\"taxa_ca_max\": 230}");
            Assert.Equal(230, LimitesPilares.Carregar(pad, usu).TaxaCaMax);          // usuário ausente
            File.WriteAllText(usu, new LimitesPilares(180).Gravar());
            Assert.Equal(180, LimitesPilares.Carregar(pad, usu).TaxaCaMax);
            File.WriteAllText(usu, "{ quebrado");
            var av = new List<string>();
            Assert.Equal(230, LimitesPilares.Carregar(pad, usu, av).TaxaCaMax);
            Assert.Single(av);
            Assert.Equal(230, LimitesPilares.LerTexto("{\"taxa_ca_max\": -5}", new LimitesPilares(230)).TaxaCaMax);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Lambda_e_proporcao_editaveis()
    {
        var l = LimitesPilares.LerTexto("{\"lambda_max\": 100, \"proporcao_max\": 1.5}");
        Assert.Equal(new LimitesPilares(250, 100, 1.5), l);
        Assert.Equal(new LimitesPilares(250, 100, 1.5), LimitesPilares.LerTexto(l.Gravar()));
        Assert.Equal(2, LimitesPilares.LerTexto("{\"proporcao_max\": 0.5}").ProporcaoMax);   // < 1 → ignora
        var r = l.Aplicar(new RegraSecoes());
        Assert.Equal(100, r.LambdaMax);
        Assert.Equal(1.5, r.ProporcaoMax);
        var cfg = LimitesPilares.Carregar(Path.Combine(Raiz, "config", LimitesPilares.NomeArquivo), null);
        Assert.Equal(new LimitesPilares(250, 140, 2), cfg);
        var cob = LimitesPilares.CarregarCobertura(Path.Combine(Raiz, "config", LimitesPilares.NomeArquivo));
        Assert.Equal(new CoberturaPilares(), cob);
    }

    [Fact]
    public void Aplicar_na_regra_e_validacao()
    {
        Assert.Equal(300, new LimitesPilares(300).Aplicar(new RegraSecoes(40, 60)).TetoTaxa);
        Assert.Equal(40, new LimitesPilares(300).Aplicar(new RegraSecoes(40, 60)).FaceMinCm);
        Assert.NotNull(new LimitesPilares(0).Erro());
        Assert.Null(new LimitesPilares(250).Erro());
    }
}
