using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPL;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>Etapa 6 — entradas editáveis por marca (EditorEntradas) e linha de resultado (ResumoResultado).</summary>
public class EntradasTests
{
    private static PadroesProjeto Padroes() =>
        PadroesProjeto.CarregarArquivo(Path.Combine(AppContext.BaseDirectory, "config", PadroesProjeto.NomeArquivo));

    private static readonly LajeLida LA02 = new() { Marca = "LA02", Modelo = "LP20", VaoLajeCm = 780, SobrecargaTotal = 1000, CapaCm = 5, EstruturaCm = 20, Id = 2 };
    private static readonly LajeLida LA01 = new() { Marca = "LA01", Modelo = "LP26,5", VaoLajeCm = 780, SobrecargaTotal = 2000, CapaCm = 7, EstruturaCm = 26.5, Id = 1 };

    private static int _id = 500;
    private static VigaLida V(string marca, double? comp, LajeLida? dir = null, double hsup = 25) => new()
    {
        Id = _id++, Marca = marca, NomeTipo = "L90-40x65cm-" + marca, H = 90, Bw = 40, Hsup = hsup, AssentoLargura = 20,
        ComprimentoCm = comp, LajeDireita = dir, StatusPisos = dir is null ? "SEM_LAJE" : "OK",
    };

    /// <summary>V05 da obra real: 10 peças em LA02, 3 em LA01 (incompatível).</summary>
    private static GrupoViga V05() => Assert.Single(AgrupadorVigas.Agrupar(
        Enumerable.Range(0, 8).Select(_ => V("V05", 947.46, LA02))
            .Concat(new[] { V("V05", 582.46, LA02), V("V05", 312.46, LA02), V("V05", 312.46, LA01), V("V05", 307.4, LA01), V("V05", 647.27, LA01) }),
        Padroes()));

    [Fact]
    public void Inicial_preenche_com_o_modelo_e_os_padroes_da_obra()
    {
        var p = Padroes();
        var obra = EntradasObra.De(p.Base);
        var m = EditorEntradas.Inicial(V05(), obra, p);
        Assert.Equal("V05", m.Marca);
        Assert.False(m.SobrescreverObra);
        Assert.Equal(("II", 50.0, 35.0, 40.0), (m.Caa, m.Fck, m.Fckj, m.FckCp));
        Assert.Equal(947.5, m.VaoCm);
        Assert.Equal(0, m.HPar);
        Assert.Equal(2, m.Pontuais.Length);
        Assert.Equal(new[] { "LA02", "LA01" }, m.Lajes.Select(l => l.Rotulo));
        var la02 = m.Lajes[0];
        Assert.Equal(("LP20", 10, 5.0, false, 780.0, 200.0, 800.0, "comercial"),
                     (la02.Modelo, la02.NPecas, la02.Capa, la02.Incompativel, la02.VaoLajeCm, la02.Rev, la02.Acd, la02.Uso));
        Assert.True(m.Lajes[1].Incompativel);
        Assert.Empty(EditorEntradas.Validar(obra, m));
    }

