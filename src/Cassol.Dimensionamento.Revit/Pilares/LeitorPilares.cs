using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Cassol.Dimensionamento.Core.Pilares.Leitura;
using Cassol.Dimensionamento.Revit.Leitura;

namespace Cassol.Dimensionamento.Revit.Pilares;

/// <summary>
/// PI6a (docs/21) — lê o pórtico do modelo: o plano vem da vista de corte ativa (ou de 2+ pilares selecionados), os pilares
/// são as instâncias CASSOL-PREO-Pilar* do modelo inteiro e as vigas, CASSOL-PREO-Viga-* (bw de apoio por família). A decisão
/// (quais pilares, seção no plano, altura livre, faixa de vento, bw) fica no Core (<see cref="LeitorPortico"/>). Só leitura.
/// </summary>
public static class LeitorPilares
{
    public const string PrefixoPilares = "CASSOL-PREO-Pilar";
    public const string PrefixoVigas = "CASSOL-PREO-Viga-";

    /// <summary>Largura de apoio da viga por tipologia (sufixo da família).</summary>
    private static string ParamBw(string tipologia) => tipologia switch
    {
        "T" => "ALMA-Largura",
        "I" => "MESA INFERIOR-Largura",
        _ => "SEÇÃO-Largura",
    };

    public sealed record Origem(string Descricao, PlanoCorte Plano, IReadOnlyCollection<long>? Somente);

    /// <summary>Plano do pórtico: 2+ pilares Cassol selecionados → a linha entre os dois mais distantes; senão a vista de corte
    /// ativa. Null (com a mensagem) se nenhum dos dois.</summary>
    public static (Origem? O, string Mensagem) Plano(UIDocument uidoc, IReadOnlyList<PilarModelo> pilares)
    {
        var doc = uidoc.Document;
        var ids = uidoc.Selection.GetElementIds().Select(i => i.Value).ToHashSet();
        var sel = pilares.Where(p => ids.Contains(p.Id)).ToList();
        if (sel.Count >= 2)
        {
            (PilarModelo A, PilarModelo B, double D) melhor = (sel[0], sel[1], -1);
            for (int i = 0; i < sel.Count; i++)
                for (int j = i + 1; j < sel.Count; j++)
                {
                    double d = Math.Pow(sel[i].X - sel[j].X, 2) + Math.Pow(sel[i].Y - sel[j].Y, 2);
                    if (d > melhor.D) melhor = (sel[i], sel[j], d);
                }
            var pl = PlanoCorte.PorDoisPontos(melhor.A.X, melhor.A.Y, melhor.B.X, melhor.B.Y);
            return (new Origem($"{sel.Count} pilares selecionados → linha inteira (PQ24)", pl, sel.Select(p => p.Id).ToHashSet()), "");
        }
        if (doc.ActiveView is ViewSection vs && vs.ViewType == ViewType.Section)
        {
            var t = vs.CropBox.Transform;
            var dir = t.BasisX;
            double l = Math.Sqrt(dir.X * dir.X + dir.Y * dir.Y);
            if (l < 1e-6) return (null, "A vista de corte ativa não é vertical.");
            double? xmin = null, xmax = null;
            if (vs.CropBoxActive)
            {
                xmin = RevitParametros.PesParaCm(vs.CropBox.Min.X);
                xmax = RevitParametros.PesParaCm(vs.CropBox.Max.X);
            }
            // plano de corte = face próxima da região de corte (Max.Z local; 0 na vista de corte padrão)
            var o = t.OfPoint(new XYZ(0, 0, vs.CropBox.Max.Z));
            var pl = new PlanoCorte(RevitParametros.PesParaCm(o.X), RevitParametros.PesParaCm(o.Y),
                dir.X / l, dir.Y / l, xmin, xmax);
            return (new Origem($"vista de corte \"{vs.Name}\"", pl, null), "");
        }
        return (null, "Abra uma vista de corte que atravesse o pórtico (os pilares cortados por ela formam o pórtico) " +
                      "ou selecione 2 ou mais pilares Cassol do mesmo pórtico.");
    }

