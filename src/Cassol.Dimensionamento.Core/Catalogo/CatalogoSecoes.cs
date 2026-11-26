using System.Text.Json;

namespace Cassol.Dimensionamento.Core.Catalogo;

/// <summary>Seção L de forma fixa do catálogo Cassol (engine/catalogo_secoes.json → "L_fixa").</summary>
public sealed record SecaoCatalogoL(string Nome, double Bw, double Bf, double H, double Hinf, double Hsup, double Area);

/// <summary>
/// Catálogo de seções Cassol (DWG + PDF da prancha S01-B). Fonte única: engine/catalogo_secoes.json,
/// embutido no assembly. As demais tipologias (T, I, U…) ficam disponíveis em <see cref="Bruto"/>.
/// </summary>
public sealed class CatalogoSecoes
{
    private const string Recurso = "Cassol.Dimensionamento.Core.catalogo_secoes.json";
    private static readonly Lazy<CatalogoSecoes> _padrao = new(() => Carregar());

    public IReadOnlyList<SecaoCatalogoL> LFixa { get; }
    public JsonDocument Bruto { get; }

    private CatalogoSecoes(JsonDocument doc)
    {
        Bruto = doc;
        LFixa = doc.RootElement.GetProperty("L_fixa").EnumerateArray()
            .Select(s => new SecaoCatalogoL(
                s.GetProperty("nome").GetString()!,
                s.GetProperty("bw").GetDouble(), s.GetProperty("bf").GetDouble(),
                s.GetProperty("h").GetDouble(), s.GetProperty("hinf").GetDouble(),
                s.GetProperty("hsup").GetDouble(), s.GetProperty("area").GetDouble()))
            .ToList();
    }

    /// <summary>Catálogo embutido (engine/catalogo_secoes.json no momento do build).</summary>
    public static CatalogoSecoes Padrao => _padrao.Value;

    public static CatalogoSecoes Carregar(Stream? json = null)
    {
        using var s = json ?? typeof(CatalogoSecoes).Assembly.GetManifestResourceStream(Recurso)
            ?? throw new InvalidOperationException($"Recurso {Recurso} não encontrado no assembly.");
        return new CatalogoSecoes(JsonDocument.Parse(s));
    }
}
