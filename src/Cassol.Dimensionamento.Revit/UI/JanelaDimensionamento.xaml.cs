using System.Windows;
using System.Windows.Markup;

namespace Cassol.Dimensionamento.Revit.UI;

/// <summary>Janela de dimensionamento (etapa 6): uma linha por Marca de tipo, otimizador em background.</summary>
public partial class JanelaDimensionamento : Window
{
    private readonly VmDimensionamento _vm;

    public JanelaDimensionamento(VmDimensionamento vm)
    {
        InitializeComponent();
        Language = XmlLanguage.GetLanguage("pt-BR");
        _vm = vm;
        DataContext = vm;
        Closing += (_, e) =>
        {
            if (!_vm.Ocupado) return;
            _vm.CancelarCmd.Execute(null);
            e.Cancel = true;   // espera o cálculo da marca atual terminar
        };
    }

    /// <summary>Reabre a janela de entradas na marca selecionada; Cancelar desfaz as edições.</summary>
    private void Entradas_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.Ocupado) return;
        var desfazer = _vm.Entradas.Instantaneo();
        var j = new JanelaEntradas(_vm.Entradas, _vm.Selecionada?.Marca) { Owner = this };
        if (j.ShowDialog() != true) desfazer();
    }
}
