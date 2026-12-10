using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Cassol.Dimensionamento.Core.Pilares;
using Cassol.Dimensionamento.Core.Pilares.PCalc;
using Cassol.Dimensionamento.Revit.UI;

namespace Cassol.Dimensionamento.Revit.Pilares;

/// <summary>Uma linha da tabela "Esforços" (característicos; N de compressão negativo, como no P-Calc).</summary>
public sealed class LinhaEsforcoPCalc : Observavel
{
    private string _n = "", _mxt = "0", _myt = "0", _mxb = "0", _myb = "0";
    public string N { get => _n; set => Definir(ref _n, value); }
    public string MxTopo { get => _mxt; set => Definir(ref _mxt, value); }
    public string MyTopo { get => _myt; set => Definir(ref _myt, value); }
    public string MxBase { get => _mxb; set => Definir(ref _mxb, value); }
    public string MyBase { get => _myb; set => Definir(ref _myb, value); }
}

/// <summary>Uma barra na tabela "Por coordenadas" (cm a partir do canto inferior esquerdo; Ø em mm).</summary>
public sealed class LinhaBarraPCalc : Observavel
{
    private string _x = "", _y = "", _fi = "";
    public string X { get => _x; set => Definir(ref _x, value); }
    public string Y { get => _y; set => Definir(ref _y, value); }
    public string FiMm { get => _fi; set => Definir(ref _fi, value); }
}

/// <summary>Resultado aceito na janela ("Usar no pilar").</summary>
public sealed record EscolhaPCalc(double Hx, double Hy, List<double[]> Barras, ConfigPCalc Config, List<double[]> Esforcos);

