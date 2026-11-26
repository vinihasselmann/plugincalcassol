using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Cassol.Dimensionamento.Core.Mapeamento;
using Cassol.Dimensionamento.Core.Vigas.VPL;
using Cassol.Dimensionamento.Revit.Leitura;
using static Cassol.Dimensionamento.Revit.Leitura.RevitParametros;

namespace Cassol.Dimensionamento.Revit.Comandos;

/// <summary>
/// Etapa 4 — "Conferir parâmetros": para as vigas Cassol selecionadas (ou da vista ativa) e os pisos
/// apoiados nelas, confere cada parâmetro de config/mapeamento_parametros.json (existe? instância ou
/// tipo? storage? unidade? valor lido e convertido), detecta os pisos por geometria e lê a capa das
/// camadas do piso. Só leitura: não altera o modelo. Gera CSVs em %TEMP% e abre o resumo.
/// </summary>
[Transaction(TransactionMode.ReadOnly)]
public class ConferirParametrosCmd : IExternalCommand
{
    private const string PrefixoFamilia = "CASSOL-PREO-Viga";
    private static readonly string[] PalavrasChave = { "LAJE", "PECA", "PEÇA", "VAO", "VÃO", "TAXA", "SEÇÃO", "SECAO", "ASSENTO", "COMPRIMENTO" };

