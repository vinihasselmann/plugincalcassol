using System.Collections.Concurrent;
using static Cassol.Dimensionamento.Core.Vigas.VPT.TabelasVPT;

namespace Cassol.Dimensionamento.Core.Vigas.VPT;

/// <summary>
/// Motor de cálculo — Viga Protendida T (VP-T). Porte fiel de engine/vpt_engine.py, réplica célula a célula
/// da planilha 'VIGA 00 - VPT 00X00.xlsx' (aba "Viga T Protendida"). Mesma ordem de cálculo; cada variável traz
/// a célula de origem. NÃO corrigir fórmulas (docs/05 §VP-T). Independente da VP-L (não usa nada de Vigas/VPL).
/// </summary>
public static class MotorVPT
{
    /// <summary>Divisão com a semântica do Python: denominador zero lança exceção.</summary>
    private static double D(double a, double b) =>
        b == 0 ? throw new DivideByZeroException("divisão por zero no motor VP-T") : a / b;

    private static double P(double b, double e) => Math.Pow(b, e);

    /// <summary>
    /// a − b com a regra do Excel: operandos de mesmo sinal a até 7 ULPs → 0 exato (medido no Excel 16,
    /// 1459 pares, 2026-11-27). Só decide o sinal do m2 no apoio (DT118/H47, informativos).
    /// </summary>
    internal static double SubExcel(double a, double b)
    {
        if (a != b && (a > 0) == (b > 0)
            && Math.Abs(BitConverter.DoubleToInt64Bits(a) - BitConverter.DoubleToInt64Bits(b)) <= 7)
            return 0.0;
        return a - b;
    }

    private sealed record Diagrama(double[] MNeg, double[] MPos);

    // ---- Cargas pontuais — EXTENSÃO NOSSA (M2, 2026-12-03; a planilha não calcula). Convenção da VP-L: ELU
    // 1,3·G1 + 1,4·(G2 + Q); serviço G1 + G2 + ψ·Q; viga biapoiada; não entram na montagem. Sem pontuais este código
    // não é chamado (resultado idêntico ao de antes). Porte bit a bit de _m_pontuais do Python.
    private static List<CargaPontualT> Ativas(EntradaVPT e) =>
        e.Pontuais.Where(p => p.G1 != 0 || p.G2 != 0 || p.Q != 0).ToList();

    /// <summary>x de cada ponto do diagrama (V…DR), soma acumulada como no Excel.</summary>
    private static double[] Xs(double vao)
    {
        var xs = new double[NPontos];
        double x = 0.0;
        for (int i = 0; i < NPontos; i++) { if (i > 0) x = x + vao / 100; xs[i] = x; }
        return xs;
    }

    private static double[] MPontuais(double[] xs, double vao, IReadOnlyList<(double P, double A)> cargas)
    {
        var o = new double[xs.Length];
        for (int i = 0; i < xs.Length; i++)
        {
            double x = xs[i], m = 0.0;
            foreach (var (P, a) in cargas) m += x <= a ? P * (vao - a) * x / vao : P * a * (vao - x) / vao;
            o[i] = m;
        }
        return o;
    }

    private static double MaxSoma(double[] a, double[] b)
    {
        double m = double.NegativeInfinity;
        for (int i = 0; i < a.Length; i++) { double s = a[i] + b[i]; if (s > m) m = s; }
        return m;
    }

    private static readonly ConcurrentDictionary<(double, double, double, double, double, double, double), Diagrama> _cache = new();

    /// <summary>Linhas V…DR: m1 = r_iso·x − carga_iso·x²/2; m2 = −m_esq + r_esq2·x − fator·carga_hip·x².
    /// Cache: só depende de cargas/vão/engaste (não da armadura); função pura.</summary>
    private static Diagrama CalcDiagrama(double vao, double mEsq, double rEsq2, double cargaIso, double rIso,
                                         double cargaHip, double fatorHip)
    {
        var chave = (vao, mEsq, rEsq2, cargaIso, rIso, cargaHip, fatorHip);
        if (_cache.TryGetValue(chave, out var d)) return d;
        var mneg = new double[NPontos];
        var mpos = new double[NPontos];
        double x = 0.0;                                       // V120
        for (int i = 0; i < NPontos; i++)
        {
            if (i > 0) x = x + vao / 100;                     // soma acumulada, como no Excel
            double m1 = rIso * x - cargaIso * P(x, 2) / 2;
            double m2 = SubExcel(-mEsq + rEsq2 * x, fatorHip * cargaHip * P(x, 2));
            mneg[i] = m2 < 0 ? m2 : 0;
            mpos[i] = m2 < 0 ? m1 : m2 + m1;
        }
        d = new Diagrama(mneg, mpos);
        if (_cache.Count > 4096) _cache.Clear();
        _cache[chave] = d;
        return d;
    }

