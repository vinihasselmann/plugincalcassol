using System.IO;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Cassol.Dimensionamento.Core.Mapeamento;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPI.Leitura;
using Cassol.Dimensionamento.Revit.Leitura;

namespace Cassol.Dimensionamento.Revit.VPI;

/// <summary>Leitura das vigas I: grupos por Marca de tipo + contexto.</summary>
public sealed record ResultadoLeituraI(IReadOnlyList<GrupoVigaI> Grupos, int NVigas, string Origem, int NPisos,
                                       IReadOnlyList<string> AvisosGerais);

/// <summary>Configuração da I: mapeamento da I (vigas), mapeamento da L (pisos, só leitura), obra e padrões da I.</summary>
public sealed record ConfigI(MapeamentoParametros MapaI, MapeamentoParametros MapaPisos, PadroesProjeto Obra, PadroesVPI Padroes);

/// <summary>
/// I7b — leitura das vigas VP-I (família CASSOL-PREO-Viga-I, Modelo "I") da seleção ou do modelo.
/// Pisos: o MESMO LeitorPisos/DetectorPisos da L, chamados sem alteração; a sonda fica na borda da mesa superior
/// (bs/2 + 5 cm), como na T (lajes apoiadas sobre a mesa). Geometria pelos parâmetros de tipo (docs/09 §Família I):
/// h.3 = SEÇÃO-Altura − h.1 − h.2 − h.4 − h.5. I16: EXTENSÃO DA ALMA ≠ 0 ou SEÇÃO SUPERIOR ligada → não dimensiona.
/// </summary>
public static class LeitorVigasI
{
    public const string NomeMapa = "mapeamento_parametros_vpi.json";
    private const double Tol = 0.05;

    public static ConfigI CarregarConfig()
    {
        var (mapaL, obra) = LeitorVigas.CarregarConfig();   // obra + tetos do usuário; mapa da L só para pisos
        var mapaI = MapeamentoParametros.CarregarArquivo(Path.Combine(LeitorVigas.PastaAddin, NomeMapa));
        var pi = PadroesVPI.CarregarArquivo(Path.Combine(LeitorVigas.PastaAddin, PadroesVPI.NomeArquivo));
        return new ConfigI(mapaI, mapaL, obra, pi);
    }

    /// <summary>Instância é VP-I (família do mapeamento da I e Modelo = "I").</summary>
    public static bool EhVPI(FamilyInstance fi, MapeamentoParametros mapaI)
    {
        var modelo = mapaI.Campo("viga", "modelo");
        return fi.Symbol?.FamilyName == mapaI.FamiliaVPL
               && (modelo is null || string.Equals(RevitParametros.Texto(fi, modelo.Parametro, modelo.BuiltIn, modelo.Nivel).Trim(),
                                                   "I", StringComparison.OrdinalIgnoreCase));
    }

    public static ResultadoLeituraI Ler(UIDocument uidoc, ConfigI cfg, bool modeloInteiro = false)
    {
        var doc = uidoc.Document;
        var avisos = new List<string>();
        var (vigas, origem, _) = Coletar(uidoc, cfg.MapaI, modeloInteiro);
        if (vigas.Count == 0) return new ResultadoLeituraI(Array.Empty<GrupoVigaI>(), 0, origem, 0, avisos);
        var pisos = LeitorPisos.Coletar(doc, cfg.MapaPisos);
        var lidas = vigas.Select(v => LerViga(v, cfg.MapaI, pisos)).ToList();
        // telhas W apoiadas (2026-12-09): SC-G1/SC-G2/SC-Q da marca pela reação das W (planilha REAÇÃO) — editável na janela
        var cargasW = Telhas.LeitorTelhasW.CargasPorMarca(doc, avisos);
        return new ResultadoLeituraI(AgrupadorVigasI.Agrupar(lidas, cfg.Obra, cfg.Padroes, cargasW), vigas.Count, origem, pisos.Count, avisos);
    }

    private static (List<FamilyInstance> Vigas, string Origem, int Outras) Coletar(UIDocument uidoc, MapeamentoParametros mapaI, bool modeloInteiro)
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
        var vpi = sel.Where(v => EhVPI(v, mapaI)).ToList();
        return (vpi, origem, sel.Count - vpi.Count);
    }

    private static VigaLidaI LerViga(FamilyInstance viga, MapeamentoParametros mapa, IReadOnlyList<PisoInfo> pisos)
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
        double? hp = N("hp"), h1 = N("h1"), h2 = N("h2"), h4 = N("h4"), h5 = N("h5"), ba = N("ba");
        double? bw = N("bw") ?? (ba is double a && N("aba_inf_largura") is double li ? a + 2 * li : null);
        double? bs = N("bs") ?? (ba is double a2 && N("aba_sup_largura") is double ls ? a2 + 2 * ls : null);
        double? h3 = hp is double h && h1 is double x1 && h2 is double x2 && h4 is double x4 && h5 is double x5
            ? Math.Round(h - x1 - x2 - x4 - x5, 4) : null;

        // I16 (usuário 2026-12-03): blocos fora dos 5 trechos da planilha → avisa e não dimensiona
        var bloq = new List<string>();
        if (N("extensao_alma") is double ext && Math.Abs(ext) > Tol) bloq.Add($"EXTENSÃO DA ALMA-Altura = {RevitParametros.F(ext)} cm");
        if (N("secao_sup_altura") is double ssa && ssa > Tol) bloq.Add($"SEÇÃO SUPERIOR-Altura = {RevitParametros.F(ssa)} cm");
        if (N("secao_sup_visivel") is double ssv && ssv > 0.5) bloq.Add("SEÇÃO SUPERIOR visível");
        if (h3 is double hh3 && hh3 <= 0) bloq.Add($"altura da alma calculada {RevitParametros.F(hh3)} cm (≤ 0)");

        var det = DetectorPisos.Detectar(viga, pisos, (bs ?? 50) / 2);   // borda da mesa superior
        return new VigaLidaI
        {
            Id = viga.Id.Value, Marca = T("marca_tipo"), NomeTipo = viga.Symbol?.Name ?? T("nome_tipo"),
            Bs = bs, Bw = bw, Ba = ba, H1 = h1, H2 = h2, H3 = h3, H4 = h4, H5 = h5,
            SolidarizacaoAltura = N("solidarizacao"), SolidarizacaoLargura = N("solidarizacao_largura"), ComprimentoCm = N("vao"),
            LajeEsquerda = Laje(det.Esquerda.Piso), LajeDireita = Laje(det.Direita.Piso),
            StatusPisos = det.Status, MensagemPisos = det.Mensagem,
            MotivoBloqueio = bloq.Count == 0 ? null
                : $"seção fora dos 5 trechos da planilha I ({string.Join("; ", bloq)})",
        };
    }

    private static LajeLida? Laje(PisoInfo? p) => p is null ? null : new LajeLida
    {
        Id = p.Piso.Id.Value, Marca = p.Marca, Modelo = p.Modelo, VaoLajeCm = p.VaoLajeCm,
        SobrecargaTotal = p.SobrecargaTotal, CapaCm = p.CapaCm, EstruturaCm = p.EstruturaCm,
    };
}
