using System.Text.Json.Nodes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace Cassol.RevitMcp;

/// <summary>
/// Ferramentas expostas ao MCP. Leitura: livre. Escrita: só com confirmação do usuário no Revit
/// (TaskDialog Sim/Não) e dentro de uma Transaction "Claude (MCP): …" — desfazível com Ctrl+Z.
/// </summary>
public static class Ferramentas
{
    private const double PesParaCm = 30.48;
    private static readonly HashSet<string> Escritas = new() { "definir_parametro", "trocar_tipo" };

    public static bool EhEscrita(string ferramenta) => Escritas.Contains(ferramenta);

    public static JsonObject Erro(string msg) => new() { ["ok"] = false, ["erro"] = msg };

    public static JsonNode Executar(UIApplication app, string nome, JsonObject a)
    {
        var uidoc = app.ActiveUIDocument;
        if (uidoc is null) return Erro("nenhum modelo aberto no Revit");
        var doc = uidoc.Document;
        return nome switch
        {
            "contexto" => Contexto(app, uidoc),
            "selecao" => Selecao(uidoc, Int(a, "limite", 200)),
            "listar_elementos" => ListarElementos(uidoc, a),
            "parametros" => Parametros(doc, Id(a), Bool(a, "incluir_tipo", true)),
            "listar_tipos" => ListarTipos(doc, Str(a, "familia")),
            "camadas_piso" => CamadasPiso(doc, Id(a)),
            "localizacao" => Localizacao(doc, Id(a)),
            "selecionar" => Selecionar(uidoc, Ids(a)),
            "definir_parametro" => DefinirParametro(doc, Id(a), Str(a, "parametro"), Str(a, "valor"), Bool(a, "no_tipo", false)),
            "trocar_tipo" => TrocarTipo(doc, Ids(a), new ElementId(Long(a, "tipo_id"))),
            _ => Erro($"ferramenta desconhecida: {nome}"),
        };
    }

    // ------------------------------------------------------------------ leitura

    private static JsonObject Contexto(UIApplication app, UIDocument uidoc)
    {
        var doc = uidoc.Document;
        return new JsonObject
        {
            ["ok"] = true,
            ["revit"] = $"{app.Application.VersionName} ({app.Application.VersionBuild})",
            ["modelo"] = doc.Title,
            ["caminho"] = doc.PathName,
            ["vista_ativa"] = doc.ActiveView is { } v ? $"{v.ViewType}: {v.Name}" : null,
            ["selecionados"] = uidoc.Selection.GetElementIds().Count,
            ["documentos_abertos"] = new JsonArray(app.Application.Documents.Cast<Document>()
                .Select(d => (JsonNode?)JsonValue.Create(d.Title)).ToArray()),
        };
    }

    private static JsonObject Selecao(UIDocument uidoc, int limite)
    {
        var doc = uidoc.Document;
        var ids = uidoc.Selection.GetElementIds();
        return new JsonObject
        {
            ["ok"] = true,
            ["total"] = ids.Count,
            ["elementos"] = new JsonArray(ids.Take(limite).Select(i => (JsonNode)Resumo(doc.GetElement(i))).ToArray()),
        };
    }

    private static JsonObject ListarElementos(UIDocument uidoc, JsonObject a)
    {
        var doc = uidoc.Document;
        var cat = Categoria(Str(a, "categoria"));
        string fam = Str(a, "familia_contem", ""), tipo = Str(a, "tipo_contem", "");
        bool soVista = Bool(a, "apenas_vista_ativa", false);
        int limite = Int(a, "limite", 500);
        var col = soVista ? new FilteredElementCollector(doc, doc.ActiveView.Id) : new FilteredElementCollector(doc);
        var els = col.OfCategory(cat).WhereElementIsNotElementType().ToElements()
            .Where(e => Contem(NomeFamilia(e), fam) && Contem(NomeTipo(e), tipo)).ToList();
        var porTipo = els.GroupBy(e => $"{NomeFamilia(e)} : {NomeTipo(e)}")
            .Select(g => (JsonNode)new JsonObject { ["familia_tipo"] = g.Key, ["quantidade"] = g.Count() }).ToArray();
        return new JsonObject
        {
            ["ok"] = true,
            ["categoria"] = cat.ToString(),
            ["total"] = els.Count,
            ["por_tipo"] = new JsonArray(porTipo),
            ["elementos"] = new JsonArray(els.Take(limite).Select(e => (JsonNode)Resumo(e)).ToArray()),
        };
    }

