using System.Text.Json;
using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.Vigas.VPL;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>Leitura dos golden JSON gerados pelo motor Python (tests/golden/).</summary>
internal static class Golden
{
    public static readonly JsonSerializerOptions Opcoes = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = false,
    };

    public static JsonArray Carregar(string arquivo)
    {
        var caminho = Path.Combine(AppContext.BaseDirectory, "golden", arquivo);
        return JsonNode.Parse(File.ReadAllText(caminho))!.AsArray();
    }

    public static EntradaVPL Entrada(JsonNode no) =>
        no.Deserialize<EntradaVPL>(Opcoes) ?? throw new InvalidOperationException("entrada nula");

    /// <summary>Compara como pytest.approx(rel=1e-9, abs=1e-9): |a − e| ≤ max(1e-9·|e|, 1e-9).</summary>
    public static bool Proximo(double atual, double esperado, double rel = 1e-9, double abs = 1e-9) =>
        Math.Abs(atual - esperado) <= Math.Max(rel * Math.Abs(esperado), abs);
}
