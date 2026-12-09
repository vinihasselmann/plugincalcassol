namespace Cassol.Dimensionamento.Core.Pilares.PCalc;

// DiscretizaSecao, CurvaMr, CurvaMrRotEixos, ELS — porte de engine/pcalc_engine.py (mesma ordem de operações).

internal static class Concreto
{
    public static (double n, double ec2, double ecu) Parametros(double fck)
    {
        if (fck <= 0.5) return (2.0, 2.0, 3.5);
        double n = 1.4 + 23.4 * Math.Pow(0.9 - fck, 4.0);
        double ec2 = Math.Min(2.0 + 0.085 * Math.Pow(100.0 * fck - 50.0, 0.53), 2.6);
        double ecu = 2.6 + 35.0 * Math.Pow(0.9 - fck, 4.0);
        return (n, ec2, ecu);
    }

    /// <summary>Coordenadas y rotacionadas (−s·x + c·y) — só o y é usado nas somas.</summary>
    public static double[] YRot(List<double[]> coords, double teta)
    {
        double c = Math.Cos(teta), s = Math.Sin(teta);
        var y = new double[coords.Count];
        for (int i = 0; i < y.Length; i++) y[i] = -s * coords[i][0] + c * coords[i][1];
        return y;
    }
}

public static class DiscretizaSecao
{
    public static void Calcular(DadosPCalc d)
    {
        var s = d.Secao;
        if (s.TipoSecao != "Retangular") throw new NotSupportedException("Só seção Retangular (pilares Cassol).");
        int nSecao = d.Config.NSecao;
        double xm = s.Xm, ym = s.Ym, hx = s.Hx, hy = s.Hy;
        int nhx = Math.Max(10, (int)Math.Sqrt(hx * nSecao / hy));
        int nhy = Math.Max(10, nSecao / nhx);
        var c = new List<double[]>(nhx * nhy + 4);
        for (int iy = 0; iy < nhy; iy++)
            for (int ix = 0; ix < nhx; ix++)
                c.Add(new[] { (0.5 + ix) * hx / nhx - xm, (0.5 + iy) * hy / nhy - ym, hx * hy / nhx / nhy, hx / nhx, hy / nhy });
        c.Add(new[] { -xm, -ym, 0.0, 0.0, 0.0 });
        c.Add(new[] { hx - xm, -ym, 0.0, 0.0, 0.0 });
        c.Add(new[] { hx - xm, hy - ym, 0.0, 0.0, 0.0 });
        c.Add(new[] { -xm, hy - ym, 0.0, 0.0, 0.0 });
        d.Resultados.SecaoC = c;
        d.Resultados.SecaoS = d.Barras.Select(b => new[] { b[0] - xm, b[1] - ym, b[2] }).ToList();
    }
}

/// <summary>CurvaMr — diagrama de interação Mx × My por combinação (solver com estado entre chamadas: PC6).</summary>
public sealed class CurvaMr
{
    private readonly DadosPCalc _d;
    private readonly double _n, _ec2, _ecu, _fyd, _fcd, _ey;
    private readonly int _tipoCurvaC;
    private readonly List<double[]> _secaoC, _secaoS;
    private double _xAnterior, _limXMax, _limXMin;

    public static void Calcular(DadosPCalc d) => _ = new CurvaMr(d);

