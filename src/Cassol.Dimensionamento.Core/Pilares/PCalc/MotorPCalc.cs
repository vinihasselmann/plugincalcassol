namespace Cassol.Dimensionamento.Core.Pilares.PCalc;

// CalculaMomCurv, AlphaB, CalculaEsforcos (2ª ordem, métodos 1–5), CalculaFs, CalculaFsMomentoMin, verifica e Dimensiona —
// porte de engine/pcalc_engine.py (mesma ordem de operações).

public static class MomCurv
{
    private static readonly double[] Angulos = { 0.0, Math.PI, 1.5707963267948966, 4.71238898038469 };

    public static void Calcular(DadosPCalc d)
    {
        var r = d.Resultados;
        var cfg = d.Config;
        var curvas = new List<List<double[]>?>[8];
        for (int k = 0; k < 8; k++) curvas[k] = new();
        var eis = new List<double[]?>[4];
        for (int k = 0; k < 4; k++) eis[k] = new();
        for (int i = 0; i < d.Esforcos.Count; i++)
        {
            if (d.Erros.Nrd[i] == null)
            {
                double nsd = d.Esforcos[i][0] * cfg.GamaF;
                var sem = Angulos.Select(t => new CurvaMrRotEixos().Curva(d, nsd, t, 1.0, 0.85)).ToArray();
                var com = Angulos.Select(t => new CurvaMrRotEixos().Curva(d, nsd, t, cfg.GamaF3, 1.1)).ToArray();
                for (int k = 0; k < 4; k++)
                {
                    curvas[k].Add(sem[k]);
                    curvas[4 + k].Add(com[k]);
                }
                for (int k = 0; k < 4; k++)
                {
                    double mu = new CurvaMrRotEixos().CalculaMu(d, nsd, Angulos[k]);
                    eis[k].Add(EiAprox(com[k], mu / cfg.GamaF3));
                }
            }
            else
            {
                for (int k = 0; k < 8; k++) curvas[k].Add(null);
                for (int k = 0; k < 4; k++) eis[k].Add(null);
            }
        }
        r.MomCurv = curvas;
        r.EiSecX1 = eis[0];
        r.EiSecX2 = eis[1];
        r.EiSecY1 = eis[2];
        r.EiSecY2 = eis[3];
    }

    private static double[] EiAprox(List<double[]> curva, double mi)
    {
        double ei = 0.0, fi = 0.0;
        for (int j = 0; j < curva.Count - 1; j++)
        {
            double m1 = curva[j][0], m2 = curva[j + 1][0];
            double fi1 = curva[j][2], fi2 = curva[j + 1][2];
            if (!(Math.Abs(m1) < Math.Abs(mi) && Math.Abs(mi) <= Math.Abs(m2))) continue;
            double fiI = (mi - m1) * (fi2 - fi1) / (m2 - m1) + fi1;
            ei = mi / fiI;
            fi = fiI;
        }
        return new[] { ei, mi, fi };
    }
}

public sealed class CalculaEsforcos
{
    public const string Msg2Ord = "A determinação dos efeitos de 2ª ordem não convergiu com o número máximo iterações.";

    private readonly DadosPCalc _d;
    private readonly int _n = 3;
    private const int NItMax = 100;
    private readonly int _tipoVinculacao;
    private readonly double _ac, _fcd, _l, _lFlamb;
    private readonly bool _limMb;

    public static double? AlphaB(int tipoVinc, double mdTopo, double mdBase)
    {
        double abCal = 1.0;
        double? ab = null;
        if (tipoVinc == 1)
        {
            double ma = Math.Max(Math.Abs(mdTopo), Math.Abs(mdBase));
            double mb = Math.Min(Math.Abs(mdTopo), Math.Abs(mdBase));
            if (mdTopo * -mdBase < 0.0) mb = -mb;
            if (ma != 0.0) abCal = 0.6 + 0.4 * mb / ma;
            ab = Math.Min(1.0, Math.Max(abCal, 0.4));
        }
        if (tipoVinc == 2)
        {
            double ma = -mdBase;
            double mc = (mdTopo - mdBase) / 2.0;
            if (ma != 0.0) abCal = 0.8 + 0.2 * mc / ma;
            ab = Math.Min(1.0, Math.Max(abCal, 0.85));
        }
        return ab;
    }

    public static void Calcular(DadosPCalc d) => _ = new CalculaEsforcos(d);

