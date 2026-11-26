using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Cassol.Dimensionamento.Core.Vigas.Leitura;

namespace Cassol.Dimensionamento.Revit.UI;

/// <summary>Base dos desenhos: redesenha quando a VmMarca (DataContext) muda.</summary>
public abstract class DesenhoBase : FrameworkElement
{
    protected static readonly Brush Concreto = Congelar(new SolidColorBrush(Color.FromRgb(0xD9, 0xD9, 0xD9)));
    protected static readonly Brush Laje = Congelar(new SolidColorBrush(Color.FromRgb(0xC6, 0xDB, 0xEF)));
    protected static readonly Brush Capa = Congelar(new SolidColorBrush(Color.FromRgb(0xF2, 0xE2, 0xB8)));
    protected static readonly Brush Parede = Congelar(new SolidColorBrush(Color.FromRgb(0xE8, 0xC4, 0xB0)));
    protected static readonly Brush Texto = Brushes.Black;
    protected static readonly Brush Cota = Congelar(new SolidColorBrush(Color.FromRgb(0x1F, 0x4E, 0x99)));
    protected static readonly Brush Carga = Congelar(new SolidColorBrush(Color.FromRgb(0xB0, 0x24, 0x18)));
    protected static readonly Pen Contorno = Congelar(new Pen(Brushes.Black, 1.2));
    protected static readonly Pen PenCota = Congelar(new Pen(Cota, 0.8));
    protected static readonly Pen PenCarga = Congelar(new Pen(Carga, 1.4));
    protected static readonly Pen PenFino = Congelar(new Pen(Brushes.Gray, 0.6) { DashStyle = DashStyles.Dash });
    private static readonly Typeface Fonte = new("Segoe UI");

    private static T Congelar<T>(T f) where T : Freezable { f.Freeze(); return f; }

    protected DesenhoBase()
    {
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is INotifyPropertyChanged a) a.PropertyChanged -= Mudou;
            if (e.NewValue is INotifyPropertyChanged b) b.PropertyChanged += Mudou;
            InvalidateVisual();
        };
        SizeChanged += (_, _) => InvalidateVisual();
        ClipToBounds = true;
    }

    private void Mudou(object? s, PropertyChangedEventArgs e) => InvalidateVisual();

    protected VmMarca? Marca => DataContext as VmMarca;

    protected FormattedText Txt(string s, double tam = 11, Brush? cor = null, bool negrito = false) =>
        new(s, CultureInfo.GetCultureInfo("pt-BR"), FlowDirection.LeftToRight,
            negrito ? new Typeface(Fonte.FontFamily, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal) : Fonte,
            tam, cor ?? Texto, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    protected void Escrever(DrawingContext dc, string s, Point p, double tam = 11, Brush? cor = null,
                            bool centro = false, bool negrito = false, double girar = 0)
    {
        var t = Txt(s, tam, cor, negrito);
        if (girar != 0) dc.PushTransform(new RotateTransform(girar, p.X, p.Y));
        dc.DrawText(t, new Point(p.X - (centro ? t.Width / 2 : 0), p.Y - t.Height / 2));
        if (girar != 0) dc.Pop();
    }

    /// <summary>Cota horizontal de x1 a x2 na altura y (linhas de chamada desde yRef).</summary>
    protected void CotaH(DrawingContext dc, double x1, double x2, double y, double yRef, string texto)
    {
        dc.DrawLine(PenCota, new Point(x1, yRef), new Point(x1, y + (y > yRef ? 4 : -4)));
        dc.DrawLine(PenCota, new Point(x2, yRef), new Point(x2, y + (y > yRef ? 4 : -4)));
        dc.DrawLine(PenCota, new Point(x1, y), new Point(x2, y));
        Tique(dc, x1, y); Tique(dc, x2, y);
        Escrever(dc, texto, new Point((x1 + x2) / 2, y + (y > yRef ? 9 : -9)), 10.5, Cota, centro: true);
    }

    /// <summary>Cota vertical de y1 a y2 na posição x (linhas de chamada desde xRef).</summary>
    protected void CotaV(DrawingContext dc, double y1, double y2, double x, double xRef, string texto)
    {
        dc.DrawLine(PenCota, new Point(xRef, y1), new Point(x + (x > xRef ? 4 : -4), y1));
        dc.DrawLine(PenCota, new Point(xRef, y2), new Point(x + (x > xRef ? 4 : -4), y2));
        dc.DrawLine(PenCota, new Point(x, y1), new Point(x, y2));
        Tique(dc, x, y1); Tique(dc, x, y2);
        Escrever(dc, texto, new Point(x + (x > xRef ? 9 : -9), (y1 + y2) / 2), 10.5, Cota, centro: true, girar: -90);
    }

    private static void Tique(DrawingContext dc, double x, double y) =>
        dc.DrawLine(PenCota, new Point(x - 3, y + 3), new Point(x + 3, y - 3));

    protected static Geometry Poligono(params Point[] p)
    {
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(p[0], true, true);
            c.PolyLineTo(p.Skip(1).ToList(), true, true);
        }
        g.Freeze();
        return g;
    }

    protected void Vazio(DrawingContext dc, string msg) =>
        Escrever(dc, msg, new Point(ActualWidth / 2, ActualHeight / 2), 12, Brushes.Gray, centro: true);
}

