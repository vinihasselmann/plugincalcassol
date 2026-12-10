using System.Windows;
using System.Windows.Markup;

namespace Cassol.Dimensionamento.Revit.UI.Unificada;

/// <summary>Janela de dimensionamento unificada: contadores gerais, abas L, T, I, R e J, Aplicar grava todas juntas.</summary>
public partial class JanelaDimensionamentoTodas : Window
{
    private readonly VmTodas _vm;

    /// <summary>Nome da obra e caminho do .rvt (fornecidos pelo comando) — memoriais (docs/15).</summary>
    public string Obra { get; set; } = "";
    public string CaminhoModelo { get; set; } = "";

    public JanelaDimensionamentoTodas(VmTodas vm)
    {
        InitializeComponent();
        Language = XmlLanguage.GetLanguage("pt-BR");
        _vm = vm;
        DataContext = vm;
        Manual.EditorManual.Dono = this;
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
        int n = plano.L.Count + plano.T.Count + plano.I.Count + plano.R.Count + plano.J.Count;
        if (n == 0) { MessageBox.Show(this, "Nenhuma linha aprovada marcada para aplicar.", Title); return; }

        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Gravar no modelo {n} marca(s)? (um Ctrl+Z desfaz tudo)\n");
        foreach (var (_, a) in plano.L)
        {
            sb.Append($"• L {a.Marca} ({a.Instancias.Count} peça(s)): TAXA-CA {a.TaxaCA:0} · TAXA-CP {a.TaxaCP:0}");
            if (a.TrocaSecao)
                sb.Append($"\n     seção {a.SecaoAntes} → {a.SecaoDepois}: tipo {a.NomeTipoNovo} " +
                          $"(SEÇÃO-Altura {a.H:0.#}, ASSENTO-Altura {a.AssentoAltura:0.#}, ASSENTO-Largura {a.AssentoLargura:0.#} cm)");
            if (a.Incompativeis.Count > 0) sb.Append($"\n     ⚠ {a.Incompativeis.Count} peça(s) incompatíveis também trocadas");
            sb.AppendLine();
        }
        foreach (var (_, a) in plano.T)
        {
            sb.Append($"• T {a.Marca} ({a.Instancias.Count} peça(s)): TAXA-CA {a.TaxaCA:0} · TAXA-CP {a.TaxaCP:0}");
            if (a.TrocaSecao)
                sb.Append($"\n     seção {a.SecaoAntes} → {a.SecaoDepois}: tipo {a.NomeTipoNovo} " +
                          $"(SEÇÃO-Altura {a.Hp:0.#}, ALMA-Largura {a.Bw:0.#}, MESA SUPERIOR-Altura {a.H3:0.#} cm)");
            sb.AppendLine();
        }
        foreach (var (_, a) in plano.I)
        {
            sb.Append($"• I {a.Marca} ({a.Instancias.Count} peça(s)): TAXA-CA {a.TaxaCA:0} · TAXA-CP {a.TaxaCP:0}");
            if (a.TrocaSecao)
                sb.Append($"\n     seção {a.SecaoAntes} → {a.SecaoDepois} ({a.Forma.ToLowerInvariant()}): tipo {a.NomeTipoNovo} " +
                          $"(SEÇÃO-Altura {a.Hp:0.#}; mesas {a.Bw:0.#}×{a.H1:0.#} / {a.Bs:0.#}×{a.H5:0.#}; alma {a.Ba:0.#}; mísulas {a.H2:0.#}/{a.H4:0.#} cm)");
            sb.AppendLine();
        }
        foreach (var (_, a) in plano.R)
        {
            sb.Append($"• R {a.Marca} ({a.Instancias.Count} peça(s)): TAXA-CA {a.TaxaCA:0} · TAXA-CP {a.TaxaCP:0}");
            if (a.TrocaSecao)
                sb.Append($"\n     seção {a.SecaoAntes} → {a.SecaoDepois}: tipo {a.NomeTipoNovo} (SEÇÃO-Largura {a.Bw:0.#}, SEÇÃO-Altura {a.H:0.#} cm)");
            sb.AppendLine();
        }
        foreach (var (_, a) in plano.J)
        {
            sb.Append($"• J {a.Marca} ({a.Instancias.Count} peça(s)): TAXA-CA {a.TaxaCA:0} · TAXA-CP {a.TaxaCP:0}");
            if (a.TrocaSecao)
                sb.Append($"\n     seção {a.SecaoAntes} → {a.SecaoDepois}: tipo {a.NomeTipoNovo} (SEÇÃO-Largura {a.Bw:0.#}, lados {a.HMenor:0.#}/{a.HMaior:0.#}; " +
                          $"canal topo {a.CanalTopo:0.#}, fundo {a.CanalFundo:0.#}, altura do fundo {a.AlturaFundo:0.#} cm)");
            sb.AppendLine();
        }
        // AM-V3 (docs/22): soluções manuais — as que não passam são gravadas com aviso (AM1)
        var manuais = plano.L.Select(p => ("L " + p.Linha.Rotulo, p.Linha.EhManual, p.Linha.ManualNaoPassa))
            .Concat(plano.T.Select(p => ("T " + p.Linha.Rotulo, p.Linha.EhManual, p.Linha.ManualNaoPassa)))
            .Concat(plano.I.Select(p => ("I " + p.Linha.Rotulo, p.Linha.EhManual, p.Linha.ManualNaoPassa)))
            .Concat(plano.R.Select(p => ("R " + p.Linha.Rotulo, p.Linha.EhManual, p.Linha.ManualNaoPassa)))
            .Concat(plano.J.Select(p => ("J " + p.Linha.Rotulo, p.Linha.EhManual, p.Linha.ManualNaoPassa)))
            .Where(x => x.Item2).ToList();
        bool algumaNaoPassa = manuais.Any(x => x.Item3);
        if (manuais.Count > 0)
        {
            sb.AppendLine($"\nSolução MANUAL (escolhida pelo projetista): {string.Join(", ", manuais.Select(x => x.Item1))}");
            if (algumaNaoPassa)
                sb.AppendLine($"⚠ NÃO PASSA nas verificações e será gravada mesmo assim: {string.Join(", ", manuais.Where(x => x.Item3).Select(x => x.Item1))}");
        }
        if (MessageBox.Show(this, sb.ToString(), Title, MessageBoxButton.YesNo,
                            algumaNaoPassa ? MessageBoxImage.Warning : MessageBoxImage.Question) != MessageBoxResult.Yes) return;

        var r = _vm.Gravar(plano);
        if (!r.Ok)
        {
            MessageBox.Show(this, $"Nada foi gravado (tudo desfeito):\n\n{r.Erro}", Title, MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        var avisos = (r.L?.Avisos ?? Array.Empty<string>()).Concat(r.T?.Avisos ?? Array.Empty<string>())
                     .Concat(r.I?.Avisos ?? Array.Empty<string>()).Concat(r.R?.Avisos ?? Array.Empty<string>()).Concat(r.J?.Avisos ?? Array.Empty<string>()).ToList();
        var logs = new[] { r.L?.Log, r.T?.Log, r.I?.Log, r.R?.Log, r.J?.Log }.Where(l => !string.IsNullOrEmpty(l)).ToList();
        var msg = $"{n} marca(s) gravada(s): {(r.L?.TiposCriados ?? 0) + (r.T?.TiposCriados ?? 0) + (r.I?.TiposCriados ?? 0) + (r.R?.TiposCriados ?? 0) + (r.J?.TiposCriados ?? 0)} tipo(s) criado(s), " +
                  $"{(r.L?.InstanciasTrocadas ?? 0) + (r.T?.InstanciasTrocadas ?? 0) + (r.I?.InstanciasTrocadas ?? 0) + (r.R?.InstanciasTrocadas ?? 0) + (r.J?.InstanciasTrocadas ?? 0)} peça(s) trocada(s) de tipo." +
                  (logs.Count > 0 ? "\n\nLog:\n" + string.Join("\n", logs) : "") +
                  (avisos.Count > 0 ? "\n\nAvisos:\n" + string.Join("\n", avisos.Take(15).Select(x => "• " + x)) +
                                      (avisos.Count > 15 ? $"\n… e mais {avisos.Count - 15} no log" : "") : "");
        MessageBox.Show(this, msg, Title, MessageBoxButton.OK, avisos.Count > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);
    }

    private void Memorial_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.Ocupado) return;
        Memorial.ExportadorMemoriais.Exportar(this, ign => Memorial.MontadorMemoriais.DeVigas(_vm, Obra, ign), Obra, CaminhoModelo);
    }

    private void Entradas_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.Ocupado) return;
        var desfazer = _vm.Instantaneo();
        var j = new JanelaEntradasTodas(_vm) { Owner = this };
        if (j.ShowDialog() != true) desfazer();
    }
}
