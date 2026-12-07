using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Cassol.Dimensionamento.Core.Mapeamento;
using Cassol.Dimensionamento.Core.Vigas.Apoios;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Revit.Leitura;
using Cassol.Dimensionamento.Revit.VPI;
using Cassol.Dimensionamento.Revit.VPR;
using Cassol.Dimensionamento.Revit.VPT;

namespace Cassol.Dimensionamento.Revit.Apoios;

/// <summary>
/// Vigas apoiadas em vigas (2026-12-07, só informativo): junta as peças L/T/I/R do MODELO INTEIRO (a viga apoiada pode estar
/// fora da seleção), lê o eixo (LocationCurve) e a faixa de cota (bounding box) de cada uma e detecta os apoios no Core
/// (<see cref="ApoiosVigas.Detectar"/>). Cargas de cada marca = as das entradas lidas (padrões da obra + modelo; seção modelada).
/// Os leitores das tipologias não mudam: com seleção, a seleção é esvaziada só durante a releitura e restaurada em seguida.
/// </summary>
public static class LeitorApoios
{
    public static ApoiosObra? Ler(UIDocument uidoc, MapeamentoParametros mapaL, PadroesProjeto padroes,
                                  ConfigT? cfgT, ConfigI? cfgI, ConfigR? cfgR,
                                  ResultadoLeitura? rL, ResultadoLeituraT? rT, ResultadoLeituraI? rI, ResultadoLeituraR? rR,
                                  List<string>? avisos = null)
    {
        try
        {
            if (uidoc.Selection.GetElementIds().Count > 0)
                (rL, rT, rI, rR) = SemSelecao(uidoc, () => (
                    Tentar(() => LeitorVigas.Ler(uidoc, mapaL, padroes, modeloInteiro: true)),
                    cfgT is null ? null : Tentar(() => LeitorVigasT.Ler(uidoc, cfgT, modeloInteiro: true)),
                    cfgI is null ? null : Tentar(() => LeitorVigasI.Ler(uidoc, cfgI, modeloInteiro: true)),
                    cfgR is null ? null : Tentar(() => LeitorVigasR.Ler(uidoc, cfgR, modeloInteiro: true))));

            var marcas = new List<MarcaApoios>();
            var larguras = new Dictionary<long, double>();
            foreach (var g in rL?.Grupos ?? Array.Empty<GrupoViga>())
            {
                marcas.Add(new MarcaApoios("L", g.Marca, g.Instancias.Select(v => v.Id).ToList(),
                    g.Cenarios.Where(c => !c.Incompativel).Select(c => ApoiosVigas.Tentar(() => ApoiosVigas.Cargas(c.Entrada)))
                     .OfType<CargasViga>().ToList()));
                foreach (var v in g.Instancias) larguras[v.Id] = v.Bw ?? 40;
            }
            foreach (var g in rT?.Grupos ?? Array.Empty<Core.Vigas.VPT.Leitura.GrupoVigaT>())
            {
                var cen = g.Cenarios.Where(c => !c.Incompleto).ToList();
                marcas.Add(new MarcaApoios("T", g.Marca, g.Instancias.Select(v => v.Id).ToList(),
                    cen.Select(c => ApoiosVigas.Tentar(() => ApoiosVigas.Cargas(c.Entrada))).OfType<CargasViga>().ToList(),
                    cen.Any(c => c.Entrada.EngE != 0 || c.Entrada.EngD != 0)));
                foreach (var v in g.Instancias) larguras[v.Id] = v.Bw ?? 40;
            }
            foreach (var g in rI?.Grupos ?? Array.Empty<Core.Vigas.VPI.Leitura.GrupoVigaI>())
            {
                var cen = g.Bloqueio is null ? g.Cenarios.Where(c => !c.Incompleto).ToList() : new();
                marcas.Add(new MarcaApoios("I", g.Marca, g.Instancias.Select(v => v.Id).ToList(),
                    cen.Select(c => ApoiosVigas.Tentar(() => ApoiosVigas.Cargas(c.Entrada))).OfType<CargasViga>().ToList(),
                    cen.Any(c => c.Entrada.EngE != 0 || c.Entrada.EngD != 0)));
                foreach (var v in g.Instancias) larguras[v.Id] = Math.Max(v.Bs ?? 0, v.Bw ?? 0) is > 0 and var b ? b : 40;
            }
            foreach (var g in rR?.Grupos ?? Array.Empty<Core.Vigas.VPR.Leitura.GrupoVigaR>())
            {
                var c = g.EntradaBase is { Vao: > 0 } e ? ApoiosVigas.Tentar(() => ApoiosVigas.Cargas(e)) : null;
                marcas.Add(new MarcaApoios("R", g.Marca, g.Instancias.Select(v => v.Id).ToList(),
                    c is null ? Array.Empty<CargasViga>() : new[] { c }));
                foreach (var v in g.Instancias) larguras[v.Id] = v.Bw ?? 20;
            }

            var doc = uidoc.Document;
            var pecas = new List<PecaGeo>();
            foreach (var m in marcas)
                foreach (var id in m.Ids)
                    if (Geo(doc, id, m, larguras.GetValueOrDefault(id, 40)) is { } p) pecas.Add(p);
            return new ApoiosObra(marcas, ApoiosVigas.Detectar(pecas));
        }
        catch (Exception ex)
        {
            avisos?.Add($"vigas apoiadas em vigas não detectadas: {ex.Message}");
            return null;
        }
    }

