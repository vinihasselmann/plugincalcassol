using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.Pilares;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>Otimizador dos pilares (PI5) × engine/pilar_otimizador.py (tests/golden/pilar_otimizador_casos.json).</summary>
public class OtimizadorPilarTests
{
    private static readonly JsonArray Casos = JsonNode.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "golden", "pilar_otimizador_casos.json")))!.AsArray();

    public static IEnumerable<object[]> Ids() => Casos.Select(c => new object[] { (string)c!["id"]! });

    private static SecaoPilar Sec(JsonNode n) => new((string)n["nome"]!, (double)n["b"]!, (double)n["h"]!);

    private static RegraSecoes Regra(JsonNode n) =>
        new((double)n["face_min_cm"]!, (int)n["dim_max_cm"]!, (int)n["passo_cm"]!, (double)n["teto_taxa"]!,
            (double?)n["lambda_max"], (double?)n["proporcao_max"], (double?)n["lado_maior_min_cm"]);   // ausentes no golden = sem limite (como foi gerado)

    private static object Sec(SecaoPilar s) => new Dictionary<string, object?> { ["nome"] = s.Nome, ["b"] = s.B, ["h"] = s.H };

    private static object Pilar(ResultadoPilar r) => new Dictionary<string, object?>
    {
        ["nome"] = r.Nome,
        ["atual"] = Sec(r.Atual),
        ["esforcos"] = r.Esforcos,
        ["tentativas"] = r.Tentativas.Select(t => new Dictionary<string, object?>
        {
            ["secao"] = Sec(t.Secao), ["arma"] = t.Arma, ["motivo"] = t.Motivo, ["fi"] = t.Fi, ["nLadoX"] = t.NLadoX,
            ["nLadoY"] = t.NLadoY, ["nBarras"] = t.NBarras, ["areaAs"] = t.AreaAs, ["rho"] = t.Rho, ["taxa"] = t.Taxa,
            ["fsMin"] = t.FsMin, ["obs"] = t.Obs,
            ["opcoes"] = t.Opcoes.Select(o => new Dictionary<string, object?> { ["fi"] = o.Fi, ["obs"] = o.Obs, ["area"] = o.Area }).ToList(),
        }).ToList(),
    };

    /// <summary>Compara dicionário/lista montado do resultado C# com o nó do golden.</summary>
    private static void Comparar(JsonNode? esperado, object? atual, string caminho)
    {
        if (esperado is JsonObject obj)
        {
            var dic = Assert.IsType<Dictionary<string, object?>>(atual);
            foreach (var (k, v) in obj) Comparar(v, dic[k], $"{caminho}.{k}");
            return;
        }
        if (esperado is JsonArray arr && atual is System.Collections.IEnumerable en && atual is not string)
        {
            var lista = en.Cast<object?>().ToList();
            Assert.True(arr.Count == lista.Count, $"{caminho}: tamanho {lista.Count} × {arr.Count}");
            for (int i = 0; i < arr.Count; i++) Comparar(arr[i], lista[i], $"{caminho}[{i}]");
            return;
        }
        PCalcTests.Comparar(esperado, atual, caminho);
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void Igual_ao_Python(string id)
    {
        var c = Casos.First(x => (string)x!["id"]! == id)!;
        var e = c["entrada"]!;
        if ((string)c["tipo"]! == "pilar")
        {
            var esf = OtimizadorPilar.EsforcosPCalc((double)e["fz_max"]!, (double)e["fz_min"]!, (double)e["m_topo"]!, (double)e["m_base"]!);
            var r = OtimizadorPilar.Otimizar(id, Sec(e["secao"]!), (double)e["altura_tramo"]!, esf, regra: Regra(e["regra"]!));
            Comparar(c["saida"], Pilar(r), id);
            // em paralelo (lotes de 4) o resultado é o mesmo
            var rp4 = OtimizadorPilar.Otimizar(id, Sec(e["secao"]!), (double)e["altura_tramo"]!, esf, regra: Regra(e["regra"]!), paralelo: 4);
            Comparar(c["saida"], Pilar(rp4), id + "(paralelo)");
            return;
        }
        var (lev, obra) = LevantamentoPilarTests.Entradas(e);
        var ent = EntradaPortico.Portico0X();
        var pilares = ent.Pilares.Select(_ => new PilarDoPortico(Sec(e["secao_inicial"]!), lev, Regra(e["regra"]!))).ToList();
        var rp = OtimizadorPilar.DimensionarPortico(ent, pilares, obra, paralelo: 4);
        var meu = new Dictionary<string, object?>
        {
            ["iteracoes"] = rp.Iteracoes,
            ["secoes"] = rp.Secoes.Select(Sec).ToList(),
            ["fz"] = rp.Fz.Select(f => new[] { f.FzMax, f.FzMin }).ToList(),
            ["pilares"] = rp.Pilares.Select(Pilar).ToList(),
        };
        Comparar(c["saida"], meu, id);
    }

    [Fact]
    public void AM_P1_secao_manual_fica_e_o_portico_e_recalculado_com_ela()
    {
        var ent = EntradaPortico.Portico0X();
        int n = ent.Pilares.Count;
        var ini = Enumerable.Repeat(OtimizadorPilar.Secao(50, 60), n).ToList();
        var regras = Enumerable.Repeat<RegraSecoes?>(new RegraSecoes(), n).ToList();
        (double, double) Fz(int k, SecaoPilar s) => (157.16, 129.33);
        var auto = OtimizadorPilar.DimensionarPortico(ent, ini, regras, Fz, paralelo: 4);
        var forcadas = new SecaoPilar?[n];
        forcadas[0] = OtimizadorPilar.Secao(70, 70);
        var man = OtimizadorPilar.DimensionarPortico(ent, ini, regras, Fz, paralelo: 4, forcadas: forcadas);
        Assert.Equal("70x70", man.Secoes[0].Nome);
        Assert.True(man.Pilares[0].Manual);
        var t = Assert.Single(man.Pilares[0].Tentativas);
        Assert.True(t.Arma);
        Assert.False(auto.Pilares[0].Manual);
        // a rigidez do pilar mudou → o pórtico (momentos) muda
        Assert.NotEqual(auto.Portico.Pior[0].MBase, man.Portico.Pior[0].MBase);
    }

    [Fact]
    public void Mesma_marca_mesma_secao_unificar()
    {
        // em termos do modelo (Largura, Altura): o 2º tem a Largura no plano (gira) → 40x60 (b×h) = Largura 60, Altura 40
        var s = new[] { OtimizadorPilar.Secao(50, 60), OtimizadorPilar.Secao(40, 60), OtimizadorPilar.Secao(30, 30) };
        var g = new GrupoSecao?[] { new("P02", false), new("P02", true), null };
        var u = OtimizadorPilar.Unificar(s, g);
        // Largura = max(50, 60) = 60, Altura = max(60, 40) = 60
        Assert.Equal("60x60", u[0].Nome);
        Assert.Equal("60x60", u[1].Nome);
        Assert.Equal("30x30", u[2].Nome);
        // seção forçada (manual) não muda, mas entra no máximo
        var f = new SecaoPilar?[] { null, OtimizadorPilar.Secao(40, 70), null };
        var uf = OtimizadorPilar.Unificar(new[] { s[0], f[1]!, s[2] }, g, f);
        Assert.Equal("70x60", uf[0].Nome);      // forçado 40x70 girado = Largura 70, Altura 40 → Largura max(50, 70), Altura max(60, 40)
        Assert.Equal("40x70", uf[1].Nome);
    }

    [Fact]
    public void Mesma_marca_mesma_secao_no_portico()
    {
        // usuário 2026-12-11: pilares da mesma marca de tipo não podem sair com seções diferentes
        var ent = EntradaPortico.Portico0X();
        int n = ent.Pilares.Count;
        var ini = Enumerable.Repeat(OtimizadorPilar.Secao(50, 60), n).ToList();
        var regras = Enumerable.Repeat<RegraSecoes?>(new RegraSecoes(30, 100, 10), n).ToList();
        (double, double) Fz(int k, SecaoPilar s) => k == 0 ? (157.16, 129.33) : (40.0, 20.0);
        var livre = OtimizadorPilar.DimensionarPortico(ent, ini, regras, Fz, paralelo: 4);
        Assert.NotEqual(livre.Secoes[0].Nome, livre.Secoes[1].Nome);       // sem grupo: saem diferentes
        var grupos = Enumerable.Repeat<GrupoSecao?>(new GrupoSecao("P02", false), n).ToList();
        var r = OtimizadorPilar.DimensionarPortico(ent, ini, regras, Fz, paralelo: 4, grupos: grupos);
        Assert.All(r.Secoes, x => Assert.Equal(r.Secoes[0].Nome, x.Nome));
        Assert.All(r.Pilares, p => { Assert.True(p.Final is not null); Assert.Equal(r.Secoes[0].Nome, p.Final!.Secao.Nome); });
    }

    [Fact]
    public void AM7_secao_manual_fora_das_regras_so_avisa()
    {
        var av = OtimizadorPilar.AvisosSecaoManual(OtimizadorPilar.Secao(20, 60), new RegraSecoes(), 12.0);
        Assert.Contains(av, a => a.StartsWith("menor face 20"));
        Assert.Contains(av, a => a.StartsWith("proporção 3"));
        Assert.Contains(av, a => a.StartsWith("λ "));
        Assert.Empty(OtimizadorPilar.AvisosSecaoManual(OtimizadorPilar.Secao(50, 50), new RegraSecoes(), 5.0));
        var r = OtimizadorPilar.Manual("P", OtimizadorPilar.Secao(30, 40), 5.0,
            OtimizadorPilar.EsforcosPCalc(157.16, 129.33, 0, 37.47), regra: new RegraSecoes(TetoTaxa: 1));
        Assert.True(r.Final is not null || r.Tentativas[0].Motivo.Length > 0);
        if (r.Final is not null) Assert.Contains(r.Avisos, a => a.Contains("acima do teto"));
        Assert.Equal(81, OtimizadorPilar.ListaManual().Count);   // 20…100 de 10 em 10, as duas faces = 9 × 9
    }

    [Fact]
    public void Esforcos_como_digitados_no_PCalc()
    {
        var esf = OtimizadorPilar.EsforcosPCalc(157.16404, 129.3314, 0.0, 37.47230514236717);
        Assert.Equal(new[] { -157.16, 0.0, 0.0, 37.47, 3.75 }, esf[0]);
        Assert.Equal(new[] { -129.33, 0.0, 0.0, 37.47, 3.75 }, esf[1]);
    }

    [Fact]
    public void Candidatas_de_10_em_10_pela_area()
    {
        // PQ25: de 10 em 10 como a SEÇÃO_PILAR da planilha, seção mínima 30x40
        Assert.Equal(new[] { "50x50", "50x60", "60x50", "60x60" },
            OtimizadorPilar.Candidatas(new RegraSecoes(50, 60)).Select(s => s.Nome).ToArray());
        var semLimite = new RegraSecoes(LambdaMax: null, ProporcaoMax: null);
        Assert.Equal(63, OtimizadorPilar.Candidatas(semLimite).Count);           // 30…100 cm, as duas orientações, sem 30x30
        Assert.Equal("30x40", OtimizadorPilar.Candidatas(semLimite)[0].Nome);
        Assert.Equal(51, OtimizadorPilar.Candidatas().Count);                    // RP16: proporção ≤ 2
        // regra antiga (golden): 5 em 5, sem lado mínimo
        Assert.Equal(new[] { "50x50", "50x55", "55x50", "50x60", "60x50", "55x55", "55x60", "60x55", "60x60" },
            OtimizadorPilar.Candidatas(new RegraSecoes(50, 60, 5, LadoMaiorMinCm: null)).Select(s => s.Nome).ToArray());
    }

    [Fact]
    public void Face_minima_pelo_bw_da_viga()
    {
        Assert.Equal(new[] { "30x40", "40x30", "40x40" },
            OtimizadorPilar.Candidatas(new RegraSecoes(20, 45).ComBw(22)).Select(s => s.Nome).ToArray());
        var c = OtimizadorPilar.Candidatas(new RegraSecoes(20, 45).ComBw(32));
        Assert.Equal("40x40", c[0].Nome);                                // 32 → próximo múltiplo de 10
        Assert.All(c, s => Assert.True(Math.Min(s.B, s.H) >= 0.4 - 1e-9));
        var bw40 = OtimizadorPilar.Candidatas(new RegraSecoes().ComBw(40));
        Assert.Equal("40x40", bw40[0].Nome);
        Assert.Equal(15, new RegraSecoes(15).ComBw(10).FaceMinCm);      // regra guarda o maior; o piso de 20 vale na grade
        Assert.Equal("20x40", OtimizadorPilar.Candidatas(new RegraSecoes(15))[0].Nome);   // piso 20; lado maior ≥ 40
    }

    [Fact]
    public void Minimo_das_iteracoes_so_cresce()
    {
        var c = OtimizadorPilar.Candidatas(new RegraSecoes(30, 60), OtimizadorPilar.Secao(40, 50));
        Assert.Equal("40x50", c[0].Nome);
        Assert.All(c, s => Assert.True(s.B >= 0.4 - 1e-9 && s.H >= 0.5 - 1e-9));
    }

    [Fact]
    public void Levantamento_usa_area_da_secao_fora_da_BASES()
    {
        var (lev, obra) = LevantamentoPilarTests.Entradas(Casos.First(x => (string)x!["tipo"]! == "portico")!["entrada"]!);
        var a = LevantamentoPilar.Calcular(OtimizadorPilar.ComSecao(lev, OtimizadorPilar.Secao(50, 60)), obra);
        var b = LevantamentoPilar.Calcular(lev.ComSecao("50x60"), obra);   // 50x60 existe na BASES: mesmo peso
        Assert.Equal(b.FzMax, a.FzMax, 12);
        var c = LevantamentoPilar.Calcular(OtimizadorPilar.ComSecao(lev, OtimizadorPilar.Secao(45, 55)), obra);
        Assert.True(c.FzMax < a.FzMax && c.FzMax > 0);
    }

    [Fact]
    public void RP16_esbeltez_e_proporcao()
    {
        Assert.Equal(166.27687752661222, OtimizadorPilar.Esbeltez(25, 12.0), 9);
        var c = OtimizadorPilar.Candidatas(new RegraSecoes(), null, 12.0);       // P03 da 30.360: 12 m livres
        Assert.Equal("30x40", c[0].Nome);                                     // √12·1200/140 = 29,7
        Assert.All(c, s => Assert.True(Math.Max(s.B, s.H) <= 2 * Math.Min(s.B, s.H) + 1e-9));
        Assert.All(c, s => Assert.True(OtimizadorPilar.Esbeltez(Math.Min(s.B, s.H) * 100, 12.0) <= 140 + 1e-9));
        Assert.DoesNotContain(c, s => s.Nome == "25x90" || s.Nome == "30x70");
        Assert.Contains(c, s => s.Nome == "30x60");
        Assert.Equal("40x40", OtimizadorPilar.Candidatas(new RegraSecoes().ComBw(40), null, 6.75)[0].Nome);
    }
}
