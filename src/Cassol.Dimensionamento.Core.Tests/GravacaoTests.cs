using Cassol.Dimensionamento.Core.Vigas.Escrita;
using Cassol.Dimensionamento.Core.Vigas.Leitura;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>Etapa 7 — plano de gravação (sem Revit): arredondamentos, nome do tipo, incompatíveis, log.</summary>
public class GravacaoTests
{
    private static PadroesProjeto Padroes() =>
        PadroesProjeto.CarregarArquivo(Path.Combine(AppContext.BaseDirectory, "config", PadroesProjeto.NomeArquivo));

    private static readonly LajeLida LA02 = new() { Marca = "LA02", Modelo = "LP20", VaoLajeCm = 780, SobrecargaTotal = 1000, CapaCm = 5, EstruturaCm = 20, Id = 2 };
    private static readonly LajeLida LA01 = new() { Marca = "LA01", Modelo = "LP26,5", VaoLajeCm = 780, SobrecargaTotal = 2000, CapaCm = 7, EstruturaCm = 26.5, Id = 1 };

    private static int _id = 900;
    private static VigaLida V(string marca, double comp, LajeLida dir, string tipo = "L90-40x65cm-V05", double hsup = 25) => new()
    {
        Id = _id++, Marca = marca, NomeTipo = tipo, H = 90, Bw = 40, Hsup = hsup, AssentoLargura = 20, ComprimentoCm = comp, LajeDireita = dir,
    };

    [Theory]
    [InlineData(120.4, 120)]
    [InlineData(122.5, 125)]     // meio para cima
    [InlineData(122.49, 120)]
    [InlineData(195.8, 195)]
    [InlineData(197.5, 200)]
    public void TaxaCA_ao_multiplo_de_5(double calc, double gravada) => Assert.Equal(gravada, PlanoGravacao.ArredondarCA(calc));

    [Theory]
    [InlineData(28.2, 28)]
    [InlineData(28.5, 29)]
    [InlineData(23.49, 23)]
    public void TaxaCP_ao_inteiro(double calc, double gravada) => Assert.Equal(gravada, PlanoGravacao.ArredondarCP(calc));

    [Fact]
    public void Nome_do_tipo_segue_o_padrao_do_modelo()
    {
        Assert.Equal("L75-40x50cm-V05", PlanoGravacao.NomeTipo(75, 40, 50, "V05"));
        Assert.Equal("L90-40x58.5cm-V06", PlanoGravacao.NomeTipo(90, 40, 58.5, "V06"));
        Assert.Equal("L75-40x50cm", PlanoGravacao.NomeTipo(75, 40, 50, ""));
    }

    [Fact]
    public void V05_troca_para_L65_com_assento_25_e_lista_as_incompativeis()   // 2026-12-07: J112 dispensada (antes L75)
    {
        var vigas = Enumerable.Range(0, 8).Select(_ => V("V05", 947.46, LA02))
            .Concat(new[] { V("V05", 312.46, LA02), V("V05", 312.46, LA01), V("V05", 307.4, LA01) }).ToList();
        var g = Assert.Single(AgrupadorVigas.Agrupar(vigas, Padroes()));
        var a = PlanoGravacao.Montar(g, DimensionadorGrupo.Dimensionar(g))!;
        Assert.NotNull(a);
        Assert.True(a.TrocaSecao);
        Assert.Equal(("L90/65x40", "L65/40x40"), (a.SecaoAntes, a.SecaoDepois));
        Assert.Equal((65.0, 40.0, 20.0, 40.0), (a.H, a.Bw, a.Bf, a.Hinf));
        Assert.Equal((25.0, 20.0), (a.AssentoAltura, a.AssentoLargura));
        Assert.Equal("L65-40x40cm-V05", a.NomeTipoNovo);
        Assert.Equal((130.0, 37.0), (a.TaxaCA, a.TaxaCP));
        Assert.Equal(11, a.Instancias.Count);
        Assert.Equal(vigas.Skip(9).Select(v => v.Id), a.Incompativeis);
        Assert.Equal(new[] { "L90-40x65cm-V05" }, a.TiposAtuais);
    }

    [Fact]
    public void V06_LP26_5_capa_7_tem_hinf_50_e_assento_34_da_planilha()
    {
        var g = Assert.Single(AgrupadorVigas.Agrupar(
            new[] { V("V06", 849.9, LA01, "L90-40x58.5cm-V06", 31.5), V("V06", 783.6, LA01, "L90-40x58.5cm-V06", 31.5) }, Padroes()));
        var a = PlanoGravacao.Montar(g, DimensionadorGrupo.Dimensionar(g))!;
        Assert.Equal("L84/50x40", a.SecaoDepois);
        Assert.Equal("L84-40x50cm-V06", a.NomeTipoNovo);
        Assert.Equal(34.0, a.AssentoAltura, 9);   // LP26,5 = 27 na tabela + capa 7
        Assert.Empty(a.Incompativeis);
    }

    [Fact]
    public void Nao_passou_nao_grava()
    {
        var g = Assert.Single(AgrupadorVigas.Agrupar(new[] { V("V09", 500, LA01) }, Padroes()));   // só incompatível
        Assert.Null(PlanoGravacao.Montar(g, DimensionadorGrupo.Dimensionar(g)));
    }

    [Fact]
    public void Log_csv_tem_cabecalho_uma_vez_e_escapa_texto()
    {
        var a = new AlteracaoMarca
        {
            Marca = "V05", Instancias = new long[] { 1, 2 }, Incompativeis = new long[] { 2 }, TiposAtuais = new[] { "L90-40x65cm-V05" },
            SecaoAntes = "L90/65x40", SecaoDepois = "L75/50x40", TrocaSecao = true, TaxaCA = 120, TaxaCP = 28,
            TaxaCACalculada = 120.4, TaxaCPCalculada = 28.25,
        };
        string linha = PlanoGravacao.LinhaCsv(new DateTime(2026, 11, 26, 10, 0, 0), a, "L75-40x50cm-V05", true, 0, null, new[] { "aviso; com ponto e vírgula" });
        Assert.Equal("2026-11-26 10:00:00;V05;2;L90-40x65cm-V05;L75-40x50cm-V05;sim;L90/65x40;L75/50x40;0;120;120.4;;28;28.25;2;\"aviso; com ponto e vírgula\"", linha);

        string arq = Path.Combine(Path.GetTempPath(), $"cassol_log_teste_{Guid.NewGuid():N}.csv");
        try
        {
            PlanoGravacao.AcrescentarLog(arq, new[] { linha });
            PlanoGravacao.AcrescentarLog(arq, new[] { linha });
            var linhas = File.ReadAllLines(arq);
            Assert.Equal(3, linhas.Length);
            Assert.Equal(PlanoGravacao.CabecalhoCsv, linhas[0].TrimStart('﻿'));
        }
        finally { File.Delete(arq); }
    }
}