    private static PecaGeo? Geo(Document doc, long id, MarcaApoios m, double larguraCm)
    {
        if (doc.GetElement(new ElementId(id)) is not FamilyInstance { Location: LocationCurve lc } fi) return null;
        var bb = fi.get_BoundingBox(null);
        if (bb is null) return null;
        P3 P(XYZ x) => new(RevitParametros.PesParaCm(x.X), RevitParametros.PesParaCm(x.Y), RevitParametros.PesParaCm(x.Z));
        return new PecaGeo(id, m.Tipologia, m.Marca, P(lc.Curve.GetEndPoint(0)), P(lc.Curve.GetEndPoint(1)), larguraCm,
                           RevitParametros.PesParaCm(bb.Min.Z), RevitParametros.PesParaCm(bb.Max.Z));
    }

    private static T? Tentar<T>(Func<T> f) where T : class
    {
        try { return f(); } catch { return null; }
    }

    /// <summary>Roda <paramref name="f"/> com a seleção vazia (os leitores usam a seleção quando há) e restaura a seleção.</summary>
    private static T SemSelecao<T>(UIDocument uidoc, Func<T> f)
    {
        var sel = uidoc.Selection.GetElementIds();
        try
        {
            uidoc.Selection.SetElementIds(new List<ElementId>());
            return f();
        }
        finally { uidoc.Selection.SetElementIds(sel); }
    }
}

/// <summary>Apoios da janela aberta, para os painéis de entradas (conversor) — definido pelo comando antes de abrir a janela.</summary>
public static class ApoiosJanela
{
    public static ApoiosObra? Atual { get; set; }

    public const string Cabecalho = "Vigas apoiadas nesta viga — reação característica no apoio (x a partir do início da viga no Revit):";

    public static string Texto(string tipologia, string marca)
    {
        var l = Atual?.Linhas(tipologia, marca);
        return l is { Count: > 0 } ? Cabecalho + "\n" + string.Join("\n", l) : "";
    }
}

/// <summary>Binding: Text="{Binding Grupo.Marca, Converter={StaticResource ApoiosConv}, ConverterParameter=R}".</summary>
public sealed class ApoiosConverter : System.Windows.Data.IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
        ApoiosJanela.Texto(parameter as string ?? "", value as string ?? "");

    public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
        throw new NotSupportedException();
}
