using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Cassol.Dimensionamento.Core.Pilares;
using Cassol.Dimensionamento.Revit.Leitura;

namespace Cassol.Dimensionamento.Revit.Pilares;

/// <summary>RP15 — teto da TAXA-CA dos pilares: padrão da instalação (config/padroes_pilares.json) + arquivo do usuário.</summary>
public static class ConfigPilares
{
    public static string ArquivoPadrao => Path.Combine(LeitorVigas.PastaAddin, LimitesPilares.NomeArquivo);

    /// <summary>Salvo pelo projetista; vence o padrão e sobrevive à reinstalação.</summary>
    public static string ArquivoUsuario => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Cassol", "Dimensionamento", LimitesPilares.NomeArquivoUsuario);

    public static LimitesPilares Carregar(List<string>? avisos = null) => LimitesPilares.Carregar(ArquivoPadrao, ArquivoUsuario, avisos);

    /// <summary>Cobertura de pilar sem viga (só do arquivo da instalação).</summary>
    public static Core.Pilares.Cargas.CoberturaPilares Cobertura(List<string>? avisos = null) =>
        LimitesPilares.CarregarCobertura(ArquivoPadrao, avisos);

    public static void Salvar(LimitesPilares l)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ArquivoUsuario)!);
        File.WriteAllText(ArquivoUsuario, l.Gravar());
    }

    /// <summary>Volta ao padrão da instalação (apaga o arquivo do usuário).</summary>
    public static void Restaurar()
    {
        if (File.Exists(ArquivoUsuario)) File.Delete(ArquivoUsuario);
    }
}

/// <summary>Janela simples para editar os limites dos pilares (como os tetos das vigas na janela de dimensionamento).</summary>
public sealed class JanelaLimitesPilares : Window
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
    private readonly TextBox _taxa, _lambda, _prop;
    private readonly TextBlock _erro;
    public LimitesPilares? Resultado { get; private set; }
    public bool RestaurarPadrao { get; private set; }

    public JanelaLimitesPilares(LimitesPilares atual, LimitesPilares padrao)
    {
        Title = "Cassol — Limites dos pilares";
        Width = 470; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var p = new StackPanel { Margin = new Thickness(14) };
        p.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10),
            Text = "Seção que não respeita estes limites não serve: o plugin tenta a próxima (da menor área para a maior). " +
                   $"Padrão da instalação: {padrao.Texto()}. O valor salvo vale para as próximas vezes.",
        });
        TextBox Linha(string rotulo, double v, string fmt)
        {
            var l = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 2) };
            l.Children.Add(new TextBlock { Text = rotulo, VerticalAlignment = VerticalAlignment.Center, Width = 300 });
            var t = new TextBox { Width = 90, Text = v.ToString(fmt, Br) };
            l.Children.Add(t);
            p.Children.Add(l);
            return t;
        }
        _taxa = Linha("TAXA-CA máxima (kg/m³):", atual.TaxaCaMax, "0.#");
        _lambda = Linha("Esbeltez máxima λ = √12·l/dim (duas direções):", atual.LambdaMax, "0.#");
        _prop = Linha("Proporção máxima lado maior / lado menor:", atual.ProporcaoMax, "0.##");
        _erro = new TextBlock { Foreground = System.Windows.Media.Brushes.Firebrick, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap };
        p.Children.Add(_erro);
        var botoes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        var restaurar = new Button { Content = "Restaurar padrão", Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(0, 0, 8, 0) };
        restaurar.Click += (_, _) => { RestaurarPadrao = true; Resultado = padrao; DialogResult = true; };
        var ok = new Button { Content = "Salvar e recalcular", IsDefault = true, Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(0, 0, 8, 0) };
        ok.Click += (_, _) => Confirmar();
        var cancelar = new Button { Content = "Cancelar", IsCancel = true, Padding = new Thickness(10, 3, 10, 3) };
        botoes.Children.Add(restaurar); botoes.Children.Add(ok); botoes.Children.Add(cancelar);
        p.Children.Add(botoes);
        Content = p;
    }

    private static bool Num(TextBox t, out double v)
    {
        string s = t.Text.Trim();
        return double.TryParse(s, NumberStyles.Float, Br, out v) || double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
    }

    private void Confirmar()
    {
        if (!Num(_taxa, out double t) || !Num(_lambda, out double l) || !Num(_prop, out double pr)) { _erro.Text = "Número inválido."; return; }
        var lim = new LimitesPilares(t, l, pr);
        if (lim.Erro() is string e) { _erro.Text = e; return; }
        Resultado = lim;
        DialogResult = true;
    }
}
