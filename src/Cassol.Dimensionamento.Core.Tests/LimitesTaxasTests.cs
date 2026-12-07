using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPL;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>Tetos de taxa por tipologia: padroes_projeto.json + arquivo do usuário → ConfigOtimizador.</summary>
public class LimitesTaxasTests
{
    private static PadroesProjeto Padroes() =>
        PadroesProjeto.CarregarArquivo(Path.Combine(AppContext.BaseDirectory, "config", PadroesProjeto.NomeArquivo));

    [Fact]
    public void Padrao_da_obra_traz_L_T_I_R_com_os_valores_do_app()
    {
        var p = Padroes();
        Assert.Equal(new[] { "I", "L", "R", "T" }, p.LimitesTaxas.Keys.OrderBy(k => k));
        Assert.Equal(new LimitesTaxa { PassivaMax = 200, PassivaMaxSemProtensao = 160, ProtendidaMax = 40 }, p.Limites("L"));
        Assert.Equal(LimitesTaxa.Padrao, p.Limites("X"));          // tipologia sem entrada
        Assert.Equal(LimitesTaxa.Padrao, LimitesTaxa.De(new ConfigOtimizador()));
    }

    [Fact]
    public void Arquivo_do_usuario_vence_o_padrao_e_faz_ida_e_volta()
    {
        var p = Padroes();
        var usuario = new Dictionary<string, LimitesTaxa>
        {
            ["L"] = new() { PassivaMax = 180, PassivaMaxSemProtensao = 150, ProtendidaMax = 35 },
            ["T"] = new() { PassivaMax = 220, PassivaMaxSemProtensao = 170, ProtendidaMax = 45 },
        };
        string json = LimitesTaxas.Gravar(usuario);
        Assert.Equal(usuario, LimitesTaxas.LerTexto(json));
        var u = p.ComLimitesUsuario(json);
        Assert.Equal(usuario["L"], u.Limites("L"));
        Assert.Equal(usuario["T"], u.Limites("t"));                // sem diferenciar maiúsculas
        Assert.Equal(p.Limites("I"), u.Limites("I"));              // não salvo → padrão da obra
        Assert.Equal(p.Limites("L"), u.LimitesTaxasObra["L"]);     // "restaurar" continua disponível
        Assert.Same(p, p.ComLimitesUsuario(""));
    }

    [Fact]
    public void Valores_invalidos_sao_apontados()
    {
        Assert.Null(LimitesTaxa.Padrao.Erro());
        Assert.NotNull((LimitesTaxa.Padrao with { ProtendidaMax = 0 }).Erro());
        Assert.NotNull((LimitesTaxa.Padrao with { PassivaMax = double.NaN }).Erro());
    }

    [Fact]
    public void Nao_passa_explica_os_motivos_e_guarda_a_melhor_tentativa_com_protensao()
    {
        var e = new EntradaVPL
        {
            Vao = 9.531, H = 90, Bw = 40, Bf = 20, Capa = 5, Laje = "LP20", Rev = 200, Acd = 6000, VaoLaje = 7.8,
        };
        var cfg = new ConfigOtimizador();
        var r = OtimizadorVPL.Dimensionar(e, cfg);
        Assert.False(r.Passou);
        Assert.NotEmpty(OtimizadorVPL.MotivosReprovacao(r.Calc!, r.Layout!, cfg));
        Assert.NotNull(r.MelhorComProtensao);
        Assert.True(r.MelhorComProtensao!.Value.Layout.NCord > 0);

        var g = new GrupoViga
        {
            Marca = "VX", Instancias = Array.Empty<VigaLida>(), Histograma = Array.Empty<(double, int)>(), Avisos = Array.Empty<string>(),
            Cenarios = new[] { new CenarioLaje(new LajeLida { Marca = "LA", Modelo = "LP20" }, 1, e, Array.Empty<string>()) },
            EntradaBase = e,
        };
        var linha = ResumoResultado.De(g, DimensionadorGrupo.Dimensionar(g, cfg), cfg);
        Assert.Equal(StatusLinha.NaoPassa, linha.Status);
        Assert.StartsWith("tentativa exibida", linha.Motivos[0]);

        // solução aprovada → sem motivos
        var ok = OtimizadorVPL.Dimensionar(e with { Acd = 800 }, cfg);
        Assert.True(ok.Passou);
        Assert.Empty(OtimizadorVPL.MotivosReprovacao(ok.Calc!, ok.Layout!, cfg));
        Assert.Null(ok.MelhorComProtensao);
    }

    [Fact]
    public void Teto_menor_muda_a_solucao_do_otimizador()
    {
        // V05 / LA02: com os tetos padrão sai L65/40x40 com CP 37,3 kg/m³ (2026-12-07, J112 dispensada; antes L75 com CP 28,2)
        var e = new EntradaVPL
        {
            Vao = 9.475, H = 90, Bw = 40, Bf = 20, Capa = 5, Laje = "LP20", Rev = 200, Acd = 800, VaoLaje = 7.8,
        };
        var padrao = OtimizadorVPL.Dimensionar(e);
        Assert.Equal("L65/40x40", padrao.Secao!.Nome);
        Assert.True(padrao.Calc!.TxProt > 25);

        var lim = new LimitesTaxa { PassivaMax = 200, PassivaMaxSemProtensao = 160, ProtendidaMax = 25 };
        var cfg = lim.Aplicar(new ConfigOtimizador());
        Assert.Equal((200.0, 160.0, 25.0), (cfg.TaxaPassivaMax, cfg.TaxaPassivaMaxSemProtensao, cfg.TaxaProtendidaMax));
        var r = OtimizadorVPL.Dimensionar(e, cfg);
        Assert.True(r.Passou);
        Assert.True(r.Calc!.TxProt <= 25);
        Assert.NotEqual(("L65/40x40", padrao.Calc.TxProt), (r.Secao!.Nome, r.Calc.TxProt));
    }
}