    private static JsonObject Parametros(Document doc, ElementId id, bool incluirTipo)
    {
        var el = doc.GetElement(id) ?? throw new ArgumentException($"elemento {id.Value} não existe");
        var r = Resumo(el);
        r["ok"] = true;
        r["instancia"] = ListaParametros(el);
        if (incluirTipo && doc.GetElement(el.GetTypeId()) is { } t)
        {
            r["tipo_id"] = t.Id.Value;
            r["tipo"] = ListaParametros(t);
        }
        return r;
    }

    private static JsonObject ListarTipos(Document doc, string familia)
    {
        var tipos = new FilteredElementCollector(doc).OfClass(typeof(FamilySymbol)).Cast<FamilySymbol>()
            .Where(s => string.Equals(s.FamilyName, familia, StringComparison.OrdinalIgnoreCase)).ToList();
        if (tipos.Count == 0)
        {
            var parecidas = new FilteredElementCollector(doc).OfClass(typeof(Family)).Cast<Family>()
                .Select(f => f.Name).Where(n => Contem(n, familia.Length > 3 ? familia[..4] : familia)).Take(30);
            return Erro($"família '{familia}' sem tipos. Famílias parecidas: {string.Join(", ", parecidas)}");
        }
        return new JsonObject
        {
            ["ok"] = true,
            ["familia"] = familia,
            ["tipos"] = new JsonArray(tipos.Select(s => (JsonNode)new JsonObject
            {
                ["id"] = s.Id.Value,
                ["nome"] = s.Name,
                ["instancias"] = new FilteredElementCollector(doc).OfClass(typeof(FamilyInstance))
                    .Cast<FamilyInstance>().Count(i => i.Symbol.Id == s.Id),
            }).ToArray()),
        };
    }

    private static JsonObject CamadasPiso(Document doc, ElementId id)
    {
        var el = doc.GetElement(id);
        var tipo = el as FloorType ?? (el is Floor f ? f.FloorType : null)
                   ?? throw new ArgumentException($"{id.Value} não é Piso nem tipo de Piso");
        var cs = tipo.GetCompoundStructure();
        var camadas = new JsonArray();
        if (cs is not null)
            foreach (var c in cs.GetLayers())
                camadas.Add(new JsonObject
                {
                    ["funcao"] = c.Function.ToString(),
                    ["material"] = doc.GetElement(c.MaterialId)?.Name,
                    ["espessura_cm"] = Math.Round(c.Width * PesParaCm, 4),
                });
        return new JsonObject { ["ok"] = true, ["tipo"] = tipo.Name, ["tipo_id"] = tipo.Id.Value, ["camadas"] = camadas };
    }

    private static JsonObject Localizacao(Document doc, ElementId id)
    {
        var el = doc.GetElement(id) ?? throw new ArgumentException($"elemento {id.Value} não existe");
        var r = new JsonObject { ["ok"] = true, ["id"] = id.Value, ["unidade"] = "cm" };
        if (el.Location is LocationCurve lc)
        {
            r["inicio"] = Ponto(lc.Curve.GetEndPoint(0));
            r["fim"] = Ponto(lc.Curve.GetEndPoint(1));
            r["comprimento_cm"] = Math.Round(lc.Curve.Length * PesParaCm, 3);
        }
        else if (el.Location is LocationPoint lp) r["ponto"] = Ponto(lp.Point);
        if (el.get_BoundingBox(null) is { } bb) { r["bbox_min"] = Ponto(bb.Min); r["bbox_max"] = Ponto(bb.Max); }
        return r;
    }