    private CalculaEsforcos(DadosPCalc d)
    {
        _d = d;
        var cfg = d.Config;
        var s = d.Secao;
        _tipoVinculacao = s.TipoVinculacao;
        double gf = cfg.GamaF;
        double hx = s.Hx / 100.0;
        double hy = s.Hy / 100.0;
        _ac = s.AreaAc;
        _fcd = cfg.Fck / cfg.GamaC;
        _l = s.L / 100.0;
        _lFlamb = 0.0;
        if (_tipoVinculacao == 1) _lFlamb = _l * 100.0;
        if (_tipoVinculacao == 2) _lFlamb = 2.0 * _l * 100.0;
        _limMb = cfg.LimMb;
        int met = cfg.MetodoSegOrd;
        int c2 = cfg.Calcular2ord;
        if (met == 4 || met == 5) _n = 11;
        long lambX = s.LambdaX, lambY = s.LambdaY;
        var nsdL = new List<double>();
        var msxd = new List<double[]?>();
        var msyd = new List<double[]?>();
        var msxd2 = new List<double[]?>();
        var msyd2 = new List<double[]?>();
        var msdMin = new List<double[]>();
        double msxMin = 0.0, msyMin = 0.0, msx2Min = 0.0, msy2Min = 0.0;
        for (int i = 0; i < d.Esforcos.Count; i++)
        {
            var e = d.Esforcos[i];
            double nsd = gf * e[0];
            nsdL.Add(nsd);
            if (_tipoVinculacao == 0)
            {
                msxd.Add(new[] { gf * e[1] });
                msyd.Add(new[] { gf * e[2] });
                msxd2.Add(msxd[i]);
                msyd2.Add(msyd[i]);
                if (cfg.LimMomentoMin)
                {
                    msx2Min = msxMin = Math.Abs(nsd * (0.015 + 0.03 * hy));
                    msy2Min = msyMin = Math.Abs(nsd * (0.015 + 0.03 * hx));
                }
            }
            if (_tipoVinculacao != 0)
            {
                if (d.Erros.Nrd[i] == null)
                {
                    double mxT = gf * e[1];
                    double mxB = gf * e[3];
                    msxd.Add(M1(mxT, mxB));
                    SegOrdem(msxd2, msxd[i]!, nsd, hy, mxT, mxB, 'x', i, lambX, met, c2);
                    double myT = gf * -e[2];
                    double myB = gf * -e[4];
                    if (cfg.ConsiderarFluencia == 0 && nsd < 0.0)
                        throw new NotSupportedException("considerarFluencia = 0 (calculaMomentoF) — código morto (PC1).");
                    msyd.Add(M1(myT, myB));
                    SegOrdem(msyd2, msyd[i]!, nsd, hx, myT, myB, 'y', i, lambY, met, c2);
                    if (met == 5)
                    {
                        if (c2 == 1 && nsd < 0.0)
                        {
                            var m2 = P5(nsd, mxT, mxB, myT, myB, i, "m", true, true);
                            msxd2.Add(m2[0]);
                            msyd2.Add(m2[1]);
                        }
                        if (c2 == 2 && nsd < 0.0)
                        {
                            bool cx = true;
                            double abx = AlphaB(_tipoVinculacao, mxT, mxB)!.Value;
                            double e1x = Math.Max(Math.Abs(mxT), Math.Abs(mxB)) / Math.Abs(nsd);
                            long l1x = J.Round(Math.Min(90.0, Math.Max(35.0, (25.0 + 12.5 * e1x / hy) / abx)));
                            if (lambX < l1x) cx = false;
                            bool cy = true;
                            double aby = AlphaB(_tipoVinculacao, myT, myB)!.Value;
                            double e1y = Math.Max(Math.Abs(myT), Math.Abs(myB)) / Math.Abs(nsd);
                            long l1y = J.Round(Math.Min(90.0, Math.Max(35.0, (25.0 + 12.5 * e1y / hx) / aby)));
                            if (lambY < l1y) cy = false;
                            var m2 = P5(nsd, mxT, mxB, myT, myB, i, "m", cx, cy);
                            msxd2.Add(m2[0]);
                            msyd2.Add(m2[1]);
                        }
                    }
                    if (cfg.LimMomentoMin)
                    {
                        msx2Min = msxMin = Math.Abs(nsd * (0.015 + 0.03 * hy));
                        msy2Min = msyMin = Math.Abs(nsd * (0.015 + 0.03 * hx));
                        if (c2 != 3 && nsd < 0.0)
                        {
                            double e1 = Math.Max(Math.Abs(mxT), Math.Abs(mxB)) / Math.Abs(nsd);
                            double lamb1 = Math.Min(90.0, Math.Max(35.0, (25.0 + 12.5 * e1 / hy) / 1.0));
                            if (lambX > lamb1 || c2 == 1) msx2Min = M2Min(nsd, hy, msxMin, 'x', i, lambX, met, msx2Min);
                            if (lambY > lamb1 || c2 == 1) msy2Min = M2Min(nsd, hx, msyMin, 'y', i, lambY, met, msy2Min);
                        }
                    }
                }
                else
                {
                    msxd.Add(null);
                    msxd2.Add(null);
                    msyd.Add(null);
                    msyd2.Add(null);
                }
            }
            msdMin.Add(new[] { msxMin, msyMin, msx2Min, msy2Min, 0.0 });
        }
        var r = d.Resultados;
        r.Nsd = nsdL;
        r.Msxd = msxd;
        r.Msyd = msyd;
        r.Msxd2 = msxd2;
        r.Msyd2 = msyd2;
        r.MomentoMin = msdMin;
    }

    private void SegOrdem(List<double[]?> lista2, double[] md1, double nsd, double h, double mT, double mB, char eixo,
        int comb, long lamb, int met, int c2)
    {
        if (c2 == 1 && nsd < 0.0 && met != 5) lista2.Add(Metodo(met, nsd, h, md1, mT, mB, eixo, comb, lamb));
        if (c2 == 2 && nsd < 0.0 && met != 5)
        {
            double ab = AlphaB(_tipoVinculacao, mT, mB)!.Value;
            double e1 = Math.Max(Math.Abs(mT), Math.Abs(mB)) / Math.Abs(nsd);
            long lamb1 = J.Round(Math.Min(90.0, Math.Max(35.0, (25.0 + 12.5 * e1 / h) / ab)));
            lista2.Add(lamb >= lamb1 ? Metodo(met, nsd, h, md1, mT, mB, eixo, comb, lamb) : md1);
        }
        if (c2 == 3 || nsd >= 0.0) lista2.Add(md1);
    }

