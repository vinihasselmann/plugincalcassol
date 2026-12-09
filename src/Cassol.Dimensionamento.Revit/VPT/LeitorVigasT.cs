using System.IO;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Cassol.Dimensionamento.Core.Mapeamento;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPT.Leitura;
using Cassol.Dimensionamento.Revit.Leitura;

namespace Cassol.Dimensionamento.Revit.VPT;

/// <summary>Leitura das vigas T: grupos por Marca de tipo + contexto.</summary>
public sealed record ResultadoLeituraT(IReadOnlyList<GrupoVigaT> Grupos, int NVigas, string Origem, int NPisos,
                                       IReadOnlyList<string> AvisosGerais);

/// <summary>Configuração da T: mapeamento da T (vigas), mapeamento da L (pisos, só leitura), obra e padrões da T.</summary>
public sealed record ConfigT(MapeamentoParametros MapaT, MapeamentoParametros MapaPisos, PadroesProjeto Obra, PadroesVPT Padroes);

/// <summary>
/// T7b — leitura das vigas VP-T (família CASSOL-PREO-Viga-T, Modelo "T") da seleção ou da vista ativa.
/// Pisos: o MESMO LeitorPisos/DetectorPisos da L, chamados sem alteração; a sonda fica na borda da mesa
/// ((bw + 40)/2 + 5 cm) — conferido no rvt-exemplo (docs/06 §T7).
/// </summary>
public static class LeitorVigasT
{
    public const string NomeMapa = "mapeamento_parametros_vpt.json";

    public static ConfigT CarregarConfig()
    {
        var (mapaL, obra) = LeitorVigas.CarregarConfig();   // obra + tetos do usuário (inclui "T"); mapa da L só para pisos
        var mapaT = MapeamentoParametros.CarregarArquivo(Path.Combine(LeitorVigas.PastaAddin, NomeMapa));
        var pt = PadroesVPT.CarregarArquivo(Path.Combine(LeitorVigas.PastaAddin, PadroesVPT.NomeArquivo));
        return new ConfigT(mapaT, mapaL, obra, pt);
    }

    /// <summary>Instância é VP-T (família do mapeamento da T e Modelo = "T").</summary>
    public static bool EhVPT(FamilyInstance fi, MapeamentoParametros mapaT)
    {
        var modelo = mapaT.Campo("viga", "modelo");
        return fi.Symbol?.FamilyName == mapaT.FamiliaVPL
               && (modelo is null || string.Equals(RevitParametros.Texto(fi, modelo.Parametro, modelo.BuiltIn, modelo.Nivel).Trim(),
                                                   "T", StringComparison.OrdinalIgnoreCase));
    }

    public static ResultadoLeituraT Ler(UIDocument uidoc, ConfigT cfg, bool modeloInteiro = false)
    {
        var doc = uidoc.Document;
        var avisos = new List<string>();
        var (vigas, origem, outras) = Coletar(uidoc, cfg.MapaT, modeloInteiro);
        if (outras > 0) avisos.Add($"{outras} viga(s) de outras famílias/modelos ignoradas (só VP-T)");
        if (vigas.Count == 0) return new ResultadoLeituraT(Array.Empty<GrupoVigaT>(), 0, origem, 0, avisos);
        var pisos = LeitorPisos.Coletar(doc, cfg.MapaPisos);
        var lidas = vigas.Select(v => LerViga(v, cfg.MapaT, pisos)).ToList();
        // P2 (2026-12-09): SC-G1/SC-G2/SC-Q da marca pela reação das telhas W apoiadas (planilha REAÇÃO) — editável na janela
        var cargasW = Telhas.LeitorTelhasW.CargasPorMarca(doc, avisos);
        return new ResultadoLeituraT(AgrupadorVigasT.Agrupar(lidas, cfg.Obra, cfg.Padroes, cargasW), vigas.Count, origem, pisos.Count, avisos);
    }

    private static (List<FamilyInstance> Vigas, string Origem, int Outras) Coletar(UIDocument uidoc, MapeamentoParametros mapaT, bool modeloInteiro)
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
        var vpt = sel.Where(v => EhVPT(v, mapaT)).ToList();
        return (vpt, origem, sel.Count - vpt.Count);
    }

    private static VigaLidaT LerViga(FamilyInstance viga, MapeamentoParametros mapa, IReadOnlyList<PisoInfo> pisos)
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
        var det = DetectorPisos.Detectar(viga, pisos, ((bw ?? 40) + 40) / 2);   // borda da mesa
        return new VigaLidaT
        {
            Id = viga.Id.Value, Marca = T("marca_tipo"), NomeTipo = viga.Symbol?.Name ?? T("nome_tipo"),
            Hp = N("hp"), Bw = bw, H3 = N("h3"), H2 = N("h2"), Hc = N("hc"), SolidarizacaoAltura = N("solidarizacao"), SolidarizacaoLargura = N("solidarizacao_largura"),
            ComprimentoCm = N("vao"),
            LajeEsquerda = Laje(det.Esquerda.Piso), LajeDireita = Laje(det.Direita.Piso),
            StatusPisos = det.Status, MensagemPisos = det.Mensagem,
        };
    }

    private static LajeLida? Laje(PisoInfo? p) => p is null ? null : new LajeLida
    {
        Id = p.Piso.Id.Value, Marca = p.Marca, Modelo = p.Modelo, VaoLajeCm = p.VaoLajeCm,
        SobrecargaTotal = p.SobrecargaTotal, CapaCm = p.CapaCm, EstruturaCm = p.EstruturaCm,
    };
}
