using System.Reflection;

namespace Cassol.Dimensionamento.Core;

/// <summary>Informações do núcleo de cálculo (versão exibida no add-in).</summary>
public static class InfoNucleo
{
    /// <summary>Versão do assembly do núcleo (Directory.Build.props).</summary>
    public static string Versao =>
        typeof(InfoNucleo).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    /// <summary>Tipologias já implementadas no núcleo.</summary>
    public static IReadOnlyList<string> Tipologias { get; } = Array.Empty<string>();
}
