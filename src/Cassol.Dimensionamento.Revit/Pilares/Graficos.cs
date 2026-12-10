using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Cassol.Dimensionamento.Revit.Pilares;

/// <summary>Uma série de um gráfico: linha (ou só pontos) com nome na legenda.</summary>
public sealed record Serie(string Nome, IReadOnlyList<Point> Pontos, Brush Cor, bool SoPontos = false, double Espessura = 1.5,
                           bool Tracejada = false);

/// <summary>
/// PI6b: gráfico XY simples desenhado em WPF (equivalente aos JFreeChart do P-Calc — GraficoMr, GraficoNrMr, GraficoEIsec):
/// eixos com marcas, grade, linhas pelo zero, legenda. <see cref="EscalaIgual"/> = mesma escala nos dois eixos (curva Mr).
/// </summary>
public sealed class GraficoXY : FrameworkElement
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
    private static readonly Typeface Fonte = new("Segoe UI");
    public string Titulo { get; set; } = "";
    public string RotuloX { get; set; } = "";
    public string RotuloY { get; set; } = "";
    public bool EscalaIgual { get; set; }
    public List<Serie> Series { get; } = new();
    /// <summary>Texto livre no canto (ex.: FS).</summary>
    public string Nota { get; set; } = "";

    public void Definir(string titulo, string rx, string ry, IEnumerable<Serie> series, bool escalaIgual = false, string nota = "")
    {
        Titulo = titulo; RotuloX = rx; RotuloY = ry; EscalaIgual = escalaIgual; Nota = nota;
        Series.Clear();
        Series.AddRange(series);
        InvalidateVisual();
    }

    private FormattedText Texto(string s, double tam, Brush cor, bool negrito = false) =>
        new(s, Br, FlowDirection.LeftToRight, negrito ? new Typeface(Fonte.FontFamily, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal) : Fonte,
            tam, cor, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    /// <summary>Passo "redondo" (1, 2, 5 × 10ⁿ) para ~n divisões.</summary>
    internal static double Passo(double faixa, int n)
    {
        if (faixa <= 0 || !double.IsFinite(faixa)) return 1;
        double bruto = faixa / n, mag = Math.Pow(10, Math.Floor(Math.Log10(bruto))), r = bruto / mag;
        return (r < 1.5 ? 1 : r < 3 ? 2 : r < 7 ? 5 : 10) * mag;
    }

    private static string Fmt(double v, double passo) =>
        (Math.Abs(v) < passo * 1e-6 ? 0.0 : v).ToString(passo >= 1 ? "0" : passo >= 0.1 ? "0.0" : passo >= 0.01 ? "0.00" : "0.###", Br);

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        dc.DrawRectangle(Brushes.White, new Pen(new SolidColorBrush(Color.FromRgb(0xD0, 0xD4, 0xDA)), 1), new Rect(0, 0, w, h));
        if (w < 80 || h < 80) return;
        var pts = Series.SelectMany(s => s.Pontos).Where(p => double.IsFinite(p.X) && double.IsFinite(p.Y)).ToList();
        double ml = 58, mr = 14, mt = Titulo.Length > 0 ? 26 : 10, mb = 40;
        if (Titulo.Length > 0) dc.DrawText(Texto(Titulo, 12.5, Brushes.Black, true), new Point(ml, 5));
        if (pts.Count == 0)
        {
            dc.DrawText(Texto("sem dados — clique Calcular!", 12, Brushes.Gray), new Point(ml, h / 2));
            return;
        }
        double x0 = Math.Min(0, pts.Min(p => p.X)), x1 = Math.Max(0, pts.Max(p => p.X));
        double y0 = Math.Min(0, pts.Min(p => p.Y)), y1 = Math.Max(0, pts.Max(p => p.Y));
        if (x1 - x0 < 1e-12) { x0 -= 1; x1 += 1; }
        if (y1 - y0 < 1e-12) { y0 -= 1; y1 += 1; }
        double fx = (x1 - x0) * 0.06, fy = (y1 - y0) * 0.06;
        x0 -= fx; x1 += fx; y0 -= fy; y1 += fy;
        double pw = w - ml - mr, ph = h - mt - mb;
        double sx = pw / (x1 - x0), sy = ph / (y1 - y0);
        if (EscalaIgual)
        {
            double s = Math.Min(sx, sy);
            double cx = (x0 + x1) / 2, cy = (y0 + y1) / 2;
            x0 = cx - pw / s / 2; x1 = cx + pw / s / 2; y0 = cy - ph / s / 2; y1 = cy + ph / s / 2;
            sx = sy = s;
        }
        Point P(double x, double y) => new(ml + (x - x0) * sx, mt + ph - (y - y0) * sy);

        var grade = new Pen(new SolidColorBrush(Color.FromRgb(0xEC, 0xEE, 0xF1)), 1);
        var eixo = new Pen(new SolidColorBrush(Color.FromRgb(0x80, 0x86, 0x8E)), 1);
        dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h)));
        double px = Passo(x1 - x0, 6), py = Passo(y1 - y0, 6);
        for (double x = Math.Ceiling(x0 / px) * px; x <= x1; x += px)
        {
            dc.DrawLine(grade, P(x, y0), P(x, y1));
            var t = Texto(Fmt(x, px), 10.5, Brushes.DimGray);
            dc.DrawText(t, new Point(P(x, y0).X - t.Width / 2, mt + ph + 3));
        }
        for (double y = Math.Ceiling(y0 / py) * py; y <= y1; y += py)
        {
            dc.DrawLine(grade, P(x0, y), P(x1, y));
            var t = Texto(Fmt(y, py), 10.5, Brushes.DimGray);
            dc.DrawText(t, new Point(ml - t.Width - 4, P(x0, y).Y - t.Height / 2));
        }
        dc.DrawRectangle(null, eixo, new Rect(ml, mt, pw, ph));
        if (x0 < 0 && x1 > 0) dc.DrawLine(eixo, P(0, y0), P(0, y1));
        if (y0 < 0 && y1 > 0) dc.DrawLine(eixo, P(x0, 0), P(x1, 0));
        var rx = Texto(RotuloX, 11, Brushes.Black);
        dc.DrawText(rx, new Point(ml + pw / 2 - rx.Width / 2, h - 18));
        var ry = Texto(RotuloY, 11, Brushes.Black);
        dc.PushTransform(new RotateTransform(-90, 12, mt + ph / 2));
        dc.DrawText(ry, new Point(12 - ry.Width / 2, mt + ph / 2 - ry.Height / 2 - 2));
        dc.Pop();

        dc.PushClip(new RectangleGeometry(new Rect(ml, mt, pw, ph)));
        foreach (var s in Series)
        {
            var ok = s.Pontos.Where(p => double.IsFinite(p.X) && double.IsFinite(p.Y)).ToList();
            if (ok.Count == 0) continue;
            var pen = new Pen(s.Cor, s.Espessura);
            if (s.Tracejada) pen.DashStyle = DashStyles.Dash;
            if (s.SoPontos)
            {
                foreach (var p in ok) dc.DrawEllipse(s.Cor, null, P(p.X, p.Y), 3.5, 3.5);
                continue;
            }
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(P(ok[0].X, ok[0].Y), false, false);
                c.PolyLineTo(ok.Skip(1).Select(p => P(p.X, p.Y)).ToList(), true, true);
            }
            g.Freeze();
            dc.DrawGeometry(null, pen, g);
        }
        dc.Pop();

        // legenda
        double ly = mt + 4;
        foreach (var s in Series.Where(s => s.Nome.Length > 0))
        {
            var t = Texto(s.Nome, 10.5, Brushes.Black);
            double lx = ml + pw - t.Width - 26;
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(0xE0, 0xFF, 0xFF, 0xFF)), null, new Rect(lx - 4, ly - 1, t.Width + 30, t.Height + 2));
            if (s.SoPontos) dc.DrawEllipse(s.Cor, null, new Point(lx + 8, ly + t.Height / 2), 3.5, 3.5);
            else dc.DrawLine(new Pen(s.Cor, 2), new Point(lx, ly + t.Height / 2), new Point(lx + 16, ly + t.Height / 2));
            dc.DrawText(t, new Point(lx + 20, ly));
            ly += t.Height + 2;
        }
        if (Nota.Length > 0)
        {
            var t = Texto(Nota, 11.5, Brushes.Black, true);
            dc.DrawText(t, new Point(ml + 6, mt + 4));
        }
        dc.Pop();
    }
}