    public Result Execute(ExternalCommandData dados, ref string mensagem, ElementSet elementos)
    {
        var uidoc = dados.Application.ActiveUIDocument;
        if (uidoc is null) { TaskDialog.Show("Cassol", "Abra um modelo antes."); return Result.Cancelled; }
        var doc = uidoc.Document;

        MapeamentoParametros mapa;
        string caminhoMapa = Path.Combine(Path.GetDirectoryName(typeof(App).Assembly.Location)!, MapeamentoParametros.NomeArquivo);
        try { mapa = MapeamentoParametros.CarregarArquivo(caminhoMapa); }
        catch (Exception ex)
        {
            TaskDialog.Show("Cassol — Conferir parâmetros", $"Não foi possível ler {caminhoMapa}:\n{ex.Message}");
            return Result.Failed;
        }

        var (vigas, origem) = ColetarVigas(uidoc);
        if (vigas.Count == 0)
        {
            TaskDialog.Show("Cassol — Conferir parâmetros",
                $"Nenhuma viga das famílias {PrefixoFamilia}-* encontrada (seleção, vista ativa e modelo).");
            return Result.Cancelled;
        }

        var pisos = LeitorPisos.Coletar(doc, mapa);
        var linhasVigas = new List<string[]>();
        var linhasParams = new List<string[]>();
        var pisosUsados = new Dictionary<long, PisoInfo>();
        int comAviso = 0;

        foreach (var viga in vigas)
        {
            var avisos = new List<string>();
            var tipo = doc.GetElement(viga.GetTypeId()) as FamilySymbol;
            string familia = tipo?.FamilyName ?? "";
            bool ehVPL = familia == mapa.FamiliaVPL;
            if (!ehVPL) avisos.Add($"família {familia} não é VP-L (só conferência)");

            // --- parâmetros mapeados da viga
            var valores = new Dictionary<string, InfoParametro>();
            foreach (var item in mapa.DoGrupo("viga"))
            {
                var info = Ler(viga, item.Parametro, item.BuiltIn, item.Nivel);
                valores[item.Campo + "|" + item.Parametro] = info;
                linhasParams.Add(LinhaParametro(viga, "viga", item, info));
                if (!ehVPL) continue;   // T/I/R/…: só conferência, parâmetros próprios de cada família
                if (!info.Existe) avisos.Add($"{item.Parametro} ausente");
                else if (item.Nivel.Length > 0 && item.Nivel != info.EncontradoEm)
                    avisos.Add($"{item.Parametro} é de {info.EncontradoEm} (esperado {item.Nivel})");
            }
            ExtrasPorNome(viga, mapa, linhasParams);

            string marca = Valor(valores, "marca_tipo")?.Texto.Trim() ?? "";
            if (marca.Length == 0 || marca == "0") avisos.Add("Marca de tipo vazia ou \"0\"");
            if (ehVPL && !string.Equals(Valor(valores, "modelo")?.Texto.Trim(), "L", StringComparison.OrdinalIgnoreCase))
                avisos.Add($"Modelo do tipo = \"{Valor(valores, "modelo")?.Texto}\" (esperado \"L\")");

            double? h = Valor(valores, "h")?.Convertido;
            double? bw = Valor(valores, "bw")?.Convertido;
            double? hsup = Valor(valores, "hsup")?.Convertido;
            // bf = bw − ASSENTO-Largura: o 2º parâmetro do campo "bf" (o 1º é o próprio bw)
            var itemAssento = mapa.DoGrupo("viga").FirstOrDefault(i => i.Campo == "bf" && i.Parametro != mapa.Campo("viga", "bw")?.Parametro);
            double? assentoLarg = itemAssento is null ? null : valores.GetValueOrDefault("bf|" + itemAssento.Parametro)?.Convertido;
            double? bf = bw is double a && assentoLarg is double b ? a - b : null;
            double? pecaComp = Valor(valores, "vao")?.Convertido;

            double? compEixo = NumeroBuiltIn(viga, BuiltInParameter.INSTANCE_LENGTH_PARAM);
            double? compCorte = NumeroBuiltIn(viga, BuiltInParameter.STRUCTURAL_FRAME_CUT_LENGTH);
            double? compCurva = viga.Location is LocationCurve lc ? PesParaCm(lc.Curve.Length) : null;

            // --- pisos apoiados
            var det = DetectorPisos.Detectar(viga, pisos, (bw ?? 40) / 2);
            if (det.Status is "SEM_LAJE" or "AMBIGUO" or "ERRO") avisos.Add($"pisos: {det.Status} {det.Mensagem}".Trim());
            if (det.Esquerda.Piso is { } pe && det.Direita.Piso is { } pd && pe.Rotulo != pd.Rotulo)
                avisos.Add($"lajes diferentes nos dois lados ({pe.Rotulo} × {pd.Rotulo})");
            foreach (var p in new[] { det.Esquerda.Piso, det.Direita.Piso })
                if (p is not null)
                {
                    pisosUsados[p.Piso.Id.Value] = p;
                    avisos.AddRange(AvisosPiso(p));
                }

            if (avisos.Count > 0) comAviso++;
            linhasVigas.Add(new[]
            {
                viga.Id.Value.ToString(), familia, tipo?.Name ?? "", marca, Valor(valores, "modelo")?.Texto ?? "",
                F(h), F(bw), F(hsup), F(assentoLarg), F(bf),
                F(pecaComp), F(compEixo), F(compCorte), F(compCurva),
                Valor(valores, "taxa_passiva")?.Texto ?? "", Valor(valores, "taxa_protendida")?.Texto ?? "",
                det.Status,
                det.Esquerda.Piso?.Rotulo ?? "", det.Esquerda.Piso?.Modelo ?? "", det.Esquerda.Amostras.ToString(),
                det.Direita.Piso?.Rotulo ?? "", det.Direita.Piso?.Modelo ?? "", det.Direita.Amostras.ToString(),
                F(Laje(det)?.VaoLajeCm), F(Laje(det)?.SobrecargaTotal), F(Laje(det)?.CapaCm), F(Laje(det)?.EstruturaCm),
                string.Join(" | ", avisos),
            });
        }

        // --- parâmetros mapeados dos pisos usados
        foreach (var p in pisosUsados.Values)
        {
            foreach (var item in mapa.DoGrupo("laje"))
                linhasParams.Add(LinhaParametro(p.Piso, "laje", item, Ler(p.Piso, item.Parametro, item.BuiltIn, item.Nivel)));
            linhasParams.Add(LinhaCalculada(p.Piso, "laje", "capa", "(camada Capeamento/Substrato)", p.CapaCm));
            linhasParams.Add(LinhaCalculada(p.Piso, "laje", "espessura_laje", "(camada Estrutura)", p.EstruturaCm));
            ExtrasPorNome(p.Piso, mapa, linhasParams);
        }

        // --- grava
        string carimbo = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
        string pasta = Path.GetTempPath();
        string csvVigas = Path.Combine(pasta, $"Cassol_ConferirParametros_{carimbo}_vigas.csv");
        string csvParams = Path.Combine(pasta, $"Cassol_ConferirParametros_{carimbo}_parametros.csv");
        GravarCsv(csvVigas, new[]
        {
            "Id", "Família", "Tipo", "Marca de tipo", "Modelo",
            "h SEÇÃO-Altura (cm)", "bw SEÇÃO-Largura (cm)", "hsup ASSENTO-Altura (cm)", "ASSENTO-Largura (cm)", "bf = bw − ASSENTO-Largura (cm)",
            "PEÇA-Comprimento (cm)", "Comprimento eixo (cm)", "Comprimento do corte (cm)", "Curva de localização (cm)",
            "TAXA-CA", "TAXA-CP",
            "Detecção pisos", "Piso esquerda", "Modelo esq.", "Amostras esq.", "Piso direita", "Modelo dir.", "Amostras dir.",
            "LAJE-Vão (cm)", "LAJE-Sobrecarga", "Capa (cm)", "Estrutura laje (cm)", "Avisos",
        }, linhasVigas);
        GravarCsv(csvParams, new[]
        {
            "Elemento Id", "Grupo", "Família/Tipo", "Campo", "Parâmetro", "Nível esperado", "Encontrado em",
            "Storage", "Tipo de dado (spec)", "Somente leitura", "Compartilhado", "Valor (texto Revit)",
            "Valor interno API", "Valor convertido", "Unidade convertida", "Observação",
        }, linhasParams);

        try { Process.Start(new ProcessStartInfo(csvVigas) { UseShellExecute = true }); } catch { /* sem app associado */ }

        TaskDialog.Show("Cassol — Conferir parâmetros",
            $"Vigas conferidas: {vigas.Count} ({origem})\n" +
            $"Pisos no modelo: {pisos.Count}; apoiados nas vigas: {pisosUsados.Count}\n" +
            $"Vigas com aviso: {comAviso}\n\n" +
            $"Resumo por viga:\n{csvVigas}\n\nParâmetros (um por linha):\n{csvParams}\n\n" +
            $"Mapeamento: {mapa.Status}");
        return Result.Succeeded;
    }

