using System.Windows;
using System.Windows.Markup;

namespace Cassol.Dimensionamento.Revit.UI;

/// <summary>Janela de entradas (etapa 6): padrões da obra + entradas por Marca de tipo, com desenhos.</summary>
public partial class JanelaEntradas : Window
{
    private readonly VmEntradas _vm;

    public JanelaEntradas(VmEntradas vm, VmMarca? selecionar = null)
    {
        InitializeComponent();
        Language = XmlLanguage.GetLanguage("pt-BR");
        _vm = vm;
        DataContext = vm;
        if (selecionar is not null) vm.Selecionada = selecionar;
    }

    private void Confirmar_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.ErrosObra.Length > 0)
        {
            MessageBox.Show(this, _vm.ErrosObra, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var pendentes = _vm.Marcas.Where(m => m.TemErros).ToList();
        if (pendentes.Count == _vm.Marcas.Count)
        {
            MessageBox.Show(this, "Nenhuma marca está pronta para dimensionar:\n\n" +
                            string.Join("\n", pendentes.Select(m => $"{m.Rotulo}: {m.Erros[0]}")),
                            Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (pendentes.Count > 0 &&
            MessageBox.Show(this, $"{pendentes.Count} marca(s) com pendência ficam como ERRO no dimensionamento:\n\n" +
                                  string.Join("\n", pendentes.Select(m => $"{m.Rotulo}: {m.Erros[0]}")) + "\n\nContinuar?",
                            Title, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        DialogResult = true;
    }
}
