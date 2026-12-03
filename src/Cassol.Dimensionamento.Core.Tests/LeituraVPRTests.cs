using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPR;
using Cassol.Dimensionamento.Core.Vigas.VPR.Escrita;
using Cassol.Dimensionamento.Core.Vigas.VPR.Leitura;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>Pilha Core da R (fase R4a): agrupamento, entradas (caixas Laje/Parede desligadas), dimensionamento da marca com
/// a altura da maior L, linha da tabela e plano de gravação.</summary>
[Collection(ColecaoPesadosR.Nome)]
public class LeituraVPRTests
{
    private static string Config(string arq) => Path.Combine(AppContext.BaseDirectory, "config", arq);
    private static readonly PadroesProjeto Obra = PadroesProjeto.CarregarArquivo(Config(PadroesProjeto.NomeArquivo));
    private static readonly EntradasObra O = EntradasObra.De(Obra.Base);
    private static readonly LajeLida LA = new() { Id = 9, Marca = "LA09", Modelo = "LP20", VaoLajeCm = 600, SobrecargaTotal = 500, CapaCm = 5, EstruturaCm = 20 };

    private static VigaLidaR V(long id, string tipo, double bw, double h, double comp, LajeLida? laje = null) => new()
    {
        Id = id, Marca = "V11", NomeTipo = tipo, Bw = bw, H = h, ComprimentoCm = comp, LajeEsquerda = laje,
    };

    private static GrupoVigaR V11(LajeLida? laje = null) => Assert.Single(AgrupadorVigasR.Agrupar(
        new[] { V(1, "R50-20x50cm-V11", 20, 50, 529, laje), V(2, "R50-20x50cm-V11", 20, 50, 531), V(3, "R50-20x50cm-V11", 20, 50, 380) }, Obra));

    [Fact]
    public void Agrupa_com_vao_pela_moda_e_sem_laje_nem_parede()
    {
        var g = V11();
        Assert.Equal(531, g.VaoCm);
        var e = g.EntradaBase!;
        Assert.Equal((20.0, 20.0, 50.0, "0", 0.0, 0.0, 0.0), (e.Bw, e.Bf, e.H, e.Laje, e.VaoLaje, e.Capa, e.HPar));
        Assert.Equal(Obra.Base.Fck, e.Fck);
        Assert.True(g.Pronto);
        Assert.Contains(g.Avisos, a => a.StartsWith("comprimentos diferentes"));
    }

    [Fact]
    public void Tipos_diferentes_e_laje_detectada_viram_aviso()
    {
        var g = Assert.Single(AgrupadorVigasR.Agrupar(new[] { V(1, "R50-20x50cm-V11", 20, 50, 529, LA), V(2, "R50-20x50cm-V11", 20, 50, 529),
                                                               V(3, "R60-20x60cm-V11", 20, 60, 529) }, Obra));
        Assert.Contains(g.Avisos, a => a.StartsWith("marca com 2 tipos diferentes"));
        Assert.Equal("LP20", g.LajeDetectada!.Modelo);
        Assert.Contains(g.Avisos, a => a.Contains("caixa \"Laje\" vem desligada"));
    }

    [Fact]
    public void Entradas_caixas_desligadas_e_ligadas()
    {
        var g = V11(LA);
        var m = EditorEntradasR.Inicial(g, O, Obra);
        Assert.False(m.LajeLigada);
        Assert.False(m.ParedeLigada);
        Assert.Equal(("LP20", 600.0, 300.0, 5.0), (m.Laje, m.VaoLajeCm, m.Acd, m.Capa));   // pré-preenchida pela laje detectada
        var e0 = EditorEntradasR.Aplicar(g, O, m).EntradaBase!;
        Assert.Equal(("0", 0.0, 0.0, 0.0), (e0.Laje, e0.VaoLaje, e0.Capa, e0.HPar));
        Assert.Contains(EditorEntradasR.Validar(O, m with { ParedeLigada = true }), x => x.Contains("altura da parede"));
        var e1 = EditorEntradasR.Aplicar(g, O, m with { ParedeLigada = true, HPar = 2.6, LajeLigada = true }).EntradaBase!;
        Assert.Equal(("LP20", 6.0, 5.0, 2.6), (e1.Laje, e1.VaoLaje, e1.Capa, e1.HPar));
        var e2 = EditorEntradasR.Aplicar(g, O, m with { ParedeLigada = false, HPar = 2.6 }).EntradaBase!;
        Assert.Equal(0.0, e2.HPar);                                                          // caixa desligada ignora a altura
    }

    [Fact]
    public void Altura_da_maior_L_dimensionada()
    {
        Assert.Null(DimensionadorGrupoR.AlturaMaiorL(Array.Empty<(double?, double?)>()));
        Assert.Equal(90, DimensionadorGrupoR.AlturaMaiorL(new (double?, double?)[] { (90, 82), (75, null), (65, 90) }));
        Assert.Equal(82, DimensionadorGrupoR.AlturaMaiorL(new (double?, double?)[] { (90, 82), (75, null) }));   // L de 90 reduzida para 82
    }

    [Fact]
    public void Dimensiona_a_marca_com_altura_da_maior_L_e_planeja_a_gravacao()
    {
        var g = V11();
        var rg = DimensionadorGrupoR.Dimensionar(g, DimensionadorGrupoR.ComLimites(new ConfigOtimizadorR(), PadroesVPR.Limites(Obra)), 90);
        var r = rg.Resultado!;
        Assert.True(r.Passou);
        Assert.Equal(90, r.Secao!.H);
        var linha = ResumoResultadoR.De(g, rg);
        Assert.Equal(StatusLinha.Passa, linha.Status);
        Assert.Equal("SEM protensão", linha.Protensao);
        Assert.Contains("altura igualada à maior L", linha.Mensagem);
        Assert.Contains(linha.CelulasPlanilha, c => c.StartsWith("C32 h = 90"));
        var a = PlanoGravacaoR.Montar(g, rg)!;
        Assert.True(a.TrocaSecao);
        Assert.Equal($"R90-{r.Secao.Bw}x90cm-V11", a.NomeTipoNovo);
        Assert.Equal((r.Secao.Bw, 90.0, 0.0), (a.Bw, a.H, a.TaxaCP));
        Assert.Equal(3, a.Instancias.Count);
    }

    [Fact]
    public void Sem_L_no_projeto_nao_iguala()
    {
        var rg = DimensionadorGrupoR.Dimensionar(V11(), null, null);
        Assert.Equal(rg.Resultado!.SecaoEstrutural, rg.Resultado.Secao);
        Assert.Contains(rg.Avisos, a => a.StartsWith("sem viga L"));
    }
}