    // ------------------------------------------------------------------ auxiliares
    private static (List<FamilyInstance> Vigas, string Origem) ColetarVigas(UIDocument uidoc)
    {
        var doc = uidoc.Document;
        bool EhViga(Element e) => e is FamilyInstance fi
            && fi.Category?.BuiltInCategory == BuiltInCategory.OST_StructuralFraming
            && (fi.Symbol?.FamilyName ?? "").StartsWith(PrefixoFamilia, StringComparison.OrdinalIgnoreCase);

        var sel = uidoc.Selection.GetElementIds().Select(doc.GetElement).Where(e => e is not null && EhViga(e))
                       .Cast<FamilyInstance>().ToList();
        if (sel.Count > 0) return (sel, "seleção");
        var vista = new FilteredElementCollector(doc, doc.ActiveView.Id).OfCategory(BuiltInCategory.OST_StructuralFraming)
                        .WhereElementIsNotElementType().Where(EhViga).Cast<FamilyInstance>().ToList();
        if (vista.Count > 0) return (vista, "vista ativa");
        var todas = new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_StructuralFraming)
                        .WhereElementIsNotElementType().Where(EhViga).Cast<FamilyInstance>().ToList();
        return (todas, "modelo inteiro");
    }

    private static InfoParametro? Valor(Dictionary<string, InfoParametro> v, string campo) =>
        v.FirstOrDefault(kv => kv.Key.StartsWith(campo + "|", StringComparison.Ordinal)).Value;

    private static PisoInfo? Laje(DeteccaoPisos d) => d.Esquerda.Piso ?? d.Direita.Piso;

    private static double? NumeroBuiltIn(Element e, BuiltInParameter bip)
    {
        var p = e.get_Parameter(bip);
        return p is { StorageType: StorageType.Double } ? PesParaCm(p.AsDouble()) : null;
    }

    private static IEnumerable<string> AvisosPiso(PisoInfo p)
    {
        if (string.IsNullOrWhiteSpace(p.Marca) || p.Marca == "0") yield return $"piso id {p.Piso.Id.Value}: Marca de tipo vazia";
        if (!TabelasVPL.Lajes.ContainsKey(p.Modelo)) yield return $"piso {p.Rotulo}: Modelo \"{p.Modelo}\" não é LP15/LP20/LP26,5/LP32/LP40/LP50";
        if (p.CapaCm is double c && !new[] { 5.0, 7, 10 }.Any(x => Math.Abs(x - c) < 0.01))
            yield return $"piso {p.Rotulo}: capa {F(c)} cm (permitidas 5/7/10)";
        if (p.CapaCm is null) yield return $"piso {p.Rotulo}: camada de capa não encontrada";
        if (p.EstruturaCm is double s && p.Modelo.StartsWith("LP")
            && double.TryParse(p.Modelo[2..].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var nominal)
            && Math.Abs(nominal - s) > 0.05)
            yield return $"piso {p.Rotulo}: estrutura {F(s)} cm ≠ {p.Modelo}";
        if (p.VaoLajeCm is null) yield return $"piso {p.Rotulo}: LAJE-Vão ausente";
        if (p.SobrecargaTotal is null) yield return $"piso {p.Rotulo}: LAJE-Sobrecarga ausente";
    }

    private static string[] LinhaParametro(Element el, string grupo, ParametroMapeado item, InfoParametro info)
    {
        string obs = !info.Existe ? "AUSENTE"
                   : item.Nivel.Length > 0 && item.Nivel != info.EncontradoEm ? $"nível diferente do mapeamento ({item.Nivel})"
                   : "";
        return new[]
        {
            el.Id.Value.ToString(), grupo, FamiliaTipo(el), item.Campo, item.Parametro, item.Nivel, info.EncontradoEm,
            info.Storage, info.TipoDado, info.Existe ? (info.SomenteLeitura ? "sim" : "não") : "",
            info.Existe ? (info.Compartilhado ? "sim" : "não") : "", info.Texto, F(info.Interno, "0.#########"),
            F(info.Convertido), info.Unidade, obs,
        };
    }

    private static string[] LinhaCalculada(Element el, string grupo, string campo, string origem, double? cm) => new[]
    {
        el.Id.Value.ToString(), grupo, FamiliaTipo(el), campo, origem, "tipo", cm is null ? "ausente" : "tipo",
        "", "", "", "", "", "", F(cm), cm is null ? "" : "cm", cm is null ? "AUSENTE" : "lido das camadas do tipo de piso",
    };

    /// <summary>Parâmetros não mapeados cujo nome contém palavras-chave (para achar grafias diferentes).</summary>
    private static void ExtrasPorNome(Element el, MapeamentoParametros mapa, List<string[]> linhas)
    {
        var mapeados = new HashSet<string>(mapa.Itens.Select(i => i.Parametro), StringComparer.OrdinalIgnoreCase);
        var tipo = el.Document.GetElement(el.GetTypeId());
        foreach (var (alvo, onde) in new (Element? E, string O)[] { (el, "instancia"), (tipo, "tipo") })
        {
            if (alvo is null) continue;
            foreach (Parameter p in alvo.Parameters)
            {
                string nome = p.Definition?.Name ?? "";
                if (mapeados.Contains(nome)) continue;
                string up = nome.ToUpperInvariant();
                if (!PalavrasChave.Any(k => up.Contains(k))) continue;
                var info = Ler(alvo, nome);
                linhas.Add(new[]
                {
                    el.Id.Value.ToString(), "extra", FamiliaTipo(el), "", nome, "", onde, info.Storage, info.TipoDado,
                    info.SomenteLeitura ? "sim" : "não", info.Compartilhado ? "sim" : "não", info.Texto,
                    F(info.Interno, "0.#########"), F(info.Convertido), info.Unidade, "não mapeado",
                });
            }
        }
    }

    private static string FamiliaTipo(Element el)
    {
        var tipo = el.Document.GetElement(el.GetTypeId()) as ElementType;
        return tipo is null ? el.Name : $"{tipo.FamilyName}: {tipo.Name}";
    }

    /// <summary>CSV para o Excel pt-BR: separador ';', UTF-8 com BOM, campos entre aspas quando preciso.</summary>
    private static void GravarCsv(string caminho, string[] cabecalho, IEnumerable<string[]> linhas)
    {
        static string Q(string s) => s.IndexOfAny(new[] { ';', '"', '\n', '\r' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(";", cabecalho.Select(Q)));
        foreach (var l in linhas) sb.AppendLine(string.Join(";", l.Select(Q)));
        File.WriteAllText(caminho, sb.ToString(), new UTF8Encoding(true));
    }
}
