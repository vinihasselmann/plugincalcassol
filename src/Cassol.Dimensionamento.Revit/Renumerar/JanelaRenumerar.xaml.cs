using System.Windows;
using Cassol.Dimensionamento.Core.Renumerar;

namespace Cassol.Dimensionamento.Revit.Renumerar;

public partial class JanelaRenumerar : Window
{
    private readonly VmRenumerar _vm;

    /// <summary>Grava no modelo (fornecido pelo comando).</summary>
    public Func<List<LinhaRenumerar>, ResultadoRenumerar>? Gravador { get; set; }
    /// <summary>Seleciona/enquadra as peças no Revit (fornecido pelo comando).</summary>
    public Action<IReadOnlyList<long>, string>? MostrarPecas { get; set; }
    /// <summary>Algo foi gravado (o comando relê e reabre, se quiser).</summary>
    public bool Gravou { get; private set; }

    public JanelaRenumerar(VmRenumerar vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
    }

    private void RenumerarTodas_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, "Refazer TODAS as marcas do 01 (V, P e LA)?\nSó preenche a coluna; nada é gravado até clicar em Renumerar.",
                            Title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            _vm.RenumerarTodasCmd.Execute(null);
    }

    private void Pecas_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.Selecionada is not { } l) { _vm.Mensagem = "selecione uma linha"; return; }
        MostrarPecas?.Invoke(l.Tipo.Instancias, $"{l.Elemento} {l.NomeAtual}");
    }

    private void Renumerar_Click(object sender, RoutedEventArgs e)
    {
        var linhas = _vm.AGravar();
        if (linhas.Count == 0) { MessageBox.Show(this, "Nada a gravar (sem mudanças marcadas, ou só linhas com erro).", Title); return; }
        if (Gravador is null) return;
        var sb = new System.Text.StringBuilder($"Gravar {linhas.Count} tipo(s)? (um Ctrl+Z desfaz tudo)\n\n");
        foreach (var l in linhas.Take(25))
            sb.AppendLine($"• {l.Tipo.NomeAtual}  →  {l.NomeNovo}" + (l.Marca != l.Tipo.Marca ? $"   (marca {l.Tipo.Marca} → {l.Marca})" : ""));
        if (linhas.Count > 25) sb.AppendLine($"… e mais {linhas.Count - 25}");
        if (MessageBox.Show(this, sb.ToString(), Title, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        var r = Gravador(linhas);
        if (!r.Ok)
        {
            MessageBox.Show(this, $"Nada foi gravado (tudo desfeito):\n\n{r.Erro}", Title, MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        Gravou = true;
        MessageBox.Show(this, $"{r.Nomes} tipo(s) renomeado(s), {r.Marcas} marca(s) gravada(s)." + (r.Log.Length > 0 ? $"\n\nLog: {r.Log}" : ""),
                        Title, MessageBoxButton.OK, MessageBoxImage.Information);
        DialogResult = true;
    }

    private void Fechar_Click(object sender, RoutedEventArgs e) => Close();
}