    private static JsonObject Selecionar(UIDocument uidoc, List<ElementId> ids)
    {
        uidoc.Selection.SetElementIds(ids);
        return new JsonObject { ["ok"] = true, ["selecionados"] = ids.Count };
    }

    // ------------------------------------------------------------------ escrita (com confirmação)

    private static JsonObject DefinirParametro(Document doc, ElementId id, string nome, string valor, bool noTipo)
    {
        var el = doc.GetElement(id) ?? throw new ArgumentException($"elemento {id.Value} não existe");
        var alvo = noTipo ? doc.GetElement(el.GetTypeId()) ?? throw new ArgumentException("elemento sem tipo") : el;
        var p = alvo.LookupParameter(nome) ?? throw new ArgumentException($"parâmetro '{nome}' não existe em {(noTipo ? "tipo" : "instância")}");
        if (p.IsReadOnly) return Erro($"parâmetro '{nome}' é somente leitura");
        string antes = Valor(p) ?? "";
        string onde = noTipo ? $"tipo '{alvo.Name}' (afeta todas as instâncias)" : $"elemento {id.Value} ({Rotulo(el)})";
        if (!Confirmar("Alterar parâmetro", $"{onde}\n\n{nome}:  {antes}  →  {valor}"))
            return Erro("cancelado pelo usuário no Revit");
        using var t = new Transaction(doc, $"Claude (MCP): {nome}");
        t.Start();
        bool ok = p.StorageType switch
        {
            StorageType.String => p.Set(valor),
            StorageType.Integer => p.Set(int.Parse(valor)),
            StorageType.ElementId => p.Set(new ElementId(long.Parse(valor))),
            StorageType.Double => p.SetValueString(valor),   // na unidade de exibição do projeto
            _ => false,
        };
        if (!ok) { t.RollBack(); return Erro($"o Revit recusou o valor '{valor}' para '{nome}'"); }
        t.Commit();
        return new JsonObject { ["ok"] = true, ["antes"] = antes, ["depois"] = Valor(p) };
    }

    private static JsonObject TrocarTipo(Document doc, List<ElementId> ids, ElementId tipoId)
    {
        var tipo = doc.GetElement(tipoId) as ElementType ?? throw new ArgumentException($"{tipoId.Value} não é um tipo");
        var els = ids.Select(doc.GetElement).Where(e => e is not null).ToList();
        string lista = string.Join("\n", els.Take(15).Select(e => $"  {e!.Id.Value}: {Rotulo(e)}")) + (els.Count > 15 ? "\n  …" : "");
        if (!Confirmar("Trocar tipo", $"{els.Count} elemento(s) → {tipo.FamilyName} : {tipo.Name}\n\n{lista}"))
            return Erro("cancelado pelo usuário no Revit");
        using var t = new Transaction(doc, $"Claude (MCP): trocar tipo → {tipo.Name}");
        t.Start();
        foreach (var e in els) e!.ChangeTypeId(tipoId);
        t.Commit();
        return new JsonObject { ["ok"] = true, ["trocados"] = els.Count };
    }

    private static bool Confirmar(string titulo, string texto)
    {
        var td = new TaskDialog("Claude (MCP) — " + titulo)
        {
            MainInstruction = "O Claude quer alterar o modelo. Permitir?",
            MainContent = texto + "\n\n(Desfazível com Ctrl+Z.)",
            CommonButtons = TaskDialogCommonButtons.Yes | TaskDialogCommonButtons.No,
            DefaultButton = TaskDialogResult.No,
        };
        return td.Show() == TaskDialogResult.Yes;
    }

    // ------------------------------------------------------------------ utilitários

