using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPL;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>Etapa 5 — agrupamento por marca, moda do vão e cenários de laje, com dados falsos (sem Revit).</summary>
public class LeituraTests
{
    private static PadroesProjeto Padroes() =>
        PadroesProjeto.CarregarArquivo(Path.Combine(AppContext.BaseDirectory, "config", PadroesProjeto.NomeArquivo));

    private static readonly LajeLida LA02 = new() { Marca = "LA02", Modelo = "LP20", VaoLajeCm = 780, SobrecargaTotal = 1000, CapaCm = 5, EstruturaCm = 20, Id = 2 };
    private static readonly LajeLida LA01 = new() { Marca = "LA01", Modelo = "LP26,5", VaoLajeCm = 780, SobrecargaTotal = 2000, CapaCm = 7, EstruturaCm = 26.5, Id = 1 };
    private static readonly LajeLida InLoco = new() { Marca = "", Modelo = "", EstruturaCm = 20, Id = 6701192 };

    private static int _id = 100;
    private static VigaLida V(string marca, double comp, LajeLida? esq = null, LajeLida? dir = null,
                              string tipo = "L90-40x65cm-V05", double h = 90, double hsup = 25) => new()
    {
        Id = _id++, Marca = marca, NomeTipo = tipo, H = h, Bw = 40, Hsup = hsup, AssentoLargura = 20,
        ComprimentoCm = comp, LajeEsquerda = esq, LajeDireita = dir,
        StatusPisos = esq is null && dir is null ? "SEM_LAJE" : "OK",
    };

    [Fact]
    public void Padroes_do_projeto_carregam_do_json()
    {
        var p = Padroes();
        Assert.Equal(200, p.Rev);
        Assert.Equal(5, p.CapaSeAusente);
        Assert.Equal("II", p.Base.Caa);
        Assert.Equal(50, p.Base.Fck);
        Assert.Equal("comercial", p.Base.Uso);
    }

    [Fact]
    public void Moda_do_exemplo_do_prompt_5x5_10x65_5x4_da_650()
    {
        var comps = Enumerable.Repeat(500.0, 5).Concat(Enumerable.Repeat(650.0, 10)).Concat(Enumerable.Repeat(400.0, 5));
        Assert.Equal(650, AgrupadorVigas.Moda(comps, out var hist));
        Assert.Equal(new[] { (400.0, 5), (500.0, 5), (650.0, 10) }, hist);
    }

    [Fact]
    public void Moda_empate_usa_o_maior_e_absorve_ruido_do_revit()
    {
        // 307,399 e 307,404 (obra real) são o mesmo comprimento
        Assert.Equal(947.5, AgrupadorVigas.Moda(new[] { 307.399, 307.404, 947.46, 947.46 }, out var hist));
        Assert.Equal(2, hist.Count);
        Assert.Null(AgrupadorVigas.Moda(Array.Empty<double>(), out _));
    }

    [Fact]
    public void Agrupa_por_marca_monta_entrada_com_bf_vao_capa_e_acidental()
    {
        var vigas = new[] { V("V07", 952.8, dir: LA02), V("V07", 952.8, esq: LA02), V("V07", 656.9, dir: LA02) };
        var g = Assert.Single(AgrupadorVigas.Agrupar(vigas, Padroes()));
        Assert.Equal("V07", g.Marca);
        Assert.Equal(952.8, g.VaoCm);
        Assert.True(g.Pronto);
        var c = Assert.Single(g.Cenarios);
        Assert.Equal(3, c.NPecas);
        var e = c.Entrada;
        Assert.Equal(9.528, e.Vao, 9);
        Assert.Equal(90, e.H);
        Assert.Equal(40, e.Bw);
        Assert.Equal(20, e.Bf);              // bw − ASSENTO-Largura
        Assert.Equal("LP20", e.Laje);
        Assert.Equal(5, e.Capa);
        Assert.Equal(200, e.Rev);
        Assert.Equal(800, e.Acd);            // LAJE-Sobrecarga − rev
        Assert.Equal(7.8, e.VaoLaje, 9);
        Assert.Empty(c.Avisos);              // hsup 25 = LP20 + capa 5
        Assert.Contains(g.Avisos, a => a.Contains("moda"));
    }