    public static List<PilarModelo> Pilares(Document doc)
    {
        var lista = new List<PilarModelo>();
        foreach (var fi in new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_StructuralColumns)
                     .WhereElementIsNotElementType().OfType<FamilyInstance>())
        {
            string fam = fi.Symbol?.FamilyName ?? "";
            if (!fam.StartsWith(PrefixoPilares, StringComparison.Ordinal)) continue;
            if (fi.Location is not LocationPoint lp) continue;
            double? larg = RevitParametros.Numero(fi, "SEÇÃO-Largura", null, "tipo");
            double? alt = RevitParametros.Numero(fi, "SEÇÃO-Altura", null, "tipo");
            if (larg is null || alt is null) continue;
            var mao = fi.HandOrientation;
            double lm = Math.Sqrt(mao.X * mao.X + mao.Y * mao.Y);
            if (lm < 1e-6) continue;                                   // pilar inclinado/deitado: fora
            var p = lp.Point;
            lista.Add(new PilarModelo(fi.Id.Value, fam, fi.Symbol?.Name ?? "", MarcaTipo(fi),
                RevitParametros.PesParaCm(p.X), RevitParametros.PesParaCm(p.Y), RevitParametros.PesParaCm(p.Z),
                larg.Value, alt.Value, mao.X / lm, mao.Y / lm,
                RevitParametros.Numero(fi, "PEÇA-Comprimento"), RevitParametros.Numero(fi, "PEÇA-Altura Engastamento", null, "tipo"),
                Comprimento(fi), fam.EndsWith("+PL", StringComparison.Ordinal)
                    ? RevitParametros.Numero(fi, "CONDUTOR PLUVIAL-Diâmetro", null, "tipo") : null));
        }
        return lista;
    }

    public static List<VigaModelo> Vigas(Document doc)
    {
        var lista = new List<VigaModelo>();
        foreach (var fi in new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_StructuralFraming)
                     .WhereElementIsNotElementType().OfType<FamilyInstance>())
        {
            string fam = fi.Symbol?.FamilyName ?? "";
            if (!fam.StartsWith(PrefixoVigas, StringComparison.Ordinal)) continue;
            if (fi.Location is not LocationCurve { Curve: { } c } || fi.get_BoundingBox(null) is not { } bb) continue;
            string tip = fam.Substring(PrefixoVigas.Length);
            double bw = RevitParametros.Numero(fi, ParamBw(tip), null, "tipo")
                        ?? RevitParametros.Numero(fi, "SEÇÃO-Largura", null, "tipo") ?? 0;
            XYZ a = c.GetEndPoint(0), b = c.GetEndPoint(1);
            double zFundo = RevitParametros.PesParaCm(bb.Min.Z);          // fundo da viga (apoio)
            // PI4c: seção (m²) = volume / comprimento da peça; comprimento = PEÇA-Comprimento (senão a linha de locação)
            double compM = (RevitParametros.Numero(fi, "PEÇA-Comprimento") ?? RevitParametros.PesParaCm(c.Length)) / 100.0;
            var pv = fi.get_Parameter(BuiltInParameter.HOST_VOLUME_COMPUTED);
            double? secao = pv is { HasValue: true } && compM > 0
                ? UnitUtils.ConvertFromInternalUnits(pv.AsDouble(), UnitTypeId.CubicMeters) / compM : null;
            lista.Add(new VigaModelo(fi.Id.Value, fam, fi.Symbol?.Name ?? "", MarcaTipo(fi), bw,
                RevitParametros.PesParaCm(a.X), RevitParametros.PesParaCm(a.Y), zFundo,
                RevitParametros.PesParaCm(b.X), RevitParametros.PesParaCm(b.Y), zFundo, secao, compM));
        }
        return lista;
    }

    private static double? Comprimento(FamilyInstance fi)
    {
        var p = fi.get_Parameter(BuiltInParameter.INSTANCE_LENGTH_PARAM);
        return p is { HasValue: true, StorageType: StorageType.Double } ? RevitParametros.PesParaCm(p.AsDouble()) : null;
    }

    private static string MarcaTipo(FamilyInstance fi) =>
        fi.Symbol?.get_Parameter(BuiltInParameter.ALL_MODEL_TYPE_MARK)?.AsString()?.Trim() ?? "";
}
