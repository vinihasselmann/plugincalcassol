using System.Windows;

namespace Cassol.Dimensionamento.Revit.UI.Manual;

public partial class JanelaAjusteManual : Window
{
    public JanelaAjusteManual(VmAjusteManual vm)
    {
        InitializeComponent();
        DataContext = vm;
        vm.Fechar += ok => { DialogResult = ok; };
    }
}

/// <summary>Abre o editor manual sobre a janela de dimensionamento (que se registra como dona ao abrir).</summary>
public static class EditorManual
{
    public static Window? Dono { get; set; }

    public static bool Abrir(IFonteManual fonte)
    {
        var j = new JanelaAjusteManual(new VmAjusteManual(fonte));
        if (Dono is { IsLoaded: true } d) j.Owner = d;
        return j.ShowDialog() == true;
    }
}