    private CurvaMr(DadosPCalc d)
    {
        _d = d;
        var cfg = d.Config;
        (_n, _ec2, _ecu) = Concreto.Parametros(cfg.Fck);
        _fyd = cfg.Fyk / cfg.GamaS;
        _fcd = cfg.Fck / cfg.GamaC;
        _secaoC = d.Resultados.SecaoC;
        _secaoS = d.Resultados.SecaoS;
        _tipoCurvaC = cfg.TipoCurvaC;
        _ey = _fyd / cfg.ModEs * 1000.0;

        int nGraf = cfg.NGraficoMr + 1;
        double gamaF = cfg.GamaF;
        double nrdMin = 0.0, nrdMax = 0.0;
        foreach (var p in _secaoC) nrdMin += Fc(-_ec2) * p[2];
        foreach (var p in _secaoS)
        {
            nrdMin += Fs(-_ec2) * p[2];
            nrdMax += Fs(10.0) * p[2];
        }
        var curvas = new List<double[][]>();
        for (int i = 0; i < d.Esforcos.Count; i++)
        {
            var e = d.Esforcos[i];
            var cur = new double[5][];
            for (int k = 0; k < 5; k++) cur[k] = new double[nGraf];
            double nd = e[0] * gamaF;
            for (int j = 0; j < nGraf; j++)
            {
                double teta = (j * 2) * Math.PI / (nGraf - 1);
                cur[0][j] = nd;
                cur[1][j] = teta;
                if (nrdMin <= nd && nd <= nrdMax)
                {
                    var mr = CalculaMr(nd, teta);
                    cur[2][j] = mr[0];
                    cur[3][j] = mr[1];
                    continue;
                }
                double nrd = nd < 0.0 ? Math.Abs(nrdMin) : Math.Abs(nrdMax);
                d.Erros.Nrd[i] = "A seção não resiste ao esforço normal solicitante (Nrd= " + UnForca(nrd) +
                                 " < Nsd= " + UnForca(Math.Abs(nd)) + ").";
                cur[2][j] = 0.0;
                cur[3][j] = 0.0;
            }
            curvas.Add(cur);
        }
        d.Resultados.CurvasMr = curvas;

        // curvas Nrd × Mrd (gráficos FCN)
        var cx = new List<double[]>();
        var cy = new List<double[]>();
        var me = MomExt(-_ec2);
        cx.Add(new[] { me[1], nrdMin });
        cy.Add(new[] { me[0], nrdMin });
        int meio = nGraf / 2;
        for (int i = 1; i < meio; i++)
        {
            double ndi = i * (nrdMax - nrdMin) / meio + nrdMin;
            cx.Add(new[] { CalculaMr(ndi, 0.0)[1], ndi });
            cy.Add(new[] { CalculaMr(ndi, 1.5707963267948966)[0], ndi });
        }
        me = MomExt(10.0);
        cx.Add(new[] { me[1], nrdMax });
        cy.Add(new[] { me[0], nrdMax });
        for (int i = 1; i < meio; i++)
        {
            double ndi = (-i) * (nrdMax - nrdMin) / meio + nrdMax;
            cx.Add(new[] { CalculaMr(ndi, Math.PI)[1], ndi });
            cy.Add(new[] { CalculaMr(ndi, 4.71238898038469)[0], ndi });
        }
        cx.Add(cx[0]);
        cy.Add(cy[0]);
        d.Resultados.CurvasNrdMrdx = cx;
        d.Resultados.CurvasNrdMrdy = cy;
    }

    /// <summary>Unidade padrão de força do programa: kN com 1 casa (tf × 10).</summary>
    internal static string UnForca(double v) => FormatoPCalc.Formatar(v * 10.0, 1) + "kN";

    private double Fc(double ec)
    {
        double f = 0.0;
        if (_tipoCurvaC == 0)
        {
            if (-_ec2 < ec && ec < 0.0) f = -0.85 * _fcd * (1.0 - Math.Pow(1.0 + ec / _ec2, _n));
            if (-_ecu * 1.0001 <= ec && ec <= -_ec2) f = -0.85 * _fcd;
        }
        return f;
    }

    private double Fs(double es)
    {
        double f = 0.0;
        double a = Math.Abs(es);
        if (a < _ey) f = es * _fyd / _ey - Fc(es);
        if (_ey <= a && a <= 10.1) f = _fyd * es / a - Fc(es);
        return f;
    }

