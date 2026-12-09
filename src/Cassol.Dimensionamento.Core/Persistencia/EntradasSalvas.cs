using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cassol.Dimensionamento.Core.Persistencia;

// P1 (2026-12-09, docs/20 §P1): entradas digitadas nas janelas gravadas DENTRO do projeto (.rvt, Extensible Storage — a gravação
// fica no add-in Revit). Aqui só a parte pura: o documento JSON e a "diferença" entre o valor do modelo e o digitado.
// Regra: guarda-se só o que o usuário MUDOU em relação ao valor vindo do modelo; ao reabrir, o resto volta a seguir o modelo
// (vão, lajes, seção…) e os campos salvos prevalecem.

/// <summary>Documento gravado no projeto: grupo (L, T, I, R, J, W, LP…) → chave (marca) → campos alterados; configurações
/// (otimizador de cada aba, obra) por chave.</summary>
public sealed class DocEntradasSalvas
{
    public const int VersaoAtual = 1;
    public int Versao { get; set; } = VersaoAtual;
    /// <summary>grupo → marca → diferença (JSON).</summary>
    public Dictionary<string, Dictionary<string, JsonObject>> Marcas { get; set; } = new();
    /// <summary>chave da configuração (ex.: "config:I", "obra:vigas") → diferença.</summary>
    public Dictionary<string, JsonObject> Config { get; set; } = new();

    public JsonObject? Marca(string grupo, string marca) =>
        Marcas.TryGetValue(grupo, out var d) && d.TryGetValue(marca, out var o) ? o : null;

    /// <summary>Grava/remove a diferença de uma marca (vazia = remove). Marcas que não estão na janela ficam como estão.</summary>
    public void DefinirMarca(string grupo, string marca, JsonObject? diff)
    {
        if (!Marcas.TryGetValue(grupo, out var d)) Marcas[grupo] = d = new();
        if (diff is null || diff.Count == 0) d.Remove(marca); else d[marca] = diff;
        if (d.Count == 0) Marcas.Remove(grupo);
    }

    public void DefinirConfig(string chave, JsonObject? diff)
    {
        if (diff is null || diff.Count == 0) Config.Remove(chave); else Config[chave] = diff;
    }

    public int NMarcas => Marcas.Values.Sum(d => d.Count);

    public string ParaJson() => JsonSerializer.Serialize(this, DiffJson.Opcoes);

    /// <summary>Lê o JSON gravado; vazio/inválido/versão futura → documento vazio (nunca trava a janela).</summary>
    public static DocEntradasSalvas DeJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new();
        try
        {
            var d = JsonSerializer.Deserialize<DocEntradasSalvas>(json, DiffJson.Opcoes);
            return d is null || d.Versao > VersaoAtual ? new() : d;
        }
        catch (JsonException) { return new(); }
    }
}

/// <summary>Diferença campo a campo entre dois objetos (serializados em JSON) e sobreposição da diferença num objeto novo.</summary>
public static class DiffJson
{
    public static readonly JsonSerializerOptions Opcoes = new()
    {
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals,
        WriteIndented = false,
    };

    /// <summary>Campo que identifica um item de lista (ex.: cenário de laje): sempre guardado, e o item só é reaplicado se bater.</summary>
    public const string CampoIdentidade = "Rotulo";

    public static JsonObject ParaObjeto<T>(T valor) =>
        JsonSerializer.SerializeToNode(valor, Opcoes) as JsonObject ?? throw new ArgumentException("valor não é objeto JSON");

    public static T DeObjeto<T>(JsonObject o) => o.Deserialize<T>(Opcoes) ?? throw new JsonException("objeto nulo");

