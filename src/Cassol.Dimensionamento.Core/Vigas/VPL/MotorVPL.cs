using static Cassol.Dimensionamento.Core.Vigas.VPL.TabelasVPL;

namespace Cassol.Dimensionamento.Core.Vigas.VPL;

/// <summary>
/// Motor de cálculo — Viga Protendida L (VP-L). Porte fiel de engine/vpl_engine.py, que replica
/// célula a célula a planilha 'VIGA_00 - VPL_00X00.xlsx' (aba VP-L). Mesma ordem de cálculo;
/// cada variável traz a célula de origem. NÃO corrigir fórmulas (ver docs/05-pendencias.md).
/// Unidades da planilha: cm, kgf, kgf/cm², tf, tf/m, tfm, MPa.
/// </summary>
public static class MotorVPL
{
    /// <summary>Divisão com a semântica do Python: denominador zero lança exceção (ZeroDivisionError).</summary>
    private static double D(double a, double b) =>
        b == 0 ? throw new DivideByZeroException("divisão por zero no motor VP-L") : a / b;

    private static double P(double b, double e) => Math.Pow(b, e);

    /// <summary>Reações, posição de cortante nula e momento máximo (blocos linhas 77-92).</summary>
    internal static (double RE, double RD, double X, double M) MsdViga(
        double q, double P1, double P2, double x1, double x2, double vao)
    {
        double RE = D(P1 * (vao - x1) + P2 * (vao - x2) + q * 0.5 * P(vao, 2), vao);
        double RD = D(P1 * x1 + P2 * x2 + q * 0.5 * P(vao, 2), vao);
        double S = D(RE, q);
        double T = D(RE - P1, q);
        double U = D(RE - P1 - P2, q);
        double X;
        int Y;
        if (S > 0)
        {
            if (S <= x1) { X = S; Y = 1; }
            else if ((RE - q * x1 - P1) <= 0) { X = x1; Y = 1; }
            else if (T <= x2) { X = T; Y = 2; }
            else if ((RE - q * x2 - P1 - P2) <= 0) { X = x2; Y = 2; }
            else if (U < vao) { X = U; Y = 3; }
            else throw new ArgumentException("erro posição Xo");
        }
        else throw new ArgumentException("erro posição Xo");
        double M = RE * X - q * 0.5 * P(X, 2);
        if (Y >= 2) M -= P1 * (X - x1);
        if (Y >= 3) M -= P2 * (X - x2);
        return (RE, RD, X, M);
    }

