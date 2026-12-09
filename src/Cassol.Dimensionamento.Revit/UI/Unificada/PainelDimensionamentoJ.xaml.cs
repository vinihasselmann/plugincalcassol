using System.ComponentModel;
using Cassol.Dimensionamento.Revit.VPJ.UI;

namespace Cassol.Dimensionamento.Revit.UI.Unificada;

public partial class PainelDimensionamentoJ : System.Windows.Controls.UserControl
{
    public PainelDimensionamentoJ()
    {
        InitializeComponent();
        // barra "Peças no modelo" (clicar seleciona no Revit — 2026-12-03, opção B)
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is INotifyPropertyChanged a) a.PropertyChanged -= Mudou;
            if (e.NewValue is INotifyPropertyChanged b) b.PropertyChanged += Mudou;
            AtualizarPecas();
        };
    }

    private void Mudou(object? s, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(VmDimensionamentoJ.Selecionada) or "") AtualizarPecas();
    }

    private void AtualizarPecas()
    {
        var l = (DataContext as VmDimensionamentoJ)?.Selecionada;
        Pecas.Atualizar(l?.Rotulo ?? "", l?.Grupo.Instancias.Select(v => (v.Id, v.NomeTipo)));
    }
}
