using System.Windows;
using System.Windows.Media;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPI;
using Cassol.Dimensionamento.Revit.UI;

namespace Cassol.Dimensionamento.Revit.VPI.UI;

/// <summary>
/// Seção I cotada (planilha VP-I): mesa inferior bw × h.1, mísula h.2, alma ba × h.3, mísula h.4, mesa superior
/// bs × h.5; lajes LP dos dois lados apoiadas sobre a mesa superior (apoio da tabela N63:Q68), moldado no local entre
/// as pontas (altura da MAIOR laje — C79) e capa por cima.
/// </summary>
public sealed class DesenhoSecaoI : DesenhoBase
{
    private VmMarcaI? MarcaI => DataContext as VmMarcaI;

    private static bool InfoLaje(string modelo, out double esp, out double apoio)
    {
        esp = apoio = 0;
        if (modelo == "0" || !TabelasVPI.Lajes.TryGetValue(modelo ?? "", out var t)) return false;   // "0" = sem laje (SL5)
        esp = AgrupadorVigas.EspessuraNominal(modelo!);
        apoio = t.Apoio;
        return true;
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, ActualWidth, ActualHeight));
        var s = MarcaI?.Secao;
        if (s?.Bw is not double bw || s.Bs is not double bs || s.Ba is not double ba || s.H1 is not double h1 || s.H2 is not double h2
            || s.H3 is not double h3 || s.H4 is not double h4 || s.H5 is not double h5 || bw <= 0 || h3 <= 0)
        { Vazio(dc, "seção incompleta no modelo"); return; }
        var par = MarcaI!.ParDesenho;
        bool temE = InfoLaje(par?.Esq.Modelo ?? "", out var espE, out var apE);
        bool temD = InfoLaje(par?.Dir.Modelo ?? "", out var espD, out var apD);
        double capa = par is not null && Num.TryLer(par.Capa, out var c) ? c : 0;
        double hp = h1 + h2 + h3 + h4 + h5;
        double espMax = Math.Max(temE ? espE : 0, temD ? espD : 0);
        double h = hp + espMax + (espMax > 0 ? capa : 0);
        double bMax = Math.Max(bs, bw);
        double balanco = Math.Max(bMax * 0.45, 30);
        double larg = bMax + 2 * balanco;

        const double mE = 58, mD = 70, mS = 34, mI = 44;
        double esc = Math.Min((ActualWidth - mE - mD) / larg, (ActualHeight - mS - mI) / h);
        if (esc <= 0) return;
        double x0 = mE + (balanco + bMax / 2) * esc, y0 = mS + h * esc;   // origem = eixo, face inferior
        Point P(double x, double y) => new(x0 + x * esc, y0 - y * esc);

        double topo = hp + espMax;
        void LajeLado(bool tem, double esp, double apoio, int sinal, string rotulo)
        {
            if (!tem) { Escrever(dc, "(sem laje — informar)", P(sinal * (bs / 2 + balanco / 2), hp + 6), 10, Carga, centro: true); return; }
            double xi = sinal * (bs / 2 - apoio), xf = sinal * (bMax / 2 + balanco);
            dc.DrawRectangle(Laje, Contorno, new Rect(P(Math.Min(xi, xf), hp + esp), P(Math.Max(xi, xf), hp)));
            Escrever(dc, rotulo, P((xi + xf) / 2, hp + esp / 2), 10.5, centro: true, negrito: true);
        }
        LajeLado(temE, espE, apE, -1, $"{par?.Esq.Rotulo} · {par?.Esq.Modelo}");
        LajeLado(temD, espD, apD, +1, $"{par?.Dir.Rotulo} · {par?.Dir.Modelo}");
        if (temE && temD)
        {
            double xe = -(bs / 2 - apE), xd = bs / 2 - apD;
            dc.DrawRectangle(Concreto, Contorno, new Rect(P(xe, topo), P(xd, hp)));
            Escrever(dc, $"bf {Num.Txt(xd - xe)}", P(0, (topo + hp) / 2), 9.5, centro: true);
        }
        if (capa > 0 && espMax > 0)
        {
            dc.DrawRectangle(Capa, Contorno, new Rect(P(-(bMax / 2 + balanco), topo + capa), P(bMax / 2 + balanco, topo)));
            Escrever(dc, $"capa {Num.Txt(capa)}", P(bMax / 2 + balanco * 0.55, topo + capa / 2), 9.5, centro: true);
        }

        // pré-moldado I: mesa inferior, mísula, alma, mísula, mesa superior
        double y1 = h1, y2 = h1 + h2, y3 = y2 + h3, y4 = y3 + h4;
        dc.DrawGeometry(Concreto, Contorno, Poligono(
            P(-bw / 2, 0), P(bw / 2, 0), P(bw / 2, y1), P(ba / 2, y2), P(ba / 2, y3), P(bs / 2, y4), P(bs / 2, hp),
            P(-bs / 2, hp), P(-bs / 2, y4), P(-ba / 2, y3), P(-ba / 2, y2), P(-bw / 2, y1)));

        // cotas
        CotaH(dc, P(-bw / 2, 0).X, P(bw / 2, 0).X, y0 + 22, y0, $"bw {Num.Txt(bw)}");
        CotaH(dc, P(-bs / 2, h).X, P(bs / 2, h).X, mS - 16, P(0, hp).Y, $"bs {Num.Txt(bs)}");
        Escrever(dc, $"alma {Num.Txt(ba)}", P(0, y2 + h3 / 2), 9.5, Cota, centro: true, girar: -90);
        double xc = P(-(bMax / 2 + balanco), 0).X - 22;
        CotaV(dc, P(0, 0).Y, P(0, hp).Y, xc, P(-bw / 2, 0).X, $"h {Num.Txt(hp)}");
        double xd2 = P(bMax / 2 + balanco, 0).X + 20;
        CotaV(dc, P(0, 0).Y, P(0, y1).Y, xd2, P(bw / 2, 0).X, Num.Txt(h1));
        CotaV(dc, P(0, y1).Y, P(0, y2).Y, xd2 + 24, P(bw / 2, y1).X, Num.Txt(h2));
        CotaV(dc, P(0, y2).Y, P(0, y3).Y, xd2, P(ba / 2, y2).X, Num.Txt(h3));
        CotaV(dc, P(0, y3).Y, P(0, y4).Y, xd2 + 24, P(ba / 2, y3).X, Num.Txt(h4));
        CotaV(dc, P(0, y4).Y, P(0, hp).Y, xd2, P(bs / 2, y4).X, Num.Txt(h5));
    }
}