    private double[] Metodo(int met, double nsd, double h, double[] md1, double mT, double mB, char eixo, int comb, long lamb)
    {
        return met switch
        {
            1 => P1(nsd, h, md1),
            2 => P2(nsd, h, md1),
            3 => P3(nsd, h, md1, comb, eixo, lamb),
            4 => P4(nsd, mT, mB, eixo, comb, "m"),
            _ => throw new ArgumentOutOfRangeException(nameof(met)),
        };
    }

    private double M2Min(double nsd, double h, double mMin, char eixo, int comb, long lamb, int met, double atual)
    {
        var tres = new[] { mMin, mMin, mMin };
        if (met == 1) return P1(nsd, h, tres)[1];
        if (met == 2) return P2(nsd, h, tres)[1];
        if (met == 3) return P3(nsd, h, tres, comb, eixo, lamb)[1];
        double[] arr;
        if (met == 4) arr = P4(nsd, mMin, -mMin, eixo, comb, "mMin");
        else if (eixo == 'x') arr = P5(nsd, mMin, -mMin, 0.0, 0.0, comb, "mMin", true, false)[0];
        else arr = P5(nsd, 0.0, 0.0, mMin, -mMin, comb, "mMin", false, true)[1];
        foreach (var v in arr) atual = Math.Max(atual, Math.Abs(v));
        return atual;
    }

    private static void LimitaMb(ref double mdBase, ref double mdTopo)
    {
        if (Math.Abs(mdBase) < Math.Abs(mdTopo))
        {
            if (-Math.Abs(mdBase) < -0.5 * Math.Abs(mdTopo)) mdBase = 0.5 * mdTopo;
        }
        else if (-Math.Abs(mdTopo) < -0.5 * Math.Abs(mdBase)) mdTopo = 0.5 * mdBase;
    }

    private double[] M1(double mdTopo, double mdBase)
    {
        int n = _n;
        var md = new double[n];
        int met = _d.Config.MetodoSegOrd;
        if (met == 4 || met == 5)
        {
            if (_tipoVinculacao == 1)
            {
                if (_limMb && -mdBase * mdTopo < 0.0) LimitaMb(ref mdBase, ref mdTopo);
                double ry = (mdBase + mdTopo) / _l;
                for (int k = 0; k < n; k++)
                {
                    double zk = k * _l / (n - 1);
                    md[k] = -mdBase + ry * zk;
                }
            }
            if (_tipoVinculacao == 2)
            {
                for (int k = 0; k < n; k++)
                {
                    double zk = k * _l / (n - 1);
                    md[k] = mdTopo + (-mdBase - mdTopo) * (_l - zk) / _l;
                }
            }
        }
        else
        {
            double mdI = 0.0;
            if (_tipoVinculacao == 1)
            {
                double ab = 0.0;
                double ma = Math.Max(Math.Abs(mdTopo), Math.Abs(mdBase));
                double mb = Math.Min(Math.Abs(mdTopo), Math.Abs(mdBase));
                if (mdTopo * -mdBase < 0.0) ma = -ma;
                if (ma != 0.0) ab = Math.Min(1.0, Math.Max(0.6 + 0.4 * mb / ma, 0.4));
                mdI = Math.Abs(mdTopo) < Math.Abs(mdBase) ? -mdBase * ab : mdTopo * ab;
            }
            if (_tipoVinculacao == 2)
            {
                double ab = 0.0;
                double ma = -mdBase;
                double mc = (mdTopo - mdBase) / 2.0;
                if (ma != 0.0) ab = Math.Min(1.0, Math.Max(0.8 + 0.2 * mc / ma, 0.85));
                mdI = ma * ab;
            }
            md[0] = -mdBase;
            md[1] = mdI;
            md[2] = mdTopo;
        }
        return md;
    }

    private double[] P1(double nsd, double h, double[] md1)
    {
        var md2 = md1.Take(3).ToArray();
        double ni = Math.Abs(nsd / _ac / _fcd);
        double invR = Math.Min(0.005 / h / (ni + 0.5), 0.005 / h);
        if (md2[1] != 0.0)
            md2[1] = md2[1] - nsd * _lFlamb / 100.0 * _lFlamb / 100.0 / 10.0 * invR * (md2[1] / Math.Abs(md2[1]));
        return md2;
    }

    private double[] P2(double nsd, double h, double[] md1)
    {
        var md2 = md1.Take(3).ToArray();
        double md1Max = Math.Abs(md1[1]);
        double a = 5.0 * h;
        double b = -h * h * nsd + nsd * _lFlamb / 100.0 * _lFlamb / 100.0 / 320.0 - 5.0 * h * md1Max;
        double c = nsd * h * h * md1Max;
        if (md2[1] != 0.0)
            md2[1] = (-b + Math.Sqrt(b * b - 4.0 * a * c)) / 2.0 / a * (md2[1] / Math.Abs(md2[1]));
        return md2;
    }