    /// <summary>Campos de <paramref name="atual"/> diferentes de <paramref name="modelo"/>. Listas de objetos com o mesmo tamanho →
    /// diferença item a item (com a identidade do item); listas de tamanhos diferentes ou de valores → a lista inteira.</summary>
    public static JsonObject Diferenca(JsonObject modelo, JsonObject atual)
    {
        var d = new JsonObject();
        foreach (var (k, v) in atual)
        {
            modelo.TryGetPropertyValue(k, out var m);
            if (JsonNode.DeepEquals(m, v)) continue;
            if (m is JsonArray am && v is JsonArray av && am.Count == av.Count && av.All(x => x is JsonObject) && am.All(x => x is JsonObject))
            {
                var itens = new JsonArray();
                for (int i = 0; i < av.Count; i++)
                {
                    var di = Diferenca((JsonObject)am[i]!, (JsonObject)av[i]!);
                    if (((JsonObject)av[i]!).TryGetPropertyValue(CampoIdentidade, out var id) && !di.ContainsKey(CampoIdentidade))
                        di[CampoIdentidade] = id?.DeepClone();
                    itens.Add(di);
                }
                d[k] = new JsonObject { ["$itens"] = itens };
            }
            else if (m is JsonObject om && v is JsonObject ov)
                d[k] = new JsonObject { ["$campos"] = Diferenca(om, ov) };
            else
                d[k] = v?.DeepClone();
        }
        return d;
    }

    /// <summary>Sobrepõe <paramref name="diff"/> em <paramref name="modelo"/> (cópia). <paramref name="campos"/> recebe os campos
    /// aplicados ("Pares[1].Esq.Rev"…); itens de lista que não batem (outro tamanho/identidade) são ignorados com aviso.</summary>
    public static JsonObject Aplicar(JsonObject modelo, JsonObject diff, List<string> campos, List<string> avisos, string prefixo = "")
    {
        var r = (JsonObject)modelo.DeepClone();
        foreach (var (k, v) in diff)
        {
            if (!r.ContainsKey(k)) { avisos.Add($"campo salvo \"{prefixo}{k}\" não existe mais — ignorado"); continue; }
            if (v is JsonObject { Count: 1 } ob && ob.TryGetPropertyValue("$itens", out var itensNo) && itensNo is JsonArray itens)
            {
                if (r[k] is not JsonArray alvo || alvo.Count != itens.Count)
                {
                    avisos.Add($"{prefixo}{k}: o número de itens mudou no modelo — valores salvos desses itens ignorados");
                    continue;
                }
                for (int i = 0; i < itens.Count; i++)
                {
                    if (itens[i] is not JsonObject di || alvo[i] is not JsonObject ai) continue;
                    if (di.TryGetPropertyValue(CampoIdentidade, out var id) && ai.TryGetPropertyValue(CampoIdentidade, out var ida)
                        && !JsonNode.DeepEquals(id, ida))
                    {
                        avisos.Add($"{prefixo}{k}[{i + 1}]: era {id} no salvo, agora {ida} — valores salvos desse item ignorados");
                        continue;
                    }
                    var semId = (JsonObject)di.DeepClone();
                    semId.Remove(CampoIdentidade);
                    alvo[i] = Aplicar(ai, semId, campos, avisos, $"{prefixo}{k}[{i + 1}].");
                }
            }
            else if (v is JsonObject { Count: 1 } oc && oc.TryGetPropertyValue("$campos", out var cNo) && cNo is JsonObject cs && r[k] is JsonObject ar)
                r[k] = Aplicar(ar, cs, campos, avisos, $"{prefixo}{k}.");
            else
            {
                r[k] = v?.DeepClone();
                campos.Add(prefixo + k);
            }
        }
        return r;
    }

    public static JsonObject DiferencaDe<T>(T modelo, T atual) => Diferenca(ParaObjeto(modelo), ParaObjeto(atual));

    public static T AplicarEm<T>(T modelo, JsonObject diff, List<string> campos, List<string> avisos) =>
        DeObjeto<T>(Aplicar(ParaObjeto(modelo), diff, campos, avisos));
}