/// <summary>Viga I em elevação: vão de cálculo, apoios/engastes, cargas das duas lajes, cargas extras e parede.</summary>
public sealed class DesenhoElevacaoI : DesenhoBase
{
    private VmMarcaI? MarcaI => DataContext as VmMarcaI;

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, ActualWidth, ActualHeight));
        var m = MarcaI;
        double vao = m?.VaoDesenhoM ?? 0;
        if (m is null || vao <= 0) { Vazio(dc, "informe o vão de cálculo"); return; }

        double h = (m.Hp ?? 90) / 100;
        double hPar = Math.Max(0, Num.LerOuZero(m.HPar) is double hp && double.IsFinite(hp) ? hp : 0);
        const double mE = 30, mD = 30, mI = 52;
        double esc = (ActualWidth - mE - mD) / vao;
        double hVigaPx = Math.Max(h * esc, 16);
        double hParPx = Math.Min(hPar * esc, Math.Max(ActualHeight - mI - 110 - hVigaPx, 10));
        double yInf = ActualHeight - mI, ySup = yInf - hVigaPx;
        double X(double xm) => mE + xm * esc;

        if (hPar > 0)
        {
            dc.DrawRectangle(Parede, Contorno, new Rect(X(0), ySup - hParPx, vao * esc, hParPx));
            Escrever(dc, $"parede h = {Num.Txt(hPar)} m", new Point(X(vao / 2), ySup - hParPx / 2), 10.5, centro: true);
        }
        double yCargas = ySup - hParPx;
        if (m.Pares.Count > 0)
        {
            double yq = yCargas - 22;
            dc.DrawLine(PenCarga, new Point(X(0), yq), new Point(X(vao), yq));
            int n = Math.Max(6, (int)(vao * esc / 40));
            for (int i = 0; i <= n; i++)
            {
                double x = X(vao * i / n);
                dc.DrawLine(PenCarga, new Point(x, yq), new Point(x, yCargas - 2));
                dc.DrawLine(PenCarga, new Point(x - 2.5, yCargas - 6), new Point(x, yCargas - 2));
                dc.DrawLine(PenCarga, new Point(x + 2.5, yCargas - 6), new Point(x, yCargas - 2));
            }
            string txt = string.Join("   |   ", m.Pares.Select(p =>
                $"×{p.NPecas}: esq. {p.Esq.Modelo} vão {p.Esq.VaoLajeCm} cm ({p.Esq.Rev}+{p.Esq.Acd}) · dir. {p.Dir.Modelo} vão {p.Dir.VaoLajeCm} cm ({p.Dir.Rev}+{p.Dir.Acd}) kgf/m² · {p.Uso}"));
            Escrever(dc, txt, new Point(X(vao / 2), yq - 40), 10.5, Carga, centro: true);
            double g1 = Num.LerOuZero(m.ScG1), g2 = Num.LerOuZero(m.ScG2), q = Num.LerOuZero(m.ScQ);
            if (g1 > 0 || g2 > 0 || q > 0)
                Escrever(dc, $"cargas extras: SC-G1 {Num.Txt(g1)} · SC-G2 {Num.Txt(g2)} · SC-Q {Num.Txt(q)} tf/m",
                         new Point(X(vao / 2), yq - 22), 10, Carga, centro: true);
        }

        dc.DrawRectangle(Concreto, Contorno, new Rect(X(0), ySup, vao * esc, hVigaPx));

        // cargas pontuais (M2 — extensão)
        foreach (var p in m.Pontuais.Where(p => p.Ativa))
        {
            var c = p.Carga();
            if (c.X <= 0 || c.X >= vao) continue;
            double x = X(c.X), yTopo = yCargas - 46;
            var pen = new Pen(Carga, 2.2);
            dc.DrawLine(pen, new Point(x, yTopo), new Point(x, ySup - 2));
            dc.DrawLine(pen, new Point(x - 5, ySup - 9), new Point(x, ySup - 2));
            dc.DrawLine(pen, new Point(x + 5, ySup - 9), new Point(x, ySup - 2));
            var rot = Txt($"{p.Nome}: G1 {Num.Txt(c.G1)} · G2 {Num.Txt(c.G2)} · Q {Num.Txt(c.Q)} tf (x = {Num.Txt(c.X)} m)", 10, Carga, true);
            double xr = x + rot.Width + 8 > ActualWidth ? x - rot.Width - 4 : x + 4;
            dc.DrawRectangle(Brushes.White, null, new Rect(xr - 2, yTopo - rot.Height, rot.Width + 4, rot.Height));
            dc.DrawText(rot, new Point(xr, yTopo - rot.Height));
        }
        Escrever(dc, $"{m.Rotulo} — I pré-moldada h {Num.Txt(m.Hp ?? 0)} cm", new Point(X(vao / 2), (ySup + yInf) / 2), 10.5, centro: true, negrito: true);
        double engE = Num.LerOuZero(m.EngE), engD = Num.LerOuZero(m.EngD);
        foreach (var (xa, eng) in new[] { (0.0, engE), (vao, engD) })
        {
            if (eng > 0)
            {
                double s = xa == 0 ? -1 : 1;
                dc.DrawLine(new Pen(Brushes.Black, 2), new Point(X(xa), ySup - 6), new Point(X(xa), yInf + 6));
                for (int i = 0; i < 5; i++)
                {
                    double y = ySup - 4 + i * (hVigaPx + 10) / 5;
                    dc.DrawLine(PenFino, new Point(X(xa), y), new Point(X(xa) + s * 8, y + 6));
                }
                Escrever(dc, $"engaste {Num.Txt(eng)}", new Point(X(xa) + s * -2 + (xa == 0 ? 30 : -30), yInf + 18), 9.5, Cota, centro: true);
            }
            else
                dc.DrawGeometry(Brushes.White, Contorno, Poligono(new Point(X(xa), yInf), new Point(X(xa) - 8, yInf + 12), new Point(X(xa) + 8, yInf + 12)));
        }
        CotaH(dc, X(0), X(vao), yInf + 34, yInf + 14, $"vão de cálculo {Num.Txt(vao * 100)} cm");
    }
}
