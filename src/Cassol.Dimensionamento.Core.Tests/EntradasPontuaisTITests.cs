using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPI;
using Cassol.Dimensionamento.Core.Vigas.VPI.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPT;
using Cassol.Dimensionamento.Core.Vigas.VPT.Leitura;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>M2 (2026-12-03) — cargas pontuais digitadas na janela da T e da I chegam ao cálculo, com validação da
/// posição e avisos (extensão; engaste → biapoiada).</summary>
public class EntradasPontuaisTITests
{
    private static string Config(string arq) => Path.Combine(AppContext.BaseDirectory, "config", arq);
    private static readonly PadroesProjeto Obra = PadroesProjeto.CarregarArquivo(Config(PadroesProjeto.NomeArquivo));
    private static readonly EntradasObra O = EntradasObra.De(Obra.Base);
    private static readonly LajeLida LA02 = new() { Id = 2, Marca = "LA02", Modelo = "LP20", VaoLajeCm = 780, SobrecargaTotal = 1000, CapaCm = 5, EstruturaCm = 20 };
    private static readonly LajeLida LA03 = new() { Id = 3, Marca = "LA03", Modelo = "LP20", VaoLajeCm = 780, SobrecargaTotal = 500, CapaCm = 5, EstruturaCm = 20 };

    private static GrupoVigaT GT() => Assert.Single(AgrupadorVigasT.Agrupar(new[] { new VigaLidaT
    {
        Id = 1, Marca = "V08", NomeTipo = "T55-40x35cm-V08", Hp = 55, Bw = 40, H3 = 10, H2 = 10, Hc = 0, ComprimentoCm = 700,
        LajeEsquerda = LA02, LajeDireita = LA03,
    } }, Obra, PadroesVPT.CarregarArquivo(Config(PadroesVPT.NomeArquivo))));

    private static GrupoVigaI GI() => Assert.Single(AgrupadorVigasI.Agrupar(new[] { new VigaLidaI
    {
        Id = 1, Marca = "V01", NomeTipo = "I90-50x90cm-V01", Bs = 50, Bw = 50, Ba = 20, H1 = 10, H2 = 8, H3 = 54, H4 = 8, H5 = 10,
        ComprimentoCm = 947.46, LajeEsquerda = LA02, LajeDireita = LA03,
    } }, Obra, PadroesVPI.CarregarArquivo(Config(PadroesVPI.NomeArquivo))));

    [Fact]
    public void T_pontuais_chegam_ao_calculo_e_sao_validadas()
    {
        var g = GT();
        var m = EditorEntradasT.Inicial(g, O, Obra);
        Assert.Equal(2, m.Pontuais.Length);
        Assert.DoesNotContain(m.Pontuais, p => p.Ativa);
        var m2 = m with { Pontuais = new[] { new CargaPontualT(3.5, 1, 2, 3), new CargaPontualT() } };
        Assert.Empty(EditorEntradasT.Validar(O, m2));
        var c = Assert.Single(EditorEntradasT.Aplicar(g, O, m2).Cenarios);
        Assert.Equal(new CargaPontualT(3.5, 1, 2, 3), c.Entrada.Pontuais[0]);
        Assert.Contains(c.Avisos, a => a.Contains("extensão do plugin"));
        Assert.DoesNotContain(c.Avisos, a => a.Contains("biapoiada"));
        Assert.True(MotorVPT.Calcular(c.Entrada).Msd > MotorVPT.Calcular(c.Entrada with { Pontuais = new CargaPontualT[] { new(), new() } }).Msd);
        Assert.Contains(EditorEntradasT.Validar(O, m2 with { Pontuais = new[] { new CargaPontualT(9.0, 1, 0, 0), new CargaPontualT() } }),
                        x => x.Contains("fora do vão"));
        var eng = EditorEntradasT.Aplicar(g, O, m2 with { EngE = 1 });
        Assert.Contains(Assert.Single(eng.Cenarios).Avisos, a => a.Contains("biapoiada"));
    }

    [Fact]
    public void I_pontuais_chegam_ao_calculo_e_sao_validadas()
    {
        var g = GI();
        var m = EditorEntradasI.Inicial(g, O, Obra);
        var m2 = m with { Pontuais = new[] { new CargaPontualI(2.0, 0, 3, 0), new CargaPontualI(7.0, 1, 0, 2) } };
        Assert.Empty(EditorEntradasI.Validar(O, m2));
        var c = Assert.Single(EditorEntradasI.Aplicar(g, O, m2).Cenarios);
        Assert.Equal(2, c.Entrada.Pontuais.Count(p => p.Ativa));
        Assert.Contains(c.Avisos, a => a.Contains("VP-I não calcula"));
        Assert.Contains(EditorEntradasI.Validar(O, m2 with { Pontuais = new[] { new CargaPontualI(0, 1, 0, 0), new CargaPontualI() } }),
                        x => x.Contains("fora do vão"));
        Assert.Contains(EditorEntradasI.Validar(O, m2 with { Pontuais = new[] { new CargaPontualI(2, -1, 0, 0), new CargaPontualI() } }),
                        x => x.Contains("negativos"));
        // o otimizador propaga as pontuais (montagem da seção mantém a base)
        var sec = OtimizadorVPI.SecaoDaEntrada(c.Entrada);
        var L = OtimizadorVPI.Layouts(50).First(x => x.NCord > 0);
        Assert.Equal(c.Entrada.Pontuais, OtimizadorVPI.Montar(c.Entrada, sec, L, new ConfigOtimizadorI()).Pontuais);
    }
}
