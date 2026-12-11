using Autodesk.Revit.DB;
using Cassol.Dimensionamento.Core.LajeAlveolar;
using Cassol.Dimensionamento.Core.Pilares.Cargas;
using Cassol.Dimensionamento.Revit.LajeAlveolar;
using Cassol.Dimensionamento.Revit.Leitura;

namespace Cassol.Dimensionamento.Revit.Pilares;

/// <summary>
/// PI4c (docs/21) — pisos LP do modelo para as lajes da REV.09 dos pilares: LP, capa, sobrecarga, cota do fundo e contorno em
/// planta (maior laço do esboço; sem esboço → caixa envolvente). Mesmo filtro do "Dimensionar lajes" (Modelo LP + LAJE-Sobrecarga).
/// Só leitura.
/// </summary>
public static class LajesPilares
{
    public static List<LajeModelo> Ler(Document doc, List<string> avisos)
    {
        var lista = new List<LajeModelo>();
        foreach (var f in new FilteredElementCollector(doc).OfClass(typeof(Floor)).WhereElementIsNotElementType().Cast<Floor>())
        {
            if (doc.GetElement(f.GetTypeId()) is not FloorType ft) continue;
            string lp = MotorLP.NormalizarLp(ft.get_Parameter(BuiltInParameter.ALL_MODEL_MODEL)?.AsString());
            if (!MotorLP.Tabelas.ContainsKey(lp)) continue;
            var psc = ft.LookupParameter(LeitorLajes.PSobrecarga);
            if (psc is null || !psc.HasValue) continue;
            if (f.get_BoundingBox(null) is not { } bb) continue;
            double? sc = psc.StorageType == StorageType.Double
                ? UnitUtils.ConvertFromInternalUnits(psc.AsDouble(), UnitTypeId.KilogramsForcePerSquareMeter) : LeitorLajes.Numero(psc);
            var (capa, _) = LeitorLajes.Camadas(doc, ft);
            var contorno = Contorno(doc, f);
            if (contorno.Count < 3)
            {
                contorno = new() { (Cm(bb.Min.X), Cm(bb.Min.Y)), (Cm(bb.Max.X), Cm(bb.Min.Y)), (Cm(bb.Max.X), Cm(bb.Max.Y)), (Cm(bb.Min.X), Cm(bb.Max.Y)) };
                avisos.Add($"piso {f.Id.Value}: contorno não lido — usada a caixa envolvente");
            }
            lista.Add(new LajeModelo(f.Id.Value, ft.Name, ft.get_Parameter(BuiltInParameter.ALL_MODEL_TYPE_MARK)?.AsString()?.Trim() ?? "",
                                     lp, capa, sc, Cm(bb.Min.Z), contorno));
        }
        return lista;
    }

    private static double Cm(double pes) => RevitParametros.PesParaCm(pes);

    /// <summary>Maior laço do esboço do piso (planta, cm).</summary>
    private static List<(double X, double Y)> Contorno(Document doc, Floor f)
    {
        try
        {
            if (doc.GetElement(f.SketchId) is not Sketch sk) return new();
            List<(double X, double Y)>? melhor = null;
            double maior = -1;
            foreach (CurveArray laco in sk.Profile)
            {
                var pts = new List<(double X, double Y)>();
                foreach (Curve c in laco)
                {
                    var t = c.Tessellate();
                    for (int i = 0; i < t.Count - 1; i++) pts.Add((Cm(t[i].X), Cm(t[i].Y)));
                }
                double a = 0;
                for (int i = 0; i < pts.Count; i++) { var p = pts[i]; var q = pts[(i + 1) % pts.Count]; a += p.X * q.Y - q.X * p.Y; }
                if (Math.Abs(a) > maior) { maior = Math.Abs(a); melhor = pts; }
            }
            return melhor ?? new();
        }
        catch (Exception) { return new(); }
    }
}