    private (double soma, double fi, double ecg) FuncX(double xLn, double dd, double ycMin, double ycMax,
        double[] ycRot, double[] ysRot, double nd)
    {
        double fi = 0.0, ecg = 0.0, ec;
        double r = xLn / dd;
        if (r < _ecu / (_ecu + 10.0))
        {
            ec = -10.0 * xLn / (dd - xLn);
            fi = -ec / xLn;
            ecg = ec - fi * ycMin;
        }
        if (_ecu / (_ecu + 10.0) <= r && xLn / (ycMax - ycMin) <= 1.0)
        {
            ec = -_ecu;
            fi = -ec / xLn;
            ecg = ec - fi * ycMin;
        }
        if (1.0 < xLn / (ycMax - ycMin))
        {
            ec = -_ec2 * xLn / (xLn - (ycMax - ycMin) * (_ecu - _ec2) / _ecu);
            fi = -ec / xLn;
            ecg = ec - fi * ycMin;
        }
        double soma = 0.0;
        for (int k = 0; k < _secaoC.Count; k++) soma += Fc(ecg + ycRot[k] * fi) * _secaoC[k][2];
        for (int k = 0; k < _secaoS.Count; k++) soma += Fs(ecg + ysRot[k] * fi) * _secaoS[k][2];
        soma -= nd;
        return (soma, fi, ecg);
    }

    private double[] CalculaMr(double nd, double teta)
    {
        var yc = Concreto.YRot(_secaoC, teta);
        var ys = Concreto.YRot(_secaoS, teta);
        double ycMin = 1.0e11, ycMax = -1.0e11, ysMax = -1.0e11;
        foreach (var y in yc)
        {
            ycMin = J.Min(y, ycMin);
            ycMax = J.Max(y, ycMax);
        }
        foreach (var y in ys) ysMax = J.Max(y, ysMax);
        double dd = ysMax - ycMin;
        double x0, xu;
        if (teta == 0.0) { x0 = -dd; xu = 2.0 * dd; }
        else { x0 = _limXMin; xu = _limXMax; }
        double erroX = _d.Config.TolVarLn, erroNd = _d.Config.TolSomaN;
        int nCont = _d.Config.TolIt;
        double f0 = 0.0, fu = 0.0;
        while (true)
        {
            f0 = FuncX(x0, dd, ycMin, ycMax, yc, ys, nd).soma;
            if (f0 > 0.0) break;
            xu = x0; fu = f0;
            x0 -= x0 * 10.0;
        }
        while (true)
        {
            fu = FuncX(xu, dd, ycMin, ycMax, yc, ys, nd).soma;
            if (fu < 0.0) break;
            x0 = xu; f0 = fu;
            xu += xu * 10.0;
        }
        _limXMin = x0;
        _limXMax = xu;
        int cont = 0;
        double fi = 0.0, ecg = 0.0;
        while (true)
        {
            double xLn = cont == 0 && teta != 0.0 ? _xAnterior : (x0 * fu - xu * f0) / (fu - f0);
            var (soma, rfi, recg) = FuncX(xLn, dd, ycMin, ycMax, yc, ys, nd);
            if (soma < 0.0) { xu = xLn; fu = soma; }
            else { x0 = xLn; f0 = soma; }
            bool parar = false;
            if (Math.Abs((xLn - _xAnterior) / J.Max(xLn, _xAnterior)) < erroX && Math.Abs(soma) < erroNd)
            {
                parar = true; fi = rfi; ecg = recg;
            }
            if (cont >= nCont)
            {
                parar = true; fi = rfi; ecg = recg;
            }
            cont++;
            _xAnterior = xLn;
            if (parar) break;
        }
        double mrx = 0.0, mry = 0.0;
        for (int k = 0; k < _secaoC.Count; k++)
        {
            var p = _secaoC[k];
            double f = Fc(ecg + yc[k] * fi);
            mrx += f * p[2] * p[1] / 100.0;
            mry += f * p[2] * p[0] / 100.0;
        }
        for (int k = 0; k < _secaoS.Count; k++)
        {
            var p = _secaoS[k];
            double f = Fs(ecg + ys[k] * fi);
            mrx += f * p[2] * p[1] / 100.0;
            mry += f * p[2] * p[0] / 100.0;
        }
        return new[] { -mry, mrx };
    }

    private double[] MomExt(double e)
    {
        double mrx = 0.0, mry = 0.0;
        foreach (var p in _secaoC)
        {
            mrx += Fc(e) * p[2] * p[1] / 100.0;
            mry += Fc(e) * p[2] * p[0] / 100.0;
        }
        foreach (var p in _secaoS)
        {
            mrx += Fs(e) * p[2] * p[1] / 100.0;
            mry += Fs(e) * p[2] * p[0] / 100.0;
        }
        return new[] { -mry, mrx };
    }
}