    [Fact]
    public void P18_marca_com_lajes_compativeis_diferentes_vira_dois_cenarios()
    {
        var la03 = LA02 with { Marca = "LA03", SobrecargaTotal = 500, Id = 3 };
        var vigas = Enumerable.Range(0, 4).Select(_ => V("V07", 952.8, dir: la03))
                              .Concat(new[] { V("V07", 947.46, dir: LA02), V("V07", 647.27, InLoco, LA02) });
        var g = Assert.Single(AgrupadorVigas.Agrupar(vigas, Padroes()));
        Assert.Equal(952.8, g.VaoCm);        // faixa 947,5…952,8 → o maior
        Assert.Equal(new[] { "LA03", "LA02" }, g.Cenarios.Select(c => c.Laje.Rotulo));
        Assert.Equal(new[] { 4, 2 }, g.Cenarios.Select(c => c.NPecas));
        Assert.All(g.Cenarios, c => Assert.False(c.Incompativel));
        Assert.Equal(9.528, g.Cenarios[0].Entrada.Vao, 9);
        Assert.Equal((300.0, 800.0), (g.Cenarios[0].Entrada.Acd, g.Cenarios[1].Entrada.Acd));
        Assert.Contains(g.Avisos, a => a.Contains("pior caso"));
        Assert.Contains(g.Avisos, a => a.Contains("ignorado"));   // P20: piso in loco do outro lado
    }

    [Fact]
    public void V05_real_laje_mais_alta_que_o_assento_fica_incompativel_e_fora_do_pior_caso()
    {
        // obra real: V05 (assento 25) com 10 peças em LA02 (LP20) e 3 em LA01 (LP26,5 não cabe)
        var vigas = Enumerable.Range(0, 8).Select(_ => V("V05", 947.46, dir: LA02))
            .Concat(new[] { V("V05", 582.46, dir: LA02), V("V05", 312.46, dir: LA02),
                            V("V05", 312.46, dir: LA01), V("V05", 307.4, dir: LA01), V("V05", 647.27, InLoco, LA01) });
        var g = Assert.Single(AgrupadorVigas.Agrupar(vigas, Padroes()));
        Assert.Equal(947.5, g.VaoCm);
        Assert.Equal(new[] { (false, 10), (true, 3) }, g.Cenarios.Select(c => (c.Incompativel, c.NPecas)));
        Assert.True(g.Pronto);
        Assert.Contains(g.Avisos, a => a.StartsWith("PEÇAS INCOMPATÍVEIS: 3 peça(s) apoiam LA01"));
        Assert.DoesNotContain(g.Avisos, a => a.Contains("dimensiona pelo pior caso"));
        Assert.DoesNotContain(g.Cenarios[1].Avisos, a => a.Contains("ASSENTO-Altura"));   // não repete o P19
        Assert.Equal(new[] { "LA02" }, AvaliacoesSemOtimizar(g));
        // só incompatível → não fica pronto
        var so = Assert.Single(AgrupadorVigas.Agrupar(new[] { V("V09", 500, dir: LA01) }, Padroes()));
        Assert.False(so.Pronto);
    }

    private static IEnumerable<string> AvaliacoesSemOtimizar(GrupoViga g) =>
        g.Cenarios.Where(c => !c.Incompativel).Select(c => c.Laje.Rotulo);

    [Fact]
    public void P19_assento_diferente_de_laje_mais_capa_gera_aviso()
    {
        // obra real: V06 assento 31,5 com LP26,5 + capa 7 = 33,5 (cabe, mas não bate)
        var g = Assert.Single(AgrupadorVigas.Agrupar(new[] { V("V06", 849.9, dir: LA01, tipo: "L90-40x58.5cm-V06", hsup: 31.5) }, Padroes()));
        var c = Assert.Single(g.Cenarios);
        Assert.False(c.Incompativel);
        Assert.Contains(c.Avisos, a => a.Contains("ASSENTO-Altura 31,5") && a.Contains("33,5"));
    }

    [Fact]
    public void Moda_por_faixas_de_10cm_V07_da_obra_real()
    {
        var v07 = new[] { 218.271, 218.271, 223.271, 307.399, 307.399, 307.404, 312.459, 434.334, 642.216, 647.271,
                          654.675, 656.889, 657.747, 763.73, 763.73, 783.61, 788.666, 891.99, 947.46, 947.46,
                          952.55, 952.63, 952.799, 953.098 };
        Assert.Equal(953.1, AgrupadorVigas.Moda(v07, out var hist, out var faixas));
        Assert.Equal((953.1, 6), faixas.Last());
        Assert.Equal((312.5, 4), faixas.Single(f => f.Cm < 400 && f.Cm > 300));
        Assert.Equal(19, hist.Count);        // histograma bruto mantido para o relatório
    }

    [Fact]
    public void P20_lado_com_LP_vence_e_dois_LP_diferentes_entram_os_dois()
    {
        var av = new List<string>();
        Assert.Equal(new[] { LA01 }, AgrupadorVigas.LajesDaInstancia(V("X", 500, InLoco, LA01), av));
        Assert.Equal(new[] { LA02, LA01 }, AgrupadorVigas.LajesDaInstancia(V("X", 500, LA02, LA01), av));
        Assert.Equal(new[] { LA02 }, AgrupadorVigas.LajesDaInstancia(V("X", 500, LA02, LA02), av));
        Assert.Empty(AgrupadorVigas.LajesDaInstancia(V("X", 500, InLoco), av));
        Assert.Empty(AgrupadorVigas.LajesDaInstancia(V("X", 500), av));
        Assert.Contains(av, a => a.Contains("sem laje apoiada"));
        Assert.Contains(av, a => a.Contains("dois lados"));
    }

