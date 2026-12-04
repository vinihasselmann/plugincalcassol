using Autodesk.Revit.DB;
using Cassol.Dimensionamento.Core.Renumerar;

namespace Cassol.Dimensionamento.Revit.Renumerar;

/// <summary>Tipos usados + nomes já ocupados por tipos SEM peças (por família; pisos = "Piso").</summary>
public sealed record LeituraRenumerar(List<TipoLido> Tipos, Dictionary<string, IReadOnlyCollection<string>> Ocupados);

/// <summary>
/// N3 (docs/11-renumerar.md) — leitura dos tipos como a rotina RenomearElementos.dyn: tipos das 5 famílias Cassol e tipos de
/// piso com LAJE-Sobrecarga e LAJE-Vão, só os que têm ≥ 1 instância. get_double da rotina: comprimento → cm; outra unidade →
/// unidade de exibição do parâmetro; Integer → valor; sem valor → AsDouble() = 0. Só leitura.
/// </summary>
public static class LeitorRenumerar
{
    public static double? GetDouble(Element el, string nome)
    {
        var p = el.LookupParameter(nome);
        if (p is null) return null;
        if (p.StorageType == StorageType.Double)
        {
            try { if (p.Definition.GetDataType() == SpecTypeId.Length) return UnitUtils.ConvertFromInternalUnits(p.AsDouble(), UnitTypeId.Centimeters); }
            catch (Exception) { }
            try { return UnitUtils.ConvertFromInternalUnits(p.AsDouble(), p.GetUnitTypeId()); }
            catch (Exception) { }
            return p.AsDouble();
        }
        if (p.StorageType == StorageType.Integer) return p.AsInteger();
        return null;
    }

    public static string Marca(Element tipo) =>
        tipo.get_Parameter(BuiltInParameter.ALL_MODEL_TYPE_MARK)?.AsString()?.Trim() ?? "";

    public static LeituraRenumerar Ler(Document doc)
    {
        var tipos = new List<TipoLido>();
        var ocupados = new Dictionary<string, IReadOnlyCollection<string>>();

        var porTipo = new FilteredElementCollector(doc).OfClass(typeof(FamilyInstance)).WhereElementIsNotElementType()
            .GroupBy(e => e.GetTypeId().Value).ToDictionary(g => g.Key, g => g.Select(e => e.Id.Value).ToList());
        var simbolos = new FilteredElementCollector(doc).OfClass(typeof(FamilySymbol)).Cast<FamilySymbol>().ToList();
        foreach (var f in Renumerador.Familias)
        {
            var daFamilia = simbolos.Where(s => s.Family?.Name == f.Nome).ToList();
            ocupados[f.Nome] = daFamilia.Where(s => !porTipo.ContainsKey(s.Id.Value)).Select(s => s.Name).ToHashSet();
            foreach (var s in daFamilia.Where(s => porTipo.ContainsKey(s.Id.Value)))
            {
                var inst = porTipo[s.Id.Value];
                tipos.Add(new TipoLido
                {
                    Id = s.Id.Value, Familia = f.Nome, Categoria = f.Categoria, Modelo = f.Modelo, NomeAtual = s.Name, Marca = Marca(s),
                    NPecas = inst.Count, Instancias = inst,
                    Parametros = Renumerador.ParametrosDe(f).ToDictionary(n => n, n => GetDouble(s, n)),
                });
            }
        }

        var pisosPorTipo = new FilteredElementCollector(doc).OfClass(typeof(Floor)).WhereElementIsNotElementType()
            .GroupBy(e => e.GetTypeId().Value).ToDictionary(g => g.Key, g => g.Select(e => e.Id.Value).ToList());
        var tiposPiso = new FilteredElementCollector(doc).OfClass(typeof(FloorType)).Cast<FloorType>().ToList();
        var noLista = new HashSet<long>();
        foreach (var ft in tiposPiso)
        {
            if (ft.LookupParameter(Renumerador.Sobrecarga) is not { } psc || ft.LookupParameter(Renumerador.VaoLaje) is null) continue;
            if (!pisosPorTipo.TryGetValue(ft.Id.Value, out var inst)) continue;
            noLista.Add(ft.Id.Value);
            tipos.Add(new TipoLido
            {
                Id = ft.Id.Value, Familia = Renumerador.FamiliaPiso, Categoria = CategoriaElemento.Laje, Modelo = "LP", NomeAtual = ft.Name,
                Marca = Marca(ft), NPecas = inst.Count, Instancias = inst, SobrecargaVazia = !psc.HasValue,
                Parametros = Renumerador.ParametrosLaje.ToDictionary(n => n, n => GetDouble(ft, n))
                    .Append(new KeyValuePair<string, double?>(Renumerador.CapaLaje,
                                                              LajeAlveolar.LeitorLajes.Camadas(doc, ft).Capa))   // D7: capa real
                    .ToDictionary(kv => kv.Key, kv => kv.Value),
            });
        }
        ocupados[Renumerador.FamiliaPiso] = tiposPiso.Where(t => !noLista.Contains(t.Id.Value)).Select(t => t.Name).ToHashSet();
        return new LeituraRenumerar(tipos, ocupados);
    }
}
