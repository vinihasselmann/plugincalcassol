using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.Pilares.Cargas;

namespace Cassol.Dimensionamento.Core.Pilares;

/// <summary>
/// RP15 (usuário, 2026-12-10) — teto da TAXA-CA dos pilares (kg/m³), editável como os tetos das vigas: padrão em
/// config/padroes_pilares.json ("taxa_ca_max", 250); o projetista pode sobrescrever e salvar o arquivo do usuário
/// %AppData%\Cassol\Dimensionamento\limites_taxas_pilares.json, que vence o padrão. Arquivos próprios — os tetos das vigas
/// (padroes_projeto.json / LimitesTaxas) ficam intocados (trava da VP-L).
/// RP16: λ máximo (nas duas direções) e proporção máxima entre os lados — no mesmo arquivo, também editáveis.
/// </summary>
public sealed record LimitesPilares(double TaxaCaMax = OtimizadorPilar.TetoTaxa, double LambdaMax = OtimizadorPilar.LambdaMax,
    double ProporcaoMax = OtimizadorPilar.ProporcaoMax)
{
    public const string NomeArquivo = "padroes_pilares.json";
    public const string NomeArquivoUsuario = "limites_taxas_pilares.json";

    public static LimitesPilares Padrao { get; } = new();

    public string? Erro() =>
        !(TaxaCaMax > 0) ? "a taxa máxima dos pilares precisa ser > 0"
        : !(LambdaMax > 0) ? "a esbeltez máxima precisa ser > 0"
        : !(ProporcaoMax >= 1) ? "a proporção máxima entre os lados precisa ser ≥ 1"
        : null;

    /// <summary>Regra de seções com estes limites.</summary>
    public RegraSecoes Aplicar(RegraSecoes r) => r with { TetoTaxa = TaxaCaMax, LambdaMax = LambdaMax, ProporcaoMax = ProporcaoMax };

    /// <summary>Lê {"taxa_ca_max": …, "lambda_max": …, "proporcao_max": …}; campo ausente/inválido → <paramref name="base_"/>.</summary>
    public static LimitesPilares LerTexto(string json, LimitesPilares? base_ = null)
    {
        var b = base_ ?? Padrao;
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        if (r.ValueKind != JsonValueKind.Object) return b;
        double N(string campo, double atual, double minimo) =>
            r.TryGetProperty(campo, out var v) && v.ValueKind == JsonValueKind.Number && v.GetDouble() >= minimo && v.GetDouble() > 0
                ? v.GetDouble() : atual;
        return b with
        {
            TaxaCaMax = N("taxa_ca_max", b.TaxaCaMax, 0), LambdaMax = N("lambda_max", b.LambdaMax, 0),
            ProporcaoMax = N("proporcao_max", b.ProporcaoMax, 1),
        };
    }

    /// <summary>JSON do arquivo do usuário.</summary>
    public string Gravar() => new JsonObject
    {
        ["_descricao"] = "Limites dos pilares definidos pelo projetista: teto da TAXA-CA (kg/m³), esbeltez máxima λ e proporção máxima entre os lados. Vence config/padroes_pilares.json.",
        ["taxa_ca_max"] = TaxaCaMax,
        ["lambda_max"] = LambdaMax,
        ["proporcao_max"] = ProporcaoMax,
    }.ToJsonString(new JsonSerializerOptions { WriteIndented = true });

    /// <summary>Cobertura apoiada direto no pilar (seção "cobertura" do config/padroes_pilares.json); ausente → padrão.</summary>
    public static CoberturaPilares CarregarCobertura(string? arquivoPadrao, List<string>? avisos = null)
    {
        var c = new CoberturaPilares();
        if (string.IsNullOrEmpty(arquivoPadrao) || !File.Exists(arquivoPadrao)) return c;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(arquivoPadrao));
            if (!doc.RootElement.TryGetProperty("cobertura", out var o) || o.ValueKind != JsonValueKind.Object) return c;
            string T(string k, string a) => o.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : a;
            double D(string k, double a) => o.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : a;
            return new CoberturaPilares(T("tipo_cob", c.TipoCob), D("utilidades", c.Utilidades), D("acidental", c.Acidental),
                D("vao_tercas", c.VaoTercas), T("tipo_telha", c.TipoTelha));
        }
        catch (Exception ex) { avisos?.Add($"{Path.GetFileName(arquivoPadrao)}: cobertura ilegível ({ex.Message}) — padrão"); return c; }
    }

    /// <summary>Padrão (arquivo da instalação) sobrescrito pelo arquivo do usuário; arquivos ausentes/ilegíveis são ignorados.</summary>
    public static LimitesPilares Carregar(string? arquivoPadrao, string? arquivoUsuario, List<string>? avisos = null)
    {
        var l = Padrao;
        foreach (var arq in new[] { arquivoPadrao, arquivoUsuario })
        {
            if (string.IsNullOrEmpty(arq) || !File.Exists(arq)) continue;
            try { l = LerTexto(File.ReadAllText(arq), l); }
            catch (Exception ex) { avisos?.Add($"{Path.GetFileName(arq)} ilegível ({ex.Message}) — ignorado"); }
        }
        return l;
    }

    public string Texto() => string.Create(CultureInfo.GetCultureInfo("pt-BR"),
        $"TAXA-CA ≤ {TaxaCaMax:0.#} kg/m³, λ ≤ {LambdaMax:0.#}, lados ≤ {ProporcaoMax:0.##}:1");
}