/// <summary>PI6b: desenho da seção transversal com as barras (painel "Seção Transversal" do P-Calc, DesenhaSecao).</summary>
public sealed class DesenhoSecaoPilar : FrameworkElement
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
    public double Hx { get; set; } = 40;
    public double Hy { get; set; } = 40;
    /// <summary>Barras [x, y, As, Ø] em cm a partir do canto inferior esquerdo (convenção do P-Calc).</summary>
    public List<double[]> Barras { get; set; } = new();
    public string Legenda { get; set; } = "";

    public void Definir(double hx, double hy, IEnumerable<double[]> barras, string legenda)
    {
        Hx = hx; Hy = hy; Barras = barras.ToList(); Legenda = legenda;
        InvalidateVisual();
    }

    private FormattedText T(string s, double tam, Brush cor) =>
        new(s, Br, FlowDirection.LeftToRight, new Typeface("Segoe UI"), tam, cor, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        dc.DrawRectangle(Brushes.White, new Pen(new SolidColorBrush(Color.FromRgb(0xD0, 0xD4, 0xDA)), 1), new Rect(0, 0, w, h));
        if (Hx <= 0 || Hy <= 0 || !double.IsFinite(Hx) || !double.IsFinite(Hy) || w < 60 || h < 60) return;
        double m = 46;
        double s = Math.Min((w - 2 * m) / Hx, (h - 2 * m - 18) / Hy);
        double ox = (w - Hx * s) / 2, oy = (h - 18 - Hy * s) / 2 + Hy * s;   // canto inferior esquerdo
        Point P(double x, double y) => new(ox + x * s, oy - y * s);
        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0xE4, 0xE7, 0xEB)), new Pen(Brushes.Black, 1.5),
                         new Rect(P(0, Hy), P(Hx, 0)));
        // eixos pelo centro
        var eixo = new Pen(Brushes.SteelBlue, 1) { DashStyle = DashStyles.DashDot };
        dc.DrawLine(eixo, P(-Hx * 0.12, Hy / 2), P(Hx * 1.12, Hy / 2));
        dc.DrawLine(eixo, P(Hx / 2, -Hy * 0.12), P(Hx / 2, Hy * 1.12));
        var tx = T("x", 11, Brushes.SteelBlue); dc.DrawText(tx, P(Hx * 1.12, Hy / 2) + new Vector(2, -tx.Height / 2));
        var ty = T("y", 11, Brushes.SteelBlue); dc.DrawText(ty, P(Hx / 2, Hy * 1.12) + new Vector(-ty.Width / 2, -ty.Height - 1));
        foreach (var b in Barras)
        {
            double r = Math.Max(2.0, b[3] / 2 * s);
            dc.DrawEllipse(Brushes.Black, null, P(b[0], b[1]), r, r);
        }
        var cx = T($"hx = {Hx.ToString("0.#", Br)} cm", 11, Brushes.Black);
        dc.DrawText(cx, P(Hx / 2, 0) + new Vector(-cx.Width / 2, 6));
        var cy = T($"hy = {Hy.ToString("0.#", Br)} cm", 11, Brushes.Black);
        dc.PushTransform(new RotateTransform(-90, P(0, Hy / 2).X - 8, P(0, Hy / 2).Y));
        dc.DrawText(cy, P(0, Hy / 2) + new Vector(-8 - cy.Width / 2, -cy.Height / 2));
        dc.Pop();
        if (Legenda.Length > 0)
        {
            var l = T(Legenda, 11.5, Brushes.Black);
            dc.DrawText(l, new Point(Math.Max(4, (w - l.Width) / 2), h - l.Height - 4));
        }
    }
}