/// <summary>
/// PI6b (docs/21, RP10): janela no estilo do P-Calc 1.4 para UM pilar — entradas (Geometria, Materiais, Esforços, Armação,
/// Critérios, 2ª ordem local), "Calcular!" (verificação = MotorPCalc.Verificar, o mesmo cálculo do P-Calc), dimensionamento
/// automático com a escolha da opção (JFrameSelecAs — RP9), e as saídas: seção, esforços ao longo do pilar, resultados (FS),
/// diagramas Mrx × Mry (FCO), N × M (FCN), N, M, 1/r e avisos. Unidades: tf, cm, tf·m (N de compressão negativo).
/// AM-P2: mudar hx/hy aqui e "Usar no pilar" = seção manual (o pórtico é recalculado na janela do pórtico).
/// </summary>
public sealed class JanelaPCalc : Window
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
    private static readonly double[] FisMm = { 10, 12.5, 16, 20, 25, 32, 40 };
    private static readonly Brush[] Cores =
    {
        new SolidColorBrush(Color.FromRgb(0x1F, 0x5F, 0xA8)), new SolidColorBrush(Color.FromRgb(0xC0, 0x39, 0x2B)),
        new SolidColorBrush(Color.FromRgb(0x27, 0x8E, 0x4B)), new SolidColorBrush(Color.FromRgb(0x8E, 0x44, 0xAD)),
    };

    private readonly ConfigPCalc _cfg0;
    private readonly Dictionary<string, TextBox> _c = new();
    private readonly ComboBox _vinc = new(), _calc2 = new(), _metodo = new(), _fluencia = new(), _fiArr = new();
    private readonly CheckBox _limMb = new() { Content = "Limitar M_B ≥ −0,5·M_A (Método Geral)" };
    private readonly CheckBox _limMmin = new() { Content = "Verificar momento mínimo M1d,mín" };
    private readonly CheckBox _limFiEst = new() { Content = "Ø estribo 6,3 / 8 / 10 para Ø25 / 32 / 40" };
    private readonly CheckBox[] _fiDim = FisMm.Select(f => new CheckBox { Content = $"Ø{f.ToString("0.#", Br)}", Margin = new Thickness(0, 0, 8, 2) }).ToArray();
    private readonly ObservableCollection<LinhaEsforcoPCalc> _esf = new();
    private readonly ObservableCollection<LinhaBarraPCalc> _barras = new();
    private readonly TextBlock _propGeo = new() { Foreground = Brushes.DimGray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
    private readonly TextBlock _propAs = new() { Foreground = Brushes.DimGray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 4) };
    private readonly ListBox _opcoes = new() { Height = 150, FontFamily = new FontFamily("Consolas"), FontSize = 11.5 };
    private readonly TextBlock _status = new() { VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
    private readonly TextBox _resultados = Saida(), _avisos = Saida();
    private readonly DesenhoSecaoPilar _secao = new();
    private readonly GraficoXY _gN = new(), _gMx = new(), _gMy = new(), _gMr = new(), _gNMx = new(), _gNMy = new(), _gMc = new();
    private readonly Button _bCalcular, _bDimensionar, _bUsar;
    private DadosPCalc? _ultimo;
    private readonly ObservableCollection<string> _combItens = new();
    private readonly List<ComboBox> _combos = new();
    private int _combSel;
    private bool _sincronizando;

    /// <summary>Seletor "Combinação:" (um por aba de saída, todos sincronizados).</summary>
    private ComboBox NovoComb()
    {
        var c = new ComboBox { MinWidth = 60, ItemsSource = _combItens };
        c.SelectionChanged += (_, _) =>
        {
            if (_sincronizando || c.SelectedIndex < 0) return;
            _combSel = c.SelectedIndex;
            _sincronizando = true;
            foreach (var o in _combos) o.SelectedIndex = _combSel;
            _sincronizando = false;
            Desenhar();
        };
        _combos.Add(c);
        return c;
    }
    private OpcaoArmacao[]? _ultimasOpcoes;

    public EscolhaPCalc? Escolha { get; private set; }

    private static TextBox Saida() => new()
    {
        IsReadOnly = true, FontFamily = new FontFamily("Consolas"), FontSize = 11.5, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, TextWrapping = TextWrapping.NoWrap, Padding = new Thickness(6),
    };

    private static string T(double v, string f = "0.###") => v.ToString(f, Br);

    public JanelaPCalc(string titulo, double hx, double hy, double lCm, IEnumerable<double[]> barras, IEnumerable<double[]> esforcos,
                       ConfigPCalc? config, string contexto)
    {
        _cfg0 = config?.Clonar() ?? ConfigPCalc.PadraoCassol();
        Title = $"P-Calc (Cassol) — {titulo}";
        Width = 1280; Height = 820; MinWidth = 1000; MinHeight = 640;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Language = System.Windows.Markup.XmlLanguage.GetLanguage("pt-BR");
        FontSize = 12.5;

        _bCalcular = Botao("Calcular!", async () => await Calcular(), negrito: true);
        _bDimensionar = Botao("Dimensionar (automático)…", async () => await Dimensionar());
        _bUsar = Botao("Usar no pilar", Usar, negrito: true);

        var raiz = new DockPanel { Margin = new Thickness(8) };
        // barra de ferramentas
        var barra = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
        barra.Children.Add(_bCalcular);
        barra.Children.Add(_bDimensionar);
        barra.Children.Add(new TextBlock { Text = contexto, Foreground = Brushes.DimGray, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), TextWrapping = TextWrapping.Wrap, MaxWidth = 900 });
        DockPanel.SetDock(barra, Dock.Top);
        raiz.Children.Add(barra);
        // rodapé
        var rod = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
        var bts = new StackPanel { Orientation = Orientation.Horizontal };
        bts.Children.Add(_bUsar);
        bts.Children.Add(Botao("Fechar", () => { DialogResult = false; }));
        DockPanel.SetDock(bts, Dock.Right);
        rod.Children.Add(bts);
        rod.Children.Add(_status);
        DockPanel.SetDock(rod, Dock.Bottom);
        raiz.Children.Add(rod);

        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(460) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
        g.ColumnDefinitions.Add(new ColumnDefinition());
        var entradas = new TabControl();
        entradas.Items.Add(new TabItem { Header = "Geometria", Content = Rolar(AbaGeometria(hx, hy, lCm)) });
        entradas.Items.Add(new TabItem { Header = "Materiais", Content = Rolar(AbaMateriais()) });
        entradas.Items.Add(new TabItem { Header = "Esforços", Content = AbaEsforcos(esforcos) });
        entradas.Items.Add(new TabItem { Header = "Armação", Content = AbaArmacao(barras) });
        entradas.Items.Add(new TabItem { Header = "Critérios", Content = Rolar(AbaCriterios()) });
        entradas.Items.Add(new TabItem { Header = "2ª Ordem local", Content = Rolar(Aba2Ordem()) });
        g.Children.Add(entradas);
        var gs = new GridSplitter { Width = 6, HorizontalAlignment = HorizontalAlignment.Stretch, Background = Brushes.Transparent };
        Grid.SetColumn(gs, 1); g.Children.Add(gs);
        var saidas = new TabControl();
        saidas.Items.Add(new TabItem { Header = "Seção Transversal", Content = _secao });
        saidas.Items.Add(new TabItem { Header = "Esforços", Content = AbaSaidaEsforcos() });
        saidas.Items.Add(new TabItem { Header = "Resultados", Content = _resultados });
        saidas.Items.Add(new TabItem { Header = "N, Mx, My (FCO)", Content = ComComb(_gMr) });
        saidas.Items.Add(new TabItem { Header = "N, Mx (FCN)", Content = _gNMx });
        saidas.Items.Add(new TabItem { Header = "N, My (FCN)", Content = _gNMy });
        saidas.Items.Add(new TabItem { Header = "N, M, 1/r", Content = ComComb(_gMc) });
        saidas.Items.Add(new TabItem { Header = "Avisos", Content = _avisos });
        Grid.SetColumn(saidas, 2); g.Children.Add(saidas);
        raiz.Children.Add(g);
        Content = raiz;

        AtualizarGeo();
        AtualizarSecao();
        Loaded += async (_, _) => { if (_barras.Count > 0) await Calcular(); else _status.Text = "Sem armadura: use Armação → Gerar arranjo, ou Dimensionar (automático)."; };
    }

    // ------------------------------------------------------------------ montagem das abas
    private static ScrollViewer Rolar(UIElement e) => new() { Content = e, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(8) };

    private Button Botao(string t, Action a, bool negrito = false)
    {
        var b = new Button { Content = t, Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0), MinWidth = 90 };
        if (negrito) b.FontWeight = FontWeights.SemiBold;
        b.Click += (_, _) => a();
        return b;
    }

    private Grid NovaGrade()
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(190) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        return g;
    }

    private TextBox Campo(Grid g, string chave, string rotulo, double valor, string unidade, string fmt = "0.####")
    {
        int r = g.RowDefinitions.Count;
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var l = new TextBlock { Text = rotulo, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 2, 6, 2), TextWrapping = TextWrapping.Wrap };
        var t = new TextBox { Text = valor.ToString(fmt, Br), Margin = new Thickness(0, 2, 6, 2), Padding = new Thickness(2) };
        var u = new TextBlock { Text = unidade, VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.DimGray };
        Grid.SetRow(l, r); Grid.SetRow(t, r); Grid.SetRow(u, r);
        Grid.SetColumn(t, 1); Grid.SetColumn(u, 2);
        g.Children.Add(l); g.Children.Add(t); g.Children.Add(u);
        _c[chave] = t;
        return t;
    }

    private static void Linha(Grid g, string rotulo, UIElement e)
    {
        int r = g.RowDefinitions.Count;
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var l = new TextBlock { Text = rotulo, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 2, 6, 2), TextWrapping = TextWrapping.Wrap };
        Grid.SetRow(l, r); Grid.SetRow(e, r); Grid.SetColumn(e, 1); Grid.SetColumnSpan(e, 2);
        g.Children.Add(l); g.Children.Add(e);
    }

    private static TextBlock Titulo(string t) => new() { Text = t, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 4) };

    private UIElement AbaGeometria(double hx, double hy, double lCm)
    {
        var p = new StackPanel();
        p.Children.Add(Titulo("Seção retangular"));
        var g = NovaGrade();
        Campo(g, "hx", "hx (fora do plano do pórtico)", hx, "cm").TextChanged += (_, _) => { AtualizarGeo(); AtualizarSecao(); };
        Campo(g, "hy", "hy (no plano do pórtico)", hy, "cm").TextChanged += (_, _) => { AtualizarGeo(); AtualizarSecao(); };
        foreach (var s in new[] { "Única seção (sem 2ª ordem)", "Pilar biapoiado", "Pilar em balanço" }) _vinc.Items.Add(s);
        _vinc.SelectedIndex = 1;
        _vinc.SelectionChanged += (_, _) => AtualizarGeo();
        Linha(g, "Vinculação", _vinc);
        Campo(g, "l", "Comprimento l (altura livre)", lCm, "cm").TextChanged += (_, _) => AtualizarGeo();
        p.Children.Add(g);
        p.Children.Add(_propGeo);
        p.Children.Add(new TextBlock
        {
            Text = "Mx usa hy (momento no plano do pórtico); My usa hx (My = 10 % de Mx — RP2). Alterar hx/hy e clicar " +
                   "\"Usar no pilar\" = seção MANUAL: o pórtico é recalculado com ela (AM-P1).",
            TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray, Margin = new Thickness(0, 10, 0, 0),
        });
        return p;
    }

    private UIElement AbaMateriais()
    {
        var p = new StackPanel();
        p.Children.Add(Titulo("Concreto"));
        var g = NovaGrade();
        Campo(g, "fck", "fck", _cfg0.Fck * 100, "MPa");
        Campo(g, "gc", "γc", _cfg0.GamaC, "");
        p.Children.Add(g);
        p.Children.Add(new TextBlock { Text = "Diagrama parábola-retângulo (NBR 6118).", Foreground = Brushes.DimGray });
        p.Children.Add(Titulo("Aço"));
        var g2 = NovaGrade();
        Campo(g2, "fyk", "fyk", _cfg0.Fyk * 100, "MPa");
        Campo(g2, "es", "Es", _cfg0.ModEs / 10, "GPa");
        Campo(g2, "gs", "γs", _cfg0.GamaS, "");
        p.Children.Add(g2);
        p.Children.Add(Titulo("Ações"));
        var g3 = NovaGrade();
        Campo(g3, "gf", "γf", _cfg0.GamaF, "");
        Campo(g3, "gf3", "γf3", _cfg0.GamaF3, "");
        p.Children.Add(g3);
        return p;
    }

    private UIElement AbaEsforcos(IEnumerable<double[]> esforcos)
    {
        foreach (var e in esforcos)
            _esf.Add(new LinhaEsforcoPCalc { N = T(e[0], "0.##"), MxTopo = T(e[1], "0.##"), MyTopo = T(e[2], "0.##"), MxBase = T(e[3], "0.##"), MyBase = T(e[4], "0.##") });
        var dg = new DataGrid
        {
            ItemsSource = _esf, AutoGenerateColumns = false, CanUserAddRows = true, CanUserDeleteRows = true, HeadersVisibility = DataGridHeadersVisibility.All,
            Margin = new Thickness(0, 4, 0, 4),
        };
        foreach (var (h, p) in new[] { ("N (tf)", "N"), ("Mx topo", "MxTopo"), ("My topo", "MyTopo"), ("Mx base", "MxBase"), ("My base", "MyBase") })
            dg.Columns.Add(new DataGridTextColumn { Header = h, Binding = new System.Windows.Data.Binding(p) { UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.LostFocus }, Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        var d = new DockPanel { Margin = new Thickness(8) };
        var txt = new TextBlock
        {
            Text = "Uma linha por combinação — valores CARACTERÍSTICOS (o cálculo multiplica por γf). N em tf, compressão NEGATIVA; " +
                   "momentos em tf·m. Do plugin: Fz máx e Fz mín da REV.09/cargas, M do pórtico (pior caso do vento).",
            TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray,
        };
        DockPanel.SetDock(txt, Dock.Top);
        d.Children.Add(txt);
        d.Children.Add(dg);
        return d;
    }

    private UIElement AbaArmacao(IEnumerable<double[]> barras)
    {
        var lista = barras.ToList();
        foreach (var b in lista) _barras.Add(new LinhaBarraPCalc { X = T(b[0], "0.###"), Y = T(b[1], "0.###"), FiMm = T(b[3] * 10, "0.#") });
        var p = new DockPanel { Margin = new Thickness(8) };
        var topo = new StackPanel();
        topo.Children.Add(Titulo("Por nº de barras (barras de canto incluídas)"));
        var g = NovaGrade();
        int nx = 2, ny = 2; double fi = lista.Count > 0 ? lista[0][3] * 10 : 16, dl = lista.Count > 0 ? lista.Min(b => b[0]) : 4;
        if (lista.Count > 0)
        {
            nx = lista.Count(b => Math.Abs(b[1] - lista.Min(c => c[1])) < 1e-6);
            ny = lista.Count(b => Math.Abs(b[0] - lista.Min(c => c[0])) < 1e-6);
        }
        Campo(g, "nx", "Barras no lado x (hx)", nx, "", "0");
        Campo(g, "ny", "Barras no lado y (hy)", ny, "", "0");
        foreach (var f in FisMm) _fiArr.Items.Add(f.ToString("0.#", Br));
        _fiArr.SelectedItem = fi.ToString("0.#", Br);
        if (_fiArr.SelectedIndex < 0) _fiArr.SelectedIndex = 2;
        Linha(g, "Ø (mm)", _fiArr);
        Campo(g, "dl", "d′ (face → eixo da barra)", dl, "cm");
        topo.Children.Add(g);
        var bts = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        bts.Children.Add(Botao("Gerar arranjo", GerarArranjo));
        bts.Children.Add(Botao("Apagar armaduras", () => { _barras.Clear(); AtualizarSecao(); }));
        topo.Children.Add(bts);
        topo.Children.Add(_propAs);
        topo.Children.Add(Titulo("Dimensionamento automático — escolha uma opção de armação"));
        topo.Children.Add(_opcoes);
        var bo = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
        bo.Children.Add(Botao("Usar a opção selecionada", UsarOpcao));
        topo.Children.Add(bo);
        topo.Children.Add(Titulo("Por coordenadas (cm a partir do canto inferior esquerdo)"));
        DockPanel.SetDock(topo, Dock.Top);
        p.Children.Add(topo);
        var dg = new DataGrid { ItemsSource = _barras, AutoGenerateColumns = false, CanUserAddRows = true, CanUserDeleteRows = true, MinHeight = 120 };
        foreach (var (h, pr) in new[] { ("x (cm)", "X"), ("y (cm)", "Y"), ("Ø (mm)", "FiMm") })
            dg.Columns.Add(new DataGridTextColumn { Header = h, Binding = new System.Windows.Data.Binding(pr), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        dg.CellEditEnding += (_, _) => Dispatcher.BeginInvoke(new Action(AtualizarSecao), System.Windows.Threading.DispatcherPriority.Background);
        p.Children.Add(dg);
        return p;
    }

    private UIElement AbaCriterios()
    {
        var p = new StackPanel();
        p.Children.Add(Titulo("Linha neutra e discretização"));
        var g = NovaGrade();
        Campo(g, "tolIt", "Máx. iterações", _cfg0.TolIt, "", "0");
        Campo(g, "tolN", "Tolerância ΣN", _cfg0.TolSomaN, "tf");
        Campo(g, "tolLn", "Tolerância de x (relativa)", _cfg0.TolVarLn, "");
        Campo(g, "nSecao", "Nº de elementos da seção", _cfg0.NSecao, "≤ 4000", "0");
        Campo(g, "nMr", "Pontos da curva Mr", _cfg0.NGraficoMr, "≤ 400", "0");
        Campo(g, "nMc", "Pontos da curva N, M, 1/r", _cfg0.NGraficoMomCruv, "≤ 100", "0");
        p.Children.Add(g);
        p.Children.Add(Titulo("Fluência e momentos"));
        var g2 = NovaGrade();
        foreach (var s in new[] { "Sempre", "Só se λmáx > 90", "Nunca" }) _fluencia.Items.Add(s);
        _fluencia.SelectedIndex = Math.Clamp(_cfg0.ConsiderarFluencia - 1, 0, 2);
        Linha(g2, "Considerar a fluência", _fluencia);
        Campo(g2, "coefF", "Coeficiente de fluência φ", _cfg0.CoefF, "");
        p.Children.Add(g2);
        _limMb.IsChecked = _cfg0.LimMb; _limMmin.IsChecked = _cfg0.LimMomentoMin; _limFiEst.IsChecked = _cfg0.LimFiEst;
        p.Children.Add(_limMb);
        p.Children.Add(_limMmin);
        p.Children.Add(Titulo("Armadura"));
        var g3 = NovaGrade();
        Campo(g3, "rhoMin", "Taxa mínima ρmín", _cfg0.TaxaAs[0] * 100, "% Ac");
        Campo(g3, "rhoMax", "Taxa máxima ρmáx", _cfg0.TaxaAs[1] * 100, "% Ac");
        Campo(g3, "cob", "Cobrimento", _cfg0.Cobrimento, "cm");
        Campo(g3, "espMin", "Espaçamento livre mínimo", _cfg0.EspMin, "cm");
        Campo(g3, "fiEst", "Ø do estribo", _cfg0.FiEst * 10, "mm");
        Campo(g3, "custoAs", "Custo do aço", _cfg0.CustoAs, "R$/kg");
        Campo(g3, "custoArm", "Custo da armação", _cfg0.CustoArm, "R$/barra");
        p.Children.Add(g3);
        p.Children.Add(_limFiEst);
        p.Children.Add(new TextBlock { Text = "Ø permitidos no dimensionamento automático:", Margin = new Thickness(0, 6, 0, 2) });
        var wp = new WrapPanel();
        for (int i = 0; i < _fiDim.Length; i++) { _fiDim[i].IsChecked = _cfg0.FiDim[i]; wp.Children.Add(_fiDim[i]); }
        p.Children.Add(wp);
        return p;
    }

    private UIElement Aba2Ordem()
    {
        var p = new StackPanel();
        p.Children.Add(Titulo("Quando calcular"));
        foreach (var s in new[] { "Sempre", "Só se λ ≥ λ1", "Não calcular" }) _calc2.Items.Add(s);
        _calc2.SelectedIndex = Math.Clamp(_cfg0.Calcular2ord - 1, 0, 2);
        p.Children.Add(_calc2);
        p.Children.Add(Titulo("Método"));
        foreach (var s in new[]
                 {
                     "1 — Pilar-Padrão com curvatura aproximada", "2 — Pilar-Padrão com rigidez κ aproximada",
                     "3 — Pilar-Padrão acoplado com diagrama N, M, 1/r", "4 — Método Geral acoplado com diagrama N, M, 1/r",
                     "5 — Método Geral acoplado com diagrama N, Mx, My, 1/r",
                 }) _metodo.Items.Add(s);
        _metodo.SelectedIndex = Math.Clamp(_cfg0.MetodoSegOrd - 1, 0, 4);
        p.Children.Add(_metodo);
        p.Children.Add(new TextBlock
        {
            Text = "Padrão da Cassol (projeto P1): sempre, método 1. Os métodos 4 e 5 levam mais tempo (11 pontos, iteração da elástica).",
            TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray, Margin = new Thickness(0, 8, 0, 0),
        });
        return p;
    }

    private UIElement AbaSaidaEsforcos()
    {
        var d = new DockPanel();
        var topo = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
        topo.Children.Add(new TextBlock { Text = "Combinação:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
        topo.Children.Add(NovoComb());
        DockPanel.SetDock(topo, Dock.Top);
        d.Children.Add(topo);
        var g = new UniformGrid3(_gN, _gMx, _gMy);
        d.Children.Add(g);
        return d;
    }

    private UIElement ComComb(UIElement grafico)
    {
        var d = new DockPanel();
        var topo = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
        topo.Children.Add(new TextBlock { Text = "Combinação:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
        topo.Children.Add(NovoComb());
        DockPanel.SetDock(topo, Dock.Top);
        d.Children.Add(topo);
        d.Children.Add(grafico);
        return d;
    }

    /// <summary>Três painéis lado a lado (Nsd, Msd,x, Msd,y — como o painel "Esforços" do P-Calc).</summary>
    private sealed class UniformGrid3 : Grid
    {
        public UniformGrid3(params UIElement[] e)
        {
            for (int i = 0; i < e.Length; i++)
            {
                ColumnDefinitions.Add(new ColumnDefinition());
                SetColumn(e[i], i);
                Children.Add(e[i]);
            }
        }
    }

    // ------------------------------------------------------------------ leitura das entradas
    private double V(string chave) => Num.Ler(_c[chave].Text);

    private void AtualizarGeo()
    {
        double hx = V("hx"), hy = V("hy"), l = V("l");
        if (!(hx > 0 && hy > 0) || (_vinc.SelectedIndex != 0 && !(l > 0))) { _propGeo.Text = "dimensões inválidas"; return; }
        var s = SecaoPCalc.Retangular(hx, hy, _vinc.SelectedIndex, double.IsFinite(l) ? l : 0);
        _propGeo.Text = $"Ac = {T(s.AreaAc, "0.##")} cm² · Ix = {T(s.Ix, "#,0")} cm⁴ · Iy = {T(s.Iy, "#,0")} cm⁴\n" +
                        $"λx = {s.LambdaX} · λy = {s.LambdaY} · λmáx = {s.LambdaMax}" + (s.LambdaMax > 140 ? "  ⚠ acima de 140 (RP16)" : "");
    }

    private (List<double[]>? Barras, string Erro) LerBarras()
    {
        var b = new List<double[]>();
        foreach (var l in _barras)
        {
            if (string.IsNullOrWhiteSpace(l.X) && string.IsNullOrWhiteSpace(l.Y) && string.IsNullOrWhiteSpace(l.FiMm)) continue;
            double x = Num.Ler(l.X), y = Num.Ler(l.Y), fi = Num.Ler(l.FiMm);
            if (!double.IsFinite(x) || !double.IsFinite(y) || !(fi > 0)) return (null, $"barra inválida ({l.X}; {l.Y}; Ø {l.FiMm})");
            double f = fi / 10;
            b.Add(new[] { x, y, Math.PI * f * f / 4, f });
        }
        return (b, "");
    }

    private void AtualizarSecao()
    {
        double hx = V("hx"), hy = V("hy");
        var (b, _) = LerBarras();
        b ??= new();
        double area = b.Sum(x => x[2]);
        double rho = hx > 0 && hy > 0 ? area / (hx * hy) : double.NaN;
        string leg = b.Count == 0 ? "sem armadura" : $"{b.Count} barras · As = {T(area, "0.00")} cm² · ρ = {T(rho * 100, "0.00")} %";
        _propAs.Text = b.Count == 0 ? "" : leg + $" · TAXA-CA = {T(LevantamentoPilar.TaxaCA(rho), "0")} kg/m³";
        _secao.Definir(double.IsFinite(hx) ? hx : 0, double.IsFinite(hy) ? hy : 0, b, leg);
    }

    private void GerarArranjo()
    {
        int nx = (int)V("nx"), ny = (int)V("ny");
        double dl = V("dl"), fi = Num.Ler(_fiArr.SelectedItem as string) / 10, hx = V("hx"), hy = V("hy");
        if (nx < 2 || ny < 2 || !(dl > 0) || !(fi > 0) || !(hx > 2 * dl) || !(hy > 2 * dl)) { _status.Text = "arranjo inválido (nx, ny ≥ 2; d′ > 0)"; return; }
        var s = SecaoPCalc.Retangular(hx, hy, 1, 100);
        _barras.Clear();
        foreach (var b in s.ArmacaoTela(nx, ny, dl, fi))
            _barras.Add(new LinhaBarraPCalc { X = T(b[0], "0.###"), Y = T(b[1], "0.###"), FiMm = T(b[3] * 10, "0.#") });
        AtualizarSecao();
        _status.Text = "Arranjo gerado — clique Calcular!";
    }

    private (DadosPCalc? D, string Erro) Montar(bool comBarras)
    {
        double hx = V("hx"), hy = V("hy"), l = V("l");
        if (!(hx > 0 && hy > 0)) return (null, "Geometria: hx e hy devem ser > 0");
        if (_vinc.SelectedIndex != 0 && !(l > 0)) return (null, "Geometria: comprimento l inválido");
        var c = _cfg0.Clonar();
        try
        {
            double P(string k, string nome)
            {
                double v = V(k);
                if (!double.IsFinite(v)) throw new FormatException(nome);
                return v;
            }
            c.Fck = P("fck", "fck") / 100; c.GamaC = P("gc", "γc"); c.Fyk = P("fyk", "fyk") / 100; c.ModEs = P("es", "Es") * 10;
            c.GamaS = P("gs", "γs"); c.GamaF = P("gf", "γf"); c.GamaF3 = P("gf3", "γf3");
            c.TolIt = (int)P("tolIt", "iterações"); c.TolSomaN = P("tolN", "tolerância ΣN"); c.TolVarLn = P("tolLn", "tolerância x");
            c.NSecao = (int)P("nSecao", "elementos"); c.NGraficoMr = (int)P("nMr", "pontos Mr"); c.NGraficoMomCruv = (int)P("nMc", "pontos 1/r");
            c.ConsiderarFluencia = _fluencia.SelectedIndex + 1; c.CoefF = P("coefF", "φ");
            c.LimMb = _limMb.IsChecked == true; c.LimMomentoMin = _limMmin.IsChecked == true; c.LimFiEst = _limFiEst.IsChecked == true;
            c.TaxaAs = new[] { P("rhoMin", "ρmín") / 100, P("rhoMax", "ρmáx") / 100 };
            c.Cobrimento = P("cob", "cobrimento"); c.EspMin = P("espMin", "espaçamento"); c.FiEst = P("fiEst", "Ø estribo") / 10;
            c.CustoAs = P("custoAs", "custo do aço"); c.CustoArm = P("custoArm", "custo da armação");
            c.FiDim = _fiDim.Select(x => x.IsChecked == true).ToArray();
            c.Calcular2ord = _calc2.SelectedIndex + 1; c.MetodoSegOrd = _metodo.SelectedIndex + 1;
        }
        catch (FormatException ex) { return (null, $"valor inválido: {ex.Message}"); }
        if (c.NSecao is < 10 or > 4000 || c.NGraficoMr is < 8 or > 400 || c.NGraficoMomCruv is < 5 or > 100)
            return (null, "Critérios: discretização/pontos fora dos limites do P-Calc");
        var esf = new List<double[]>();
        foreach (var e in _esf)
        {
            if (string.IsNullOrWhiteSpace(e.N)) continue;
            var v = new[] { Num.Ler(e.N), Num.LerOuZero(e.MxTopo), Num.LerOuZero(e.MyTopo), Num.LerOuZero(e.MxBase), Num.LerOuZero(e.MyBase) };
            if (v.Any(x => !double.IsFinite(x))) return (null, "Esforços: valor inválido");
            esf.Add(v);
        }
        if (esf.Count == 0) return (null, "Esforços: nenhuma combinação");
        List<double[]> barras = new();
        if (comBarras)
        {
            var (b, erro) = LerBarras();
            if (b is null) return (null, "Armação: " + erro);
            if (b.Count == 0) return (null, "Armação: sem barras — gere um arranjo ou use Dimensionar (automático)");
            barras = b;
        }
        var sec = SecaoPCalc.Retangular(hx, hy, _vinc.SelectedIndex, _vinc.SelectedIndex == 0 ? 0 : l);
        return (new DadosPCalc(c, sec, barras, esf), "");
    }

    private void Ocupado(bool sim, string texto = "")
    {
        _bCalcular.IsEnabled = _bDimensionar.IsEnabled = _bUsar.IsEnabled = !sim;
        Cursor = sim ? System.Windows.Input.Cursors.Wait : null;
        if (texto.Length > 0) _status.Text = texto;
    }

    // ------------------------------------------------------------------ ações
    private async Task Calcular()
    {
        var (d, erro) = Montar(true);
        if (d is null) { _status.Text = erro; return; }
        Ocupado(true, "calculando…");
        var t0 = DateTime.Now;
        try
        {
            var r = await Task.Run(() => MotorPCalc.Verificar(d));
            _ultimo = r;
            _sincronizando = true;
            _combItens.Clear();
            for (int i = 0; i < r.Esforcos.Count; i++) _combItens.Add((i + 1).ToString(Br));
            _combSel = Math.Clamp(_combSel, 0, r.Esforcos.Count - 1);
            foreach (var o in _combos) o.SelectedIndex = _combSel;
            _sincronizando = false;
            Desenhar();
            bool passa = Passa(r);
            _status.Text = $"{(passa ? "PASSA" : "NÃO PASSA")} — FS mín = {T(r.Resultados.FsMin, "0.00")} (combinação {r.Resultados.CombFsMin + 1}) · " +
                           $"{(DateTime.Now - t0).TotalSeconds:0.0} s";
            _status.Foreground = passa ? Brushes.DarkGreen : Brushes.DarkRed;
        }
        catch (Exception ex) { _status.Text = $"falha no cálculo: {ex.Message}"; _status.Foreground = Brushes.DarkRed; }
        finally { Ocupado(false); }
    }

    private static bool Passa(DadosPCalc r) =>
        r.Resultados.FsMin >= 1.0 && Enumerable.Range(0, r.Esforcos.Count)
            .All(i => string.IsNullOrEmpty(r.Erros.Nrd[i]) && string.IsNullOrEmpty(r.Erros.Ord2[i]) && string.IsNullOrEmpty(r.Erros.Ord2MMin[i]));

    private async Task Dimensionar()
    {
        var (d, erro) = Montar(false);
        if (d is null) { _status.Text = erro; return; }
        Ocupado(true, "dimensionando (todos os Ø permitidos)…");
        try
        {
            var r = await Task.Run(() => MotorPCalc.Dimensionar(d));
            _ultimasOpcoes = r.Resultados.ResultadoAs;
            _opcoes.Items.Clear();
            for (int i = 0; i < 7; i++)
            {
                var o = _ultimasOpcoes![i];
                if (!d.Config.FiDim[i]) continue;
                string s = o.Barras is null
                    ? $"Ø{T(FisMm[i], "0.#"),-5} —  {o.Obs}"
                    : $"Ø{T(FisMm[i], "0.#"),-5}{o.Barras.Count,3} ({o.NLadoX}×{o.NLadoY}) As {T(o.AreaAs, "0.00"),6} " +
                      $"ρ {T(o.AreaAs / d.Secao.AreaAc * 100, "0.00")}% TX {T(LevantamentoPilar.TaxaCA(o.AreaAs / d.Secao.AreaAc), "0")}" +
                      (i == r.Resultados.ICustoMin ? " ← menor custo" : "") + (string.IsNullOrEmpty(o.Obs) ? "" : $" {o.Obs}");
                _opcoes.Items.Add(new ListBoxItem { Content = s, Tag = i, IsEnabled = o.Barras is not null });
                if (i == r.Resultados.ICustoMin) _opcoes.SelectedIndex = _opcoes.Items.Count - 1;
            }
            _status.Text = r.Resultados.ICustoMin >= 0 && _ultimasOpcoes[r.Resultados.ICustoMin].Barras is not null
                ? "Escolha uma opção de armação (aba Armação) e clique \"Usar a opção selecionada\"."
                : "Nenhum Ø arma esta seção.";
            _status.Foreground = Brushes.Black;
        }
        catch (Exception ex) { _status.Text = $"falha no dimensionamento: {ex.Message}"; }
        finally { Ocupado(false); }
    }

    private async void UsarOpcao()
    {
        if (_opcoes.SelectedItem is not ListBoxItem { Tag: int i } || _ultimasOpcoes?[i].Barras is not { } b) { _status.Text = "selecione uma opção que arma"; return; }
        var o = _ultimasOpcoes[i];
        _barras.Clear();
        foreach (var x in b) _barras.Add(new LinhaBarraPCalc { X = T(x[0], "0.###"), Y = T(x[1], "0.###"), FiMm = T(x[3] * 10, "0.#") });
        if (o.NLadoX is int nx) _c["nx"].Text = nx.ToString(Br);
        if (o.NLadoY is int ny) _c["ny"].Text = ny.ToString(Br);
        if (o.Dl is double dl) _c["dl"].Text = T(dl, "0.###");
        _fiArr.SelectedItem = T(FisMm[i], "0.#");
        AtualizarSecao();
        await Calcular();
    }

    private void Usar()
    {
        var (d, erro) = Montar(true);
        if (d is null) { _status.Text = erro; return; }
        Escolha = new EscolhaPCalc(d.Secao.Hx, d.Secao.Hy, d.Barras, d.Config, d.Esforcos);
        DialogResult = true;
    }

    // ------------------------------------------------------------------ saídas
    private void Desenhar()
    {
        var d = _ultimo;
        if (d is null) return;
        var r = d.Resultados;
        int c = Math.Clamp(_combSel, 0, d.Esforcos.Count - 1);
        AtualizarSecao();

        // esforços ao longo do pilar (z em m; base = 0)
        double l = d.Secao.L / 100.0;
        List<Point> AoLongo(double[]? m)
        {
            if (m is null) return new();
            if (m.Length == 1) return new() { new(m[0], 0), new(m[0], Math.Max(l, 1)) };
            return m.Select((v, j) => new Point(v, l * j / (m.Length - 1))).ToList();
        }
        double nsd = r.Nsd.Count > c ? r.Nsd[c] : double.NaN;
        _gN.Definir("Nsd", "N (tf)", "z (m)", new[] { new Serie("", new[] { new Point(nsd, 0), new Point(nsd, Math.Max(l, 1)) }, Cores[0], Espessura: 2) });
        _gMx.Definir("Msd,x", "M (tf·m)", "z (m)", new[]
        {
            new Serie("1ª ordem", AoLongo(r.Msxd.ElementAtOrDefault(c)), Cores[2], Tracejada: true),
            new Serie("2ª ordem", AoLongo(r.Msxd2.ElementAtOrDefault(c)), Cores[1], Espessura: 2),
        });
        _gMy.Definir("Msd,y", "M (tf·m)", "z (m)", new[]
        {
            new Serie("1ª ordem", AoLongo(r.Msyd.ElementAtOrDefault(c)), Cores[2], Tracejada: true),
            new Serie("2ª ordem", AoLongo(r.Msyd2.ElementAtOrDefault(c)), Cores[1], Espessura: 2),
        });

        // curva Mr (FCO) no Nd da combinação + pontos Msd
        var series = new List<Serie>();
        if (r.CurvasMr.Count > c)
        {
            var cur = r.CurvasMr[c];
            series.Add(new Serie($"Mrd (Nd = {T(cur[0][0], "0.##")} tf)", cur[2].Select((x, j) => new Point(x, cur[3][j])).ToList(), Cores[0], Espessura: 2));
        }
        if (r.Msxd2.ElementAtOrDefault(c) is { } mx && r.Msyd2.ElementAtOrDefault(c) is { } my)
            series.Add(new Serie("Msd (pontos do pilar)", mx.Select((x, j) => new Point(x, my[Math.Min(j, my.Length - 1)])).ToList(), Cores[1], SoPontos: true));
        if (r.MomentoMin.Count > c && r.MomentoMin[c] is { Length: >= 4 } mm)
            series.Add(new Serie("M1d,mín (elipse)", Enumerable.Range(0, 73).Select(j => new Point(mm[2] * Math.Cos(j * Math.PI / 36), mm[3] * Math.Sin(j * Math.PI / 36))).ToList(), Cores[3], Tracejada: true));
        string fs = r.Fs.Count > c ? $"FS = {string.Join(" / ", r.Fs[c].Select(x => T(x, "0.00")))}" : "";
        _gMr.Definir("Diagrama de interação N, Mx, My (flexão composta oblíqua)", "Mx (tf·m)", "My (tf·m)", series, escalaIgual: true, nota: fs);

        // N × M (FCN) com os pontos de todas as combinações
        List<Serie> Fcn(List<double[]> curva, IList<double[]?> ms)
        {
            var s = new List<Serie> { new("Nrd × Mrd", curva.Select(p => new Point(p[0], p[1])).ToList(), Cores[0], Espessura: 2) };
            var pts = new List<Point>();
            for (int i = 0; i < d.Esforcos.Count; i++)
                if (ms.ElementAtOrDefault(i) is { } m && r.Nsd.Count > i)
                    pts.AddRange(m.Select(v => new Point(v, r.Nsd[i])));
            s.Add(new Serie("(Msd, Nsd)", pts, Cores[1], SoPontos: true));
            return s;
        }
        _gNMx.Definir("Diagrama de interação N, Mx (flexão composta normal)", "Mx (tf·m)", "N (tf)", Fcn(r.CurvasNrdMrdx, r.Msxd2));
        _gNMy.Definir("Diagrama de interação N, My (flexão composta normal)", "My (tf·m)", "N (tf)", Fcn(r.CurvasNrdMrdy, r.Msyd2));

        // N, M, 1/r: 4 sentidos, com e sem γf3
        var mc = new List<Serie>();
        string[] nomes = { "+x", "−x", "+y", "−y" };
        for (int k = 0; k < 8; k++)
            if (r.MomCurv[k] is { } lst && lst.ElementAtOrDefault(c) is { } pts)
                mc.Add(new Serie(k < 4 ? $"{nomes[k]} 0,85 fcd" : $"{nomes[k - 4]} 1,10 fcd (γf3)",
                                 pts.Select(p => new Point(Math.Abs(p[2]), Math.Abs(p[0]))).ToList(), Cores[k % 4], Tracejada: k >= 4));
        _gMc.Definir("Diagrama N, M, 1/r (momento × curvatura)", "1/r", "M (tf·m)", mc);

        _resultados.Text = TextoResultados(d);
        _avisos.Text = TextoAvisos(d);
    }

    private static string TextoResultados(DadosPCalc d)
    {
        var r = d.Resultados;
        var sb = new StringBuilder();
        var s = d.Secao;
        double area = d.Barras.Sum(b => b[2]), rho = area / s.AreaAc;
        sb.AppendLine($"Seção {T(s.Hx, "0.#")} × {T(s.Hy, "0.#")} cm · l = {T(s.L, "0.#")} cm · λx {s.LambdaX} · λy {s.LambdaY}");
        sb.AppendLine($"Armadura: {d.Barras.Count} barras · As = {T(area, "0.00")} cm² · ρ = {T(rho * 100, "0.00")} % · TAXA-CA = {T(LevantamentoPilar.TaxaCA(rho), "0")} kg/m³");
        sb.AppendLine($"fck {T(d.Config.Fck * 100, "0.#")} MPa · γf {T(d.Config.GamaF)} · γf3 {T(d.Config.GamaF3)} · 2ª ordem: método {d.Config.MetodoSegOrd} " +
                      $"({(d.Config.Calcular2ord == 1 ? "sempre" : d.Config.Calcular2ord == 2 ? "se λ ≥ λ1" : "não calcula")})");
        sb.AppendLine();
        for (int i = 0; i < d.Esforcos.Count; i++)
        {
            var e = d.Esforcos[i];
            sb.AppendLine($"Combinação {i + 1}: N {T(e[0], "0.##")} tf · Mx topo/base {T(e[1], "0.##")} / {T(e[3], "0.##")} · My topo/base {T(e[2], "0.##")} / {T(e[4], "0.##")} tf·m");
            if (r.Nsd.Count > i) sb.AppendLine($"   Nsd = {T(r.Nsd[i], "0.##")} tf");
            if (r.Msxd.ElementAtOrDefault(i) is { } m1) sb.AppendLine($"   Msd,x 1ª ordem: {string.Join(" ; ", m1.Select(v => T(v, "0.##")))}");
            if (r.Msxd2.ElementAtOrDefault(i) is { } m2) sb.AppendLine($"   Msd,x 2ª ordem: {string.Join(" ; ", m2.Select(v => T(v, "0.##")))}");
            if (r.Msyd.ElementAtOrDefault(i) is { } m3) sb.AppendLine($"   Msd,y 1ª ordem: {string.Join(" ; ", m3.Select(v => T(v, "0.##")))}");
            if (r.Msyd2.ElementAtOrDefault(i) is { } m4) sb.AppendLine($"   Msd,y 2ª ordem: {string.Join(" ; ", m4.Select(v => T(v, "0.##")))}");
            if (r.Fs.Count > i) sb.AppendLine($"   FS por ponto (base → topo): {string.Join(" ; ", r.Fs[i].Select(v => T(v, "0.00")))}");
            if (r.MomentoMin.Count > i && r.MomentoMin[i] is { Length: >= 5 } mm)
                sb.AppendLine($"   Momento mínimo: M1d,mín x/y {T(mm[0], "0.##")} / {T(mm[1], "0.##")} · com 2ª ordem {T(mm[2], "0.##")} / {T(mm[3], "0.##")} tf·m · FS {T(mm[4], "0.00")}");
        }
        sb.AppendLine();
        sb.AppendLine($"FS mínimo = {T(r.FsMin, "0.00")} (combinação {r.CombFsMin + 1}) → {(Passa(d) ? "PASSA (FS ≥ 1,0)" : "NÃO PASSA")}");
        return sb.ToString();
    }

    private static string TextoAvisos(DadosPCalc d)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < d.Esforcos.Count; i++)
            foreach (var (tipo, e) in new[] { ("Nrd", d.Erros.Nrd[i]), ("2ª ordem", d.Erros.Ord2[i]), ("2ª ordem (momento mínimo)", d.Erros.Ord2MMin[i]) })
                if (!string.IsNullOrEmpty(e)) sb.AppendLine($"Combinação {i + 1} — {tipo}: {e}");
        return sb.Length == 0 ? "Nenhum aviso." : sb.ToString();
    }
}