/// <summary>
/// Seção L cotada: bw, bf, h, hinf/assento e a laje (LPxx + capa) apoiada no dente.
/// Geometria: base bw × hinf; alma bf × (h − hinf) à esquerda; dente (bw − bf) à direita recebe a laje.
/// </summary>
public sealed class DesenhoSecaoL : DesenhoBase
{
    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, ActualWidth, ActualHeight));
        var m = Marca;
        if (m?.H is not double h || m.Bw is not double bw || m.Bf is not double bf || h <= 0 || bw <= 0)
        { Vazio(dc, "seção incompleta no modelo"); return; }

        var laje = m.LajeDesenho;
        double esp = laje is not null && TryEsp(laje.Modelo, out var e) ? e : 0;
        double capa = laje?.Capa ?? 0;
        double hsup = m.Hsup ?? esp + capa;
        double hinf = h - hsup;
        double balanco = Math.Max(bw * 0.9, 30);         // trecho de laje desenhado além da viga

        // escala: largura total = bw + balanço; altura = h; margens para as cotas
        const double mE = 58, mD = 62, mS = 34, mI = 44;
        double esc = Math.Min((ActualWidth - mE - mD) / (bw + balanco), (ActualHeight - mS - mI) / h);
        if (esc <= 0) return;
        double x0 = mE, y0 = mS + h * esc;               // origem = canto inferior esquerdo
        Point P(double x, double y) => new(x0 + x * esc, y0 - y * esc);

        // laje + capa sobre o dente (x de bf até bw + balanço)
        if (laje is not null && esp > 0)
        {
            var corLaje = laje.Incompativel ? Brushes.MistyRose : Laje;
            dc.DrawRectangle(corLaje, Contorno, new Rect(P(bf, hinf + esp), P(bw + balanco, hinf)));
            if (capa > 0)
                dc.DrawRectangle(Capa, Contorno, new Rect(P(bf, hinf + esp + capa), P(bw + balanco, hinf + esp)));
            Escrever(dc, $"{laje.Rotulo} · {laje.Modelo}", P(bw + balanco * 0.55, hinf + esp / 2), 10.5, centro: true, negrito: true);
            if (capa > 0)
                Escrever(dc, $"capa {Num.Txt(capa)}", P(bw + balanco * 0.55, hinf + esp + capa / 2), 9.5, centro: true);
            if (laje.Incompativel)
                Escrever(dc, "não cabe no assento", P(bw + balanco * 0.55, hinf - 4), 10, Carga, centro: true);
        }

        // viga L
        dc.DrawGeometry(Concreto, Contorno, Poligono(P(0, 0), P(bw, 0), P(bw, hinf), P(bf, hinf), P(bf, h), P(0, h)));

        // cotas
        CotaH(dc, P(0, 0).X, P(bw, 0).X, y0 + 22, y0, $"bw {Num.Txt(bw)}");
        CotaH(dc, P(0, h).X, P(bf, h).X, mS - 16, mS, $"bf {Num.Txt(bf)}");
        CotaV(dc, P(0, 0).Y, P(0, h).Y, x0 - 22, x0, $"h {Num.Txt(h)}");
        double xd = P(bw + balanco, 0).X + 20;
        CotaV(dc, P(0, 0).Y, P(0, hinf).Y, xd, P(bw, 0).X, $"hinf {Num.Txt(hinf)}");
        CotaV(dc, P(0, hinf).Y, P(0, h).Y, xd, P(bf, h).X, $"assento {Num.Txt(hsup)}");
    }

    private static bool TryEsp(string modelo, out double esp)
    {
        esp = 0;
        try { esp = AgrupadorVigas.EspessuraNominal(modelo); return esp > 0; }
        catch (FormatException) { return false; }
        catch (ArgumentOutOfRangeException) { return false; }
    }
}