    private static JsonObject Resumo(Element e) => new()
    {
        ["id"] = e.Id.Value,
        ["categoria"] = e.Category?.Name,
        ["familia"] = NomeFamilia(e),
        ["tipo"] = NomeTipo(e),
        ["nome"] = e.Name,
    };

    private static JsonArray ListaParametros(Element e)
    {
        var lista = new JsonArray();
        foreach (var p in e.Parameters.Cast<Parameter>().OrderBy(p => p.Definition?.Name))
        {
            var o = new JsonObject
            {
                ["nome"] = p.Definition?.Name,
                ["valor"] = Valor(p),
                ["storage"] = p.StorageType.ToString(),
                ["somente_leitura"] = p.IsReadOnly,
                ["compartilhado"] = p.IsShared,
            };
            if (p.StorageType == StorageType.Double && p.HasValue)
            {
                o["interno"] = p.AsDouble();
                try { o["unidade"] = p.GetUnitTypeId().TypeId; } catch { }
            }
            lista.Add(o);
        }
        return lista;
    }

    private static string? Valor(Parameter p) => p.StorageType switch
    {
        StorageType.String => p.AsString(),
        StorageType.ElementId => p.AsValueString() ?? p.AsElementId().Value.ToString(),
        _ => p.AsValueString() ?? (p.StorageType == StorageType.Integer ? p.AsInteger().ToString() : null),
    };

    private static string NomeFamilia(Element e) => e switch
    {
        FamilyInstance fi => fi.Symbol?.FamilyName ?? "",
        _ => (e.Document.GetElement(e.GetTypeId()) as ElementType)?.FamilyName ?? "",
    };

    private static string NomeTipo(Element e) => e.Document.GetElement(e.GetTypeId())?.Name ?? "";
    private static string Rotulo(Element e) => $"{NomeFamilia(e)} : {NomeTipo(e)}";

    private static JsonObject Ponto(XYZ p) => new()
    {
        ["x"] = Math.Round(p.X * PesParaCm, 3), ["y"] = Math.Round(p.Y * PesParaCm, 3), ["z"] = Math.Round(p.Z * PesParaCm, 3),
    };

    private static bool Contem(string s, string parte) =>
        parte.Length == 0 || s.Contains(parte, StringComparison.OrdinalIgnoreCase);

    private static BuiltInCategory Categoria(string nome) => nome.ToLowerInvariant() switch
    {
        "vigas" or "quadro estrutural" => BuiltInCategory.OST_StructuralFraming,
        "pisos" or "lajes" => BuiltInCategory.OST_Floors,
        "pilares" => BuiltInCategory.OST_StructuralColumns,
        "fundacoes" or "fundações" => BuiltInCategory.OST_StructuralFoundation,
        "paredes" => BuiltInCategory.OST_Walls,
        _ => Enum.TryParse<BuiltInCategory>(nome, true, out var c) ? c
            : throw new ArgumentException($"categoria '{nome}' desconhecida (use vigas, pisos, pilares, paredes ou OST_*)"),
    };

    private static string Str(JsonObject a, string k, string? padrao = null) =>
        a[k]?.ToString() ?? padrao ?? throw new ArgumentException($"falta o argumento '{k}'");
    private static int Int(JsonObject a, string k, int padrao) => a[k] is { } v ? (int)v.GetValue<double>() : padrao;
    private static long Long(JsonObject a, string k) =>
        a[k] is { } v ? (long)v.GetValue<double>() : throw new ArgumentException($"falta o argumento '{k}'");
    private static bool Bool(JsonObject a, string k, bool padrao) => a[k] is { } v ? v.GetValue<bool>() : padrao;
    private static ElementId Id(JsonObject a) => new(Long(a, "id"));
    private static List<ElementId> Ids(JsonObject a) =>
        (a["ids"] as JsonArray ?? throw new ArgumentException("falta o argumento 'ids'"))
        .Select(n => new ElementId((long)n!.GetValue<double>())).ToList();
}
