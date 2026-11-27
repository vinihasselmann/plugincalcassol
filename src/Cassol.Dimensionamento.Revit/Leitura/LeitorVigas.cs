using System.IO;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Cassol.Dimensionamento.Core.Mapeamento;
using Cassol.Dimensionamento.Core.Vigas.Leitura;

namespace Cassol.Dimensionamento.Revit.Leitura;

/// <summary>Resultado da leitura do modelo: grupos por Marca de tipo + contexto.</summary>
public sealed record ResultadoLeitura(IReadOnlyList<GrupoViga> Grupos, int NVigas, string Origem, int NPisos,
                                      IReadOnlyList<string> AvisosGerais);

/// <summary>
/// Etapa 5 — leitura das vigas VP-L do modelo: seleção atual ou, se vazia, a vista ativa.
/// Lê os parâmetros pelo config/mapeamento_parametros.json (convertendo para cm), detecta os pisos
/// apoiados em cada lado e entrega ao AgrupadorVigas (Core), que agrupa por Marca de tipo, calcula a
/// moda do vão e monta os cenários de laje com os padrões de config/padroes_projeto.json.
/// </summary>
public static class LeitorVigas
{
    public static string PastaAddin => Path.GetDirectoryName(typeof(App).Assembly.Location)!;

    /// <summary>Tetos de taxa salvos pelo projetista (vence padroes_projeto.json; sobrevive à reinstalação).</summary>
    public static string ArquivoLimitesUsuario => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Cassol", "Dimensionamento", LimitesTaxas.NomeArquivoUsuario);

    public static (MapeamentoParametros Mapa, PadroesProjeto Padroes) CarregarConfig()
    {
        var mapa = MapeamentoParametros.CarregarArquivo(Path.Combine(PastaAddin, MapeamentoParametros.NomeArquivo));
        var padroes = PadroesProjeto.CarregarArquivo(Path.Combine(PastaAddin, PadroesProjeto.NomeArquivo));
        if (File.Exists(ArquivoLimitesUsuario))
            padroes = padroes.ComLimitesUsuario(File.ReadAllText(ArquivoLimitesUsuario));
        return (mapa, padroes);
    }

    /// <summary>Grava os tetos de taxa do usuário.</summary>
    public static void SalvarLimitesUsuario(IReadOnlyDictionary<string, LimitesTaxa> limites)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ArquivoLimitesUsuario)!);
        File.WriteAllText(ArquivoLimitesUsuario, LimitesTaxas.Gravar(limites));
    }

    /// <param name="modeloInteiro">true: sem seleção, lê o modelo inteiro (botão "Dimensionar vigas", 2026-11-27);
    /// false (padrão, comportamento original): sem seleção, lê a vista ativa.</param>
    public static ResultadoLeitura Ler(UIDocument uidoc, MapeamentoParametros mapa, PadroesProjeto padroes, bool modeloInteiro = false)
    {
        var doc = uidoc.Document;
        var avisos = new List<string>();
        var (vigas, origem, outras) = ColetarVPL(uidoc, mapa, modeloInteiro);
        if (outras > 0) avisos.Add($"{outras} viga(s) de outras famílias/modelos ignoradas (só VP-L)");
        if (vigas.Count == 0) return new ResultadoLeitura(Array.Empty<GrupoViga>(), 0, origem, 0, avisos);

        var pisos = LeitorPisos.Coletar(doc, mapa);
        var lidas = vigas.Select(v => LerViga(v, mapa, pisos)).ToList();
        return new ResultadoLeitura(AgrupadorVigas.Agrupar(lidas, padroes), vigas.Count, origem, pisos.Count, avisos);
    }

    /// <summary>VP-L = família do mapeamento e Modelo do tipo = "L".</summary>
    private static (List<FamilyInstance> Vigas, string Origem, int Outras) ColetarVPL(UIDocument uidoc, MapeamentoParametros mapa, bool modeloInteiro)
    {
        var doc = uidoc.Document;
        var modelo = mapa.Campo("viga", "modelo");
        bool EhViga(Element e) => e is FamilyInstance { Category.BuiltInCategory: BuiltInCategory.OST_StructuralFraming };
        bool EhVPL(FamilyInstance fi) =>
            fi.Symbol?.FamilyName == mapa.FamiliaVPL
            && (modelo is null || string.Equals(RevitParametros.Texto(fi, modelo.Parametro, modelo.BuiltIn, modelo.Nivel).Trim(),
                                                "L", StringComparison.OrdinalIgnoreCase));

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
        var vpl = sel.Where(EhVPL).ToList();
        return (vpl, origem, sel.Count - vpl.Count);
    }

    private static VigaLida LerViga(FamilyInstance viga, MapeamentoParametros mapa, IReadOnlyList<PisoInfo> pisos)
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
        // bf = bw − ASSENTO-Largura: o parâmetro do campo "bf" que não é o do bw
        var bwItem = mapa.Campo("viga", "bw");
        var assento = mapa.DoGrupo("viga").FirstOrDefault(i => i.Campo == "bf" && i.Parametro != bwItem?.Parametro);
        double? assentoLarg = assento is null ? null : RevitParametros.Numero(viga, assento.Parametro, assento.BuiltIn, assento.Nivel);

        double? bw = N("bw");
        var det = DetectorPisos.Detectar(viga, pisos, (bw ?? 40) / 2);
        return new VigaLida
        {
            Id = viga.Id.Value,
            Marca = T("marca_tipo"),
            NomeTipo = viga.Symbol?.Name ?? T("nome_tipo"),
            H = N("h"), Bw = bw, Hsup = N("hsup"), AssentoLargura = assentoLarg,
            ComprimentoCm = N("vao"),
            LajeEsquerda = Laje(det.Esquerda.Piso),
            LajeDireita = Laje(det.Direita.Piso),
            StatusPisos = det.Status,
            MensagemPisos = det.Mensagem,
        };
    }

    private static LajeLida? Laje(PisoInfo? p) => p is null ? null : new LajeLida
    {
        Id = p.Piso.Id.Value, Marca = p.Marca, Modelo = p.Modelo, VaoLajeCm = p.VaoLajeCm,
        SobrecargaTotal = p.SobrecargaTotal, CapaCm = p.CapaCm, EstruturaCm = p.EstruturaCm,
    };
}