    private double[] P3(double nsd, double h, double[] md1, int comb, char eixo, long lamb)
    {
        var md2 = md1.Take(3).ToArray();
        if (md1[1] != 0.0)
        {
            double ni = Math.Abs(nsd / _ac / _fcd);
            double kapa = _d.Resultados.GetEiSec(comb, md1[1], eixo) / (_ac * h * h * _fcd);
            md2[1] = md2[1] / (1.0 - lamb * lamb / 120.0 / kapa * ni);
        }
        return md2;
    }

    private void Erro2Ord(int comb, string momento, string? msg)
    {
        if (momento == "m") _d.Erros.Set2Ord(comb, msg);
        if (momento == "mMin") _d.Erros.Set2OrdMMin(comb, msg);
    }

    private static void Integra(double[][] r, int k)
    {
        r[4][k] = r[4][k - 1] + (r[3][k] + r[3][k - 1]) * (r[0][k] - r[0][k - 1]) / 2.0;
        r[5][k] = r[5][k - 1] + (r[4][k] + r[4][k - 1]) * (r[0][k] - r[0][k - 1]) / 2.0;
    }

    private static double[][] Novo(int n)
    {
        var r = new double[6][];
        for (int k = 0; k < 6; k++) r[k] = new double[n];
        return r;
    }

    private static bool Convergiu(double max5, double max1) =>
        Math.Abs(max5 - max1) / Math.Abs(max5) < 1.0e-4 | max5 == 0.0;

    private double[] P4(double nsd, double mdTopo, double mdBase, char eixo, int comb, string momento)
    {
        double g3 = _d.Config.GamaF3;
        nsd /= g3;
        mdTopo /= g3;
        mdBase /= g3;
        int n = _n;
        double l = _l;
        var md = new double[n];
        int j = 0;
        var resultados = new List<double[][]>();
        var res = _d.Resultados;
        while (true)
        {
            bool parar = false;
            var r = Novo(n);
            if (j != 0) r[1] = (double[])resultados[j - 1][5].Clone();
            if (_tipoVinculacao == 1)
            {
                if (_limMb && -mdBase * mdTopo < 0.0) LimitaMb(ref mdBase, ref mdTopo);
                double ry = (mdBase + mdTopo) / l;
                for (int k = 0; k < n; k++)
                {
                    double zk = k * l / (n - 1);
                    double mk = -nsd * r[1][k] - mdBase + ry * zk;
                    r[0][k] = zk;
                    r[2][k] = mk;
                    r[3][k] = mk != 0.0 ? -mk / res.GetEiSec(comb, mk, eixo) : 0.0;
                    if (k == 0) continue;
                    Integra(r, k);
                }
                double constA = -r[5][n - 1];
                for (int k = 0; k < n; k++)
                {
                    double zk = k * l / (n - 1);
                    r[4][k] = r[4][k] + constA / l;
                    r[5][k] = r[5][k] + constA * zk / l;
                }
            }
            if (_tipoVinculacao == 2)
            {
                for (int k = 0; k < n; k++)
                {
                    double zk = k * l / (n - 1);
                    double mk = nsd * (r[1][n - 1] - r[1][k]) + mdTopo + (-mdBase - mdTopo) * (l - zk) / l;
                    r[0][k] = zk;
                    r[2][k] = mk;
                    r[3][k] = mk != 0.0 ? -mk / res.GetEiSec(comb, mk, eixo) : 0.0;
                    if (k == 0) continue;
                    Integra(r, k);
                }
            }
            double max1 = 0.0, max5 = 0.0;
            for (int k = 0; k < 11; k++)
            {
                max1 = J.Max(max1, Math.Abs(r[1][k]));
                max5 = J.Max(max5, Math.Abs(r[5][k]));
            }
            if (Convergiu(max5, max1))
            {
                Erro2Ord(comb, momento, null);
                parar = true;
                md = (double[])r[2].Clone();
            }
            else resultados.Add(r);
            if (j >= NItMax || max5 > l)
            {
                Erro2Ord(comb, momento, Msg2Ord);
                parar = true;
            }
            j++;
            if (parar) break;
        }
        return md.Select(v => v * g3).ToArray();
    }

