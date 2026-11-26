using Autodesk.Revit.DB;
using Cassol.Dimensionamento.Core.Mapeamento;

namespace Cassol.Dimensionamento.Revit.Leitura;

/// <summary>Dados de um piso (laje) lidos do modelo — valores iniciais da janela de entradas.</summary>
public sealed class PisoInfo
{
    public required Floor Piso { get; init; }
    public required string Marca { get; init; }          // Marca de tipo do FloorType
    public required string Modelo { get; init; }         // LPxx
    public double? VaoLajeCm { get; init; }              // LAJE-Vão
    public double? SobrecargaTotal { get; init; }        // LAJE-Sobrecarga (rev + acd)
    public double? CapaCm { get; init; }                 // camada de capeamento
    public double? EstruturaCm { get; init; }            // camada estrutural (espessura da laje)
    public required BoundingBoxXYZ Caixa { get; init; }
    public required IReadOnlyList<Solid> Solidos { get; init; }
    public string Rotulo => string.IsNullOrWhiteSpace(Marca) ? $"(sem marca) id {Piso.Id.Value}" : Marca;
}

/// <summary>Coleta dos pisos do modelo com os dados do tipo (mapeamento "lajes").</summary>
public static class LeitorPisos
{
    public static List<PisoInfo> Coletar(Document doc, MapeamentoParametros mapa)
    {
        var marca = mapa.Campo("laje", "marca_tipo");
        var modelo = mapa.Campo("laje", "laje");
        var vao = mapa.Campo("laje", "vao_laje");
        var sobrecarga = mapa.Campo("laje", "sobrecarga_total");
        var opcoes = new Options { DetailLevel = ViewDetailLevel.Fine, ComputeReferences = false };
        var saida = new List<PisoInfo>();

        foreach (var piso in new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_Floors)
                     .WhereElementIsNotElementType().OfType<Floor>())
        {
            var caixa = piso.get_BoundingBox(null);
            if (caixa is null) continue;
            var (capa, estrutura) = Camadas(doc, piso.FloorType);
            saida.Add(new PisoInfo
            {
                Piso = piso,
                Marca = marca is null ? "" : RevitParametros.Texto(piso, marca.Parametro, marca.BuiltIn, marca.Nivel).Trim(),
                Modelo = modelo is null ? "" : RevitParametros.Texto(piso, modelo.Parametro, modelo.BuiltIn, modelo.Nivel).Trim(),
                VaoLajeCm = vao is null ? null : RevitParametros.Numero(piso, vao.Parametro, vao.BuiltIn, vao.Nivel),
                SobrecargaTotal = sobrecarga is null ? null : RevitParametros.Numero(piso, sobrecarga.Parametro, sobrecarga.BuiltIn, sobrecarga.Nivel),
                CapaCm = capa,
                EstruturaCm = estrutura,
                Caixa = caixa,
                Solidos = Solidos(piso.get_Geometry(opcoes)),
            });
        }
        return saida;
    }

    /// <summary>Capa = camada com material "Concreto, Capeamento*" (ou função Substrato);
    /// estrutura = soma das camadas com função Estrutura. Em cm.</summary>
    public static (double? Capa, double? Estrutura) Camadas(Document doc, FloorType? tipo)
    {
        var cs = tipo?.GetCompoundStructure();
        if (cs is null) return (null, null);
        double? capa = null, estrutura = null;
        foreach (var camada in cs.GetLayers())
        {
            var mat = doc.GetElement(camada.MaterialId) as Material;
            bool ehCapa = (mat?.Name ?? "").StartsWith("Concreto, Capeamento", StringComparison.OrdinalIgnoreCase)
                          || camada.Function == MaterialFunctionAssignment.Substrate;
            double cm = RevitParametros.PesParaCm(camada.Width);
            if (ehCapa) capa = (capa ?? 0) + cm;
            else if (camada.Function == MaterialFunctionAssignment.Structure) estrutura = (estrutura ?? 0) + cm;
        }
        return (capa, estrutura);
    }

    private static List<Solid> Solidos(GeometryElement? geo)
    {
        var saida = new List<Solid>();
        if (geo is null) return saida;
        foreach (var obj in geo)
        {
            if (obj is Solid s && s.Volume > 1e-9) saida.Add(s);
            else if (obj is GeometryInstance gi) saida.AddRange(Solidos(gi.GetInstanceGeometry()));
        }
        return saida;
    }
}