/// <summary>Partes comuns de CurvaMrRotEixos e ELS (fc/fs com betaC; calculaMrd por bisseção; calculaEcMin).</summary>
public abstract class SecaoRot
{
    protected DadosPCalc D = null!;
    protected double N, Ec2, Ecu, BetaC, Fyd, Fcd, Ey, Nd;
    protected List<double[]> SecaoC = null!, SecaoS = null!;
    protected double[] Yc = null!, Ys = null!;
    protected double YCMin, YCMax, YAsMax, Dd;

    protected void Materiais(DadosPCalc d, double betaC, bool fluencia)
    {
        var cfg = d.Config;
        D = d;
        (N, Ec2, Ecu) = Concreto.Parametros(cfg.Fck);
        BetaC = betaC;
        Fyd = cfg.Fyk / cfg.GamaS;
        Fcd = cfg.Fck / cfg.GamaC;
        Ey = Fyd / cfg.ModEs * 1000.0;
        if (fluencia && (cfg.ConsiderarFluencia == 1 || (cfg.ConsiderarFluencia == 2 && d.Secao.LambdaMax > 90)))
        {
            Ec2 *= 1.0 + cfg.CoefF;
            Ecu *= 1.0 + cfg.CoefF;
        }
        SecaoC = d.Resultados.SecaoC;
        SecaoS = d.Resultados.SecaoS;
    }

    protected void SecRot(double teta)
    {
        Yc = Concreto.YRot(SecaoC, teta);
        Ys = Concreto.YRot(SecaoS, teta);
        YCMin = 1.0e11; YCMax = -1.0e11; YAsMax = -1.0e11;
        foreach (var y in Yc)
        {
            YCMin = J.Min(y, YCMin);
            YCMax = J.Max(y, YCMax);
        }
        foreach (var y in Ys) YAsMax = J.Max(y, YAsMax);
        Dd = YAsMax - YCMin;
    }

    protected double Fc(double ec)
    {
        double f = 0.0;
        if (-Ec2 < ec && ec < 0.0) f = -BetaC * Fcd * (1.0 - Math.Pow(1.0 + ec / Ec2, N));
        if (ec <= -Ec2) f = -BetaC * Fcd;
        return f;
    }

    protected double Fs(double es)
    {
        double f = 0.0;
        double a = Math.Abs(es);
        if (a < Ey) f = es * Fyd / Ey - Fc(es);
        if (Ey <= a) f = Fyd * es / a - Fc(es);
        return f;
    }

    private (double soma, double fi, double ecg) FuncX(double xLn, double ec, double es, double e37)
    {
        double fi = 0.0, ecg = 0.0;
        if (ec != 0.0)
        {
            fi = -ec / xLn;
            ecg = ec - fi * YCMin;
        }
        if (es != 0.0)
        {
            ec = -es * xLn / (Dd - xLn);
            fi = -ec / xLn;
            ecg = ec - fi * YCMin;
        }
        if (e37 != 0.0)
        {
            ec = e37 * xLn / (xLn - (YCMax - YCMin) * (Ecu - Ec2) / Ecu);
            fi = -ec / xLn;
            ecg = ec - fi * YCMin;
        }
        double soma = 0.0;
        for (int k = 0; k < SecaoC.Count; k++) soma += Fc(ecg + Yc[k] * fi) * SecaoC[k][2];
        for (int k = 0; k < SecaoS.Count; k++) soma += Fs(ecg + Ys[k] * fi) * SecaoS[k][2];
        soma -= Nd;
        return (soma, fi, ecg);
    }

