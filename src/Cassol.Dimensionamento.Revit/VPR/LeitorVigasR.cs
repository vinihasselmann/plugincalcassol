using System.IO;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Cassol.Dimensionamento.Core.Mapeamento;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPR.Leitura;
using Cassol.Dimensionamento.Revit.Leitura;

namespace Cassol.Dimensionamento.Revit.VPR;

/// <summary>Leitura das vigas R: grupos por Marca de tipo + contexto.</summary>
public sealed record ResultadoLeituraR(IReadOnlyList<GrupoVigaR> Grupos, int NVigas, string Origem, int NPisos,
                                       IReadOnlyList<string> AvisosGerais);

/// <summary>Configuração da R: mapeamento da R (vigas), mapeamento da L (pisos, só leitura) e obra.</summary>
public sealed record ConfigR(MapeamentoParametros MapaR, MapeamentoParametros MapaPisos, PadroesProjeto Obra);

/// <summary>
/// R4b — leitura das vigas VP-R (família CASSOL-PREO-Viga-R, Modelo "R") da seleção ou do modelo. Seção = SEÇÃO-Largura ×
/// SEÇÃO-Altura (tipo). Pisos: o MESMO LeitorPisos/DetectorPisos da L, chamados sem alteração (laje só informativa —
/// a caixa "Laje" vem desligada; R de fechamento).
/// </summary>
public static class LeitorVigasR
{
    public const string NomeMapa = "mapeamento_parametros_vpr.json";

    public static ConfigR CarregarConfig()
    {
        var (mapaL, obra) = LeitorVigas.CarregarConfig();   // obra + tetos do usuário; mapa da L só para pisos
        var mapaR = MapeamentoParametros.CarregarArquivo(Path.Combine(LeitorVigas.PastaAddin, NomeMapa));
        return new ConfigR(mapaR, mapaL, obra);
    }

    public static bool EhVPR(FamilyInstance fi, MapeamentoParametros mapaR)
    {
        var modelo = mapaR.Campo("viga", "modelo");
        return fi.Symbol?.FamilyName == mapaR.FamiliaVPL
               && (modelo is null || string.Equals(RevitParametros.Texto(fi, modelo.Parametro, modelo.BuiltIn, modelo.Nivel).Trim(),
                                                   "R", StringComparison.OrdinalIgnoreCase));
    }

    public static ResultadoLeituraR Ler(UIDocument uidoc, ConfigR cfg, bool modeloInteiro = false)
    {
        var doc = uidoc.Document;
        var (vigas, origem) = Coletar(uidoc, cfg.MapaR, modeloInteiro);
        if (vigas.Count == 0) return new ResultadoLeituraR(Array.Empty<GrupoVigaR>(), 0, origem, 0, Array.Empty<string>());
        var pisos = LeitorPisos.Coletar(doc, cfg.MapaPisos);
        var lidas = vigas.Select(v => LerViga(v, cfg.MapaR, pisos)).ToList();
        return new ResultadoLeituraR(AgrupadorVigasR.Agrupar(lidas, cfg.Obra), vigas.Count, origem, pisos.Count, Array.Empty<string>());
    }

    private static (List<FamilyInstance> Vigas, string Origem) Coletar(UIDocument uidoc, MapeamentoParametros mapaR, bool modeloInteiro)
    {
        var doc = uidoc.Document;
        bool EhViga(Element e) => e is FamilyInstance { Category.BuiltInCategory: BuiltInCategory.OST_StructuralFraming };
        var sel = uidoc.Selection.GetElementIds().Select(doc.GetElement).Where(e => e is not null && EhViga(e))
                       .Cast<FamilyInstance>().ToList();
        string origem = "seleção";
        if (sel.Count == 0)
        {
            var col = modeloInteiro ? new FilteredElementCollector(doc) : new FilteredElementCollector(doc, doc.ActiveView.Id);
            sel = col.OfCategory(BuiltInCategory.OST_StructuralFraming)
                      .WhereElementIsNotElementType().Where(EhViga).Cast<FamilyInstance>().ToList();
            origem = modeloInteiro ? "modelo inteiro" : "vista ativa";
        }
        return (sel.Where(v => EhVPR(v, mapaR)).ToList(), origem);
    }

    private static VigaLidaR LerViga(FamilyInstance viga, MapeamentoParametros mapa, IReadOnlyList<PisoInfo> pisos)
    {
        double? N(string campo)
        {
            var i = mapa.Campo("viga", campo);
            return i is null ? null : RevitParametros.Numero(viga, i.Parametro, i.BuiltIn, i.Nivel);
        }
        string T(string campo)
        {
            var i = mapa.Campo("viga", campo);
            return i is null ? "" : RevitParametros.Texto(viga, i.Parametro, i.BuiltIn, i.Nivel).Trim();
        }
        double? bw = N("bw");
        var det = DetectorPisos.Detectar(viga, pisos, (bw ?? 20) / 2);
        return new VigaLidaR
        {
            Id = viga.Id.Value, Marca = T("marca_tipo"), NomeTipo = viga.Symbol?.Name ?? T("nome_tipo"),
            Bw = bw, H = N("h"), ComprimentoCm = N("vao"),
            LajeEsquerda = Laje(det.Esquerda.Piso), LajeDireita = Laje(det.Direita.Piso),
            StatusPisos = det.Status, MensagemPisos = det.Mensagem,
        };
    }

    /// <summary>
    /// RR5: altura modelada (SEÇÃO-Altura) de TODAS as vigas L do modelo, por Marca de tipo (maior valor da marca) —
    /// independe da seleção. Só leitura; usa o mapeamento da L sem alterá-lo.
    /// </summary>
    public static Dictionary<string, double> AlturasLDoModelo(Document doc, MapeamentoParametros mapaL)
    {
        var modelo = mapaL.Campo("viga", "modelo");
        var h = mapaL.Campo("viga", "h");
        var marca = mapaL.Campo("viga", "marca_tipo");
        var d = new Dictionary<string, double>();
        if (h is null) return d;
        foreach (var fi in new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_StructuralFraming)
                               .WhereElementIsNotElementType().OfType<FamilyInstance>())
        {
            if (fi.Symbol?.FamilyName != mapaL.FamiliaVPL) continue;
            if (modelo is not null && !string.Equals(RevitParametros.Texto(fi, modelo.Parametro, modelo.BuiltIn, modelo.Nivel).Trim(),
                                                     "L", StringComparison.OrdinalIgnoreCase)) continue;
            if (RevitParametros.Numero(fi, h.Parametro, h.BuiltIn, h.Nivel) is not double hv) continue;
            string m = marca is null ? "" : RevitParametros.Texto(fi, marca.Parametro, marca.BuiltIn, marca.Nivel).Trim();
            if (AgrupadorVigas.MarcaVazia(m)) m = "";
            d[m] = d.TryGetValue(m, out var atual) ? Math.Max(atual, hv) : hv;
        }
        return d;
    }

    private static LajeLida? Laje(PisoInfo? p) => p is null ? null : new LajeLida
    {
        Id = p.Piso.Id.Value, Marca = p.Marca, Modelo = p.Modelo, VaoLajeCm = p.VaoLajeCm,
        SobrecargaTotal = p.SobrecargaTotal, CapaCm = p.CapaCm, EstruturaCm = p.EstruturaCm,
    };
}