    private double[][] P5(double nsd, double mxT, double mxB, double myT, double myB, int comb, string momento, bool c2x,
        bool c2y)
    {
        double g3 = _d.Config.GamaF3;
        nsd /= g3;
        mxT /= g3;
        mxB /= g3;
        myT /= g3;
        myB /= g3;
        int n = _n;
        double l = _l;
        var mdx = new double[n];
        var mdy = new double[n];
        int j = 0;
        var resX = new List<double[][]>();
        var resY = new List<double[][]>();
        while (true)
        {
            bool parar = false;
            var rx = Novo(n);
            var ry = Novo(n);
            if (j != 0)
            {
                rx[1] = (double[])resX[j - 1][5].Clone();
                ry[1] = (double[])resY[j - 1][5].Clone();
            }
            if (_tipoVinculacao == 1)
            {
                if (_limMb && -mxB * mxT < 0.0) LimitaMb(ref mxB, ref mxT);
                if (_limMb && -myB * myT < 0.0) LimitaMb(ref myB, ref myT);
                double rbx = (mxB + mxT) / l;
                double rby = (myB + myT) / l;
                for (int k = 0; k < n; k++)
                {
                    double zk = k * l / (n - 1);
                    double dmx = c2x ? -nsd * rx[1][k] : 0.0;
                    double dmy = c2y ? -nsd * ry[1][k] : 0.0;
                    double mkx = dmx - mxB + rbx * zk;
                    double mky = dmy - myB + rby * zk;
                    P5Ponto(rx, ry, k, zk, mkx, mky, nsd);
                }
                double cax = -rx[5][n - 1];
                double cay = -ry[5][n - 1];
                for (int k = 0; k < n; k++)
                {
                    double zk = k * l / (n - 1);
                    rx[4][k] = rx[4][k] + cax / l;
                    rx[5][k] = rx[5][k] + cax * zk / l;
                    ry[4][k] = ry[4][k] + cay / l;
                    ry[5][k] = ry[5][k] + cay * zk / l;
                }
            }
            if (_tipoVinculacao == 2)
            {
                for (int k = 0; k < n; k++)
                {
                    double zk = k * l / (n - 1);
                    double dmx = c2x ? nsd * (rx[1][n - 1] - rx[1][k]) : 0.0;
                    double dmy = c2y ? nsd * (ry[1][n - 1] - ry[1][k]) : 0.0;
                    double mkx = dmx + mxT + (-mxB - mxT) * (l - zk) / l;
                    double mky = dmy + myT + (-myB - myT) * (l - zk) / l;
                    P5Ponto(rx, ry, k, zk, mkx, mky, nsd);
                }
            }
            double max1 = 0.0, max5 = 0.0;
            for (int k = 0; k < 11; k++)
            {
                max1 = J.Max(max1, Math.Abs(rx[1][k]));
                max1 = J.Max(max1, Math.Abs(ry[1][k]));
                max5 = J.Max(max5, Math.Abs(rx[5][k]));
                max5 = J.Max(max5, Math.Abs(ry[5][k]));
            }
            if (Convergiu(max5, max1))
            {
                Erro2Ord(comb, momento, null);
                parar = true;
                mdx = (double[])rx[2].Clone();
                mdy = (double[])ry[2].Clone();
            }
            else
            {
                resX.Add(rx);
                resY.Add(ry);
            }
            if (j >= NItMax || max5 > l)
            {
                Erro2Ord(comb, momento, Msg2Ord);
                parar = true;
            }
            j++;
            if (parar) break;
        }
        return new[] { mdx.Select(v => v * g3).ToArray(), mdy.Select(v => v * g3).ToArray() };
    }

    private void P5Ponto(double[][] rx, double[][] ry, int k, double zk, double mkx, double mky, double nsd)
    {
        rx[0][k] = zk;
        rx[2][k] = mkx;
        ry[0][k] = zk;
        ry[2][k] = mky;
        var ei = new ELS().Calcula(_d, nsd, mkx, mky, true, 1.1);
        rx[3][k] = mkx != 0.0 ? -mkx / ei[7] : 0.0;
        ry[3][k] = mky != 0.0 ? -mky / ei[8] : 0.0;
        if (k == 0) return;
        Integra(rx, k);
        Integra(ry, k);
    }
}

public static class CalculaFs
{
    private static double Floor2(double v) =>
        !double.IsNaN(v) && !double.IsInfinity(v) ? Math.Floor(v * 100.0) / 100.0 : v;