/// <summary>
/// Viga em elevação: vão de cálculo, apoios, laje(s) apoiada(s) (carga distribuída), cargas pontuais
/// (posição x e G1/G2/Q) e parede sobre a viga, na escala do vão.
/// </summary>
public sealed class DesenhoElevacao : DesenhoBase
{
    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, ActualWidth, ActualHeight));
        var m = Marca;
        double vao = m?.VaoDesenhoM ?? 0;
        if (m is null || vao <= 0) { Vazio(dc, "informe o vão de cálculo"); return; }

        double h = (m.H ?? 60) / 100;
        double hPar = Math.Max(0, Num.LerOuZero(m.HPar) is double hp && double.IsFinite(hp) ? hp : 0);
        const double mE = 30, mD = 30, mI = 52;
        double topoLivre = 96;                            // texto das lajes + setas de carga
        double esc = (ActualWidth - mE - mD) / vao;
        double hVigaPx = Math.Max(h * esc, 16);
        double hParPx = hPar * esc;
        double disponivel = ActualHeight - mI - topoLivre - hVigaPx;
        if (hParPx > disponivel) hParPx = Math.Max(disponivel, 10);   // parede alta: comprime só a parede
        double yInf = ActualHeight - mI, ySup = yInf - hVigaPx;
        double X(double xm) => mE + xm * esc;

        // parede
        if (hPar > 0)
        {
            dc.DrawRectangle(Parede, Contorno, new Rect(X(0), ySup - hParPx, vao * esc, hParPx));
            Escrever(dc, $"parede h = {Num.Txt(hPar)} m", new Point(X(vao / 2), ySup - hParPx / 2), 10.5, centro: true);
        }
        double yCargas = ySup - hParPx;

        // laje(s): carga distribuída
        var lajes = m.Lajes.Where(l => !l.Incompativel).ToList();
        if (lajes.Count > 0)
        {
            double yq = yCargas - 22;
            dc.DrawLine(PenCarga, new Point(X(0), yq), new Point(X(vao), yq));
            int n = Math.Max(6, (int)(vao * esc / 40));
            for (int i = 0; i <= n; i++)
            {
                double x = X(vao * i / n);
                Seta(dc, x, yq, yCargas - 2);
            }
            string txt = string.Join("   |   ", lajes.Select(l =>
                $"{l.Rotulo} {l.Modelo} ×{l.NPecas}: vão {l.VaoLajeCm} cm · rev {l.Rev} + acd {l.Acd} kgf/m² · {l.Uso}"));
            Escrever(dc, txt, new Point(X(vao / 2), yq - 52), 10.5, Carga, centro: true);
        }
        var incompat = m.Lajes.Where(l => l.Incompativel).ToList();
        if (incompat.Count > 0)
            Escrever(dc, $"fora do pior caso (incompatível): {string.Join(", ", incompat.Select(l => $"{l.Rotulo} ×{l.NPecas}"))}",
                     new Point(X(vao / 2), yCargas - 22 - 68), 10, Brushes.Gray, centro: true);

        // viga + apoios
        dc.DrawRectangle(Concreto, Contorno, new Rect(X(0), ySup, vao * esc, hVigaPx));
        Escrever(dc, $"{m.Rotulo} — h {Num.Txt(m.H ?? 0)} cm", new Point(X(vao / 2), (ySup + yInf) / 2), 10.5, centro: true, negrito: true);
        foreach (var xa in new[] { 0.0, vao })
            dc.DrawGeometry(Brushes.White, Contorno, Poligono(new Point(X(xa), yInf), new Point(X(xa) - 8, yInf + 12), new Point(X(xa) + 8, yInf + 12)));

        // cargas pontuais
        foreach (var p in m.Pontuais.Where(p => p.Ativa))
        {
            var c = p.Carga();
            if (c.X <= 0 || c.X >= vao) continue;
            double x = X(c.X);
            dc.DrawLine(new Pen(Carga, 2.2), new Point(x, yCargas - 40), new Point(x, yCargas - 2));
            Seta(dc, x, yCargas - 10, yCargas - 1, 6);
            var rot = Txt($"{p.Nome}: G1 {Num.Txt(c.G1)} · G2 {Num.Txt(c.G2)} · Q {Num.Txt(c.Q)} tf", 10, Carga, true);
            double xr = x + rot.Width + 8 > ActualWidth ? x - rot.Width - 4 : x + 4;
            dc.DrawRectangle(Brushes.White, null, new Rect(xr - 2, yCargas - 40 - rot.Height, rot.Width + 4, rot.Height));
            dc.DrawText(rot, new Point(xr, yCargas - 40 - rot.Height));
            dc.DrawLine(PenFino, new Point(x, yInf), new Point(x, yInf + 30));
            Escrever(dc, $"x = {Num.Txt(c.X)} m", new Point(x, yInf + 36), 9.5, Cota, centro: true);
        }

        CotaH(dc, X(0), X(vao), yInf + 22, yInf + 14, $"vão de cálculo {Num.Txt(vao * 100)} cm");
    }

    private static void Seta(DrawingContext dc, double x, double y1, double y2, double asa = 4)
    {
        dc.DrawLine(PenCarga, new Point(x, y1), new Point(x, y2));
        dc.DrawLine(PenCarga, new Point(x - asa / 1.6, y2 - asa), new Point(x, y2));
        dc.DrawLine(PenCarga, new Point(x + asa / 1.6, y2 - asa), new Point(x, y2));
    }
}
