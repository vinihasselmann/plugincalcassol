using System.Windows;
using System.Windows.Markup;

namespace Cassol.Dimensionamento.Revit.VPT.UI;

/// <summary>Janela de dimensionamento da VP-T (T7b) — cópia adaptada da janela da L (que não foi alterada).</summary>
public partial class JanelaDimensionamentoT : Window
{
    private readonly VmDimensionamentoT _vm;

    public JanelaDimensionamentoT(VmDimensionamentoT vm)
    {
        InitializeComponent();
        Language = XmlLanguage.GetLanguage("pt-BR");
        _vm = vm;
        DataContext = vm;
        Closing += (_, e) =>
        {
            if (!_vm.Ocupado) return;
            _vm.CancelarCmd.Execute(null);
            e.Cancel = true;
        };
    }

    private void Aplicar_Click(object sender, RoutedEventArgs e)
    {
        if (!_vm.PodeGravar) return;
        var plano = _vm.PlanoAplicar();
        if (plano.Count == 0) { MessageBox.Show(this, "Nenhuma linha aprovada marcada para aplicar.", Title); return; }

        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Gravar no modelo {plano.Count} marca(s) de viga T? (Ctrl+Z desfaz tudo)\n");
        foreach (var (_, a) in plano)
        {
            sb.Append($"• {a.Marca} ({a.Instancias.Count} peça(s)): TAXA-CA {a.TaxaCA:0} · TAXA-CP {a.TaxaCP:0}");
            if (a.TrocaSecao)
                sb.Append($"\n     seção {a.SecaoAntes} → {a.SecaoDepois}: tipo {a.NomeTipoNovo} " +
                          $"(SEÇÃO-Altura {a.Hp:0.#}, ALMA-Largura {a.Bw:0.#}, MESA SUPERIOR-Altura {a.H3:0.#} cm)");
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

    private void Entradas_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.Ocupado) return;
        var desfazer = _vm.Entradas.Instantaneo();
        var j = new JanelaEntradasT(_vm.Entradas, _vm.Selecionada?.Marca) { Owner = this };
        if (j.ShowDialog() != true) desfazer();
    }
}
