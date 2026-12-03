using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Cassol.Dimensionamento.Revit.UI.Unificada;

/// <summary>
/// Ponte "mostrar no modelo" (2026-12-03, opção B aprovada): o comando define a ação (seleciona as peças, esconde a janela,
/// enquadra a vista e espera Esc); fora da janela do comando fica null e o clique não faz nada.
/// </summary>
public static class PecasNoModelo
{
    /// <summary>(Ids dos elementos, rótulo para a mensagem).</summary>
    public static Action<IReadOnlyList<long>, string>? Mostrar { get; set; }
}

/// <summary>
/// Barra acima do detalhe da marca: "Peças no modelo: [todas ×21] · I90-50x90cm-V02 ×14 · I95-40x95cm-V02 ×7".
/// Os links por tipo só aparecem quando a marca tem tipos diferentes (o aviso "marca com N tipos diferentes").
/// Só seleciona — não grava nada no modelo.
/// </summary>
public sealed class BarraPecas : WrapPanel
{
    public BarraPecas()
    {
        Margin = new Thickness(0, 4, 0, 2);
        Visibility = Visibility.Collapsed;
    }

    public void Atualizar(string marca, IEnumerable<(long Id, string Tipo)>? pecas)
    {
        Children.Clear();
        var lista = pecas?.ToList() ?? new();
        if (lista.Count == 0) { Visibility = Visibility.Collapsed; return; }
        Visibility = Visibility.Visible;
        Children.Add(new TextBlock { Text = "Peças no modelo:", Foreground = Brushes.DimGray, Margin = new Thickness(0, 0, 8, 0) });
        Children.Add(Link($"todas da marca {marca} ×{lista.Count}", lista.Select(p => p.Id).ToList(), $"marca {marca} (todas as peças)"));
        var tipos = lista.GroupBy(p => p.Tipo).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).ToList();
        if (tipos.Count > 1)
        {
            Children.Add(new TextBlock { Text = "  ·  tipos diferentes:", Foreground = Brushes.DarkOrange, Margin = new Thickness(0, 0, 6, 0) });
            foreach (var g in tipos)
                Children.Add(Link($"{g.Key} ×{g.Count()}", g.Select(p => p.Id).ToList(), $"marca {marca}, tipo {g.Key}"));
        }
    }

    private static TextBlock Link(string texto, IReadOnlyList<long> ids, string rotulo)
    {
        var h = new Hyperlink(new Run(texto)) { ToolTip = "Selecionar estas peças no Revit e enquadrar na vista" };
        h.Click += (_, _) => PecasNoModelo.Mostrar?.Invoke(ids, rotulo);
        return new TextBlock(h) { Margin = new Thickness(0, 0, 12, 0) };
    }
}