    [Fact]
    public void Aplicar_leva_as_edicoes_para_todos_os_cenarios()
    {
        var p = Padroes();
        var obra = EntradasObra.De(p.Base) with { Fck = 45 };
        var g = V05();
        var m = EditorEntradas.Inicial(g, obra, p);
        m = m with
        {
            VaoCm = 960, HPar = 2.5,
            Pontuais = new[] { new CargaPontual { X = 3, G1 = 1, G2 = 0.5, Q = 2 }, new CargaPontual() },
            Lajes = m.Lajes.Select(l => l.Rotulo == "LA02" ? l with { Acd = 500, Uso = "garagem", VaoLajeCm = 800 } : l).ToList(),
        };
        var a = EditorEntradas.Aplicar(g, obra, m);
        Assert.Equal(960, a.VaoCm);
        Assert.True(a.Pronto);
        var e = a.Cenarios[0].Entrada;
        Assert.Equal((9.6, 2.5, 45.0, "II"), (e.Vao, e.HPar, e.Fck, e.Caa));
        Assert.Equal((500.0, "garagem", 8.0, "LP20", 5.0), (e.Acd, e.Uso, e.VaoLaje, e.Laje, e.Capa));
        Assert.Equal(new CargaPontual { X = 3, G1 = 1, G2 = 0.5, Q = 2 }, e.Pontuais[0]);
        Assert.True(a.Cenarios[1].Incompativel);            // continua fora do pior caso
        Assert.Equal(9.6, a.Cenarios[1].Entrada.Vao);
        Assert.Equal((90.0, 40.0, 20.0), (e.H, e.Bw, e.Bf));  // seção não muda

        // sobrescrita por marca vence o padrão da obra
        var s = EditorEntradas.Aplicar(g, obra, m with { SobrescreverObra = true, Caa = "III", Fck = 40, Fckj = 30, FckCp = 30 });
        Assert.Equal(("III", 40.0, 30.0, 30.0), (s.Cenarios[0].Entrada.Caa, s.Cenarios[0].Entrada.Fck, s.Cenarios[0].Entrada.Fckj, s.Cenarios[0].Entrada.FckCp));
    }

    [Fact]
    public void Validar_aponta_dados_invalidos()
    {
        var p = Padroes();
        var obra = EntradasObra.De(p.Base);
        var m = EditorEntradas.Inicial(V05(), obra, p) with
        {
            VaoCm = 0,
            Pontuais = new[] { new CargaPontual { X = 0, Q = 1 }, new CargaPontual() },
        };
        m = m with { Lajes = m.Lajes.Select(l => l with { Uso = "hospital", VaoLajeCm = 0 }).ToList() };
        var erros = EditorEntradas.Validar(obra, m);
        Assert.Contains(erros, x => x.Contains("vão de cálculo"));
        Assert.Contains(erros, x => x.StartsWith("carga pontual 1"));
        Assert.Contains(erros, x => x.Contains("uso \"hospital\""));
        Assert.Contains(erros, x => x.Contains("LA02: informe o vão da laje"));
        Assert.DoesNotContain(erros, x => x.StartsWith("LA01"));   // incompatível não é validada
        Assert.Throws<ArgumentException>(() => EditorEntradas.Aplicar(V05(), obra, m));
        Assert.Contains(EditorEntradas.Validar(obra with { Fckj = 60 }, m), x => x.StartsWith("fckj"));
    }

    [Fact]
    public void Marca_sem_laje_recebe_laje_manual_e_fica_pronta()
    {
        var p = Padroes();
        var obra = EntradasObra.De(p.Base);
        var g = Assert.Single(AgrupadorVigas.Agrupar(new[] { V("V01", 600) }, p));
        Assert.False(g.Pronto);
        Assert.Contains("sem laje", ResumoResultado.MotivoNaoPronto(g));
        Assert.Equal(StatusLinha.Erro, ResumoResultado.Inicial(g).Status);

        var m = EditorEntradas.Inicial(g, obra, p);
        var l = Assert.Single(m.Lajes);
        Assert.True(l.Manual);
        Assert.Equal("", l.Modelo);                         // não assume LP: o projetista escolhe
        Assert.Contains(EditorEntradas.Validar(obra, m), x => x.Contains("escolha o modelo da laje"));
        var a = EditorEntradas.Aplicar(g, obra, m with { Lajes = new[] { l with { Modelo = "LP20", Acd = 300 } } });
        Assert.True(a.Pronto);
        Assert.Equal("LP20", a.Cenarios[0].Entrada.Laje);
        Assert.Null(ResumoResultado.MotivoNaoPronto(a));

        // laje manual que não cabe no assento → incompatível
        var b = EditorEntradas.Aplicar(g, obra, m with { Lajes = new[] { l with { Modelo = "LP32" } } });
        Assert.True(b.Cenarios[0].Incompativel);
        Assert.False(b.Pronto);
    }

