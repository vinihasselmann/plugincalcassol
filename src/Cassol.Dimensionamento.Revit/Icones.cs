using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Cassol.Dimensionamento.Revit;

/// <summary>
/// Ícones do Ribbon. Preferência: PNG do Claude Design embutido (referencias/cassol-dimensionamento-icones-v2, recurso
/// "Cassol.Icones.{nome}_{16|32}.png" — docs/13-icones-prompt.md). Sem o recurso (PC sem a pasta), desenha o ícone de
/// letras em tempo de execução.
/// </summary>
internal static class Icones
{
    private static readonly Color Azul = Color.FromRgb(0x1F, 0x4E, 0x79);

    /// <summary>Ícone "{nome}_{tamanho}.png" embutido; se não houver, o de letras (<paramref name="texto"/>).</summary>
    public static ImageSource Para(string nome, int tamanho, string texto) => Carregar(nome, tamanho) ?? Botao(tamanho, texto);

    public static ImageSource? Carregar(string nome, int tamanho)
    {
        try
        {
            using var s = typeof(Icones).Assembly.GetManifestResourceStream($"Cassol.Icones.{nome}_{tamanho}.png");
            if (s is null) return null;
            var dec = new PngBitmapDecoder(s, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            BitmapSource f = dec.Frames[0];
            if (f.PixelWidth != tamanho || f.PixelHeight != tamanho) return null;
            if (Math.Abs(f.DpiX - 96) > 0.5 || Math.Abs(f.DpiY - 96) > 0.5)
            {
                // normaliza para 96 dpi: o Ribbon dimensiona pela DPI da imagem (72 dpi deixaria o ícone maior e borrado)
                var conv = new FormatConvertedBitmap(f, PixelFormats.Pbgra32, null, 0);
                int stride = tamanho * 4;
                var px = new byte[stride * tamanho];
                conv.CopyPixels(px, stride, 0);
                f = BitmapSource.Create(tamanho, tamanho, 96, 96, PixelFormats.Pbgra32, null, px, stride);
            }
            f.Freeze();
            return f;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or FileFormatException or ArgumentException)
        {
            return null;
        }
    }

    public static ImageSource Botao(int tamanho, string texto)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            var raio = tamanho * 0.18;
            dc.DrawRoundedRectangle(new SolidColorBrush(Azul), null,
                new Rect(0, 0, tamanho, tamanho), raio, raio);
            var fonte = new FormattedText(texto, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                tamanho * (texto.Length > 1 ? 0.42 : 0.62), Brushes.White, 1.0);
            dc.DrawText(fonte, new Point((tamanho - fonte.Width) / 2, (tamanho - fonte.Height) / 2));
        }
        var bmp = new RenderTargetBitmap(tamanho, tamanho, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        bmp.Freeze();
        return bmp;
    }
}
