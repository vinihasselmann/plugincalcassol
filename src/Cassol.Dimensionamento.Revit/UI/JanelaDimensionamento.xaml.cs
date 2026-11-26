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

    /// <summary>Confirma e grava no modelo as linhas marcadas (etapa 7).</summary>
    private void Aplicar_Click(object sender, RoutedEventArgs e)
    {
        if (!_vm.PodeGravar) return;
        var plano = _vm.PlanoAplicar();
        if (plano.Count == 0) { MessageBox.Show(this, "Nenhuma linha aprovada marcada para aplicar.", Title); return; }

        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Gravar no modelo {plano.Count} marca(s)? (Ctrl+Z desfaz tudo)\n");
        foreach (var (_, a) in plano)
        {
            sb.Append($"• {a.Marca} ({a.Instancias.Count} peça(s)): TAXA-CA {a.TaxaCA:0} · TAXA-CP {a.TaxaCP:0}");
            if (a.TrocaSecao)
                sb.Append($"\n     seção {a.SecaoAntes} → {a.SecaoDepois}: tipo {a.NomeTipoNovo} " +
                          $"(SEÇÃO-Altura {a.H:0.#}, ASSENTO-Altura {a.AssentoAltura:0.#}, ASSENTO-Largura {a.AssentoLargura:0.#} cm)");
            if (a.Incompativeis.Count > 0) sb.Append($"\n     ⚠ {a.Incompativeis.Count} peça(s) incompatíveis também trocadas");
            sb.AppendLine();
        }
        if (MessageBox.Show(this, sb.ToString(), Title, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

        var r = _vm.Gravar(plano);
        if (!r.Ok)
        {
            MessageBox.Show(this, $"Nada foi gravado (tudo desfeito):\n\n{r.Erro}", Title, MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        var msg = $"{r.Marcas} marca(s) gravada(s): {r.TiposCriados} tipo(s) criado(s), {r.InstanciasTrocadas} peça(s) trocada(s) de tipo." +
                  (r.Log.Length > 0 ? $"\n\nLog: {r.Log}" : "") +
                  (r.Avisos.Count > 0 ? "\n\nAvisos:\n" + string.Join("\n", r.Avisos.Take(15).Select(x => "• " + x)) +
                                        (r.Avisos.Count > 15 ? $"\n… e mais {r.Avisos.Count - 15} no log" : "") : "");
        MessageBox.Show(this, msg, Title, MessageBoxButton.OK, r.Avisos.Count > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);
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