    protected (double fi, double ecg) Bissecao(double ec, double es, double e37)
    {
        double xMin = -Dd, xMax = 2.0 * Dd;
        double erroX = D.Config.TolVarLn, erroNd = D.Config.TolSomaN;
        int nCont = D.Config.TolIt;
        int cont = 0;
        double xAnt = 0.0;
        while (true)
        {
            double xLn = (xMin + xMax) / 2.0;
            var (soma, fi, ecg) = FuncX(xLn, ec, es, e37);
            if (soma < 0.0)
            {
                if (xLn > 0.0) xMax = xLn;
                else if (es == 0.0) xMin = xLn;
                else { xMax = xLn; xMin = 2.0 * xMin; }
            }
            else if (xLn > 0.0)
            {
                xMin = xLn;
                if (xLn / Dd >= 1.0) xMax = 2.0 * xMax;
            }
            else if (es == 0.0)
            {
                xMax = xLn;
                xMin = 2.0 * xMin;
            }
            else xMin = xLn;
            bool parar = Math.Abs((xLn - xAnt) / J.Max(xLn, xAnt)) < erroX || Math.Abs(soma) < erroNd;
            if (cont >= nCont) parar = true;
            cont++;
            xAnt = xLn;
            if (parar) return (fi, ecg);
        }
    }

    protected double CalculaEcMin(double nd)
    {
        double ecMin = -Ecu, ecMax = 10.0;
        double erroNd = D.Config.TolSomaN;
        int nCont = D.Config.TolIt;
        int cont = 0;
        double eci = 0.0;
        if (nd != 0.0)
        {
            while (true)
            {
                double soma = 0.0;
                eci = (ecMin + ecMax) / 2.0;
                foreach (var p in SecaoC) soma += Fc(eci) * p[2];
                foreach (var p in SecaoS) soma += Fs(eci) * p[2];
                soma -= nd;
                if (soma < 0.0) ecMin = eci;
                else ecMax = eci;
                bool parar = Math.Abs(soma) < erroNd;
                if (cont >= nCont) parar = true;
                cont++;
                if (parar) break;
            }
        }
        return eci;
    }
}

/// <summary>CurvaMrRotEixos — momento × curvatura numa direção; Mu.</summary>
public sealed class CurvaMrRotEixos : SecaoRot
{
    public List<double[]> Curva(DadosPCalc d, double nd, double teta, double gamaF3, double betaC)
    {
        Nd = nd / gamaF3;
        Materiais(d, betaC, fluencia: true);
        SecRot(teta);
        var mRot = new List<double[]>();
        var (ndMin, ndMax) = NdLim();
        if (ndMin <= nd && nd <= ndMax)
        {
            double ecMin = CalculaEcMin(nd);
            double nEc = 1.0;
            double nEcMax = d.Config.NGraficoMomCruv;
            var mi = new[] { M0(ecMin), ecMin, 0.0, ecMin, ecMin, ecMin };
            mRot.Add(mi);
            while (mi[3] > -Ecu && mi[4] < 10.0 && mi[5] > -Ec2 && nEc <= nEcMax)
            {
                mi = Mrd(ecMin + (-Ecu - ecMin) * nEc / nEcMax, 0.0, 0.0);
                if (mi[4] > 10.0) mi = Mrd(0.0, 10.0, 0.0);
                if (mi[5] < -Ec2) mi = Mrd(0.0, 0.0, -Ec2);
                if (mi[3] >= -Ecu && mi[4] <= 10.0 && mi[5] >= -Ec2) mRot.Add(mi);
                nEc += 1.0;
            }
        }
        return mRot;
    }

    public double CalculaMu(DadosPCalc d, double nd, double teta)
    {
        Nd = nd;
        Materiais(d, 0.85, fluencia: false);
        SecRot(teta);
        var m = Mrd(-Ecu, 0.0, 0.0);
        if (m[4] > 10.0) m = Mrd(0.0, 10.0, 0.0);
        if (m[5] < -Ec2) m = Mrd(0.0, 0.0, -Ec2);
        return m[0];
    }

    private double[] Mrd(double ec, double es, double e37)
    {
        var (fi, ecg) = Bissecao(ec, es, e37);
        double m0 = 0.0;
        for (int k = 0; k < SecaoC.Count; k++) m0 = m0 + Fc(ecg + Yc[k] * fi) * SecaoC[k][2] * Yc[k] / 100.0;
        for (int k = 0; k < SecaoS.Count; k++) m0 = m0 + Fs(ecg + Ys[k] * fi) * SecaoS[k][2] * Ys[k] / 100.0;
        return new[]
        {
            m0, ecg, fi * 100.0, ecg + YCMin * fi, ecg + YAsMax * fi,
            ecg + (YCMin + (YCMax - YCMin) * (Ecu - Ec2) / Ecu) * fi,
        };
    }