    public static void Calcular(DadosPCalc d)
    {
        var r = d.Resultados;
        var lMx2 = r.Msxd2;
        var lMy2 = r.Msyd2;
        var curvas = r.CurvasMr;
        int nseg = curvas[0][0].Length - 1;
        var listFs = new List<double[]>();
        var listTeta = new List<double[]>();
        int combMin = 0;
        double fsMin = 1.0e10;
        for (int i = 0; i < lMx2.Count; i++)
        {
            if (d.Erros.Nrd[i] == null)
            {
                var mx2 = lMx2[i]!;
                var my2 = lMy2[i]!;
                var fsI = new double[mx2.Length];
                var tetaI = new double[mx2.Length];
                var cv = curvas[i];
                for (int j = 0; j < mx2.Length; j++)
                {
                    double tetaj = 0.0, x = 0.0, y = 0.0, dist = 1.0e10, tetaMax = 0.0, tetaMomMax = -1.0e11;
                    double xMax = -1.0e11, yMax = -1.0e11, xMin = 1.0e11, yMin = 1.0e11;
                    double msxd = mx2[j];
                    double msyd = my2[j];
                    if (msxd != 0.0 || msyd != 0.0)
                    {
                        if (msxd == 0.0) msxd = 1.0e-9;
                        if (msyd == 0.0) msyd = 1.0e-9;
                        double m = msxd / msyd;
                        for (int k = 0; k < nseg; k++)
                        {
                            double t1 = cv[1][k], t2 = cv[1][k + 1];
                            double x1 = cv[2][k], x2 = cv[2][k + 1];
                            double y1 = cv[3][k], y2 = cv[3][k + 1];
                            double xj = (x2 * y1 - x1 * y2) / (y1 - y2 + x2 * m - x1 * m);
                            double yj = m * xj;
                            if (!(Math.Min(x1, x2) < xj && xj < Math.Max(x1, x2) && Math.Min(y1, y2) < yj &&
                                  yj < Math.Max(y1, y2))) continue;
                            xMax = J.Max(xMax, xj);
                            yMax = J.Max(yMax, yj);
                            xMin = J.Min(xMin, xj);
                            yMin = J.Min(yMin, yj);
                            double distI = Math.Sqrt(xj * xj + yj * yj);
                            if (dist > distI && msyd * xj > 0.0 && msxd * yj > 0.0)
                            {
                                dist = distI;
                                x = xj;
                                y = yj;
                                tetaj = t1 + (t2 - t1) * Math.Sqrt((xj - x1) * (xj - x1) + (yj - y1) * (yj - y1)) /
                                    Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));
                            }
                            if (!(tetaMomMax < Math.Sqrt(xj * xj + yj * yj))) continue;
                            tetaMax = t1 + (t2 - t1) * Math.Sqrt((xj - x1) * (xj - x1) + (yj - y1) * (yj - y1)) /
                                Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));
                            tetaMomMax = Math.Sqrt(xj * xj + yj * yj);
                        }
                    }
                    if (cv[2][0] != 0.0 || cv[3][0] != 0.0)
                    {
                        if (msxd != 0.0 || msyd != 0.0)
                        {
                            fsI[j] = Math.Sqrt(x * x + y * y) / Math.Sqrt(msyd * msyd + msxd * msxd);
                            tetaI[j] = tetaj;
                            if (xMax * xMin > 0.0)
                            {
                                fsI[j] = xMin <= msyd && msyd <= xMax && yMin <= msxd && msxd <= yMax ? 1.0e10 : 0.0;
                                tetaI[j] = tetaMax;
                            }
                        }
                        else fsI[j] = 1.0e10;
                    }
                    else fsI[j] = 0.0;
                    fsI[j] = Floor2(fsI[j]);
                    if (fsMin > fsI[j])
                    {
                        fsMin = fsI[j];
                        combMin = i;
                    }
                }
                listFs.Add(fsI);
                listTeta.Add(tetaI);
                continue;
            }
            fsMin = 0.0;
            combMin = i;
            listFs.Add(new[] { 0.0 });
            listTeta.Add(new[] { 0.0 });
        }
        r.Fs = listFs;
        r.Teta = listTeta;
        r.CombFsMin = combMin;
        r.FsMin = fsMin;
    }

    public static void CalcularMomentoMin(DadosPCalc d)
    {
        var r = d.Resultados;
        var mm = r.MomentoMin;
        var curvas = r.CurvasMr;
        int combMin = r.CombFsMin;
        double fsMin = r.FsMin;
        int nseg = curvas[0][0].Length - 1;
        for (int i = 0; i < mm.Count; i++)
        {
            double msxMin = mm[i][0], msyMin = mm[i][1], msx2 = mm[i][2], msy2 = mm[i][3];
            if (msy2 != 0.0)
            {
                var lx = new List<double>();
                var ly = new List<double>();
                for (int j = 0; j < 50; j++)
                {
                    double x1 = -msx2 + (j * 2) * msx2 / 49.0;
                    lx.Add(x1);
                    ly.Add(Math.Sqrt(Math.Abs(msy2 * msy2 * (1.0 - x1 * x1 / msx2 / msx2))));
                }
                for (int j = 1; j < 49; j++)
                {
                    double x1 = msx2 - (j * 2) * msx2 / 48.0;
                    lx.Add(x1);
                    ly.Add(-Math.Sqrt(Math.Abs(msy2 * msy2 * (1.0 - x1 * x1 / msx2 / msx2))));
                }
                double fsI = 1.0e10;
                var cv = curvas[i];
                for (int j2 = 0; j2 < lx.Count; j2++)
                {
                    double x = 0.0, y = 0.0, dist = 1.0e10;
                    double msxd = lx[j2];
                    double msyd = ly[j2];
                    if (msxd != 0.0 || msyd != 0.0)
                    {
                        if (msxd == 0.0) msxd = 1.0e-9;
                        if (msyd == 0.0) msyd = 1.0e-9;
                        double m = msxd / msyd;
                        for (int k = 0; k < nseg; k++)
                        {
                            double x12 = cv[2][k], x2 = cv[2][k + 1];
                            double y12 = cv[3][k], y2 = cv[3][k + 1];
                            double xj = (x2 * y12 - x12 * y2) / (y12 - y2 + x2 * m - x12 * m);
                            double yj = m * xj;
                            if (!(msyd * xj > 0.0 && msxd * yj > 0.0)) continue;
                            double distI = Math.Sqrt(xj * xj + yj * yj);
                            if (!(dist > distI)) continue;
                            dist = distI;
                            x = xj;
                            y = yj;
                        }
                    }
                    if (cv[2][0] != 0.0 || cv[3][0] != 0.0)
                    {
                        if (msxd != 0.0 || msyd != 0.0)
                        {
                            fsI = Math.Min(fsI, Math.Sqrt(x * x + y * y) / Math.Sqrt(msyd * msyd + msxd * msxd));
                            fsI = Floor2(fsI);
                        }
                        else fsI = 1.0e10;
                    }
                    else fsI = 0.0;
                    if (fsMin > fsI)
                    {
                        fsMin = fsI;
                        combMin = i;
                    }
                }
                mm[i] = new[] { msxMin, msyMin, msx2, msy2, fsI };
                continue;
            }
            if (!d.Config.LimMomentoMin) continue;
            fsMin = 0.0;
            combMin = i;
            mm[i] = new[] { msxMin, msyMin, msx2, msy2, 1.0 };
        }
        r.FsMin = fsMin;
        r.CombFsMin = combMin;
        r.MomentoMin = mm;
    }
}

