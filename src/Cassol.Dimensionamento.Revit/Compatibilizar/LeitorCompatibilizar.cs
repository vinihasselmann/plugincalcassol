using Autodesk.Revit.DB;
using Cassol.Dimensionamento.Core.Compatibilizar;
using Cassol.Dimensionamento.Core.Mapeamento;
using Cassol.Dimensionamento.Revit.Leitura;
using Cassol.Dimensionamento.Revit.VPI;
using Cassol.Dimensionamento.Revit.VPT;

namespace Cassol.Dimensionamento.Revit.Compatibilizar;

/// <summary>Resultado da leitura para a compatibilização.</summary>
public sealed record LeituraCA(List<PecaCA> Pecas, double CapaPadrao, string Origem, List<string> Avisos);

/// <summary>
/// "Compatibilizar altura do assento" (docs/14) — lê as vigas L, T e I (seleção ou modelo inteiro) e as lajes de cada lado
/// com o MESMO LeitorPisos/DetectorPisos das vigas, chamados sem alteração (CA6). A sonda usa a mesma largura de cada
/// leitor: L bw/2, T (bw + 40)/2 (borda da mesa), I bs/2. R fica de fora (CA2).
/// </summary>
public static class LeitorCompatibilizar
{
    public static LeituraCA Ler(Document doc, ICollection<ElementId>? selecao)
    {
        var avisos = new List<string>();
        var (mapaL, obra) = LeitorVigas.CarregarConfig();
        var cfgT = LeitorVigasT.CarregarConfig();
        var cfgI = LeitorVigasI.CarregarConfig();

        bool EhViga(Element? e) => e is FamilyInstance { Category.BuiltInCategory: BuiltInCategory.OST_StructuralFraming };
        List<FamilyInstance> vigas;
        string origem;
        var sel = selecao?.Select(doc.GetElement).Where(EhViga).Cast<FamilyInstance>().ToList() ?? new();
        if (sel.Count > 0) { vigas = sel; origem = "seleção"; }
        else
        {
            vigas = new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_StructuralFraming)
                        .WhereElementIsNotElementType().Where(EhViga).Cast<FamilyInstance>().ToList();
            origem = "modelo inteiro";
        }

        var pisos = LeitorPisos.Coletar(doc, mapaL);
        var pecas = new List<PecaCA>();
        foreach (var v in vigas)
        {
            if (EhL(v, mapaL)) pecas.Add(Ler(v, mapaL, pisos, TipologiaCA.L, "hsup", "bw", b => b / 2, 40, null));
            else if (LeitorVigasT.EhVPT(v, cfgT.MapaT)) pecas.Add(Ler(v, cfgT.MapaT, pisos, TipologiaCA.T, "solidarizacao", "bw", b => (b + 40) / 2, 40, "bw"));
            else if (LeitorVigasI.EhVPI(v, cfgI.MapaI)) pecas.Add(Ler(v, cfgI.MapaI, pisos, TipologiaCA.I, "solidarizacao", "bs", b => b / 2, 50, "ba"));
        }
        return new LeituraCA(pecas, obra.CapaSeAusente, origem, avisos);
    }

    /// <summary>VP-L = família do mapeamento da L e Modelo = "L" (mesmo critério do LeitorVigas).</summary>
    private static bool EhL(FamilyInstance fi, MapeamentoParametros mapa)
    {
        var modelo = mapa.Campo("viga", "modelo");
        return fi.Symbol?.FamilyName == mapa.FamiliaVPL
               && (modelo is null || string.Equals(RevitParametros.Texto(fi, modelo.Parametro, modelo.BuiltIn, modelo.Nivel).Trim(),
                                                   "L", StringComparison.OrdinalIgnoreCase));
    }

    private static PecaCA Ler(FamilyInstance viga, MapeamentoParametros mapa, IReadOnlyList<PisoInfo> pisos, TipologiaCA tip,
                              string campoAltura, string campoLargura, Func<double, double> meiaLargura, double larguraPadrao,
                              string? campoAlma)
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
        var det = DetectorPisos.Detectar(viga, pisos, meiaLargura(N(campoLargura) ?? larguraPadrao));
        return new PecaCA
        {
            Id = viga.Id.Value,
            TipoId = viga.GetTypeId().Value,
            NomeTipo = viga.Symbol?.Name ?? "",
            Marca = T("marca_tipo"),
            Tipologia = tip,
            AlturaAtualCm = N(campoAltura),
            SecaoAlturaCm = tip == TipologiaCA.L ? N("h") : N("hp"),
            Esquerda = Laje(det.Esquerda.Piso),
            Direita = Laje(det.Direita.Piso),
            Ambiguo = det.Status == "AMBIGUO",
            LarguraAtualCm = campoAlma is null ? null : N("solidarizacao_largura"),   // CA7
            LarguraAlvoCm = campoAlma is null ? null : N(campoAlma),
        };
    }

    private static LajeCA? Laje(PisoInfo? p) =>
        p is null ? null : new LajeCA(p.Rotulo, p.Modelo, p.EstruturaCm, p.CapaCm, p.Piso.GetTypeId().Value);
}
