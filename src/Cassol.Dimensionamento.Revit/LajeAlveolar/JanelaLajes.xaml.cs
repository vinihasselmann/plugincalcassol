using System.Text;
using System.Windows;
using Cassol.Dimensionamento.Core.LajeAlveolar;

namespace Cassol.Dimensionamento.Revit.LajeAlveolar;

public partial class JanelaLajes : Window
{
    private readonly VmLajes _vm;

    /// <summary>Grava no modelo (fornecido pelo comando).</summary>
    public Func<IReadOnlyList<GravacaoTipoLP>, IReadOnlyList<LinhaLogLaje>, ResultadoGravacaoLajes>? Gravador { get; set; }
    /// <summary>Seleciona/enquadra os pisos no Revit (fornecido pelo comando).</summary>
    public Action<IReadOnlyList<long>, string>? MostrarPisos { get; set; }
    /// <summary>Nome da obra e caminho do .rvt (fornecidos pelo comando) — memoriais (docs/15).</summary>
    public string Obra { get; set; } = "";
    public string CaminhoModelo { get; set; } = "";

    public JanelaLajes(VmLajes vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
    }

    private void Pisos_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.Selecionada is not { } m) return;
        MostrarPisos?.Invoke(m.IdsPisos, m.Rotulo);
    }

    private void Aplicar_Click(object sender, RoutedEventArgs e)
    {
        var plano = _vm.Plano();
        var muda = plano.Where(g => g.Muda).ToList();
        var log = _vm.Log(plano);
        if (muda.Count == 0)
        {
            MessageBox.Show(this, "Nada a gravar: nenhuma marca marcada (que passe, ou com \"Aumentar LP?\" ou alvéolos aceitos) com valores diferentes dos atuais.", Title);
            return;
        }
        if (Gravador is null) return;
        var sb = new StringBuilder($"Gravar {muda.Count} tipo(s) de piso? (um Ctrl+Z desfaz tudo)\n\n");
        foreach (var g in muda.Take(20))
        {
            sb.AppendLine($"• {g.Tipo}:" + (g.TrocaTipo ? $" pisos ({g.Pisos?.Count ?? 0}) → tipo {g.NomeDestino}" +
                                                         (g.VoltarSemAlveolos ? " — VOLTA AO TIPO SEM ALVÉOLOS PREENCHIDOS," : ",") : "") + (g.TrocaLp ? $" {g.LpAntes} → {g.LpNova} (camada estrutural {g.EspessuraNovaCm:0.#} cm, Modelo)," : "") +
                          $" cabos {(g.NCabosAntes?.ToString() ?? "—")} x {(g.DiametroAntesMm?.ToString("0.0") ?? "—")}mm → {g.NCabos} x {g.DiametroMm:0.0}mm" +
                          (g.ComAlveolos ? $", alvéolos {(g.NAlveolosAntes?.ToString() ?? "—")} → {g.NAlveolos} (tipo {(g.TipoAlveolosAntesCm?.ToString("0.##") ?? "—")} → {g.TipoAlveolosCm:0.##}), " +
                                           $"comprimento {(g.CompAlveolosAntesCm?.ToString("0") ?? "—")} → {g.CompAlveolosCm:0} cm em cada apoio" : "") +
                          (g.Sc is double s && g.ScAntes != s ? $", LAJE-Sobrecarga {(g.ScAntes?.ToString("0.#") ?? "—")} → {s:0.#}" : "") +
                          (g.VaoCm is double v ? $", LAJE-Vão {(g.VaoAntesCm?.ToString("0.#") ?? "—")} → {v:0.#} cm" : ""));
        }
        if (muda.Any(g => g.VoltarSemAlveolos))
            sb.AppendLine("\nAtenção — pisos que estavam num tipo com alvéolos preenchidos voltam para o tipo normal da marca (sem preenchimento).");
        var trocas = _vm.Marcas.Where(m => m.AceitarTroca).ToList();
        if (trocas.Count > 0)
        {
            sb.AppendLine("\nAtenção — LP trocada no tipo do piso. Ajuste no modelo o ASSENTO das vigas que recebem a laje e rode o");
            sb.AppendLine("Renumerar (o nome do tipo continua com a LP antiga):");
            foreach (var m in trocas) sb.AppendLine($"• {m.Rotulo}: {m.Sugestao}");
        }
        if (MessageBox.Show(this, sb.ToString(), Title, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        var r = Gravador(plano, log);
        if (!r.Ok)
        {
            MessageBox.Show(this, $"Nada foi gravado (tudo desfeito):\n\n{r.Erro}", Title, MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        MessageBox.Show(this, $"{r.Tipos} tipo(s) de piso gravado(s)." + (r.Log.Length > 0 ? $"\n\nLog: {r.Log}" : ""),
                        Title, MessageBoxButton.OK, MessageBoxImage.Information);
        DialogResult = true;
    }

    private void Memorial_Click(object sender, RoutedEventArgs e) =>
        Memorial.ExportadorMemoriais.Exportar(this, ign => Memorial.MontadorMemoriais.DeLajes(_vm, Obra, ign), Obra, CaminhoModelo);

    private void Fechar_Click(object sender, RoutedEventArgs e) => Close();
}