/// <summary>Entradas do P-Calc: verificar (JFramePrincipal.verifica) e dimensionar (Dimensiona, menor custo).</summary>
public static class MotorPCalc
{
    public static readonly double[] FiDim = { 1.0, 1.25, 1.6, 2.0, 2.5, 3.2, 4.0 };

    public static DadosPCalc Verificar(DadosPCalc d)
    {
        d.Erros.Iniciar(d.Esforcos.Count);
        DiscretizaSecao.Calcular(d);
        CurvaMr.Calcular(d);
        MomCurv.Calcular(d);
        CalculaEsforcos.Calcular(d);
        CalculaFs.Calcular(d);
        CalculaFs.CalcularMomentoMin(d);
        return d;
    }

    private static double CalculaFsDim(DadosPCalc d)
    {
        DiscretizaSecao.Calcular(d);
        d.Erros.Iniciar(d.Esforcos.Count);
        CurvaMr.Calcular(d);
        if (d.Config.Calcular2ord is 1 or 2) MomCurv.Calcular(d);
        CalculaEsforcos.Calcular(d);
        CalculaFs.Calcular(d);
        if (d.Config.LimMomentoMin) CalculaFs.CalcularMomentoMin(d);
        return d.Resultados.FsMin;
    }

    private static double? FiEstLim(int i) => i switch { 4 => 0.63, 5 => 0.8, 6 => 1.0, _ => null };

