using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Cassol.Dimensionamento.Core.Memorial;
using Cassol.Dimensionamento.Core.Persistencia;
using Cassol.Dimensionamento.Core.Pilares;
using Cassol.Dimensionamento.Core.Pilares.Cargas;
using Cassol.Dimensionamento.Core.Pilares.Escrita;
using Cassol.Dimensionamento.Core.Pilares.PCalc;
using Cassol.Dimensionamento.Revit.UI;

namespace Cassol.Dimensionamento.Revit.Pilares;

/// <summary>
/// PI6b — janela "Dimensionar pilares" de um pórtico: todos os pilares do corte (pórtico → P-Calc → seção, como no
/// Diagnóstico), seção MANUAL por pilar (AM-P1/AM6: lista de 10 em 10; o pórtico é recalculado com ela; λ/proporção/teto =
/// aviso — AM7) e "Abrir no P-Calc…" (janela no estilo do P-Calc: verificar, dimensionar, escolher o arranjo — RP9/RP10).
/// As escolhas manuais ficam gravadas no projeto (AM-P2). "Aplicar no modelo…" grava TAXA-CA/seção (PI6c, com confirmação).
/// </summary>
public sealed class JanelaPilares : Window
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
    private const string Auto = "(automática)";
    private readonly PorticoPilares _p;
    private LimitesPilares _limites;
    private readonly ObservableCollection<LinhaPilar> _linhas = new();
    private readonly DataGrid _grade;
    private readonly ComboBox _secManual = new() { MinWidth = 120, Margin = new Thickness(0, 2, 0, 6) };
    private readonly TextBox _detalhe;
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _titSel = new() { FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) };
    private readonly TextBlock _cab = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) };
    private readonly List<Button> _botoes = new();
    private readonly Button _cancelar;
    private CancellationTokenSource? _cts;
    private ResultadoPorticoCassol? _rp;
    private bool _ocupado;

    public IReadOnlyList<LinhaPilar> Linhas => _linhas;

    /// <summary>PI6c: estado dos tipos no modelo (lido na hora de aplicar) e a gravação (transação no Revit).</summary>
    public Func<IReadOnlyDictionary<string, TipoPilarModelo>>? TiposModelo { get; set; }
    public Func<PlanoPilares, ResultadoGravacaoPilares>? Gravador { get; set; }
    /// <summary>PI6d: nome da obra e caminho do .rvt (pasta padrão do memorial).</summary>
    public string Obra { get; set; } = "";
    public string CaminhoModelo { get; set; } = "";
    private bool _gravado;

    public JanelaPilares(PorticoPilares portico, LimitesPilares limites, DocEntradasSalvas salvas, List<string> avisosRestauracao)
    {
        _p = portico; _limites = limites;
        Title = $"Cassol — Dimensionar pilares — {portico.Descricao}";
        Width = 1320; Height = 800; MinWidth = 1000; MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Language = System.Windows.Markup.XmlLanguage.GetLanguage("pt-BR");
        FontSize = 12.5;

        for (int k = 0; k < portico.Leitura.Pilares.Count; k++)
        {
            var l = new LinhaPilar { K = k, Pilar = portico.Leitura.Pilares[k], CargasAuto = portico.Cargas.Rev09[k] };
            string chave = l.Id.ToString(CultureInfo.InvariantCulture);
            if (salvas.Marca(LinhaPilar.GrupoSalvo, chave) is { } o && l.Restaurar(o) is { Length: > 0 } av)
                avisosRestauracao.Add(av);
            if (salvas.Marca(LinhaPilar.GrupoCargas, chave) is { } oc)
            {
                try { l.CargasEditadas = CargasRev09.DeJson(oc); }
                catch (Exception ex) { avisosRestauracao.Add($"{l.Nome}: cargas editadas salvas ilegíveis ({ex.Message}) — usadas as automáticas"); }
            }
            _linhas.Add(l);
        }

        var raiz = new DockPanel { Margin = new Thickness(8) };
        // cabeçalho + barra
        var topo = new StackPanel();
        topo.Children.Add(_cab);
        var barra = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
        barra.Children.Add(Botao("Dimensionar pórtico", async () => await Dimensionar(), negrito: true));
        _cancelar = new Button { Content = "Cancelar", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0), IsEnabled = false };
        _cancelar.Click += (_, _) => _cts?.Cancel();
        barra.Children.Add(_cancelar);
        barra.Children.Add(Botao("Limites…", async () => await Limites()));
        barra.Children.Add(Botao("Aplicar no modelo…", () => { Aplicar(); return Task.CompletedTask; }, negrito: true));
        barra.Children.Add(Botao("Exportar memorial…", async () => await ExportarMemorial()));
        topo.Children.Add(barra);
        DockPanel.SetDock(topo, Dock.Top);
        raiz.Children.Add(topo);

        var rod = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
        var fechar = new Button { Content = "Fechar", Padding = new Thickness(14, 4, 14, 4), IsCancel = true };
        fechar.Click += (_, _) => Close();
        DockPanel.SetDock(fechar, Dock.Right);
        rod.Children.Add(fechar);
        rod.Children.Add(_status);
        DockPanel.SetDock(rod, Dock.Bottom);
        raiz.Children.Add(rod);

        // lado direito: pilar selecionado
        var lado = new StackPanel { Width = 270, Margin = new Thickness(8, 0, 0, 0) };
        lado.Children.Add(_titSel);
        lado.Children.Add(new TextBlock { Text = "Seção manual (b fora × h no plano, de 10 em 10 cm):", TextWrapping = TextWrapping.Wrap });
        _secManual.Items.Add(Auto);
        foreach (var s in OtimizadorPilar.ListaManual(new RegraSecoes())) _secManual.Items.Add(s.Nome);
        lado.Children.Add(_secManual);
        lado.Children.Add(Botao("Aplicar seção e recalcular o pórtico", async () => await AplicarSecao(), largura: true));
        lado.Children.Add(Botao("Abrir no P-Calc…", async () => await AbrirPCalc(), largura: true, negrito: true));
        lado.Children.Add(Botao("Voltar ao automático", async () => await VoltarAuto(), largura: true));
        lado.Children.Add(Botao("Cargas do pilar (REV.09)…", async () => await EditarCargas(), largura: true, negrito: true));
        lado.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray, Margin = new Thickness(0, 10, 0, 0),
            Text = "Seção manual: o pórtico é recalculado com ela e o P-Calc arma nela (λ, proporção e teto da TAXA viram só aviso). " +
                   "No P-Calc dá para escolher outro arranjo (ou outra seção) e \"Usar no pilar\". As escolhas ficam gravadas no projeto. " +
                   "\"Aplicar no modelo…\" grava a TAXA-CA no tipo e, se a seção mudou, troca os pilares do pórtico para o tipo " +
                   "R-{Largura}x{Altura}cm-{marca} (um Ctrl+Z desfaz).",
        });
        DockPanel.SetDock(lado, Dock.Right);
        raiz.Children.Add(lado);

        var centro = new Grid();
        centro.RowDefinitions.Add(new RowDefinition { Height = new GridLength(3, GridUnitType.Star) });
        centro.RowDefinitions.Add(new RowDefinition { Height = new GridLength(6) });
        centro.RowDefinitions.Add(new RowDefinition { Height = new GridLength(2, GridUnitType.Star) });
        _grade = new DataGrid
        {
            ItemsSource = _linhas, AutoGenerateColumns = false, IsReadOnly = true, SelectionMode = DataGridSelectionMode.Single,
            HeadersVisibility = DataGridHeadersVisibility.Column, GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
            HorizontalGridLinesBrush = new SolidColorBrush(Color.FromRgb(0xE6, 0xE8, 0xEB)), Background = Brushes.White,
        };
        void Col(string h, string p, double w = double.NaN)
        {
            var c = new DataGridTextColumn { Header = h, Binding = new Binding(p) };
            if (double.IsFinite(w)) c.Width = w;
            _grade.Columns.Add(c);
        }
        Col("Pilar", nameof(LinhaPilar.Nome), 150); Col("Modelo", nameof(LinhaPilar.Modelo), 70); Col("Seção", nameof(LinhaPilar.Secao), 70);
        Col("Origem", nameof(LinhaPilar.Origem), 140); Col("Cargas", nameof(LinhaPilar.CargasTexto), 135); Col("Fz máx / mín (tf)", nameof(LinhaPilar.FzTexto), 115);
        Col("M base (tf·m)", nameof(LinhaPilar.MBase), 90); Col("Arranjo", nameof(LinhaPilar.Arranjo), 90);
        Col("ρ %", nameof(LinhaPilar.RhoTexto), 55); Col("TAXA-CA", nameof(LinhaPilar.TaxaTexto), 65); Col("FS", nameof(LinhaPilar.FsTexto), 50);
        Col("Status", nameof(LinhaPilar.Status), 80);
        _grade.Columns.Add(new DataGridTextColumn { Header = "Avisos", Binding = new Binding(nameof(LinhaPilar.AvisoCurto)), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        _grade.SelectionChanged += (_, _) => Selecionou();
        _grade.MouseDoubleClick += async (_, _) => await AbrirPCalc();
        centro.Children.Add(_grade);
        var gs = new GridSplitter { Height = 6, HorizontalAlignment = HorizontalAlignment.Stretch, Background = Brushes.Transparent };
        Grid.SetRow(gs, 1); centro.Children.Add(gs);
        _detalhe = new TextBox
        {
            IsReadOnly = true, FontFamily = new FontFamily("Consolas"), FontSize = 11.5, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, TextWrapping = TextWrapping.NoWrap, Padding = new Thickness(6),
        };
        Grid.SetRow(_detalhe, 2); centro.Children.Add(_detalhe);
        raiz.Children.Add(centro);
        Content = raiz;

        Cabecalho(avisosRestauracao);
        Closing += (_, e) => { if (_ocupado) { _cts?.Cancel(); e.Cancel = true; } };
        Loaded += async (_, _) =>
        {
            _grade.SelectedIndex = 0;
            if (_p.Calculavel) await Dimensionar();
            else _status.Text = "Algum pilar sem altura livre — só a leitura (ver avisos).";
        };
    }

    private Button Botao(string t, Func<Task> a, bool negrito = false, bool largura = false)
    {
        var b = new Button { Content = t, Padding = new Thickness(12, 4, 12, 4), Margin = largura ? new Thickness(0, 0, 0, 6) : new Thickness(0, 0, 6, 0) };
        if (negrito) b.FontWeight = FontWeights.SemiBold;
        if (largura) b.HorizontalAlignment = HorizontalAlignment.Stretch;
        b.Click += async (_, _) => await a();
        _botoes.Add(b);
        return b;
    }

    private void Cabecalho(IEnumerable<string>? extra = null)
    {
        var r = _p.Leitura;
        var fach = new List<string>();
        if (r.VentoInicio) fach.Add(r.Pilares[0].Nome);
        if (r.VentoFim && r.Pilares.Count > 1) fach.Add(r.Pilares[^1].Nome);
        var av = _p.Avisos.Concat(r.Avisos).Concat(extra ?? Enumerable.Empty<string>()).ToList();
        _cab.Text = $"{r.Pilares.Count} pilar(es) · limites: {_limites.Texto()} · vento (80 kgf/m², 0,7/0,4, 2 sentidos) só nos de fachada: " +
                    $"{(fach.Count == 0 ? "nenhum" : string.Join(", ", fach))} · cargas = REV.09 montada do modelo (cobertura e lajes pela área, vigas com peso + Vsd; editável em \"Cargas do pilar\")" +
                    (av.Count > 0 ? "\n" + string.Join("\n", av.Take(6).Select(a => "! " + a)) + (av.Count > 6 ? $"\n… e mais {av.Count - 6} (no detalhe)" : "") : "");
    }

    private LinhaPilar? Sel => _grade.SelectedItem as LinhaPilar;

    private void Selecionou()
    {
        if (Sel is not { } l) { _titSel.Text = ""; _detalhe.Text = ""; return; }
        _titSel.Text = $"{l.Nome} — {l.Status}";
        _secManual.SelectedItem = l.SecaoManual?.Nome ?? Auto;
        if (_secManual.SelectedIndex < 0) _secManual.SelectedItem = Auto;
        _detalhe.Text = l.Detalhe(_p, _rp) + (l.K == 0 ? "\n" + string.Join("\n", _p.Avisos.Concat(_p.Leitura.Avisos).Select(a => "! " + a)) : "");
    }

    private void Ocupar(bool sim)
    {
        _ocupado = sim;
        foreach (var b in _botoes) b.IsEnabled = !sim;
        _cancelar.IsEnabled = sim;
        Cursor = sim ? System.Windows.Input.Cursors.Wait : null;
    }

    // ------------------------------------------------------------------ cálculo
    private async Task Dimensionar()
    {
        if (!_p.Calculavel) { _status.Text = "Algum pilar sem altura livre — não dá para montar o pórtico."; return; }
        Ocupar(true);
        _cts = new CancellationTokenSource();
        var tok = _cts.Token;
        var t0 = DateTime.Now;
        var forcadas = _linhas.Select(l => l.SecaoManual).ToList();
        var cargas = _linhas.Select(l => l.CargasEfetivas).ToList();
        var lim = _limites;
        try
        {
            _status.Text = "dimensionando o pórtico…";
            var res = await Task.Run(() => _p.Dimensionar(lim, forcadas, cargas, m => Dispatcher.BeginInvoke(() => _status.Text = m), tok), tok);
            _rp = res.Portico;
            for (int k = 0; k < _linhas.Count; k++)
                _linhas[k].Definir(res.Pilares[k], res.Fz[k], (res.Portico.Pior[k].MTopo, res.Portico.Pior[k].MBase));
            await VerificarManuais(tok);
            int np = _linhas.Count(l => l.Passa);
            _status.Text = $"{np}/{_linhas.Count} pilar(es) passam · {res.Iteracoes} rodada(s) pórtico ↔ seções · {(DateTime.Now - t0).TotalSeconds:0.0} s";
        }
        catch (OperationCanceledException) { _status.Text = "cancelado"; }
        catch (Exception ex)
        {
            foreach (var l in _linhas) l.Definir(null, null, null, $"dimensionamento não feito: {ex.Message}");
            _status.Text = $"falha: {ex.Message}";
        }
        finally
        {
            Ocupar(false);
            _cts.Dispose(); _cts = null;
            Selecionou();
        }
    }

    /// <summary>Arranjos manuais (RP9) verificados com os esforços atuais; descartados se a seção mudou.</summary>
    private async Task VerificarManuais(CancellationToken tok)
    {
        foreach (var l in _linhas)
        {
            l.AvisosManuais.Clear();
            if (l.BarrasManual is null || l.Resultado is null) continue;
            var s = l.SecaoFinal;
            if (s is null || s.Nome != l.BarrasSecao)
            {
                l.AvisosManuais.Add($"arranjo manual (seção {l.BarrasSecao}) descartado: a seção agora é {s?.Nome ?? "—"}");
                l.BarrasManual = null; l.BarrasSecao = null;
                l.Atualizar();
                continue;
            }
            var barras = l.BarrasManual;
            var cfg = l.ConfigManual;
            var esf = l.Resultado.Esforcos;
            double alt = _p.AlturaM(l.K);
            var v = await Task.Run(() => MotorPCalc.Verificar(OtimizadorPilar.DadosPCalc(s, alt, esf, cfg, barras)), tok);
            l.DefinirVerificacao(v);
            if (!l.Passa) l.AvisosManuais.Add("arranjo manual NÃO PASSA nos esforços atuais (FS < 1 ou aviso do P-Calc)");
            if (l.Taxa is double tx && tx > _limites.TaxaCaMax) l.AvisosManuais.Add($"TAXA {tx:0} acima do teto {_limites.TaxaCaMax:0} (manual — só aviso)");
            l.Atualizar();
        }
    }

    private async Task AplicarSecao()
    {
        if (Sel is not { } l) return;
        var nome = _secManual.SelectedItem as string;
        var nova = nome is null || nome == Auto ? null : OtimizadorPilar.ListaManual(new RegraSecoes()).First(s => s.Nome == nome);
        if (nova?.Nome == l.SecaoManual?.Nome) { _status.Text = "seção já aplicada"; return; }
        l.SecaoManual = nova;
        if (l.BarrasSecao != nova?.Nome) { l.BarrasManual = null; l.BarrasSecao = null; l.ConfigManual = null; }
        await Dimensionar();
    }

    private async Task VoltarAuto()
    {
        if (Sel is not { } l || !l.Manual) return;
        bool recalc = l.SecaoManual is not null;
        l.SecaoManual = null; l.BarrasManual = null; l.BarrasSecao = null; l.ConfigManual = null;
        if (recalc) await Dimensionar();
        else { l.DefinirVerificacao(null); l.AvisosManuais.Clear(); l.Atualizar(); Selecionou(); }
    }

    private async Task AbrirPCalc()
    {
        if (_ocupado || Sel is not { } l) return;
        if (l.Resultado is null || l.SecaoFinal is null) { _status.Text = "dimensione o pórtico antes (ou o pilar não arma em nenhuma seção — escolha uma seção manual)."; return; }
        var s = l.SecaoFinal;
        var barras = l.BarrasManual ?? l.Resultado.Final?.Barras ?? l.Resultado.Tentativas.LastOrDefault(t => t.Secao.Nome == s.Nome)?.Barras ?? new();
        double alt = _p.AlturaM(l.K);
        string ctx = $"{l.Nome} · pórtico {_p.Descricao} · Fz máx/mín {l.FzTexto} tf · M topo/base {l.M?.MTopo.ToString("0.00", Br)} / {l.MBase} tf·m " +
                     $"(pior caso do vento) · l = altura livre";
        var j = new JanelaPCalc($"{l.Nome} ({s.Nome})", s.B * 100, s.H * 100, alt * 100, barras, l.Resultado.Esforcos, l.ConfigManual, ctx) { Owner = this };
        if (j.ShowDialog() != true || j.Escolha is not { } e) return;

        int hx = (int)Math.Round(e.Hx), hy = (int)Math.Round(e.Hy);
        if (Math.Abs(hx - e.Hx) > 1e-9 || Math.Abs(hy - e.Hy) > 1e-9) _status.Text = $"seção arredondada para {hx}x{hy} cm";
        var sec = OtimizadorPilar.Secao(hx, hy);
        bool trocou = sec.Nome != s.Nome;
        l.BarrasManual = e.Barras;
        l.BarrasSecao = sec.Nome;
        l.ConfigManual = e.Config;
        if (EsforcosDiferentes(e.Esforcos, l.Resultado.Esforcos))
            l.AvisosManuais.Add("os esforços editados no P-Calc não são usados aqui: o pilar é verificado com os do pórtico");
        if (trocou)
        {
            l.SecaoManual = sec;
            await Dimensionar();
        }
        else
        {
            Ocupar(true);
            try { await VerificarManuais(CancellationToken.None); }
            finally { Ocupar(false); Selecionou(); }
        }
    }

    private static bool EsforcosDiferentes(List<double[]> a, List<double[]> b) =>
        a.Count != b.Count || a.Zip(b).Any(p => p.First.Zip(p.Second).Any(x => Math.Abs(x.First - x.Second) > 1e-9));

    private async Task Limites()
    {
        var padrao = LimitesPilares.Carregar(ConfigPilares.ArquivoPadrao, null);
        var j = new JanelaLimitesPilares(_limites, padrao) { Owner = this };
        if (j.ShowDialog() != true || j.Resultado is null) return;
        try
        {
            if (j.RestaurarPadrao) ConfigPilares.Restaurar();
            else ConfigPilares.Salvar(j.Resultado);
        }
        catch (Exception ex) { MessageBox.Show(this, $"Não foi possível salvar os limites:\n{ex.Message}", Title); return; }
        _limites = ConfigPilares.Carregar();
        Cabecalho();
        await Dimensionar();
    }

    // ------------------------------------------------------------------ PI6c: gravar no modelo
    public static PilarGravar ParaGravar(LinhaPilar l)
    {
        var pm = l.Pilar.Pilar;
        var s = l.SecaoFinal;
        return new PilarGravar
        {
            Id = pm.Id, Nome = l.Nome, Familia = pm.Familia, TipoAtual = pm.Tipo, Marca = pm.Marca,
            LarguraCm = pm.LarguraCm, AlturaCm = pm.AlturaCm, LarguraNoPlano = l.Pilar.LarguraNoPlano,
            CondutorMm = pm.DiametroCondutorCm * 10,
            BFinalCm = s is null ? null : Math.Round(s.B * 100, 2), HFinalCm = s is null ? null : Math.Round(s.H * 100, 2),
            Taxa = l.Taxa, Passa = l.Passa, Manual = l.Manual,
        };
    }

    private void Aplicar()
    {
        if (Gravador is null || TiposModelo is null) return;
        if (_gravado) { MessageBox.Show(this, "Este pórtico já foi gravado. Feche e rode \"Dimensionar pilares\" de novo para outra gravação.", Title); return; }
        if (_linhas.All(l => l.Resultado is null)) { MessageBox.Show(this, "Dimensione o pórtico antes.", Title); return; }
        var plano = PlanoGravacaoPilares.Montar(_linhas.Select(ParaGravar), TiposModelo());
        if (plano.Alteracoes.Count == 0)
        {
            MessageBox.Show(this, "Nada a gravar:\n" + string.Join("\n", plano.Fora), Title);
            return;
        }
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Gravar no modelo {plano.Alteracoes.Count} tipo(s) de pilar? (um Ctrl+Z desfaz tudo)\n");
        foreach (var a in plano.Alteracoes)
        {
            sb.Append($"• {a.Marca} ({a.Instancias.Count} pilar(es): {string.Join(", ", a.Pilares)}): TAXA-CA {a.TaxaCA:0}" +
                      (a.TaxaAntes is double t ? $" (era {t:0})" : "") + (a.TaxaCA != a.TaxaCalculada ? $" — calculada {a.TaxaCalculada:0}" : ""));
            if (a.TrocaSecao) sb.Append($"\n     seção {a.SecaoAntes} → {a.SecaoDepois} (Largura x Altura): tipo {a.TipoDestino}");
            if (a.NaoPassa) sb.Append("\n     ⚠ MANUAL que NÃO PASSA");
            foreach (var av in a.Avisos) sb.Append($"\n     ! {av}");
            sb.AppendLine();
        }
        if (plano.Fora.Count > 0) sb.AppendLine("\nFora da gravação:\n" + string.Join("\n", plano.Fora.Select(x => "• " + x)));
        bool alerta = plano.Alteracoes.Any(a => a.NaoPassa);
        if (MessageBox.Show(this, sb.ToString(), Title, MessageBoxButton.YesNo, alerta ? MessageBoxImage.Warning : MessageBoxImage.Question)
            != MessageBoxResult.Yes) return;

        ResultadoGravacaoPilares r;
        try { r = Gravador(plano); }
        catch (Exception ex) { MessageBox.Show(this, $"Falha ao gravar:\n{ex.Message}", Title, MessageBoxButton.OK, MessageBoxImage.Error); return; }
        if (!r.Ok)
        {
            MessageBox.Show(this, $"Nada foi gravado (tudo desfeito):\n{r.Erro}", Title, MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        _gravado = true;
        _status.Text = $"gravado: {r.Tipos} tipo(s), {r.TiposCriados} criado(s), {r.InstanciasTrocadas} pilar(es) trocado(s) de tipo";
        MessageBox.Show(this, $"Gravado: {r.Tipos} tipo(s) · {r.TiposCriados} tipo(s) criado(s) · {r.InstanciasTrocadas} pilar(es) trocado(s) de tipo." +
                              (r.Log.Length > 0 ? $"\n\nLog: {r.Log}" : "") +
                              (r.Avisos.Count > 0 ? "\n\nAvisos:\n" + string.Join("\n", r.Avisos.Select(x => "• " + x)) : ""), Title);
    }

    // ------------------------------------------------------------------ PI6d: memorial (REV.09 preenchida)
    private async Task ExportarMemorial()
    {
        if (_linhas.All(l => l.Resultado is null && l.SecaoManual is null)) { MessageBox.Show(this, "Dimensione o pórtico antes.", Title); return; }
        var fora = new List<string>();
        var pilares = new List<PilarMemorial>();
        foreach (var l in _linhas)
        {
            if (l.SecaoFinal is not { } s) { fora.Add($"{l.Nome}: sem seção ({l.Status})"); continue; }
            pilares.Add(new PilarMemorial
            {
                Nome = l.Nome, Id = l.Id, Pilar = l.Pilar, Secao = s, Cargas = l.CargasEfetivas, CargasEditadas = l.CargasEditadas is not null,
                MTopo = l.M?.MTopo ?? 0.0, MBase = l.M?.MBase ?? 0.0, Rho = l.Rho, Arranjo = l.Arranjo, AsCm2 = l.AreaAs, Fs = l.Fs,
                Status = l.Status, Origem = l.Origem,
                Avisos = (l.Resultado?.Avisos ?? new()).Concat(l.AvisosManuais).Concat(l.Pilar.Avisos).ToList(),
                Detalhe = l.Detalhe(_p, _rp).Split('\n').Select(x => x.TrimEnd('\r')).Where(x => x.Trim().Length > 0).ToList(),
            });
        }
        if (pilares.Count == 0) { MessageBox.Show(this, "Nenhum pilar com seção para o memorial.", Title); return; }

        string pasta0 = string.IsNullOrEmpty(CaminhoModelo)
            ? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) : System.IO.Path.GetDirectoryName(CaminhoModelo)!;
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Memorial dos pilares (REV.09 preenchida)", Filter = "Planilha Excel (*.xlsx)|*.xlsx",
            InitialDirectory = pasta0, FileName = MemorialPilares.NomeArquivo(_p.Descricao, 1, 1),
        };
        if (dlg.ShowDialog(this) != true) return;

        var info = new InfoPortico(Obra, _p.Descricao, App.Versao, DateTime.Now);
        Cursor = System.Windows.Input.Cursors.Wait;
        IsEnabled = false;
        List<string> gravados;
        List<string> obs;
        try
        {
            (gravados, obs) = await Task.Run(() =>
            {
                var arqs = MemorialPilares.Montar(pilares);
                var nomes = new List<string>();
                string dir = System.IO.Path.GetDirectoryName(dlg.FileName)!, base_ = System.IO.Path.GetFileNameWithoutExtension(dlg.FileName);
                for (int i = 0; i < arqs.Count; i++)
                {
                    string c = arqs.Count == 1 ? dlg.FileName : System.IO.Path.Combine(dir, $"{base_} ({i + 1} de {arqs.Count}).xlsx");
                    System.IO.File.WriteAllBytes(c, MemorialPilares.Gerar(arqs[i], info, arqs.Count));
                    nomes.Add(c);
                }
                return (nomes, arqs.SelectMany(a => a.Observacoes).ToList());
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Falha ao gerar o memorial (arquivo aberto no Excel?):\n{ex.Message}", Title, MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        finally { IsEnabled = true; Cursor = null; }

        var msg = $"Memorial gerado ({pilares.Count} pilar(es)):\n" + string.Join("\n", gravados) +
                  "\n\nAbra no Excel: as fórmulas recalculam ao abrir. Resultado do P-Calc na aba \"Plugin\"." +
                  (fora.Count > 0 ? "\n\nFora do memorial:\n• " + string.Join("\n• ", fora) : "") +
                  (obs.Count > 0 ? "\n\nObservações:\n• " + string.Join("\n• ", obs.Take(10)) : "") + "\n\nAbrir agora?";
        if (MessageBox.Show(this, msg, Title, MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes)
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(gravados[0]) { UseShellExecute = true }); } catch { /* sem Excel */ }
    }

    /// <summary>AM-P2: escolhas manuais e cargas editadas (PI4c) para gravar no projeto (null = remover).</summary>
    public void Coletar(DocEntradasSalvas d)
    {
        foreach (var l in _linhas)
        {
            string chave = l.Id.ToString(CultureInfo.InvariantCulture);
            d.DefinirMarca(LinhaPilar.GrupoSalvo, chave, l.ParaJson());
            d.DefinirMarca(LinhaPilar.GrupoCargas, chave, l.CargasEditadas?.ParaJson());
        }
    }

    /// <summary>PI4c: "Cargas do pilar (REV.09)…" — edita as entradas da REV.09 do pilar e recalcula o pórtico.</summary>
    private async Task EditarCargas()
    {
        if (_ocupado || Sel is not { } l) return;
        var s = l.SecaoFinal ?? l.Pilar.Secao;
        string ctx = $"{l.Nome} · {l.Pilar.Pilar.Familia} : {l.Pilar.Pilar.Tipo} · altura livre {(l.Pilar.AlturaLivreCm ?? 0) / 100:0.00} m · prévia com a seção {s.Nome}. " +
                     "Valores automáticos lidos do modelo (cobertura e lajes pela área de influência; vigas com o Vsd). " +
                     "Editar aqui vale só para este pilar e fica gravado no projeto.";
        var j = new JanelaCargasPilar(l.Nome, l.CargasEfetivas, c => _p.Fz(l.K, c, s), ctx) { Owner = this };
        if (j.ShowDialog() != true) return;
        l.CargasEditadas = j.Resultado;
        l.Atualizar();
        await Dimensionar();
    }
}