    [Fact]
    public void Marca_vazia_ou_zero_forma_grupo_proprio_com_aviso_e_fica_por_ultimo()
    {
        var g = AgrupadorVigas.Agrupar(new[] { V("", 500, dir: LA02), V("0", 500, dir: LA02), V("V01", 500, dir: LA02) }, Padroes());
        Assert.Equal(new[] { "V01", "" }, g.Select(x => x.Marca));
        Assert.Equal(2, g[1].Instancias.Count);
        Assert.Contains(g[1].Avisos, a => a.Contains("Marca de tipo vazia"));
    }

    [Fact]
    public void Sem_laje_ou_secao_incompleta_nao_fica_pronto()
    {
        var semLaje = Assert.Single(AgrupadorVigas.Agrupar(new[] { V("V01", 500) }, Padroes()));
        Assert.False(semLaje.Pronto);
        Assert.Contains(semLaje.Avisos, a => a.Contains("nenhuma laje LP"));

        var incompleta = V("V02", 500, dir: LA02) with { AssentoLargura = null };
        var g = Assert.Single(AgrupadorVigas.Agrupar(new[] { incompleta }, Padroes()));
        Assert.False(g.Pronto);
        Assert.Contains(g.Avisos, a => a.Contains("ASSENTO-Largura"));
    }

    [Fact]
    public void Tipos_diferentes_na_mesma_marca_usa_o_mais_frequente()
    {
        var vigas = new[] { V("V06", 783, dir: LA01, tipo: "L90-40x58.5cm-V06", hsup: 31.5), V("V06", 850, dir: LA01, tipo: "L90-40x58.5cm-V06", hsup: 31.5),
                            V("V06", 580, dir: LA01, tipo: "L85-40x51.5cm", h: 85, hsup: 33.5) };
        var g = Assert.Single(AgrupadorVigas.Agrupar(vigas, Padroes()));
        Assert.Equal("L90-40x58.5cm-V06", g.Secao!.NomeTipo);
        Assert.Contains(g.Avisos, a => a.Contains("2 tipos diferentes"));
        Assert.Equal(850, g.VaoCm);          // empate 1×/1×/1× → o maior
    }

    [Fact]
    public void Capa_ausente_usa_padrao_e_sobrecarga_menor_que_rev_zera_acidental()
    {
        var laje = LA02 with { CapaCm = null, SobrecargaTotal = 150 };
        var c = Assert.Single(Assert.Single(AgrupadorVigas.Agrupar(new[] { V("V01", 500, dir: laje) }, Padroes())).Cenarios);
        Assert.Equal(5, c.Entrada.Capa);
        Assert.Equal(0, c.Entrada.Acd);
        Assert.Contains(c.Avisos, a => a.Contains("capa não encontrada"));
        Assert.Contains(c.Avisos, a => a.Contains("acidental = 0"));
    }

    [Fact]
    public void Pior_caso_ordena_nao_passou_depois_maior_secao_depois_taxas()
    {
        static ResultadoOtimizacao R(bool passou, double h) =>
            new() { Passou = passou, Secao = new SecaoL($"L{h}", 40, 20, h) };
        var lista = new[] { R(true, 70), R(false, 60), R(true, 90) }.ToList();
        lista.Sort(DimensionadorGrupo.CompararExigencia);
        Assert.Equal(new[] { (false, 60.0), (true, 90.0), (true, 70.0) }, lista.Select(r => (r.Passou, r.Secao!.H)));
    }

    [Fact]
    public void Pior_caso_com_o_otimizador_escolhe_a_laje_mais_carregada()
    {
        var leve = LA02 with { Marca = "LA03", SobrecargaTotal = 500 };
        var vigas = new[] { V("V07", 650, dir: leve), V("V07", 650, dir: leve), V("V07", 650, dir: LA02 with { SobrecargaTotal = 1500 }) };
        var g = Assert.Single(AgrupadorVigas.Agrupar(vigas, Padroes()));
        var r = DimensionadorGrupo.Dimensionar(g);
        Assert.Equal(2, r.Avaliacoes.Count);
        Assert.NotNull(r.Escolhido);
        // o escolhido é o mais exigente de todos
        Assert.All(r.Avaliacoes, a => Assert.True(DimensionadorGrupo.CompararExigencia(r.Escolhido!.Resultado, a.Resultado) <= 0));
        Assert.Contains(r.Avisos, a => a.StartsWith("pior caso"));
        // a solução escolhida atende o próprio cenário quando passou
        var e = r.Escolhido!.Resultado;
        if (e.Passou)
            Assert.True(DimensionadorGrupo.Atende(r.Escolhido.Cenario.Entrada, e.Secao!, e.Layout!, new ConfigOtimizador()));
    }
}
