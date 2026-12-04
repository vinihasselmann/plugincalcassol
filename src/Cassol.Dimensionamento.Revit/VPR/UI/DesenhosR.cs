using System.Windows;
using System.Windows.Media;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Revit.UI;

namespace Cassol.Dimensionamento.Revit.VPR.UI;

/// <summary>
/// Seção R cotada (retângulo bw × h do modelo). Se a caixa "Laje" estiver ligada, desenha a laje (LPxx + capa) apoiada
/// num dos lados; se a "Parede" estiver ligada, o início da parede (20 cm) sobre a viga. A seção final é escolhida pelo
/// plugin (RR1–RR8) — o desenho mostra a do modelo.
/// </summary>
public sealed class DesenhoSecaoR : DesenhoBase
{
    private VmMarcaR? MarcaR => DataContext as VmMarcaR;

    private static double Espessura(string modelo)
    {
        try { return AgrupadorVigas.EspessuraNominal(modelo); }
        catch (Exception ex) when (ex is FormatException or ArgumentOutOfRangeException or ArgumentException) { return 0; }
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, ActualWidth, ActualHeight));
        var m = MarcaR;
        if (m?.Bw is not double bw || m.H is not double h || bw <= 0 || h <= 0)
        { Vazio(dc, "seção incompleta no modelo"); return; }

        double esp = m.LajeLigada ? Espessura(m.Laje) : 0;
        double capa = esp > 0 ? Math.Max(0, Num.LerOuZero(m.Capa) is double c && double.IsFinite(c) ? c : 0) : 0;
        bool parede = m.ParedeLigada;
        double hParDes = parede ? Math.Max(h * 0.35, 15) : 0;     // trecho de parede desenhado (ilustrativo)
        double balanco = esp > 0 ? Math.Max(bw * 1.2, 35) : 0;
        double larg = bw + balanco, alt = h + Math.Max(hParDes, capa);

        const double mE = 58, mD = 62, mS = 34, mI = 44;
        double esc = Math.Min((ActualWidth - mE - mD) / Math.Max(larg, bw * 1.6), (ActualHeight - mS - mI) / alt);
        if (esc <= 0) return;
        double x0 = mE + (balanco > 0 ? 0 : (ActualWidth - mE - mD - bw * esc) / 2), y0 = ActualHeight - mI;
        Point P(double x, double y) => new(x0 + x * esc, y0 - y * esc);

        // laje apoiada no topo da viga, à direita (topo da laje = topo da viga + capa)
        if (esp > 0)
        {
            double xi = bw / 2;
            dc.DrawRectangle(Laje, Contorno, new Rect(P(xi, h), P(bw + balanco, h - esp)));
            Escrever(dc, m.Laje, P(bw + balanco * 0.55, h - esp / 2), 10.5, centro: true, negrito: true);
            if (capa > 0)
            {
                dc.DrawRectangle(Capa, Contorno, new Rect(P(xi, h + capa), P(bw + balanco, h)));
                Escrever(dc, $"capa {Num.Txt(capa)}", P(bw + balanco * 0.55, h + capa / 2), 9.5, centro: true);
            }
        }

        // parede sobre a viga (20 cm, centrada)
        if (parede)
        {
            double ep = Math.Min(20, bw), xp = (bw - ep) / 2;
            dc.DrawRectangle(Parede, Contorno, new Rect(P(xp, h + hParDes), P(xp + ep, h)));
            string hp = Num.LerOuZero(m.HPar) is double v && v > 0 ? $"parede {Num.Txt(v)} m" : "parede";
            Escrever(dc, hp, P(bw / 2, h + hParDes / 2), 9.5, centro: true, girar: -90);
        }

        // viga R
        dc.DrawRectangle(Concreto, Contorno, new Rect(P(0, h), P(bw, 0)));
        Escrever(dc, m.Rotulo, P(bw / 2, h / 2), 11, centro: true, negrito: true);

        CotaH(dc, P(0, 0).X, P(bw, 0).X, y0 + 22, y0, $"bw {Num.Txt(bw)}");
        CotaV(dc, P(0, 0).Y, P(0, h).Y, x0 - 22, x0, $"h {Num.Txt(h)}");
        Escrever(dc, "seção do modelo — a final é escolhida pelo plugin", new Point(ActualWidth / 2, 12), 9.5, Brushes.Gray, centro: true);
    }
}

/// <summary>Viga R em elevação: vão de cálculo, apoios, parede e laje (se ligadas) e cargas pontuais.</summary>
public sealed class DesenhoElevacaoR : DesenhoBase
{
    private VmMarcaR? MarcaR => DataContext as VmMarcaR;

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, ActualWidth, ActualHeight));
        var m = MarcaR;
        double vao = m?.VaoDesenhoM ?? 0;
        if (m is null || vao <= 0) { Vazio(dc, "informe o vão de cálculo"); return; }

        double h = (m.H ?? 50) / 100;
        double hPar = m.ParedeLigada && Num.LerOuZero(m.HPar) is double hp && double.IsFinite(hp) ? Math.Max(0, hp) : 0;
        const double mE = 30, mD = 30, mI = 52;
        double esc = (ActualWidth - mE - mD) / vao;
        double hVigaPx = Math.Max(h * esc, 16);
        double hParPx = Math.Min(hPar * esc, Math.Max(ActualHeight - mI - 100 - hVigaPx, 10));
        double yInf = ActualHeight - mI, ySup = yInf - hVigaPx;
        double X(double xm) => mE + xm * esc;

        if (hPar > 0)
        {
            dc.DrawRectangle(Parede, Contorno, new Rect(X(0), ySup - hParPx, vao * esc, hParPx));
            Escrever(dc, $"parede h = {Num.Txt(hPar)} m", new Point(X(vao / 2), ySup - hParPx / 2), 10.5, centro: true);
        }
        double yCargas = ySup - hParPx;

        if (m.LajeLigada)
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
            Escrever(dc, $"laje {m.Laje}: vão {m.VaoLajeCm} cm · rev {m.Rev} + acd {m.Acd} kgf/m² · capa {m.Capa} · {m.Uso}",
                     new Point(X(vao / 2), yq - 14), 10.5, Carga, centro: true);
        }
        else if (hPar <= 0)
            Escrever(dc, "sem laje e sem parede (R de fechamento: só peso próprio e cargas pontuais)",
                     new Point(X(vao / 2), ySup - 40), 10, Brushes.Gray, centro: true);

        dc.DrawRectangle(Concreto, Contorno, new Rect(X(0), ySup, vao * esc, hVigaPx));
        Escrever(dc, $"{m.Rotulo} — R h {Num.Txt(m.H ?? 0)} cm (modelo)", new Point(X(vao / 2), (ySup + yInf) / 2), 10.5, centro: true, negrito: true);
        foreach (var xa in new[] { 0.0, vao })
            dc.DrawGeometry(Brushes.White, Contorno, Poligono(new Point(X(xa), yInf), new Point(X(xa) - 8, yInf + 12), new Point(X(xa) + 8, yInf + 12)));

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
        CotaH(dc, X(0), X(vao), yInf + 34, yInf + 14, $"vão de cálculo {Num.Txt(vao * 100)} cm");
    }
}