    /// <summary>Dimensiona (arranjo automático, menor custo). Só retangular. Resultado em Resultados.ResultadoAs/ICustoMin.</summary>
    public static DadosPCalc Dimensionar(DadosPCalc d)
    {
        var cfg = d.Config;
        var s = d.Secao;
        double cob = cfg.Cobrimento;
        var resAs = new OpcaoArmacao[7];
        for (int i = 0; i < 7; i++) resAs[i] = new OpcaoArmacao();
        double asMin = cfg.TaxaAs[0] * s.AreaAc;
        double asMax = cfg.TaxaAs[1] * s.AreaAc;
        double fiEst = cfg.FiEst;
        double hmin = Math.Min(s.Hx, s.Hy);

        double[][] Vertices(double dl) => new[]
        {
            new[] { dl, s.Hx - dl, s.Hx - dl, dl, dl },
            new[] { dl, dl, s.Hy - dl, s.Hy - dl, dl },
        };

        int[][] Limites(double[][] v, double fi)
        {
            var lim = new[] { new int[2], new int[2] };
            double espMin = Math.Max(cfg.EspMin, Math.Max(2.0, fi));
            double espMax = Math.Min(2.0 * hmin, 40.0);
            for (int i = 0; i < 2; i++)
            {
                double li = Math.Sqrt(Math.Pow(v[0][i + 1] - v[0][i], 2.0) + Math.Pow(v[1][i + 1] - v[1][i], 2.0));
                lim[0][i] = (int)(li / espMax);
                lim[1][i] = (int)((li - espMin - fi) / (espMin + fi));
            }
            return lim;
        }

        List<double[]> Monta(double[][] v, int[] x, double fi)
        {
            double asi = Math.PI * Math.Pow(fi, 2.0) / 4.0;
            var b = new List<double[]> { new[] { v[0][0], v[1][0], asi, fi } };
            int[] nPorLado = { x[0], x[1], x[0], x[1] };
            for (int lado = 0; lado < 4; lado++)
            {
                int nn = nPorLado[lado];
                for (int i = 0; i < nn; i++)
                {
                    double xi = (v[0][lado + 1] - v[0][lado]) * (1 + i) / (nn + 1) + v[0][lado];
                    double yi = (v[1][lado + 1] - v[1][lado]) * (1 + i) / (nn + 1) + v[1][lado];
                    b.Add(new[] { xi, yi, asi, fi });
                }
                if (lado < 3) b.Add(new[] { v[0][lado + 1], v[1][lado + 1], asi, fi });
            }
            return b;
        }

        double FsDe(List<double[]> b)
        {
            d.Barras = b;
            return CalculaFsDim(d);
        }

        (double ex, double ey) Esp(int[] x, double fi, double fe) =>
            ((s.Hx - 2.0 * cob - 2.0 * fe - fi) / (x[0] + 1), (s.Hy - 2.0 * cob - 2.0 * fe - fi) / (x[1] + 1));

        static double Area(List<double[]> b)
        {
            double a = 0.0;
            foreach (var bb in b) a += bb[2];
            return a;
        }

        for (int i = 0; i < 7; i++)
        {
            if (!cfg.FiDim[i]) continue;
            double fi = FiDim[i];
            if (FiEstLim(i) is double fel && cfg.LimFiEst) fiEst = fel;
            var v = Vertices(fi + cob + fiEst);
            var lim = Limites(v, fi);
            var asLimMin = Monta(v, lim[0], fi);
            double fsAsMin = FsDe(asLimMin);
            bool erro = false;
            for (int j = 0; j < d.Esforcos.Count; j++)
                if (d.Erros.Nrd[j] != null || d.Erros.Ord2[j] != null || d.Erros.Ord2MMin[j] != null) erro = true;
            int[] x;
            if (fsAsMin < 1.0 || erro)
            {
                double fsAsMax = FsDe(Monta(v, lim[1], fi));
                if (fsAsMax > 1.0)
                {
                    x = lim[0];
                    while (true)
                    {
                        double fsX = 0.0;
                        var xi = new int[x.Length][];
                        for (int j = 0; j < x.Length; j++) xi[j] = (int[])x.Clone();
                        for (int j = 0; j < x.Length; j++)
                        {
                            if (xi[j][j] >= lim[1][j]) continue;
                            xi[j][j] = xi[j][j] + 1;
                            double fsJ = FsDe(Monta(v, xi[j], fi));
                            if (!(fsX <= fsJ)) continue;
                            x = xi[j];
                            fsX = fsJ;
                        }
                        if (fsX >= 1.0) break;
                    }
                    var (ex, ey) = Esp(x, fi, fiEst);
                    double eMin = Math.Min(ex, ey);
                    if (ex < ey && x[1] < lim[1][1] && x[0] > lim[0][1])
                    {
                        while (true)
                        {
                            var x2 = new[] { x[0] - 1, x[1] + 1 };
                            var (ex2, ey2) = Esp(x2, fi, fiEst);
                            if (eMin < Math.Min(ex2, ey2) && FsDe(Monta(v, x2, fi)) >= 1.0)
                            {
                                x = x2;
                                continue;
                            }
                            break;
                        }
                    }
                    if (ex > ey && x[0] < lim[1][0] && x[1] > lim[0][1])
                    {
                        while (true)
                        {
                            var x2 = new[] { x[0] + 1, x[1] - 1 };
                            var (ex2, ey2) = Esp(x2, fi, fiEst);
                            if (eMin < Math.Min(ex2, ey2) && FsDe(Monta(v, x2, fi)) >= 1.0)
                            {
                                x = x2;
                                continue;
                            }
                            break;
                        }
                    }
                    var b = Monta(v, x, fi);
                    if (Area(b) < asMax)
                        resAs[i] = new OpcaoArmacao { Barras = b, Fi = fi, NLadoX = x[0] + 2, NLadoY = x[1] + 2, Dl = fi + cob + fiEst, Obs = "" };
                    else
                    {
                        resAs[i].Fi = fi;
                        resAs[i].Obs = "As > As,max";
                    }
                }
                else
                {
                    resAs[i].Fi = fi;
                    resAs[i].Obs = "Não passa";
                }
            }
            else
                resAs[i] = new OpcaoArmacao
                {
                    Barras = asLimMin, Fi = fi, NLadoX = lim[0][0] + 2, NLadoY = lim[0][1] + 2, Dl = fi + cob + fiEst,
                    Obs = "nº min de barras",
                };
            if (resAs[i].Barras == null) continue;
            if (!(Area(resAs[i].Barras!) < asMin)) continue;
            x = new[] { resAs[i].NLadoX!.Value - 2, resAs[i].NLadoY!.Value - 2 };
            var (exm, eym) = Esp(x, fi, fiEst);
            while (true)
            {
                var xAntes = (int[])x.Clone();
                if (exm < eym)
                {
                    if (x[1] < lim[1][1]) x[1] += 1;
                    else if (x[0] < lim[1][0]) x[0] += 1;
                }
                else if (x[0] < lim[1][0]) x[0] += 1;
                else if (x[1] < lim[1][1]) x[1] += 1;
                var b = Monta(v, (int[])x.Clone(), fi);
                double areaI = Area(b);
                bool parado = x[0] == xAntes[0] && x[1] == xAntes[1]; // laço sem saída do P-Calc (PC4)
                if (!(areaI > asMin))
                {
                    if (parado) throw new InvalidOperationException("Dimensiona: As,mín inatingível (laço sem saída do P-Calc — PC4).");
                    continue;
                }
                if (!(FsDe(b) >= 1.0))
                {
                    if (parado) throw new InvalidOperationException("Dimensiona: As,mín sem FS ≥ 1 (laço sem saída do P-Calc — PC4).");
                    continue;
                }
                resAs[i] = new OpcaoArmacao { Barras = b, Fi = fi, NLadoX = x[0] + 2, NLadoY = x[1] + 2, Dl = fi + cob + fiEst, Obs = "As = As,min" };
                break;
            }
        }
        int iCusto = 0;
        double custoMin = 1.0e11;
        for (int i = 0; i < 7; i++)
        {
            if (resAs[i].Barras == null) continue;
            double custo = Area(resAs[i].Barras!) / 100.0 / 100.0 * 7850.0 * cfg.CustoAs + resAs[i].Barras!.Count * cfg.CustoArm;
            if (!(custo < custoMin)) continue;
            custoMin = custo;
            iCusto = i;
        }
        d.Barras = new List<double[]>();
        d.LimpaResultados();
        d.Resultados.ResultadoAs = resAs;
        d.Resultados.ICustoMin = iCusto;
        return d;
    }
}
