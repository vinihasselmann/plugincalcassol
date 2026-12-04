using System.Windows;
using Cassol.Dimensionamento.Core.Compatibilizar;

namespace Cassol.Dimensionamento.Revit.Compatibilizar;

public partial class JanelaCompatibilizar : Window
{
    private readonly VmCompatibilizar _vm;

    /// <summary>Grava no modelo (fornecido pelo comando).</summary>
    public Func<List<LinhaCA>, ResultadoGravacaoCA>? Gravador { get; set; }
    /// <summary>Seleciona/enquadra as peças no Revit (fornecido pelo comando).</summary>
    public Action<IReadOnlyList<long>, string>? MostrarPecas { get; set; }
    /// <summary>Linhas gravadas com sucesso (vazio se nada foi gravado).</summary>
    public List<LinhaCA> Gravadas { get; private set; } = new();

    public JanelaCompatibilizar(VmCompatibilizar vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
    }

    private void Pecas_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.Selecionada is not { } l) { MessageBox.Show(this, "Selecione uma linha.", Title); return; }
        MostrarPecas?.Invoke(l.R.Pecas, $"{l.Tipologia} {l.Tipo}");
    }

    private void Aplicar_Click(object sender, RoutedEventArgs e)
    {
        var linhas = _vm.AGravar();
        if (linhas.Count == 0) { MessageBox.Show(this, "Nada a gravar (nenhum tipo marcado com mudança).", Title); return; }
        if (Gravador is null) return;
        var sb = new System.Text.StringBuilder($"Alterar {linhas.Count} tipo(s) de viga? (um Ctrl+Z desfaz tudo)\n\n");
        foreach (var l in linhas.Take(25))
            sb.AppendLine($"• {l.Tipologia} {l.NomeTipo}: " + string.Join("; ", new[]
            {
                l.MudaAltura ? $"{l.Parametro} {Compatibilizador.F(l.Atual ?? 0)} → {Compatibilizador.F(l.Novo!.Value)} cm" +
                               (l.HinfNovo is double h ? $" (hinf {Compatibilizador.F(h)})" : "") : null,
                l.MudaLargura ? $"{Compatibilizador.ParamLargura} {Compatibilizador.F(l.LarguraAtual ?? 0)} → {Compatibilizador.F(l.LarguraNova!.Value)} cm" : null,
            }.Where(x => x is not null)));
        if (linhas.Count > 25) sb.AppendLine($"… e mais {linhas.Count - 25}");
        sb.AppendLine("\nO nome dos tipos fica com a medida antiga até rodar o Renumerar.");
        if (MessageBox.Show(this, sb.ToString(), Title, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        var r = Gravador(linhas);
        if (!r.Ok)
        {
            MessageBox.Show(this, $"Nada foi gravado (tudo desfeito):\n\n{r.Erro}", Title, MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        Gravadas = linhas;
        MessageBox.Show(this, $"{r.Tipos} tipo(s) alterado(s)." + (r.Log.Length > 0 ? $"\n\nLog: {r.Log}" : ""),
                        Title, MessageBoxButton.OK, MessageBoxImage.Information);
        DialogResult = true;
    }

    private void Fechar_Click(object sender, RoutedEventArgs e) => Close();
}
