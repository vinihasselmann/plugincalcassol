using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPI;
using Cassol.Dimensionamento.Core.Vigas.VPI.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPL;
using Cassol.Dimensionamento.Core.Vigas.VPT;
using Cassol.Dimensionamento.Core.Vigas.VPT.Leitura;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>M1 (2026-12-03): b.capa digitável por marca nas vigas L, T e I. Padrão → resultado idêntico ao de antes;
/// valor digitado → chega à entrada do motor de todos os cenários.</summary>
public class BCapaEditavelTests
{
    private static string Config(string arq) => Path.Combine(AppContext.BaseDirectory, "config", arq);
    private static readonly PadroesProjeto Obra = PadroesProjeto.CarregarArquivo(Config(PadroesProjeto.NomeArquivo));
    private static readonly LajeLida LA02 = new() { Id = 2, Marca = "LA02", Modelo = "LP20", VaoLajeCm = 780, SobrecargaTotal = 1000, CapaCm = 5, EstruturaCm = 20 };
    private static readonly LajeLida LA03 = new() { Id = 3, Marca = "LA03", Modelo = "LP20", VaoLajeCm = 780, SobrecargaTotal = 500, CapaCm = 5, EstruturaCm = 20 };

    [Fact]
    public void L_padrao_da_obra_e_valor_digitado()
    {
        var v = new VigaLida { Id = 1, Marca = "V05", NomeTipo = "L90-40x65cm-V05", H = 90, Bw = 40, Hsup = 25, AssentoLargura = 20,
                               ComprimentoCm = 947.46, LajeDireita = LA02, StatusPisos = "OK" };
        var g = Assert.Single(AgrupadorVigas.Agrupar(new[] { v }, Obra));
        var obra = EntradasObra.De(Obra.Base);
        var m = EditorEntradas.Inicial(g, obra, Obra);
        Assert.Equal(Obra.Base.BCapa, m.BCapa);                       // padrão da obra (0)
        var antes = Assert.Single(g.Cenarios).Entrada;
        var depois = Assert.Single(EditorEntradas.Aplicar(g, obra, m).Cenarios).Entrada;
        Assert.Equal(antes.BCapa, depois.BCapa);                      // sem digitar → resultado idêntico
        Assert.Equal(MotorVPL.Calcular(antes).MRU, MotorVPL.Calcular(depois).MRU);
        var e = Assert.Single(EditorEntradas.Aplicar(g, obra, m with { BCapa = 120 }).Cenarios).Entrada;
        Assert.Equal(120, e.BCapa);
        Assert.Contains(EditorEntradas.Validar(obra, m with { BCapa = -1 }), x => x.Contains("b.capa"));
    }

    [Fact]
    public void T_padrao_40_e_valor_digitado()
    {
        var pt = PadroesVPT.CarregarArquivo(Config(PadroesVPT.NomeArquivo));
        var v = new VigaLidaT { Id = 1, Marca = "V08", NomeTipo = "T55-40x35cm-V08", Hp = 55, Bw = 40, H3 = 10, H2 = 10, Hc = 0,
                                ComprimentoCm = 700, LajeEsquerda = LA02, LajeDireita = LA03 };
        var g = Assert.Single(AgrupadorVigasT.Agrupar(new[] { v }, Obra, pt));
        var obra = EntradasObra.De(Obra.Base);
        var m = EditorEntradasT.Inicial(g, obra, Obra);
        Assert.Equal(40, m.BCapa);
        Assert.Equal(40, Assert.Single(EditorEntradasT.Aplicar(g, obra, m).Cenarios).Entrada.BCapa);
        Assert.Equal(150, Assert.Single(EditorEntradasT.Aplicar(g, obra, m with { BCapa = 150 }).Cenarios).Entrada.BCapa);
        Assert.Contains(EditorEntradasT.Validar(obra, m with { BCapa = 0 }), x => x.Contains("b.capa"));
    }

    [Fact]
    public void I_padrao_40_valor_digitado_chega_ao_otimizador()
    {
        var pi = PadroesVPI.CarregarArquivo(Config(PadroesVPI.NomeArquivo));
        var v = new VigaLidaI { Id = 1, Marca = "V01", NomeTipo = "I90-50x90cm-V01", Bs = 50, Bw = 50, Ba = 20, H1 = 10, H2 = 8, H3 = 54,
                                H4 = 8, H5 = 10, ComprimentoCm = 947.46, LajeEsquerda = LA02, LajeDireita = LA02 with { Marca = "LA02b", Id = 4 } };
        var g = Assert.Single(AgrupadorVigasI.Agrupar(new[] { v }, Obra, pi));
        var obra = EntradasObra.De(Obra.Base);
        var m = EditorEntradasI.Inicial(g, obra, Obra);
        Assert.Equal(40, m.BCapa);
        var e170 = Assert.Single(EditorEntradasI.Aplicar(g, obra, m with { BCapa = 170 }).Cenarios).Entrada;
        Assert.Equal(170, e170.BCapa);
        // o otimizador usa o b.capa da marca (não força mais 40): MRU maior com 170
        var sec = OtimizadorVPI.SecaoDaEntrada(e170);
        var L = OtimizadorVPI.Layouts(50).First(x => x.NCord > 0);
        var cfg = new ConfigOtimizadorI();
        var r40 = MotorVPI.Calcular(OtimizadorVPI.Montar(e170 with { BCapa = 40 }, sec, L, cfg));
        var r170 = MotorVPI.Calcular(OtimizadorVPI.Montar(e170, sec, L, cfg));
        Assert.True(r170.MRU >= r40.MRU);
        Assert.Equal(170, OtimizadorVPI.Montar(e170, sec, L, cfg).BCapa);
    }
}
