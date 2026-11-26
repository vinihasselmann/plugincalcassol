using System.Text.Json;
using Cassol.Dimensionamento.Core.Vigas.VPL;

namespace Cassol.Dimensionamento.Core.Vigas.Leitura;

/// <summary>
/// Valores padrão da obra para as entradas que não vêm do modelo (config/padroes_projeto.json).
/// A janela de entradas (etapa 6) abre com eles e permite sobrescrever por Marca de tipo.
/// </summary>
public sealed record PadroesProjeto
{
    public const string NomeArquivo = "padroes_projeto.json";

    /// <summary>Entrada com os padrões da viga (CAA, fck, cobrimento, perdas…); seção/vão/laje são do modelo.</summary>
    public EntradaVPL Base { get; init; } = new();
    /// <summary>Revestimento padrão (kgf/m²); acidental = LAJE-Sobrecarga − rev.</summary>
    public double Rev { get; init; } = 200;
    /// <summary>Capa usada quando o piso não tem camada de capeamento (com aviso).</summary>
    public double CapaSeAusente { get; init; } = 5;
    /// <summary>Tetos de taxa por tipologia ("L", "T", "I", "R"); já mesclados com o arquivo do usuário.</summary>
    public IReadOnlyDictionary<string, LimitesTaxa> LimitesTaxas { get; init; } =
        new Dictionary<string, LimitesTaxa>(StringComparer.OrdinalIgnoreCase);
    /// <summary>Tetos da obra antes do arquivo do usuário (para "restaurar padrão").</summary>
    public IReadOnlyDictionary<string, LimitesTaxa> LimitesTaxasObra { get; init; } =
        new Dictionary<string, LimitesTaxa>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Tetos da tipologia (sem entrada → padrão do otimizador).</summary>
    public LimitesTaxa Limites(string tipologia) =>
        LimitesTaxas.TryGetValue(tipologia, out var l) ? l : LimitesTaxa.Padrao;

    /// <summary>Aplica o arquivo de limites do usuário (JSON; null/vazio = nada muda).</summary>
    public PadroesProjeto ComLimitesUsuario(string? json) =>
        string.IsNullOrWhiteSpace(json) ? this
        : this with { LimitesTaxas = Core.Vigas.Leitura.LimitesTaxas.Mesclar(LimitesTaxasObra, Core.Vigas.Leitura.LimitesTaxas.LerTexto(json)) };

    public static PadroesProjeto CarregarArquivo(string caminho) => Carregar(File.ReadAllText(caminho));

    public static PadroesProjeto Carregar(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var raiz = doc.RootElement;
        var v = raiz.TryGetProperty("viga", out var x) ? x : default;
        var l = raiz.TryGetProperty("laje", out var y) ? y : default;
        var d = new EntradaVPL();

        double N(JsonElement s, string campo, double padrao) =>
            s.ValueKind == JsonValueKind.Object && s.TryGetProperty(campo, out var c) &&
            c.TryGetProperty("valor", out var val) && val.ValueKind == JsonValueKind.Number ? val.GetDouble() : padrao;
        string T(JsonElement s, string campo, string padrao) =>
            s.ValueKind == JsonValueKind.Object && s.TryGetProperty(campo, out var c) &&
            c.TryGetProperty("valor", out var val) && val.ValueKind == JsonValueKind.String ? val.GetString()! : padrao;

        double rev = N(l, "rev", 200);
        var baseE = d with
        {
            Caa = T(v, "caa", d.Caa),
            Fck = N(v, "fck", d.Fck),
            Fckj = N(v, "fckj", d.Fckj),
            FckCp = N(v, "fck_cp", d.FckCp),
            Cob = N(v, "cob", d.Cob),
            Es = N(v, "es", d.Es),
            AlfaT = N(v, "alfa_t", d.AlfaT),
            BCapa = N(v, "b_capa", d.BCapa),
            Hs = N(v, "hs", d.Hs),
            FatPi = N(v, "fat_pi", d.FatPi),
            Dpi = N(v, "dpi", d.Dpi),
            Dps = N(v, "dps", d.Dps),
            FckMt = N(v, "fck_mt", d.FckMt),
            Frete = N(v, "frete", d.Frete),
            HPar = N(v, "h_par", d.HPar),
            Uso = T(l, "uso", d.Uso),
            Rev = rev,
            Pontuais = new[] { new CargaPontual(), new CargaPontual() },
        };
        var lim = raiz.TryGetProperty("limites_taxas", out var lt) ? Core.Vigas.Leitura.LimitesTaxas.Ler(lt)
                  : new Dictionary<string, LimitesTaxa>(StringComparer.OrdinalIgnoreCase);
        return new PadroesProjeto
        {
            Base = baseE, Rev = rev, CapaSeAusente = N(l, "capa_se_ausente", 5), LimitesTaxas = lim, LimitesTaxasObra = lim,
        };
    }
}
