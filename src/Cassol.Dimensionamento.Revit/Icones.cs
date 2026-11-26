using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Cassol.Dimensionamento.Revit;

/// <summary>Ícones do Ribbon desenhados em tempo de execução (sem arquivos de imagem).</summary>
internal static class Icones
{
    private static readonly Color Azul = Color.FromRgb(0x1F, 0x4E, 0x79);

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
