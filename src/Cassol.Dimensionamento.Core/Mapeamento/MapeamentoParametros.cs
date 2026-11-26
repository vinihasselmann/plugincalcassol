using System.Text.Json;

namespace Cassol.Dimensionamento.Core.Mapeamento;

/// <summary>Um parâmetro do Revit citado em config/mapeamento_parametros.json.</summary>
/// <param name="Grupo">"viga" ou "laje".</param>
/// <param name="Secao">identificacao | entradas | saidas | filtro | chave.</param>
/// <param name="Campo">Chave no JSON (ex.: "h", "vao", "taxa_passiva").</param>
/// <param name="Parametro">Nome exato no Revit.</param>
/// <param name="Nivel">"instancia" | "tipo" | "" (não informado).</param>
/// <param name="BuiltIn">Nome do BuiltInParameter, se houver (ex.: "ALL_MODEL_TYPE_MARK").</param>
/// <param name="UnidadeRevit">Unidade como o Revit mostra (ex.: "cm", "kgf/m²").</param>
public sealed record ParametroMapeado(string Grupo, string Secao, string Campo, string Parametro,
                                      string Nivel, string? BuiltIn, string? UnidadeRevit);

/// <summary>
/// Leitura de config/mapeamento_parametros.json (nomes de parâmetro nunca ficam no código).
/// Só extrai os itens que citam um parâmetro do Revit ("parametro" ou "parametros"); regras e
/// observações continuam no JSON para leitura humana.
/// </summary>
public sealed class MapeamentoParametros
{
    public const string NomeArquivo = "mapeamento_parametros.json";

    public string Status { get; }
    public string FamiliaVPL { get; }
    public IReadOnlyList<ParametroMapeado> Itens { get; }

    private MapeamentoParametros(string status, string familia, List<ParametroMapeado> itens)
    {
        Status = status;
        FamiliaVPL = familia;
        Itens = itens;
    }

    public IEnumerable<ParametroMapeado> DoGrupo(string grupo) => Itens.Where(i => i.Grupo == grupo);

    /// <summary>Primeiro item com o campo dado (ex.: ("viga", "vao")).</summary>
    public ParametroMapeado? Campo(string grupo, string campo) =>
        Itens.FirstOrDefault(i => i.Grupo == grupo && i.Campo == campo);

    public static MapeamentoParametros CarregarArquivo(string caminho) => Carregar(File.ReadAllText(caminho));

    public static MapeamentoParametros Carregar(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var raiz = doc.RootElement;
        var itens = new List<ParametroMapeado>();
        string familia = "";

        if (raiz.TryGetProperty("vigas", out var vigas))
        {
            if (vigas.TryGetProperty("filtro", out var filtro))
            {
                if (filtro.TryGetProperty("familia", out var f)) familia = f.GetString() ?? "";
                if (filtro.TryGetProperty("modelo", out var mod)) Adicionar(itens, "viga", "filtro", "modelo", mod);
            }
            foreach (var secao in new[] { "identificacao", "entradas", "saidas" })
                if (vigas.TryGetProperty(secao, out var s))
                    foreach (var campo in s.EnumerateObject())
                        Adicionar(itens, "viga", secao, campo.Name, campo.Value);
        }
        if (raiz.TryGetProperty("lajes", out var lajes))
        {
            if (lajes.TryGetProperty("chave", out var chave)) Adicionar(itens, "laje", "chave", "marca_tipo", chave);
            if (lajes.TryGetProperty("entradas", out var s))
                foreach (var campo in s.EnumerateObject())
                    Adicionar(itens, "laje", "entradas", campo.Name, campo.Value);
        }
        string status = raiz.TryGetProperty("_status", out var st) ? st.GetString() ?? "" : "";
        return new MapeamentoParametros(status, familia, itens);
    }

    private static void Adicionar(List<ParametroMapeado> itens, string grupo, string secao, string campo, JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object || campo.StartsWith('_')) return;
        string nivel = Texto(e, "nivel") ?? "";
        string? builtin = Texto(e, "builtin");
        string? unidade = Texto(e, "unidade_revit");
        if (Texto(e, "parametro") is { } p)
            itens.Add(new ParametroMapeado(grupo, secao, campo, p, nivel, builtin, unidade));
        if (e.TryGetProperty("parametros", out var lista) && lista.ValueKind == JsonValueKind.Array)
            foreach (var x in lista.EnumerateArray())
                if (x.GetString() is { } nome && !itens.Any(i => i.Grupo == grupo && i.Parametro == nome && i.Campo == campo))
                    itens.Add(new ParametroMapeado(grupo, secao, campo, nome, nivel, null, unidade));
    }

    private static string? Texto(JsonElement e, string prop) =>
        e.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
