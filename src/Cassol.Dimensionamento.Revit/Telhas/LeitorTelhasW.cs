using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Cassol.Dimensionamento.Core.Telhas;
using Cassol.Dimensionamento.Revit.Leitura;

namespace Cassol.Dimensionamento.Revit.Telhas;

public sealed record LeituraW(IReadOnlyList<GrupoTelhaW> Grupos, int NTelhas, int NVigasApoio, string Origem, IReadOnlyList<TipoWExistente> Tipos);

/// <summary>
/// W2 (docs/20, 2026-12-09) — telhas W (família CASSOL-PREO-Viga-W) da seleção ou do modelo inteiro, agrupadas por Marca de tipo,
/// com os apoios detectados em TODAS as vigas Cassol do modelo (famílias CASSOL-PREO-Viga-*: L, T, I, R, J, U…; a regra geométrica
/// da J — RCL3 — em <see cref="ApoiosTelhaW"/>). Só leitura.
/// </summary>
public static class LeitorTelhasW
{
    public const string Familia = "CASSOL-PREO-Viga-W";
    public const string PrefixoVigas = "CASSOL-PREO-Viga-";
    public const double ToleranciaCm = 30;
    private static readonly string[] ParamsLargura = { "SEÇÃO-Largura", "ALMA-Largura", "MESA INFERIOR-Largura" };

    public static LeituraW Ler(UIDocument uidoc)
    {
        var doc = uidoc.Document;
        bool EhW(Element e) => e is FamilyInstance { Symbol.FamilyName: Familia };
        var sel = uidoc.Selection.GetElementIds().Select(doc.GetElement).Where(e => e is not null && EhW(e)).Cast<FamilyInstance>().ToList();
        string origem = "seleção";
        if (sel.Count == 0)
        {
            sel = new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_StructuralFraming).WhereElementIsNotElementType()
                      .Where(EhW).Cast<FamilyInstance>().ToList();
            origem = "modelo inteiro";
        }

        var vigas = VigasApoio(doc);
        var lidas = sel.Select(w => Telha(w, vigas)).OfType<TelhaLidaW>().ToList();

        var tipos = new FilteredElementCollector(doc).OfClass(typeof(FamilySymbol)).Cast<FamilySymbol>()
                        .Where(s => s.FamilyName == Familia).ToList();
        var usos = new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_StructuralFraming).WhereElementIsNotElementType()
                       .OfType<FamilyInstance>().Where(EhW).GroupBy(f => f.Symbol.Id.Value).ToDictionary(g => g.Key, g => g.Count());
        var existentes = tipos.Select(s => new TipoWExistente(s.Id.Value, s.Name, usos.TryGetValue(s.Id.Value, out var n) ? n : 0)).ToList();

        return new LeituraW(AgrupadorTelhasW.Agrupar(lidas), lidas.Count, vigas.Count, origem, existentes);
    }

    /// <summary>Todas as W do modelo com os apoios (para o auto-preenchimento SC-G1/G2/Q das vigas — CargasW).</summary>
    public static List<TelhaLidaW> LerModelo(Document doc)
    {
        var vigas = VigasApoio(doc);
        return new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_StructuralFraming).WhereElementIsNotElementType()
                   .OfType<FamilyInstance>().Where(f => f.Symbol?.FamilyName == Familia)
                   .Select(w => Telha(w, vigas)).OfType<TelhaLidaW>().ToList();
    }

    /// <summary>P2 (2026-12-09): reação das W por viga de apoio (planilha REAÇÃO, cargas padrão). Falha → vazio + aviso.</summary>
    public static Dictionary<long, (double G1, double G2, double Q, int NW, int Lados, string Tipos)> CargasPorViga(Document doc, List<string> avisos)
    {
        try { return Core.Telhas.CargasW.PorViga(LerModelo(doc)); }
        catch (Exception ex)
        {
            avisos.Add($"telhas W: não foi possível ler as W apoiadas ({ex.Message}) — informe SC-G1/G2/Q à mão");
            return new();
        }
    }

    /// <summary>P2: função peças da marca → SC-G1/SC-G2/SC-Q das W (pior peça); null se não há W apoiada em viga nenhuma.</summary>
    public static Func<IReadOnlyList<long>, Core.Telhas.CargaTelhasW?>? CargasPorMarca(Document doc, List<string> avisos)
    {
        var porViga = CargasPorViga(doc, avisos);
        return porViga.Count == 0 ? null : ids => Core.Telhas.CargasW.PorMarca(ids, porViga);
    }

    private static List<VigaApoioW> VigasApoio(Document doc)
    {
        var vigas = new List<VigaApoioW>();
        foreach (var fi in new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_StructuralFraming)
                               .WhereElementIsNotElementType().OfType<FamilyInstance>())
        {
            string fam = fi.Symbol?.FamilyName ?? "";
            if (!fam.StartsWith(PrefixoVigas, StringComparison.Ordinal) || fam == Familia) continue;
            if (fi.Location is not LocationCurve { Curve: { } c } || fi.get_BoundingBox(null) is not { } bb) continue;
            double? bw = null;
            foreach (var p in ParamsLargura)
                if (RevitParametros.Numero(fi, p, null, "tipo") is double v && v > 0) { bw = v; break; }
            vigas.Add(new VigaApoioW
            {
                Id = fi.Id.Value, Tipologia = fam.Substring(PrefixoVigas.Length), Marca = MarcaTipo(fi),
                A = Cm(c.GetEndPoint(0)), B = Cm(c.GetEndPoint(1)), ZTopoCm = RevitParametros.PesParaCm(bb.Max.Z), BwCm = bw ?? 40,
            });
        }
        return vigas;
    }

    private static TelhaLidaW? Telha(FamilyInstance w, IReadOnlyList<VigaApoioW> vigas)
    {
        if (w.Location is not LocationCurve { Curve: { } c } || w.get_BoundingBox(null) is not { } bb) return null;
        PontoCm a = Cm(c.GetEndPoint(0)), b = Cm(c.GetEndPoint(1));
        double z = RevitParametros.PesParaCm(bb.Min.Z);
        return new TelhaLidaW
        {
            Id = w.Id.Value, Marca = MarcaTipo(w), NomeTipo = w.Symbol?.Name ?? "", TipoId = w.Symbol?.Id.Value ?? 0,
            ComprimentoCm = RevitParametros.Numero(w, "PEÇA-Comprimento"), LarguraCm = RevitParametros.Numero(w, "SEÇÃO-Largura", null, "tipo"),
            A = a, B = b, ZFundoCm = z, Apoios = ApoiosTelhaW.Detectar(a, b, z, vigas, ToleranciaCm),
        };
    }

    private static string MarcaTipo(FamilyInstance fi) =>
        fi.Symbol?.get_Parameter(BuiltInParameter.ALL_MODEL_TYPE_MARK)?.AsString()?.Trim() ?? "";

    private static PontoCm Cm(XYZ p) => new(RevitParametros.PesParaCm(p.X), RevitParametros.PesParaCm(p.Y), RevitParametros.PesParaCm(p.Z));
}
