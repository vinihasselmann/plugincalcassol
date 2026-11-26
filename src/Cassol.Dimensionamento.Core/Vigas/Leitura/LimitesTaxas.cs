using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.Vigas.VPL;

namespace Cassol.Dimensionamento.Core.Vigas.Leitura;

/// <summary>Tetos de taxa de armadura (kg/m³) de uma tipologia de viga — critério de aprovação (docs/03 R8).</summary>
public sealed record LimitesTaxa
{
    /// <summary>Taxa passiva máxima com protensão.</summary>
    public double PassivaMax { get; init; } = 200;
    /// <summary>Taxa passiva máxima quando a solução é sem protensão (só CA).</summary>
    public double PassivaMaxSemProtensao { get; init; } = 160;
    /// <summary>Taxa protendida máxima.</summary>
    public double ProtendidaMax { get; init; } = 40;

    /// <summary>Limites padrão do app existente (os do ConfigOtimizador).</summary>
    public static LimitesTaxa Padrao { get; } = De(new ConfigOtimizador());

    public static LimitesTaxa De(ConfigOtimizador c) => new()
    {
        PassivaMax = c.TaxaPassivaMax, PassivaMaxSemProtensao = c.TaxaPassivaMaxSemProtensao, ProtendidaMax = c.TaxaProtendidaMax,
    };

    /// <summary>Config do otimizador com estes tetos.</summary>
    public ConfigOtimizador Aplicar(ConfigOtimizador c) => c with
    {
        TaxaPassivaMax = PassivaMax, TaxaPassivaMaxSemProtensao = PassivaMaxSemProtensao, TaxaProtendidaMax = ProtendidaMax,
    };

    /// <summary>Erro de valor (null = ok).</summary>
    public string? Erro() =>
        !(PassivaMax > 0 && PassivaMaxSemProtensao > 0 && ProtendidaMax > 0) ? "taxas máximas precisam ser > 0" : null;
}

/// <summary>
/// Tetos de taxa por tipologia de viga ("L" = VP-L, "T", "I", "R"…). Padrão em
/// config/padroes_projeto.json (seção "limites_taxas"); o projetista pode sobrescrever e salvar um
/// arquivo do usuário (%AppData%\Cassol\Dimensionamento\limites_taxas.json), que vence o padrão.
/// Tipologia sem entrada → <see cref="LimitesTaxa.Padrao"/>.
/// </summary>
public static class LimitesTaxas
{
    public const string NomeArquivoUsuario = "limites_taxas.json";

    /// <summary>Tipologias conhecidas, na ordem de exibição (só a L é dimensionada hoje).</summary>
    public static readonly IReadOnlyList<(string Codigo, string Nome)> Tipologias = new[]
    {
        ("L", "Viga L (VP-L)"), ("T", "Viga T (VP-T)"), ("I", "Viga I (VP-I)"), ("R", "Viga retangular (VP-R)"),
    };

    /// <summary>Lê o objeto {"L": {"passiva_max": …, "passiva_max_sem_protensao": …, "protendida_max": …}, …}.</summary>
    public static Dictionary<string, LimitesTaxa> Ler(JsonElement obj)
    {
        var d = new Dictionary<string, LimitesTaxa>(StringComparer.OrdinalIgnoreCase);
        if (obj.ValueKind != JsonValueKind.Object) return d;
        foreach (var p in obj.EnumerateObject())
        {
            if (p.Name.StartsWith('_') || p.Value.ValueKind != JsonValueKind.Object) continue;
            var b = LimitesTaxa.Padrao;
            double N(string campo, double padrao) =>
                p.Value.TryGetProperty(campo, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : padrao;
            d[p.Name] = new LimitesTaxa
            {
                PassivaMax = N("passiva_max", b.PassivaMax),
                PassivaMaxSemProtensao = N("passiva_max_sem_protensao", b.PassivaMaxSemProtensao),
                ProtendidaMax = N("protendida_max", b.ProtendidaMax),
            };
        }
        return d;
    }

    public static Dictionary<string, LimitesTaxa> LerTexto(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var raiz = doc.RootElement;
        return Ler(raiz.TryGetProperty("limites_taxas", out var x) ? x : raiz);
    }

    /// <summary>JSON do arquivo do usuário.</summary>
    public static string Gravar(IReadOnlyDictionary<string, LimitesTaxa> limites)
    {
        var raiz = new JsonObject
        {
            ["_descricao"] = "Tetos de taxa (kg/m³) por tipologia de viga definidos pelo projetista na janela de dimensionamento. Vence config/padroes_projeto.json.",
        };
        foreach (var (k, v) in limites.OrderBy(k => k.Key, StringComparer.Ordinal))
            raiz[k] = new JsonObject
            {
                ["passiva_max"] = v.PassivaMax,
                ["passiva_max_sem_protensao"] = v.PassivaMaxSemProtensao,
                ["protendida_max"] = v.ProtendidaMax,
            };
        return raiz.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>Padrão sobrescrito pelo usuário (chave a chave).</summary>
    public static Dictionary<string, LimitesTaxa> Mesclar(IReadOnlyDictionary<string, LimitesTaxa> padrao,
                                                          IReadOnlyDictionary<string, LimitesTaxa>? usuario)
    {
        var d = new Dictionary<string, LimitesTaxa>(padrao, StringComparer.OrdinalIgnoreCase);
        if (usuario is not null) foreach (var (k, v) in usuario) d[k] = v;
        return d;
    }

    public static string Texto(LimitesTaxa l) => string.Create(CultureInfo.GetCultureInfo("pt-BR"),
        $"CA ≤ {l.PassivaMax:0.#} (sem protensão ≤ {l.PassivaMaxSemProtensao:0.#}), CP ≤ {l.ProtendidaMax:0.#} kg/m³");
}