    private static readonly IReadOnlyDictionary<string, string> _semTextos = new Dictionary<string, string>();

    private static double RoundDown(double v) => v >= 0 ? Math.Floor(v) : Math.Ceiling(v);

    public static ResultadoVPT Calcular(EntradaVPT e, bool completo = false)
    {
        var R = completo ? new Dictionary<string, double>(300) : null;
        void S(string k, double v) { if (R != null) R[k] = v; }

        double fck = e.Fck, fckj = e.Fckj, fck_cp = e.FckCp;

        // ---------------- materiais (C11–C32)
        double eci = fck <= 50 ? 5600 * P(fck, 0.5) : (fck <= 90 ? 21500 * P(fck / 10 + 1.25, 1.0 / 3) : 0);  // C11
        double ecs = eci * (0.8 + 0.2 * fck / 80);                                     // C12
        double fat_i = D(e.Es, eci);                                                   // C14
        double fctm = 0.3 * P(fck, 2.0 / 3);                                           // C15
        double fcti = fctm * 0.7;                                                      // C16
        double fctf = fcti * e.AlfaT;                                                  // C19
        // C21: 2º ramo testa fck (não fck.cp) — como na planilha
        double eci_cp = fck_cp <= 50 ? 5600 * P(fck_cp, 0.5) : (fck <= 90 ? 21500 * P(fck_cp / 10 + 1.25, 1.0 / 3) : 0);
        double ecs_cp = eci_cp * (0.8 + 0.2 * fck_cp / 80);                            // C22
        double fat_cp = D(ecs_cp, ecs);                                                // C23
        double eci_j = fck <= 50 ? P(D(fckj, fck), 0.5) * eci : (fck <= 90 ? P(D(fckj, fck), 0.3) * eci : 0);  // C26
        double fctmj = 0.3 * P(fckj, 2.0 / 3);                                         // C27
        double acs_j = D(e.Es, eci_j);                                                 // C30
        double fptd = 1900 / 1.15;                                                     // C31
        double fpyd = 1710 / 1.15;                                                     // C32
        S("C11", eci); S("C12", ecs); S("C14", fat_i); S("C15", fctm); S("C16", fcti); S("C19", fctf);
        S("C21", eci_cp); S("C22", ecs_cp); S("C23", fat_cp); S("C26", eci_j); S("C27", fctmj); S("C30", acs_j);
        S("C31", fptd); S("C32", fpyd);

        // ---------------- lajes (C67:L70)
        var (pp_e, lp1, be) = Lajes[e.LajeE];                                          // D67, L67, C35
        var (pp_d, lp2, bd) = Lajes[e.LajeD];                                          // D68, L68, C36
        double E67 = (e.Capa + 1) * 25, E68 = E67;
        double L70 = Math.Max(lp1, lp2);
        S("D67", pp_e); S("D68", pp_d); S("L67", lp1); S("L68", lp2); S("C35", be); S("C36", bd);
        S("E67", E67); S("E68", E68); S("L70", L70);

        // ---------------- geometria
        double bw = e.Bw, h1 = e.H1, h2 = e.H2, h3 = e.H3, hc = e.Hc, capa = e.Capa;
        double bf = bw + 40 - be - bd;                                                 // C34
        double bf_m = bf / 100;                                                        // F34
        double h4 = Math.Abs(lp1 - lp2);                                               // C43
        double hv = h1 + h2 + h3 + h4 + hc;                                            // C44
        double h = h1 + h2 + h3 + L70 + capa;                                          // C45
        double hs = Math.Min(lp1, lp2) - hc;                                           // C84
        double h_e = lp1 < lp2 ? h3 + h4 : h3;                                         // C85
        double h_d = lp2 < lp1 ? h3 + h4 : h3;                                         // C86
        double bs1 = bw + 20;                                                          // C87
        double bs = bw + 40;                                                           // C88
        S("C34", bf); S("F34", bf_m); S("C43", h4); S("C44", hv); S("C45", h); S("C84", hs);
        S("C85", h_e); S("C86", h_d); S("C87", bs1); S("C88", bs);

        // ---------------- cordoalhas (C153:G158)
        var c = e.Cord;
        double C153 = e.Cob + 1 + c[0].Phi / 20;
        double C154 = C153 + 4;
        double C155 = C154 + 4;
        double F153 = Cordoalhas[c[0].Phi] * c[0].N, F154 = Cordoalhas[c[1].Phi] * c[1].N, F155 = Cordoalhas[c[2].Phi] * c[2].N;
        double G153 = F153 * 15.2 * e.FatPi, G154 = F154 * 15.2 * e.FatPi, G155 = F155 * 15.2 * e.FatPi;
        double asp = F153 + F154 + F155;                                               // F156
        double yp = D(F153 * C153 + F154 * C154 + F155 * C155, asp);                    // C156
        double G156 = G153 + G154 + G155;
        double C158 = (e.Cob + 1 + e.CordSup.Phi / 20) * -1;
        double F158 = Cordoalhas[e.CordSup.Phi] * e.CordSup.N;
        double G158 = F158 * 15.2 * e.FatPs;
        double TXp = (asp + F158) * 0.782 * 10000;                                     // numerador de C161
        S("C153", C153); S("C154", C154); S("C155", C155); S("F153", F153); S("F154", F154); S("F155", F155);
        S("G153", G153); S("G154", G154); S("G155", G155); S("F156", asp); S("C156", yp); S("G156", G156);
        S("C158", C158); S("F158", F158); S("G158", G158);

        // ---------------- barras (C188:F193)
        var b = e.Barras;
        double F188 = AreaBarra(b[0].Phi) * b[0].N, F189 = AreaBarra(b[1].Phi) * b[1].N, F190 = AreaBarra(b[2].Phi) * b[2].N;
        double as_i = F188 + F189 + F190;                                              // F191
        double ys = as_i > 0 ? D(F188 * b[0].Ys + F189 * b[1].Ys + F190 * b[2].Ys, as_i) : 0;   // C191
        double ys_s = (e.Cob + 0.8 + e.BarraSup.Phi / 20) * -1;                        // C193
        double as_s = AreaBarra(e.BarraSup.Phi) * e.BarraSup.N;                        // F193
        S("F188", F188); S("F189", F189); S("F190", F190); S("F191", as_i); S("C191", ys); S("C193", ys_s); S("F193", as_s);

        // ---------------- seção pré-moldada (C90:C101)
        double a0 = hc * bw, a1 = bs1 * h4, a2 = bs * h3, a3 = 0.5 * (bw + bs) * h2, a4 = bw * h1;
        double ac = a0 + a1 + a2 + a3 + a4;                                            // C95
        double cg0 = hv - 0.5 * hc;                                                    // E90
        double cg1 = hv - hc - 0.5 * h4;                                               // E91
        double cg2 = h1 + h2 + 0.5 * h3;                                               // E92
        double cg3 = h1 + D(h2 * (2 * bs + bw), 3 * (bs + bw));                         // E93
        double cg4 = 0.5 * h1;                                                         // E94
        double cg = D(a0 * cg0 + a1 * cg1 + a2 * cg2 + a3 * cg3 + a4 * cg4 + as_i * (fat_i - 1) * ys
                      + as_s * (fat_i - 1) * (hv + ys_s), ac + (fat_i - 1) * (as_i + as_s));   // C97
        double G90 = bw * P(hc, 3) + a0 * P(cg0 - cg, 2);                              // sem /12 (planilha)
        double G91 = bs1 * P(h4, 3) / 12 + a1 * P(cg - cg1, 2);
        double G92 = bs * P(h3, 3) / 12 + a2 * P(cg - cg2, 2);
        double G93 = D(P(h2, 3) * (P(bw, 2) + 4 * bw * bs + P(bs, 2)), 36 * (bw + bs)) + a3 * P(cg - cg3, 2);
        double G94 = bw * P(h1, 3) / 12 + a4 * P(cg - cg4, 2);
        double G95 = as_i * (fat_i - 1) * P(cg - ys, 2) + as_s * (fat_i - 1) * P(hv + ys_s - cg, 2);
        double ix = G90 + G91 + G92 + G93 + G94 + G95;                                 // C98
        double ws = D(ix, hv - cg);                                                    // C100
        double wi = D(ix, cg);                                                         // C101
        S("C90", a0); S("C91", a1); S("C92", a2); S("C93", a3); S("C94", a4); S("C95", ac);
        S("E90", cg0); S("E91", cg1); S("E92", cg2); S("E93", cg3); S("E94", cg4); S("C97", cg);
        S("G90", G90); S("G91", G91); S("G92", G92); S("G93", G93); S("G94", G94); S("G95", G95);
        S("C98", ix); S("C100", ws); S("C101", wi);

        // ---------------- seção composta (C103:C117)
        double b_capa_eq = e.BCapa * fat_cp;                                           // C103
        double bf_eq = bf * fat_cp;                                                    // C104
        double a_capa = b_capa_eq * capa;                                              // C106
        double a_sup = bf_eq * hs;                                                     // C107
        double cg_capa = h - capa / 2;                                                 // E106
        double cg_sup = h - capa - hs / 2;                                             // E107
        double a_cap = a_capa + a_sup - a0;                                            // C109
        double cg_cap = D(a_capa * cg_capa + a_sup * cg_sup - a0 * cg0, a_cap);         // E109
        double ac_f = ac + a_cap;                                                      // C111
        double cg_f = D(ac * cg + a_cap * cg_cap, ac_f);                                // C112
        double G106 = b_capa_eq * P(capa, 3) / 12 + a_capa * P(cg_capa - cg_f, 2);
        double G107 = bf_eq * P(hs, 3) / 12 + a_sup * P(cg_sup - cg_f, 2);
        double G108 = bw * P(hc, 3) + a0 * P(cg0 - cg_f, 2);
        double ix_cap = G106 + G107 - G108;                                            // G109
        double ix_f = ix + ac * P(cg_f - cg, 2) + ix_cap;                              // C113
        double ws_f = D(ix_f, h - cg_f);                                               // C115
        double ws_f1 = D(ix_f, hv - cg_f);                                             // C116
        double wi_f = D(ix_f, cg_f);                                                   // C117
        S("C103", b_capa_eq); S("C104", bf_eq); S("C106", a_capa); S("C107", a_sup); S("E106", cg_capa);
        S("E107", cg_sup); S("C109", a_cap); S("E109", cg_cap); S("C111", ac_f); S("C112", cg_f);
        S("G106", G106); S("G107", G107); S("G108", G108); S("G109", ix_cap); S("C113", ix_f);
        S("C115", ws_f); S("C116", ws_f1); S("C117", wi_f);

        TXp = D(TXp, ac);                                                              // C161
        S("C161", TXp);

        // ---------------- cargas (C82, C119:C125)
        double C82 = 1200 * 0.2 * e.HPar / 1000;
        double pp_viga = 2.5 * ac / 10000;                                             // C119
        double vao = e.Vao;
        double C120 = (pp_viga * P(vao, 2) / 8) * 100000;
        double E120 = C120 / 1000;
        double g1 = (pp_e * e.VaoLajeE + pp_d * e.VaoLajeD) / 2000 + pp_viga + e.ScG1;                   // C121 (+ SL-c)
        double g2 = (E67 * e.VaoLajeE + E68 * e.VaoLajeD) / 2000 + (bf * (capa + hs) - a0) * 2.5 / 10000;  // C122
        double g3 = (e.RevE * 0.5 * (e.VaoLajeE + bf_m) + e.RevD * 0.5 * (e.VaoLajeD + bf_m)) / 1000 + C82 + e.ScG2;  // C123 (+ SL-c)
        double qm = e.Qm;                                                                                  // C124
        double q = (e.AcdE * e.VaoLajeE + e.AcdD * e.VaoLajeD) / 2000 + bf_m * (e.AcdE + e.AcdD) / 2000 + e.ScQ;    // C125 (+ SL-c)
        var (psi1, psi2) = Psi[e.Uso];                                                                     // E129, G129
        S("C82", C82); S("C119", pp_viga); S("C120", C120); S("E120", E120); S("C121", g1); S("C122", g2);
        S("C123", g3); S("C124", qm); S("C125", q); S("E129", psi1); S("G129", psi2);

        // ---------------- ELU (118–125)
        double N118 = (g1 + g2 + qm) * P(vao, 2) / 8;
        double N119 = N118 * 1000 * 100;
        double m_e = e.EngE == 0 ? 0 : (e.EngD == 0 ? e.EngE * 1.4 * (g3 + q) * P(vao, 2) / 8
                                                    : e.EngE * 1.4 * (g3 + q) * P(vao, 2) / 12);   // N121
        double m_d = e.EngD == 0 ? 0 : (e.EngE == 0 ? e.EngD * 1.4 * (g3 + q) * P(vao, 2) / 8
                                                    : e.EngD * 1.4 * (g3 + q) * P(vao, 2) / 12);   // N122
        double Q121 = D(m_e - m_d + 0.7 * (g3 + q) * P(vao, 2), vao);
        double Q122 = D(-m_e + m_d + 0.7 * (g3 + q) * P(vao, 2), vao);
        double Q123 = vao * (1.3 * g1 + 1.4 * g2) / 2;
        double Q124 = vao * (1.3 * g1 + 1.4 * g2) / 2;
        var dElu = CalcDiagrama(vao, m_e, Q121, 1.3 * g1 + 1.4 * g2, Q123, g3 + q, 0.7);
        var pts = Ativas(e);                                                           // M2 (extensão)
        double Msd, Q125;
        if (pts.Count > 0)
        {
            var pd = pts.Select(p => (1.3 * p.G1 + 1.4 * (p.G2 + p.Q), p.X)).ToList();
            Msd = MaxSoma(dElu.MPos, MPontuais(Xs(vao), vao, pd));
            double RpE = 0, RpD = 0;
            foreach (var (P, a) in pd) RpE += P * (vao - a) / vao;
            foreach (var (P, a) in pd) RpD += P * a / vao;
            Q125 = Math.Max(Q121 + RpE, Q122 + RpD) + Q123;                                 // Vsd com as pontuais
            S("PONT_RE", RpE); S("PONT_RD", RpD);
        }
        else
        {
            Msd = dElu.MPos.Max();                                                     // N123
            Q125 = Math.Max(Q121, Q122) + Q123;                                         // Vsd
        }
        double soma118 = 0;
        foreach (var mn in dElu.MNeg) soma118 += mn == 0 ? vao / 100 : 0;
        double DT118 = soma118 * 20 + bf;
        double H47 = RoundDown(DT118);
        S("N118", N118); S("N119", N119); S("N121", m_e); S("N122", m_d); S("Q121", Q121); S("Q122", Q122);
        S("Q123", Q123); S("Q124", Q124); S("N123", Msd); S("Q125", Q125); S("DT118", DT118); S("H47", H47);
        S("C75", -m_e); S("C76", -m_d); S("C77", Msd); S("G75", Q121 + Q123); S("G76", Q122 + Q124);

        // ---------------- ELS (CQP, CF, CR)
        (double Max, double Ne, double Nd, double Re2, double Re1) Els(double cargaHip, double psi)
        {
            double g12 = g1 + g2;
            double n_e = e.EngE == 0 ? 0 : (e.EngD == 0 ? e.EngE * cargaHip * P(vao, 2) / 8 : e.EngE * cargaHip * P(vao, 2) / 12);
            double n_d = e.EngD == 0 ? 0 : (e.EngE == 0 ? e.EngD * cargaHip * P(vao, 2) / 8 : e.EngD * cargaHip * P(vao, 2) / 12);
            double r_e2 = D(n_e - n_d + cargaHip * P(vao, 2) / 2, vao);               // Q132
            double r_e1 = vao * g12 / 2;                                              // Q134
            var dg = CalcDiagrama(vao, n_e, r_e2, g12, r_e1, cargaHip, 0.5);
            if (pts.Count > 0)   // M2: G1 + G2 + ψ·Q, biapoiada
                return (MaxSoma(dg.MPos, MPontuais(Xs(vao), vao, pts.Select(p => (p.G1 + p.G2 + p.Q * psi, p.X)).ToList())),
                        n_e, n_d, r_e2, r_e1);
            return (dg.MPos.Max(), n_e, n_d, r_e2, r_e1);
        }
        double D133 = g3 + q * psi2, D139 = g3 + q * psi1, D145 = g3 + q;
        var cqp = Els(D133, psi2);
        var cf = Els(D139, psi1);
        var cr = Els(D145, 1.0);
        double D135 = cqp.Max * 1000 * 100, D141 = cf.Max * 1000 * 100, D147 = cr.Max * 1000 * 100;
        S("D132", g1 + g2); S("D133", D133); S("D139", D139); S("D145", D145);
        S("N132", cqp.Ne); S("N133", cqp.Nd); S("Q132", cqp.Re2); S("Q134", cqp.Re1); S("N134", cqp.Max);
        S("N138", cf.Ne); S("N139", cf.Nd); S("Q138", cf.Re2); S("Q140", cf.Re1); S("N140", cf.Max);
        S("N144", cr.Ne); S("N145", cr.Nd); S("Q144", cr.Re2); S("Q146", cr.Re1); S("N146", cr.Max);
        S("D134", cqp.Max); S("D135", D135); S("D140", cf.Max); S("D141", D141); S("D146", cr.Max); S("D147", D147);

        // ---------------- protensão (C160:C183, M162:M168)
        double M164 = D(e.Acomodacao / 1000, e.Pista);
        double M165 = -(15.2 * e.FatPi) * M164;
        double C167 = hv - cg + C158;
        double M166 = -acs_j * (D(G156 + G158, ac) + D(G156 * P(cg - yp, 2), ix) - D((E120 + G158 * C167) * (cg - yp), ix));
        double M167 = M166 + M165;
        double M168 = D(M167, -(15.2 * e.FatPi));
        double dpi = M168;                                                             // C169
        double C164 = (1 - dpi) * G156;
        double C165 = cg - yp;
        double C166 = (1 - dpi) * G158;
        double H166 = -12 * fctmj;
        double H167 = 7 * fckj;
        double C170 = (C164 * C165 - C166 * C167) / 100;
        double C172 = C170 * 1000 * 100;
        double H169 = D((C164 + C166) * 1000, ac) - D(C172, ws) + D(C120, ws);
        double H170 = D((C164 + C166) * 1000, ac) + D(C172, wi) - D(C120, wi);
        double C173 = (C164 + C166) * 1000;
        double C174 = D(C173, ac) - D(C172, ws);
        double C175 = D(C173, ac) + D(C172, wi);
        double C177 = G156 * (1 - e.Pf) * 1000;
        double C178 = G158 * (1 - e.Pf) * 1000;
        double mpf = C177 * C165 - C178 * C167;                                        // C179
        double C182 = D(C177 + C178, ac) - D(mpf, ws);
        double C183 = D(C177 + C178, ac) + D(mpf, wi);
        S("M164", M164); S("M165", M165); S("M166", M166); S("M167", M167); S("M168", M168); S("C169", dpi);
        S("C164", C164); S("C165", C165); S("C166", C166); S("C167", C167); S("H166", H166); S("H167", H167);
        S("C170", C170); S("C172", C172); S("H169", H169); S("H170", H170); S("C173", C173); S("C174", C174);
        S("C175", C175); S("C177", C177); S("C178", C178); S("C179", mpf); S("C182", C182); S("C183", C183);

        // ---------------- taxa longitudinal (C195)
        double TXs = D((as_i + as_s + h / 10) * 0.785 * 10000, ac);
        S("C195", TXs);

        // ---------------- montagem (C200:C208)
        double C200 = N119;
        double C201 = D(C200, ws);
        double C202 = D(-C200, wi);
        double C204 = 7 * e.FckMt;
        double C205 = e.SinfLimMt;
        double C207 = C174 + C201;
        double C208 = C175 + C202;
        S("C200", C200); S("C201", C201); S("C202", C202); S("C204", C204); S("C205", C205); S("C207", C207); S("C208", C208);

        // ---------------- ELS em serviço (C216:H228)
        double C216, H216;
        if (e.Caa is "I" or "II") { C216 = D135; H216 = D141; }
        else if (e.Caa is "III" or "IV") { C216 = D141; H216 = D147; }
        else throw new ArgumentException($"CAA inválida: {e.Caa} (Erro CAA)");
        double C217 = SubExcel(C216, C200), H217 = SubExcel(H216, C200);   // regra do Excel (SL2: sem laje dá 0 exato)
        double C218 = D(C217, ws_f), H218 = D(H217, ws_f);
        double C219 = D(C217, ws_f1), H219 = D(H217, ws_f1);
        double C220 = D(-C217, wi_f), H220 = D(-H217, wi_f);
        double C222 = 5 * fck, H222 = C222;
        double C223 = e.SinfLimElsd;
        double H223 = -fctf * 10;
        double C225 = C218, H225 = H218, C226 = C219, H226 = H219;
        double C227 = C182 + C201 + C219;
        double H227 = C182 + C201 + H219;
        double C228 = C183 + C202 + C220;
        double H228 = C183 + C202 + H220;
        S("C216", C216); S("H216", H216); S("C217", C217); S("H217", H217); S("C218", C218); S("H218", H218);
        S("C219", C219); S("H219", H219); S("C220", C220); S("H220", H220); S("C222", C222); S("H222", H222);
        S("C223", C223); S("H223", H223); S("C225", C225); S("H225", H225); S("C226", C226); S("H226", H226);
        S("C227", C227); S("H227", H227); S("C228", C228); S("H228", H228);

        // ---------------- ELU flexão (C248:C310)
        double fat_a3 = D(bs - bw, h2);                                                // J270
        double sig3 = 8.5 * fck / 1.4;
        double sig2 = 8.5 * fck / 1.3;

        double Y(double acc)                                                           // C273 / C292
        {
            if (acc <= a_capa) return D(acc, b_capa_eq);
            if (acc <= a_capa + a_sup) return capa + D(acc - a_capa, bf_eq);
            if (acc <= a_capa + a_sup + a1) return capa + hs + D(acc - a_capa - a_sup, bs1);
            if (acc <= a_capa + a_sup + a1 + a2) return capa + hs + h4 + D(acc - a_capa - a_sup - a1, bs);
            if (acc <= a_capa + a_sup + a1 + a2 + a3)
            {
                double disc = P(bs, 2) - 2 * fat_a3 * (acc - a_capa - a_sup - a1 - a2);
                if (disc < 0) throw new ArgumentException("#NUM! (raiz negativa no bloco de compressão da mísula, C273/C292)");
                return capa + hs + h4 + h3 + D(-bs + P(disc, 0.5), -fat_a3);
            }
            return capa + hs + h4 + h3 + h2 + D(acc - a_capa - a_sup - a1 - a2 - a3, bw);
        }

        double Mru(double acc, double y, double ysEq, double mr1, double mr2, double mr3, double mr4, double mr5)   // C278 / C297
        {
            if (y <= capa) return acc * sig3 * (h - ysEq - y / 2);
            if (y <= capa + hs) return mr1 + (acc - a_capa) * sig3 * (h - ysEq - capa - (y - capa) / 2);
            if (y <= capa + hs + h4) return mr1 + mr2 + (acc - a_capa - a_sup) * sig2 * (hv - ysEq - (y - capa - hs) / 2);
            if (y <= capa + hs + h4 + h3)
                return mr1 + mr2 + mr3 + (acc - a_capa - a_sup - a1) * sig2 * (hv - ysEq - h4 - (y - capa - hs - h4) / 2);
            if (y <= capa + hs + h4 + h3 + h2)
                return mr1 + mr2 + mr3 + mr4 + (acc - a_capa - a_sup - a1 - a2) * sig2
                       * (hv - ysEq - h4 - h3 - (y - capa - hs - h4 - h3) / 2);
            return mr1 + mr2 + mr3 + mr4 + mr5 + (acc - a_capa - a_sup - a1 - a2 - a3) * sig2
                   * (h1 - ysEq - (y - capa - hs - h4 - h3 - h2) / 2);
        }

        // domínio 3
        double C268 = asp * fpyd * 10;
        double C269 = as_i * 4347;
        double ys3 = D(C268 * yp + C269 * ys, C268 + C269);                            // C270
        double acc3 = D(C268 + C269, sig3);                                            // C271
        double y3 = Y(acc3);                                                           // C273
        double x3 = y3 / 0.8;                                                          // C274
        double C276 = D(3.5 * (h - x3 - ys3), x3);
        double mr1 = a_capa * sig3 * (cg_capa - ys3);                                  // H279
        double mr2 = a_sup * sig3 * (cg_sup - ys3);                                    // H280
        double mr3 = a1 * sig2 * (cg1 - ys3);                                          // H281
        double mr4 = a2 * sig2 * (cg2 - ys3);                                          // H282
        double mr5 = a3 * sig2 * (cg3 - ys3);                                          // H283
        double C278 = Mru(acc3, y3, ys3, mr1, mr2, mr3, mr4, mr5);
        double C279 = C278 / 100 / 1000;
        // domínio 2 (pré-alongamento)
        double C284 = D(0.9 * G156 * (1 - dpi), asp * 2);
        double C286 = fpyd + (fptd - fpyd) * C284 / 25;
        double C287 = C286 * asp * 10;
        double C288 = as_i * 4347;
        double ys2 = D(C287 * yp + C288 * ys, C287 + C288);                            // C289
        double acc2 = D(C287 + C288, sig2);                                            // C290
        double y2 = Y(acc2);                                                           // C292
        double x2 = y2 / 0.8;                                                          // C293
        double C295 = D(10 * x2, h - ys2 - x2);
        double C297 = Mru(acc2, y2, ys2, mr1, mr2, mr3, mr4, mr5);
        double C298 = C297 / 100 / 1000;
        double MRU = C276 <= 10 ? C279 : (C295 <= 3.5 ? C298 : C279);                  // C307
        double H289 = C276 <= 10 ? x3 : x2;
        double H290 = h - ys3;
        double H291 = D(H289, H290);
        S("J270", fat_a3); S("C268", C268); S("C269", C269); S("C270", ys3); S("C271", acc3); S("C273", y3);
        S("C274", x3); S("C276", C276); S("H279", mr1); S("H280", mr2); S("H281", mr3); S("H282", mr4); S("H283", mr5);
        S("C278", C278); S("C279", C279); S("C284", C284); S("C286", C286); S("C287", C287); S("C288", C288);
        S("C289", ys2); S("C290", acc2); S("C292", y2); S("C293", x2); S("C295", C295); S("C297", C297); S("C298", C298);
        S("C307", MRU); S("C248", Msd); S("C308", D(MRU, Msd)); S("H289", H289); S("H290", H290); S("H291", H291);

        // ---------------- cisalhamento (C315:C339)
        double vsd = Q125;
        double av2 = 1 - fck / 250;
        double VRd2 = 0.27 * av2 * ((fck * 10 / 1.3) * (bw * hv - bw * yp) / 1000 + (fck_cp * 10 / 1.4) * (bf_eq * hs) / 1000);  // C319
        double Vc0 = 0.6 * ((fcti * 10 / 1.3) * (ac - bw * yp) + (fcti * 10 / 1.4) * ((hs + capa) * bf_eq)) / 1000;               // C323
        double Vsw = vsd - Vc0;
        double Asw_calc = Vsw > 0 ? D(Vsw * 100, 0.9 * (h - yp) * 5 / 1.15) : 0;
        double rsw = 0.2 * fctm / 500;
        double Asw_min = rsw * bw * 100;
        double Asw = Asw_calc > Asw_min ? Asw_calc : Asw_min;
        double c_est = (2 * (h + bw)) / 100;
        double c_est_aba = (2 * bs + h_e + h_d) / 100;
        double peso = (D(Asw, e.NRam) * c_est + 3.35 * c_est_aba) * 0.782;
        double TXasw = D(peso, ac / 100 / 100);
        S("C315", vsd); S("C317", av2); S("C319", VRd2); S("C323", Vc0); S("C326", Vsw); S("C328", Asw_calc);
        S("C329", rsw); S("C330", Asw_min); S("C332", Asw); S("C335", c_est); S("C336", c_est_aba); S("C337", peso); S("C339", TXasw);

        // ---------------- resumo / custo (C344:C352)
        double TX_passiva = TXs + TXasw;
        double TX_prot = TXp;
        double M344 = TX_passiva / 10;
        double N344 = RoundDown(M344);
        double O344 = P(P(M344 - N344, 2), 0.5);
        double P344 = O344 > 0.4 ? 1 : 0;
        double Q344 = (N344 + P344) * 10;
        double? Q345 = null;
        foreach (var (k, v) in CustoCA) { if (k <= Q344) Q345 = v; else break; }
        double ac_m2 = ac / 100 / 100;
        double? custo = Q345 is double qq ? ac_m2 * (qq + TX_prot * 8.5) + 1.3 * ac_m2 * e.Frete / 10 : null;
        S("C344", TX_passiva); S("C346", TX_prot); S("Q344", Q344); S("C348", ac_m2);
        if (Q345 is double q345) S("Q345", q345);
        if (custo is double cu) S("C352", cu);

        // verificações (booleanos sempre; textos das células só no modo completo — o otimizador não usa)
        bool okJ169 = H169 >= H166, okJ170 = H170 <= H167, okE207 = C207 <= C204, okE208 = C208 >= C205;
        bool okE225 = C225 <= C222, okE226 = C226 <= C222, okE227 = C227 <= C222, okE228 = C228 >= C223;
        bool okJ225 = H225 <= H222, okJ226 = H226 <= H222, okJ227 = H227 <= H222, okJ228 = H228 >= H223;
        bool dominio = !(H291 > 0.45) && (C276 <= 10 || C295 <= 3.5);   // B300 começa com "Para a armadura imposta a seção"
        var checks = new Dictionary<string, bool>(15)
        {
            ["ato_sup"] = okJ169, ["ato_inf"] = okJ170, ["montagem_sup"] = okE207, ["montagem_inf"] = okE208,
            ["elsd_sup_capa"] = okE225, ["elsd_sup_pre"] = okE226, ["elsd_sup_pre_total"] = okE227, ["elsd_inf"] = okE228,
            ["elsf_sup_capa"] = okJ225, ["elsf_sup_pre"] = okJ226, ["elsf_sup_pre_total"] = okJ227, ["elsf_inf"] = okJ228,
            ["dominio"] = dominio, ["elu_flexao"] = MRU > Msd, ["elu_biela"] = VRd2 > vsd,
        };
        IReadOnlyDictionary<string, string> textos = _semTextos;
        if (completo)
        {
            const string ok = "Tensão ok", ex = "Excede";
            string txtDom = H291 > 0.45 ? "Para a armadura imposta, o x/d é superior a 0,45 apresentando ruptura frágil"
                : C276 <= 10 ? "Para a armadura imposta a seção da viga se encontra no domínio III de ruptura"
                : C295 <= 3.5 ? "Para a armadura imposta a seção da viga se encontra no domínio II de ruptura"
                : "ERRO de domínio, verificar situação";
            textos = new Dictionary<string, string>
            {
                ["J169"] = okJ169 ? ok : ex, ["J170"] = okJ170 ? ok : ex, ["E207"] = okE207 ? ok : ex, ["E208"] = okE208 ? ok : ex,
                ["E225"] = okE225 ? ok : ex, ["E226"] = okE226 ? ok : ex, ["E227"] = okE227 ? ok : ex, ["E228"] = okE228 ? ok : ex,
                ["J225"] = okJ225 ? ok : ex, ["J226"] = okJ226 ? ok : ex, ["J227"] = okJ227 ? ok : ex, ["J228"] = okJ228 ? ok : ex,
                ["B300"] = txtDom,
                ["B310"] = MRU > Msd ? "A viga está atendendo as condições de segurança para o momento solicitante." : "Redimensionar",
                ["B321"] = VRd2 > vsd ? "A biela comprimida resiste ao esforço cortente solicitante de cálculo." : "Redimensionar!",
            };
        }

        return new ResultadoVPT
        {
            Msd = Msd, MRU = MRU, Vsd = vsd, VRd2 = VRd2, TxPassiva = TX_passiva, TxProt = TX_prot, Custo = custo,
            C228 = C228, H223 = H223, H = h, Hv = hv, Checks = checks, Textos = textos, Celulas = R,
        };
    }
}