    [Fact]
    public void Marca_sem_comprimento_pede_o_vao_na_janela()
    {
        var p = Padroes();
        var obra = EntradasObra.De(p.Base);
        var g = Assert.Single(AgrupadorVigas.Agrupar(new[] { V("V02", null, LA02) }, p));
        Assert.NotNull(g.EntradaBase);
        Assert.False(g.Pronto);
        Assert.Contains("vão", ResumoResultado.MotivoNaoPronto(g));
        var m = EditorEntradas.Inicial(g, obra, p);
        Assert.Equal(0, m.VaoCm);
        Assert.True(EditorEntradas.Aplicar(g, obra, m with { VaoCm = 700 }).Pronto);
    }

    [Fact]
    public void Resumo_do_V05_reduz_secao_e_fica_laranja()
    {
        var g = V05();
        Assert.Equal(StatusLinha.Pendente, ResumoResultado.Inicial(g).Status);
        var r = ResumoResultado.De(g, DimensionadorGrupo.Dimensionar(g));
        Assert.Equal(StatusLinha.Passa, r.Status);
        Assert.Equal("PASSA", r.StatusTexto);
        Assert.Equal("LA02", r.LajeEscolhida);
        // 2026-12-07: J112 dispensada → reduz para L65 (antes L75/50x40, 6/2/0 + 2Ø25, custo 619,5 — planilha_mao/VIGA 05)
        Assert.Equal("L65/40x40", r.SecaoFinal);
        Assert.True(r.TrocouSecao);
        Assert.StartsWith("reduzir seção para L65/40x40", r.Mensagem);
        Assert.Equal("COM protensão", r.Protensao);
        Assert.Equal("6 / 3 / 0", r.Cordoalhas);
        Assert.Equal("2Ø25", r.Barras);
        Assert.Equal("2Ø25 / — / —", r.BarrasCamadas);
        // MRU em tf·m, não a razão
        Assert.InRange(r.Msd!.Value, 94.61, 94.63);
        Assert.InRange(r.Mru!.Value, 104.81, 104.83);
        Assert.Contains("D96:E96 cordoalhas camada 1 = 6 Ø12,7", r.CelulasPlanilha);
        Assert.Contains("D97:E97 cordoalhas camada 2 = 3 Ø12,7", r.CelulasPlanilha);
        Assert.Contains(r.CelulasPlanilha, c => c.StartsWith("C148:E148 barras camada 1 = ys 5 cm, 2 Ø25"));
        Assert.Contains(r.CelulasPlanilha, c => c.StartsWith("C149:E149") && c.EndsWith("(zerar a camada)"));
        Assert.Equal(DestaqueLinha.Laranja, r.Destaque);
        Assert.InRange(r.Custo!.Value, 551.7, 551.8);
        Assert.True(r.MruMsd >= 1.10);
        Assert.Contains(r.Avisos, a => a.StartsWith("PEÇAS INCOMPATÍVEIS"));
        Assert.DoesNotContain(r.Avisos, a => a.StartsWith("comprimentos diferentes"));   // informativo
        Assert.Contains(r.TodosAvisos, a => a.StartsWith("comprimentos diferentes"));
    }

    [Fact]
    public void Resumo_sem_cenario_compativel_e_erro_vermelho()
    {
        var g = Assert.Single(AgrupadorVigas.Agrupar(new[] { V("V09", 500, LA01) }, Padroes()));
        var r = ResumoResultado.De(g, DimensionadorGrupo.Dimensionar(g));
        Assert.Equal((StatusLinha.Erro, DestaqueLinha.Vermelho), (r.Status, r.Destaque));
        Assert.Contains("compatível", r.Mensagem);
    }
}