    private (double ndMin, double ndMax) NdLim()
    {
        double ndMax = 0.0, ndMin = 0.0;
        foreach (var p in SecaoC) ndMin += Fc(-Ec2) * p[2];
        foreach (var p in SecaoS)
        {
            ndMin += Fs(-Ec2) * p[2];
            ndMax += Fs(10.0) * p[2];
        }
        return (ndMin, ndMax);
    }

    private double M0(double e)
    {
        double m0 = 0.0;
        for (int k = 0; k < SecaoC.Count; k++) m0 += Fc(e) * SecaoC[k][2] * Yc[k] / 100.0;
        for (int k = 0; k < SecaoS.Count; k++) m0 += Fs(e) * SecaoS[k][2] * Ys[k] / 100.0;
        return m0;
    }
}

/// <summary>ELS — rigidez secante para (Nd, Mx, My); usada no método 5.</summary>
public sealed class ELS : SecaoRot
{
    private double _mExtX, _mExtY, _mExt, _erroM, _erroLN;
    private int _nCont;

    /// <summary>[θLN, εcg, 1/r, Mint,x, Mint,y, 1/r x, 1/r y, EI x, EI y].</summary>
    public double[] Calcula(DadosPCalc d, double nsd, double mExtX, double mExtY, bool fluencia, double betaC)
    {
        Nd = nsd;
        _mExtX = mExtX;
        _mExtY = mExtY;
        _mExt = Math.Sqrt(Math.Pow(mExtX, 2.0) + Math.Pow(mExtY, 2.0));
        _nCont = d.Config.TolIt;
        _erroM = d.Config.TolSomaN;
        _erroLN = d.Config.TolVarLn;
        Materiais(d, betaC, fluencia);
        double tetaLn = 0.0, ecg = 0.0, curv = 0.0;
        double mIntX = 0.0, mIntY = 0.0, curvX = 0.0, curvY = 0.0, eiX = 0.0, eiY = 0.0;
        double delta = Math.PI / 180;
        double tol = 100.0 * _erroLN * Math.PI / 180.0;
        if (Math.Abs(mExtX) + Math.Abs(mExtY) != 0.0)
        {
            double t0 = Math.Atan(mExtY / mExtX);
            if (mExtX < 0.0) t0 += Math.PI;
            var m0 = Func(t0);
            if (Math.Abs(m0[0]) < tol)
            {
                tetaLn = t0; ecg = m0[3]; curv = m0[4]; mIntX = m0[1]; mIntY = m0[2];
                curvX = m0[4] * Math.Cos(t0);
                curvY = m0[4] * Math.Sin(t0);
                if (Math.Abs(mIntX) > 1.0e-4) eiX = mIntX / curvX * 1000.0;
                if (Math.Abs(mIntY) > 1.0e-4) eiY = mIntY / curvY * 1000.0;
            }
            else
            {
                double t1 = t0 + delta;
                var m1 = Func(t1);
                if (Math.Abs(m0[0]) < Math.Abs(m1[0])) delta = -delta * 1.0;
                int cont = 0;
                while (true)
                {
                    bool parar = false;
                    if (m1[0] * m0[0] > 0.0)
                    {
                        t0 = t1; m0 = m1;
                        t1 = t0 + delta;
                        m1 = Func(t1);
                    }
                    else
                    {
                        double f0 = m0[0], x0 = t0, fu = m1[0], xu = t1;
                        int cont2 = 0;
                        while (true)
                        {
                            bool parar2 = false;
                            double xi = (x0 * fu - xu * f0) / (fu - f0);
                            var fi = Func(xi);
                            if (fi[0] < 0.0) { xu = xi; fu = fi[0]; }
                            else { x0 = xi; f0 = fi[0]; }
                            if (Math.Abs(fi[0]) < tol)
                            {
                                tetaLn = xi; ecg = fi[3]; curv = fi[4]; mIntX = fi[1]; mIntY = fi[2];
                                curvX = fi[4] * Math.Cos(xi);
                                curvY = fi[4] * Math.Sin(xi);
                                if (Math.Abs(mIntX) > 1.0e-4) eiX = mIntX / curvX * 1000.0;
                                if (Math.Abs(mIntY) > 1.0e-4) eiY = mIntY / curvY * 1000.0;
                                parar2 = true;
                            }
                            if (cont2 >= _nCont) parar2 = true;
                            cont2++;
                            if (parar2) break;
                        }
                        parar = true;
                    }
                    if (cont >= _nCont) parar = true;
                    cont++;
                    if (parar) break;
                }
            }
        }
        else
        {
            tetaLn = 0.0;
            ecg = CalculaEcMin(Nd);
            curv = 0.0;
        }
        return new[] { tetaLn, ecg, curv, mIntX, mIntY, curvX, curvY, eiX, eiY };
    }

