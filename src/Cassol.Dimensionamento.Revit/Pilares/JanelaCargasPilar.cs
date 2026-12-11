using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Cassol.Dimensionamento.Core.Pilares;
using Cassol.Dimensionamento.Core.Pilares.Cargas;

namespace Cassol.Dimensionamento.Revit.Pilares;

/// <summary>
/// PI4c (docs/21) — "Cargas do pilar…": as entradas da REV.09 do pilar, montadas do modelo e editáveis caso a caso — cobertura com
/// a chave "Considerar cobertura" e as utilidades em itens (fiação, sprinkler, forro…; usuário 2026-12-11), lajes por nível e
/// vigas apoiadas (Vsd). Prévia do Fz pela REV.09 com a seção atual. OK = cargas editadas (gravadas no projeto);
/// "Voltar ao automático" = descarta a edição.
/// </summary>
public sealed class JanelaCargasPilar : Window
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
    private readonly Func<CargasRev09, FzRev09> _calc;
    private readonly CheckBox _considerar = new() { Content = "Considerar cobertura neste pilar", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) };
    private readonly ComboBox _tipoCob = new() { MinWidth = 180, IsEditable = false };
    private readonly TextBox _areaCob = Caixa(), _acidental = Caixa(), _areaSuccao = Caixa();
    private readonly ObservableCollection<ItemCarga> _util = new();
    private readonly ObservableCollection<LajeEntrada> _lajes = new();
    private readonly ObservableCollection<VigaEntrada> _vigas = new();
    private readonly TextBlock _previa = new() { TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
    private CargasRev09 _origem;

    /// <summary>Resultado: cargas editadas; null = voltar ao automático. Só vale com DialogResult = true.</summary>
    public CargasRev09? Resultado { get; private set; }

    public JanelaCargasPilar(string titulo, CargasRev09 atual, Func<CargasRev09, FzRev09> calcular, string contexto)
    {
        _calc = calcular; _origem = atual;
        Title = $"Cassol — Cargas do pilar (REV.09) — {titulo}";
        Width = 980; Height = 760; MinWidth = 760; MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Language = System.Windows.Markup.XmlLanguage.GetLanguage("pt-BR");
        FontSize = 12.5;

        foreach (var l in BasesPilares.Padrao.TipoCob) if (l[0] is string n) _tipoCob.Items.Add(n);
        var raiz = new DockPanel { Margin = new Thickness(10) };
        var topo = new TextBlock { Text = contexto, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray, Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(topo, Dock.Top); raiz.Children.Add(topo);

        // rodapé
        var rod = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        var bts = new StackPanel { Orientation = Orientation.Horizontal };
        bts.Children.Add(Botao("Recalcular", () => Previa()));
        bts.Children.Add(Botao("Voltar ao automático", () => { Resultado = null; DialogResult = true; }));
        bts.Children.Add(Botao("OK", Ok, padrao: true));
        var canc = Botao("Cancelar", () => DialogResult = false); canc.IsCancel = true; bts.Children.Add(canc);
        DockPanel.SetDock(bts, Dock.Right); rod.Children.Add(bts); rod.Children.Add(_previa);
        DockPanel.SetDock(rod, Dock.Bottom); raiz.Children.Add(rod);

        var pilha = new StackPanel();
        // cobertura
        var gCob = new GroupBox { Header = "Cobertura", Padding = new Thickness(8), Margin = new Thickness(0, 0, 0, 8) };
        var sc = new StackPanel();
        sc.Children.Add(_considerar);
        var linha = new WrapPanel();
        linha.Children.Add(Rot("Tipo:")); linha.Children.Add(_tipoCob);
        linha.Children.Add(Rot("  Área de influência (m²):")); linha.Children.Add(_areaCob);
        linha.Children.Add(Rot("  Acidental (kgf/m²):")); linha.Children.Add(_acidental);
        sc.Children.Add(linha);
        sc.Children.Add(new TextBlock { Text = "Utilidades (kgf/m²) — fiação, rede de sprinkler, forro… (a soma vai para a REV.09):", Margin = new Thickness(0, 8, 0, 2) });
        var gU = Grade(_util, 120);
        Col(gU, "Item", nameof(ItemCarga.Nome), 260); Col(gU, "kgf/m²", nameof(ItemCarga.KgfM2), 90);
        sc.Children.Add(gU);
        var ls = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        ls.Children.Add(Rot("Área para a sucção quando a cobertura não é considerada (m²; 0 = sem sucção):")); ls.Children.Add(_areaSuccao);
        sc.Children.Add(ls);
        gCob.Content = sc; pilha.Children.Add(gCob);

        // lajes
        var gL = new GroupBox { Header = "Lajes (por nível — área de influência recortada pelo piso)", Padding = new Thickness(8), Margin = new Thickness(0, 0, 0, 8) };
        var grL = Grade(_lajes, 150);
        Col(grL, "Descrição", nameof(LajeEntrada.Descricao), 230);
        grL.Columns.Add(new DataGridComboBoxColumn
        {
            Header = "LP", Width = 110, SelectedItemBinding = new Binding(nameof(LajeEntrada.Lp)),
            ItemsSource = BasesPilares.Padrao.DadosLaje.Select(x => x[0] as string).Where(x => x is not null).ToList(),
        });
        Col(grL, "Capa (cm)", nameof(LajeEntrada.CapaCm), 80); Col(grL, "SC (kgf/m²)", nameof(LajeEntrada.Sc), 90);
        Col(grL, "Área (m²)", nameof(LajeEntrada.AreaM2), 90);
        gL.Content = grL; pilha.Children.Add(gL);

        // vigas
        var gV = new GroupBox { Header = "Vigas apoiadas (peso = seção × comp. × 2,5 × repetição + reação Vsd)", Padding = new Thickness(8) };
        var grV = Grade(_vigas, 150);
        Col(grV, "Viga", nameof(VigaEntrada.Descricao), 200); Col(grV, "Seção (m²)", nameof(VigaEntrada.SecaoM2), 90);
        Col(grV, "Comp. (m)", nameof(VigaEntrada.CompM), 80); Col(grV, "Repetição", nameof(VigaEntrada.Repeticao), 80);
        Col(grV, "Vsd (tf)", nameof(VigaEntrada.ReacaoTf), 80);
        gV.Content = grV; pilha.Children.Add(gV);

        raiz.Children.Add(new ScrollViewer { Content = pilha, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = raiz;
        Carregar(atual);
        _considerar.Checked += (_, _) => Previa();
        _considerar.Unchecked += (_, _) => Previa();
        Loaded += (_, _) => Previa();
    }

    private static TextBox Caixa() => new() { Width = 80, Margin = new Thickness(4, 0, 0, 0), VerticalContentAlignment = VerticalAlignment.Center };
    private static TextBlock Rot(string t) => new() { Text = t, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) };

    private Button Botao(string t, Action a, bool padrao = false)
    {
        var b = new Button { Content = t, Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(6, 0, 0, 0), IsDefault = padrao };
        b.Click += (_, _) => a();
        return b;
    }

    private static DataGrid Grade<T>(ObservableCollection<T> itens, double altura) => new()
    {
        ItemsSource = itens, AutoGenerateColumns = false, CanUserAddRows = true, CanUserDeleteRows = true, MinHeight = altura,
        MaxHeight = 260, HeadersVisibility = DataGridHeadersVisibility.Column, Background = Brushes.White,
        GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
        HorizontalGridLinesBrush = new SolidColorBrush(Color.FromRgb(0xE6, 0xE8, 0xEB)),
    };

    private static void Col(DataGrid g, string h, string p, double w) =>
        g.Columns.Add(new DataGridTextColumn { Header = h, Binding = new Binding(p) { ConverterCulture = Br }, Width = w });

    private static string N(double v) => v.ToString("0.###", Br);

    private void Carregar(CargasRev09 c)
    {
        var x = c.Copia();
        _considerar.IsChecked = x.Cobertura.Considerar;
        _tipoCob.SelectedItem = x.Cobertura.TipoCob;
        _areaCob.Text = N(x.Cobertura.AreaM2);
        _acidental.Text = N(x.Cobertura.Acidental);
        _areaSuccao.Text = N(x.AreaSuccaoM2);
        _util.Clear(); foreach (var i in x.Cobertura.Utilidades) _util.Add(i);
        _lajes.Clear(); foreach (var l in x.Lajes) _lajes.Add(l);
        _vigas.Clear(); foreach (var v in x.Vigas) _vigas.Add(v);
        _origem = c;
    }

    private static double Num(TextBox t, string nome)
    {
        if (double.TryParse(t.Text.Trim(), NumberStyles.Float, Br, out var v) ||
            double.TryParse(t.Text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return v;
        throw new FormatException($"{nome}: \"{t.Text}\" não é um número");
    }

    private CargasRev09 Montar()
    {
        var c = _origem.Copia();
        c.Cobertura.Considerar = _considerar.IsChecked == true;
        c.Cobertura.TipoCob = _tipoCob.SelectedItem as string ?? c.Cobertura.TipoCob;
        c.Cobertura.AreaM2 = Num(_areaCob, "área da cobertura");
        c.Cobertura.Acidental = Num(_acidental, "acidental");
        c.AreaSuccaoM2 = Num(_areaSuccao, "área para a sucção");
        c.Cobertura.Utilidades = _util.Where(i => i.Nome.Length > 0 || i.KgfM2 != 0).ToList();
        c.Lajes = _lajes.Where(l => l.AreaM2 > 0 || l.Lp.Length > 0).ToList();
        c.Vigas = _vigas.Where(v => v.SecaoM2 > 0 || v.ReacaoTf > 0).ToList();
        foreach (var l in c.Lajes)
            if (string.IsNullOrWhiteSpace(l.Lp)) throw new FormatException($"laje \"{l.Descricao}\": escolha a LP");
        c.Editado = true;
        return c;
    }

    private void Previa()
    {
        try
        {
            var f = _calc(Montar());
            _previa.Foreground = Brushes.Black;
            _previa.Text = $"REV.09: permanente {N(f.Permanente)} · acidental {N(f.Acidental)} → Fz máx {f.FzMax.ToString("0.00", Br)} · " +
                           $"Fz mín {f.FzMin.ToString("0.00", Br)} tf (seção atual)";
        }
        catch (Exception ex) { _previa.Foreground = Brushes.Firebrick; _previa.Text = ex.Message; }
    }

    private void Ok()
    {
        try { Resultado = Montar(); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, Title); return; }
        DialogResult = true;
    }
}