    public static ResultadoVPL Calcular(EntradaVPL e)
    {
        double fck = e.Fck, fckj = e.Fckj;
        // --- Materiais
        double eci = fck <= 50 ? 5600 * P(fck, 0.5)
                   : (fck <= 90 ? 21500 * P(fck / 10 + 1.25, 1.0 / 3) : 0);    // C8
        double ecs = eci * (0.8 + 0.2 * fck / 80);                            // C9
        double fat_i = D(e.Es, eci);                                          // C11
        double fctm = 0.3 * P(fck, 2.0 / 3);                                  // C12
        double fcti = fctm * 0.7;                                             // C13
        double fctf = fcti * e.AlfaT;                                         // C16
        double eci_cp;                                                        // C18 (replica: 2º ramo testa fck)
        if (e.FckCp <= 50) eci_cp = 5600 * P(e.FckCp, 0.5);
        else if (fck <= 90) eci_cp = 21500 * P(e.FckCp / 10 + 1.25, 1.0 / 3);
        else eci_cp = 0;
        double ecs_cp = eci_cp * (0.8 + 0.2 * e.FckCp / 80);                  // C19
        double fat_cp = D(ecs_cp, ecs);                                       // C20
        double fctmj = 0.3 * P(fckj, 2.0 / 3);                                // C23
        double fptd = 1900 / 1.15;                                            // C26
        double fpyd = 1710 / 1.15;                                            // C27

        // --- Geometria
        double bw = e.Bw, bf = e.Bf, bc = e.BCapa, h = e.H, capa = e.Capa, hs = e.Hs;
        var (pp_laje, lp) = Laje(e.Laje);                                     // D39, C40
        double hinf = h - capa - lp;                                          // C51
        double hsup = h - hinf - hs;                                          // C50
        double ac = bw * hinf + bf * hsup;                                    // C35
        double bf_eq = (bf + 2) * fat_cp;                                     // C54
        double bc_eq = bc * fat_cp;                                           // C55
        double A1 = bw * hinf, y1 = hinf / 2;                                 // C57/E57
        double A2 = bf * hsup, y2 = hinf + hsup / 2;                          // C58/E58
        double Asup = bf_eq * hs, ysup = hinf + hsup + hs / 2;                // C59/E59
        double Acapa = bc_eq * capa, ycapa = h - capa / 2;                    // C60/E60
        double ac_f = A1 + A2 + Asup + Acapa;                                 // C61
        double cg = D(A1 * y1 + A2 * y2, ac);                                 // C63

        // --- Armaduras
        var cord = e.Cord;
        double C96 = e.Cob + 1 + cord[0].Phi / 20;
        double[] yc = { C96, C96 + 4, C96 + 8 };                              // C96:C98
        double[] Fp = cord.Select(c => AreaCordoalha(c.Phi) * c.N).ToArray(); // F96:F98
        double[] Gp = Fp.Select(f => f * 15.2 * e.FatPi).ToArray();           // G96:G98
        double asp = Soma(Fp);                                                // F99
        double yp = D(Soma(Fp.Zip(yc, (f, y) => f * y)), asp);                // C99
        double G99 = Soma(Gp);
        double C101 = -(e.Cob + 1 + e.CordSup.Phi / 20);
        double F101 = AreaCordoalha(e.CordSup.Phi) * e.CordSup.N;
        double G101 = F101 * 15.2 * e.FatPi;

        double[] Fs = e.Barras.Select(b => AreaBarra(b.Phi) * b.N).ToArray(); // F148:F150
        double[] ys = e.Barras.Select(b => b.Ys).ToArray();                  // C148:C150
        double F151 = Soma(Fs);
        double C151 = F151 > 0 ? D(Soma(Fs.Zip(ys, (f, y) => f * y)), F151) : 0;
        double C153 = -(e.Cob + 0.8 + e.BarraSup.Phi / 20);
        double F153 = AreaBarra(e.BarraSup.Phi) * e.BarraSup.N;

        double ix = bw * P(hinf, 3) / 12 + A1 * P(cg - y1, 2) + bf * P(hsup, 3) / 12 + A2 * P(y2 - cg, 2)
                    + Soma(Fs.Zip(ys, (f, y) => f * (fat_i - 1) * P(cg - y, 2)))
                    + F153 * (fat_i - 1) * P(h - cg + C153, 2);                // C64
        double ws = D(ix, h - cg);                                            // C66
        double wi = D(ix, cg);                                                // C67
        double cg_f = D(A1 * y1 + A2 * y2 + Asup * ysup + Acapa * ycapa, ac_f);   // C69
        double ix_f = ix + ac * P(cg_f - cg, 2) + bf_eq * P(hs, 3) / 12 + Asup * P(ysup - cg_f, 2)
                      + bc_eq * P(capa, 3) / 12 + Acapa * P(ycapa - cg_f, 2); // C70
        double ws_f = D(ix_f, h - cg_f);                                      // C72
        double wi_f = D(ix_f, cg_f);                                          // C73

        // --- Cargas
        double vao = e.Vao;
        double pp_viga = 2.5 * ac / P(100, 2);                                // C75
        double M_pp = (pp_viga * P(vao, 2) / 8) * 1000 * 100;                 // C76 kgfcm
        double C48 = 1200 * 0.2 * e.HPar / 1000;
        double g1 = pp_laje * e.VaoLaje / 2000 + pp_viga;                     // C77
        double cap = (capa + 1) * 25;                                         // E39
        double g2 = (cap + e.Rev) * e.VaoLaje / 2000 + C48 + 2.5 * Asup / P(100, 2);   // C78
        double E78 = cap * e.VaoLaje / 2000 + 2.5 * Asup / P(100, 2);
        double q = e.Acd * e.VaoLaje / 2000;                                  // C79
        var (_, psi1, psi2) = Uso(e.Uso);
        var p1 = e.Pontuais[0];
        var p2 = e.Pontuais[1];
        double x1 = p1.X, x2 = p2.X;

        // ELU
        double qd = 1.3 * g1 + 1.4 * (g2 + q);                                // M77
        double P1d = 1.3 * p1.G1 + 1.4 * (p1.G2 + p1.Q);                      // I78
        double P2d = 1.3 * p2.G1 + 1.4 * (p2.G2 + p2.Q);                      // I79
        var (RE, RD, _, Msd) = MsdViga(qd, P1d, P2d, x1, x2, vao);            // P78, P79, X78, M78
        // Serviço
        double M_cqp = MsdViga(g1 + g2 + q * psi2, p1.G1 + p1.G2 + p1.Q * psi2,
                               p2.G1 + p2.G2 + p2.Q * psi2, x1, x2, vao).M;   // C86
        double M_cf = MsdViga(g1 + g2 + q * psi1, p1.G1 + p1.G2 + p1.Q * psi1,
                              p2.G1 + p2.G2 + p2.Q * psi1, x1, x2, vao).M;    // C89
        double M_cr = MsdViga(g1 + g2 + q, p1.G1 + p1.G2 + p1.Q,
                              p2.G1 + p2.G2 + p2.Q, x1, x2, vao).M;           // C92

        // --- Protensão
        double TXp = D((asp + F101) * 0.782 * P(10, 4), ac);                  // C104
        double C107 = G99;
        double C108 = yp;
        double C110 = G101;
        double C111 = C101;
        double H109 = -12 * fctmj;
        double H110 = 7 * fckj;
        double C113 = (C107 * (cg - C108) - C110 * (hinf - cg + C111)) / 100;
        double C114 = C113 * 1000 * 100;
        double H112 = D((C107 + C110) * 1000, ac) - D(C114, ws) + D(M_pp, ws);
        double H113 = D(G99 * 1000, ac) + D(C114, wi) - D(M_pp, wi);
        double C115 = D((C107 + C110) * 1000, ac) - D(C114, ws);
        double C116 = D((C107 + C110) * 1000, ac) + D(C114, wi);
        double C117 = C107 * (1 - e.Dpi) * 1000;
        double C118 = C110 * (1 - e.Dps) * 1000;
        double C119 = C117 * (cg_f - C108) - C118 * (hinf - cg_f + C111);
        double C121 = D(C117 + C118, ac_f) - D(C119, ws_f);
        double C122 = D(C117 + C118, ac_f) + D(C119, wi_f);

        // --- ELS-F montagem
        double C126 = (g1 + E78) * P(vao, 2) / 8 * 1000 * 100;
        double C128 = 7 * e.FckMt;
        double C129 = -fctf * 10 * D(e.FckMt, fck);
        double C131 = C115 + D(C126, ws);
        double C132 = C116 - D(C126, wi);

        // --- ELS-D / ELS-F serviço
        double C137, H137;
        if (e.Caa is "I" or "II") { C137 = M_cqp * 1e5; H137 = M_cf * 1e5; }
        else if (e.Caa is "III" or "IV") { C137 = M_cf * 1e5; H137 = M_cr * 1e5; }
        else throw new ArgumentException("CAA inválida");
        double C139 = 5 * fck, H139 = C139;
        double C140 = 0;
        double H140 = -fctf * 10;
        double C142 = C121 + D(C137, ws_f);
        double C143 = C122 - D(C137, wi_f);
        double H142 = C121 + D(H137, ws_f);
        double H143 = C122 - D(H137, wi_f);

        // --- Taxa passiva longitudinal
        double TXs = D((F151 + F153 + h / 10) * 0.785 * P(10, 4), ac);        // C155

        // --- ELU flexão
        double fcd_kgf = 8.5 * fck / 1.3;
        double G164 = (bc_eq + bf_eq) * capa;
        double G165 = bf_eq * (h - hinf - capa);

        (double yeq, double acc, double y, double x, double M) Bloco(double Rp)
        {
            double Rs = F151 * 4347;
            double yeq = D(Rp * yp + Rs * C151, Rp + Rs);
            double acc = D(Rp + Rs, fcd_kgf);
            double y;
            if (acc <= G164) y = D(acc, bc_eq + bf_eq);
            else if (acc <= G164 + G165) y = D(acc - G164, bf_eq);
            else y = D(acc - G164 - G165, bw);
            double x = y / 0.8;
            double M;
            if (y <= hsup) M = acc * fcd_kgf * (h - yeq - y / 2);
            else M = hsup * bf * fcd_kgf * (h - yeq - hsup / 2)
                     + (acc - hsup * bf) * fcd_kgf * (h - yeq - y + (y - hsup) / 2);
            return (yeq, acc, y, x, M);
        }

        double C163 = asp * fpyd * 10;
        var (C165, _, _, C169, C173) = Bloco(C163);
        double C171 = D(3.5 * (h - C169 - C165), C169);
        double C174 = C173 / 1e5;
        double C179 = D(0.9 * G99 * (1 - e.Dpi), asp * 2);
        double C181 = fpyd + (fptd - fpyd) * C179 / 25;
        double C182 = C181 * asp * 10;
        var (C184, _, _, C188, C192) = Bloco(C182);
        double C190 = D(10 * C188, h - C184 - C188);
        double C193 = C192 / 1e5;
        int? dominio;
        double MRU;
        if (C171 <= 10) { dominio = 3; MRU = C174; }
        else if (C190 <= 3.5) { dominio = 2; MRU = C193; }
        else { dominio = null; MRU = C174; }   // "ERRO de domínio"

        // --- ELU cisalhamento
        double Vsd = Math.Max(RE, RD);                                        // C206
        double av2 = 1 - fck / 250;
        double area_v = bf * hsup + bw * (hinf - yp);
        double VRd2 = 0.27 * av2 * (fck * 10 / 1.3) * area_v / 1000;          // C210
        double Vc0 = 0.6 * (fcti * 10 / 1.3) * area_v / 1000;                 // C215
        double Vsw = Vsd - Vc0;
        double Asw_calc = Vsw > 0 ? D(Vsw * 100, 0.9 * (h - yp) * 5 / 1.15) : 0;
        double Asw_min = 0.2 * fctm / 500 * bw * 100;
        double Asw = Math.Max(Asw_calc, Asw_min);
        double c_est = (2 * (h + bw) + bf + hinf) / 100;
        double peso_est = Asw * c_est * 0.782;
        double TXasw = D(peso_est, ac / 1e4);                                 // C228

        // --- Resumo / custo
        double TX_passiva = TXs + TXasw;                                      // C233
        double TX_prot = TXp;                                                 // C235
        double P230 = TX_passiva / 10;
        double Q230 = Math.Floor(P230);
        double T230 = (Q230 + (Math.Abs(P230 - Q230) > 0.4 ? 1 : 0)) * 10;
        double? T231 = VlookupAprox(CustoCA, T230);
        double AC_m2 = ac / 1e4;
        double? custo = T231 is double t231
            ? AC_m2 * (t231 + TX_prot * 8.5) + 1.3 * AC_m2 * e.Frete / 10
            : null;

        var checks = new Dictionary<string, bool>
        {
            ["ato_sup"] = H112 >= H109,          // J112
            ["ato_inf"] = H113 <= H110,          // J113
            ["montagem_sup"] = C131 <= C128,     // E131
            ["montagem_inf"] = C132 >= C129,     // E132
            ["elsd_sup"] = C142 <= C139,         // E142
            ["elsd_inf"] = C143 >= C140,         // E143
            ["elsf_sup"] = H142 <= H139,         // J142
            ["elsf_inf"] = H143 >= H140,         // J143
            ["elu_flexao"] = MRU > Msd,          // B203
            ["elu_biela"] = VRd2 > Vsd,          // B212
            ["dominio"] = dominio is not null,   // B195
        };

        var v = new Dictionary<string, double>
        {
            ["eci"] = eci, ["ecs"] = ecs, ["fat_i"] = fat_i, ["fctm"] = fctm, ["fcti"] = fcti,
            ["fctf"] = fctf, ["fat_cp"] = fat_cp,
            ["hinf"] = hinf, ["hsup"] = hsup, ["ac"] = ac, ["cg"] = cg, ["ix"] = ix, ["ws"] = ws,
            ["wi"] = wi, ["cg_f"] = cg_f, ["ix_f"] = ix_f,
            ["pp_viga"] = pp_viga, ["g1"] = g1, ["g2"] = g2, ["q"] = q, ["Msd"] = Msd, ["RE"] = RE, ["RD"] = RD,
            ["M_cqp"] = M_cqp, ["M_cf"] = M_cf, ["M_cr"] = M_cr, ["asp"] = asp, ["yp"] = yp, ["Fpi"] = G99,
            ["TXp"] = TXp,
            ["H109"] = H109, ["H110"] = H110, ["H112"] = H112, ["H113"] = H113, ["C115"] = C115,
            ["C116"] = C116,
            ["C121"] = C121, ["C122"] = C122, ["C128"] = C128, ["C129"] = C129, ["C131"] = C131,
            ["C132"] = C132,
            ["C139"] = C139, ["C140"] = C140, ["H140"] = H140, ["C142"] = C142, ["C143"] = C143,
            ["H142"] = H142, ["H143"] = H143,
            ["TXs"] = TXs, ["C171"] = C171, ["C190"] = C190, ["MRU"] = MRU,
            ["Vsd"] = Vsd, ["VRd2"] = VRd2, ["Vc0"] = Vc0, ["Asw"] = Asw, ["TXasw"] = TXasw,
            ["TX_passiva"] = TX_passiva, ["TX_prot"] = TX_prot,
        };
        return new ResultadoVPL(v, custo, dominio, checks);
    }

    /// <summary>Soma na ordem dos elementos (igual ao sum() do Python).</summary>
    private static double Soma(IEnumerable<double> xs)
    {
        double s = 0;
        foreach (var x in xs) s += x;
        return s;
    }
}
