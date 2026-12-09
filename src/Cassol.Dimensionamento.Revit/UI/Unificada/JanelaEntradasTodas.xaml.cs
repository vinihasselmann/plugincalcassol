using System.Windows;
using System.Windows.Markup;

namespace Cassol.Dimensionamento.Revit.UI.Unificada;

/// <summary>Janela de entradas unificada: padrões da obra comuns + abas L, T, I, R e J.</summary>
public partial class JanelaEntradasTodas : Window
{
    private readonly VmTodas _vm;

    public JanelaEntradasTodas(VmTodas vm)
    {
        InitializeComponent();
        Language = XmlLanguage.GetLanguage("pt-BR");
        _vm = vm;
        DataContext = vm;
    }

    private void Confirmar_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.ErrosObra.Length > 0)
        {
            MessageBox.Show(this, _vm.ErrosObra, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var pend = (_vm.L?.Marcas.Where(m => m.TemErros).Select(m => $"L {m.Rotulo}: {m.Erros[0]}") ?? Enumerable.Empty<string>())
            .Concat(_vm.T?.Marcas.Where(m => m.TemErros).Select(m => $"T {m.Rotulo}: {m.Erros[0]}") ?? Enumerable.Empty<string>())
            .Concat(_vm.I?.Marcas.Where(m => m.TemErros).Select(m => $"I {m.Rotulo}: {m.Erros[0]}") ?? Enumerable.Empty<string>())
            .Concat(_vm.R?.Marcas.Where(m => m.TemErros).Select(m => $"R {m.Rotulo}: {m.Erros[0]}") ?? Enumerable.Empty<string>())
            .Concat(_vm.J?.Marcas.Where(m => m.TemErros).Select(m => $"J {m.Rotulo}: {m.Erros[0]}") ?? Enumerable.Empty<string>()).ToList();
        int total = (_vm.L?.Marcas.Count ?? 0) + (_vm.T?.Marcas.Count ?? 0) + (_vm.I?.Marcas.Count ?? 0) + (_vm.R?.Marcas.Count ?? 0) + (_vm.J?.Marcas.Count ?? 0);
        if (pend.Count == total)
        {
            MessageBox.Show(this, "Nenhuma marca está pronta para dimensionar:\n\n" + string.Join("\n", pend), Title,
                            MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (pend.Count > 0 &&
            MessageBox.Show(this, $"{pend.Count} marca(s) com pendência ficam como ERRO no dimensionamento:\n\n" +
                                  string.Join("\n", pend) + "\n\nContinuar?", Title, MessageBoxButton.YesNo, MessageBoxImage.Question)
            != MessageBoxResult.Yes)
            return;
        DialogResult = true;
    }
}
