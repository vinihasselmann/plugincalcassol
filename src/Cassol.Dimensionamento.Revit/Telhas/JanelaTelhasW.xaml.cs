using System.Windows;
using Cassol.Dimensionamento.Core.Telhas;

namespace Cassol.Dimensionamento.Revit.Telhas;

public partial class JanelaTelhasW : Window
{
    private readonly VmTelhasW _vm;

    /// <summary>Grava no modelo (fornecido pelo comando).</summary>
    public Func<List<(AcaoW Acao, string Detalhe)>, ResultadoGravacaoW>? Gravador { get; set; }
    /// <summary>Seleciona/enquadra as peças no Revit (fornecido pelo comando).</summary>
    public Action<IReadOnlyList<long>, string>? MostrarPecas { get; set; }
    /// <summary>W4: obra e caminho do .rvt (pasta padrão dos memoriais).</summary>
    public string Obra { get; set; } = "";
    public string CaminhoModelo { get; set; } = "";

    public JanelaTelhasW(VmTelhasW vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
    }

    private void Pecas_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.Selecionada is not { } l) { MessageBox.Show(this, "Selecione uma linha.", Title); return; }
        MostrarPecas?.Invoke(l.Grupo.Instancias.Select(i => i.Id).ToList(), $"W {l.Marca}");
    }

    private void Aplicar_Click(object sender, RoutedEventArgs e)
    {
        var acoes = _vm.AGravar();
        if (acoes.Count == 0)
        {
            MessageBox.Show(this, "Nada a gravar: nenhuma marca marcada com troca de tipo (as que passam com o tipo modelado não mudam).", Title);
            return;
        }
        if (Gravador is null) return;
        var sb = new System.Text.StringBuilder($"Trocar o tipo de {acoes.Sum(a => a.Acao.Instancias.Count)} peça(s) W em {acoes.Count} marca(s)? (um Ctrl+Z desfaz tudo)\n\n");
        foreach (var (a, d) in acoes.Take(25)) sb.AppendLine($"• {a.Marca}: {a.TipoDe} → {a.NomeTipoPara} ({a.Instancias.Count} peça(s); {d})");
        if (acoes.Count > 25) sb.AppendLine($"… e mais {acoes.Count - 25}");
        sb.AppendLine("\nA Marca de tipo passa a ser a do tipo de destino; rode o Renumerar se precisar.");
        if (MessageBox.Show(this, sb.ToString(), Title, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        var r = Gravador(acoes);
        if (!r.Ok)
        {
            MessageBox.Show(this, $"Nada foi gravado (tudo desfeito):\n\n{r.Erro}", Title, MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        MessageBox.Show(this, $"{r.Pecas} peça(s) em {r.Marcas} marca(s) trocada(s) de tipo." + (r.Log.Length > 0 ? $"\n\nLog: {r.Log}" : ""),
                        Title, MessageBoxButton.OK, MessageBoxImage.Information);
        DialogResult = true;
    }

    private void Fechar_Click(object sender, RoutedEventArgs e) => Close();

    private void Memorial_Click(object sender, RoutedEventArgs e) =>
        Memorial.ExportadorMemoriais.Exportar(this, ign => Memorial.MontadorMemoriais.DeTelhasW(_vm, Obra, ign), Obra, CaminhoModelo);
}