    private double[] Mrd(double ec, double es, double e37)
    {
        var (fi, ecg) = Bissecao(ec, es, e37);
        double mrx = 0.0, mry = 0.0;
        for (int k = 0; k < SecaoC.Count; k++)
        {
            var p = SecaoC[k];
            double f = Fc(ecg + Yc[k] * fi);
            mrx += f * p[2] * p[1] / 100.0;
            mry += f * p[2] * p[0] / 100.0;
        }
        for (int k = 0; k < SecaoS.Count; k++)
        {
            var p = SecaoS[k];
            double f = Fs(ecg + Ys[k] * fi);
            mrx += f * p[2] * p[1] / 100.0;
            mry += f * p[2] * p[0] / 100.0;
        }
        return new[]
        {
            mrx, -mry, ecg, fi * 100.0, ecg + YCMin * fi, ecg + YAsMax * fi,
            ecg + (YCMin + (YCMax - YCMin) * (Ecu - Ec2) / Ecu) * fi,
        };
    }

    private double[] Angulos(double[] res)
    {
        double tMe = Math.Atan(_mExtY / _mExtX);
        if (_mExtX < 0.0) tMe += Math.PI;
        double tMi = Math.Atan(res[1] / res[0]);
        if (res[0] < 0.0) tMi += Math.PI;
        double dif = tMe - tMi;
        if (Math.Abs(dif) > Math.PI)
        {
            if (tMe < 0.0) tMe = Math.PI * 2 + tMe;
            if (tMi < 0.0) tMi = Math.PI * 2 + tMi;
            dif = tMe - tMi;
        }
        return new[] { dif, res[0], res[1], res[2], res[3] };
    }

    private double[] Func(double teta)
    {
        var mInt = new double[5];
        SecRot(teta);
        double x0 = CalculaEcMin(Nd);
        double f0 = 0.0;
        double xu = -Ecu;
        var res = Mrd(xu, 0.0, 0.0);
        if (res[5] > 10.0) res = Mrd(0.0, 10.0, 0.0);
        if (res[6] < -Ec2) res = Mrd(0.0, 0.0, -Ec2);
        xu = res[4];
        double fu = Math.Sqrt(Math.Pow(res[0], 2.0) + Math.Pow(res[1], 2.0));
        if (_mExt < fu)
        {
            int cont = 0;
            while (true)
            {
                bool parar = false;
                double xi = (_mExt - f0) * (xu - x0) / (fu - f0) + x0;
                res = Mrd(xi, 0.0, 0.0);
                double fi = Math.Sqrt(Math.Pow(res[0], 2.0) + Math.Pow(res[1], 2.0));
                if (fi < _mExt) { x0 = xi; f0 = fi; }
                else { xu = xi; fu = fi; }
                if (Math.Abs((_mExt - fi) / _mExt) < _erroM)
                {
                    parar = true;
                    mInt = Angulos(res);
                }
                if (cont >= _nCont) parar = true;
                cont++;
                if (parar) break;
            }
        }
        else mInt = Angulos(res);
        return mInt;
    }
}
