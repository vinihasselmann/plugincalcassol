using System.Collections.Concurrent;
using static Cassol.Dimensionamento.Core.Vigas.VPI.TabelasVPI;

namespace Cassol.Dimensionamento.Core.Vigas.VPI;

/// <summary>
/// Motor de cálculo — Viga Protendida I (VP-I). Porte fiel de engine/vpi_engine.py, réplica célula a célula
/// da planilha 'VIGA 01 - VPI 50X90.xlsx' (aba "Viga Protendida I"). Mesma ordem de cálculo; cada variável traz
/// a célula de origem. NÃO corrigir fórmulas (docs/05 §VP-I, SI1–SI9). Independente da VP-L e da VP-T
/// (diagramas e regra de subtração do Excel copiados do MotorVPT, não compartilhados).
/// </summary>
public static class MotorVPI
{
    /// <summary>Divisão com a semântica do Python: denominador zero lança exceção.</summary>
    private static double D(double a, double b) =>
        b == 0 ? throw new DivideByZeroException("divisão por zero no motor VP-I") : a / b;

    private static double P(double b, double e) => Math.Pow(b, e);

    /// <summary>a − b com a regra do Excel: mesmo sinal e até 7 ULPs → 0 exato (medido no Excel 16, 2026-11-27).</summary>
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
    private static List<CargaPontualI> Ativas(EntradaVPI e) =>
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

    /// <summary>Linhas V…DR: m1 = r_iso·x − carga_iso·x²/2; m2 = −m_esq + r_esq2·x − fator·carga_hip·x².</summary>
    private static Diagrama CalcDiagrama(double vao, double mEsq, double rEsq2, double cargaIso, double rIso,
                                         double cargaHip, double fatorHip)
    {
        var chave = (vao, mEsq, rEsq2, cargaIso, rIso, cargaHip, fatorHip);
        if (_cache.TryGetValue(chave, out var d)) return d;
        var mneg = new double[NPontos];
        var mpos = new double[NPontos];
        double x = 0.0;                                       // V111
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

    /// <summary>N125/N126…: IF(eng=0,0,IF(outro=0,eng·carga·vão²/8,eng·carga·vão²/12)).</summary>
    private static double Engaste(double engA, double engB, double carga, double vao) =>
        engA == 0 ? 0 : (engB == 0 ? engA * carga * P(vao, 2) / 8 : engA * carga * P(vao, 2) / 12);

    /// <summary>N112/N113: eng·1,4·(g.3+q)·vão²/8 ou /12 — eng·1,4 primeiro, como no Excel.</summary>
    private static double EngasteElu(double engA, double engB, double g3q, double vao) =>
        engA == 0 ? 0 : (engB == 0 ? engA * 1.4 * g3q * P(vao, 2) / 8 : engA * 1.4 * g3q * P(vao, 2) / 12);

    private static readonly IReadOnlyDictionary<string, string> _semTextos = new Dictionary<string, string>();

    public static ResultadoVPI Calcular(EntradaVPI e, bool completo = false)
    {
        var R = completo ? new Dictionary<string, double>(300) : null;
        void S(string k, double v) { if (R != null) R[k] = v; }

        double fck = e.Fck, fckj = e.Fckj, fck_cp = e.FckCp;

        // ---------------- materiais (C11–C35)
        double eci = fck <= 50 ? 5600 * P(fck, 0.5) : (fck <= 90 ? 21500 * P(fck / 10 + 1.25, 1.0 / 3) : 0);     // C11
        double ecs = eci * (0.8 + 0.2 * fck / 80);                                                                 // C12
        double fat_i = D(e.Es, eci);                                                                               // C14
        double fcd = fck / 1.4;                                                                                    // C15
        double fctm = fck <= 50 ? 0.3 * P(fck, 2.0 / 3) : (fck <= 90 ? 2.12 * Math.Log(1 + 0.11 * fck) : 0);      // C16
        double fcti = fctm * 0.7;                                                                                  // C17
        double fctf = fcti * e.AlfaSec;                                                                            // C20
        double fcd_cp = fck_cp / 1.4;                                                                              // C22
        double eci_cp = fck_cp <= 50 ? 5600 * P(fck_cp, 0.5) : (fck_cp <= 90 ? 21500 * P(fck_cp / 10 + 1.25, 1.0 / 3) : 0);  // C23
        double ecs_cp = eci_cp * (0.8 + 0.2 * fck_cp / 80);                                                        // C24
        double fat_cp = D(ecs_cp, ecs);                                                                            // C25
        double eci_j = fck <= 50 ? P(D(fckj, fck), 0.5) * eci : (fck <= 90 ? P(D(fckj, fck), 0.3) * eci : 0);     // C28
        double fctmj = 0.3 * P(fckj, 2.0 / 3);                                                                     // C29
        double acs_j = D(e.Es, eci_j);                                                                             // C32
        double fptd = 1900 / 1.15;                                                                                 // C33
        double fpyd = 1710 / 1.15;                                                                                 // C34
        double fyd = 500 / 1.15;                                                                                   // C35
        S("C11", eci); S("C12", ecs); S("C14", fat_i); S("C15", fcd); S("C16", fctm); S("C17", fcti); S("C20", fctf);
        S("C22", fcd_cp); S("C23", eci_cp); S("C24", ecs_cp); S("C25", fat_cp); S("C28", eci_j); S("C29", fctmj);
        S("C32", acs_j); S("C33", fptd); S("C34", fpyd); S("C35", fyd);

        // ---------------- lajes (D63:L64, C37:C39, C79)
        var (pp_e, lp1, be) = Lajes[e.LajeE];                                          // D63, L63, C38
        var (pp_d, lp2, bd) = Lajes[e.LajeD];                                          // D64, L64, C39
        double E63 = (e.Capa + 1) * 25, E64 = E63;
        double hs = Math.Max(lp1, lp2);                                                // C79 = LARGE(L63:L64,1)
        S("D63", pp_e); S("D64", pp_d); S("L63", lp1); S("L64", lp2); S("C38", be); S("C39", bd);
        S("E63", E63); S("E64", E64); S("C79", hs);

        // ---------------- geometria (C37, C49, C50)
        double bs = e.Bs, bw = e.Bw, ba = e.Ba;
        double h1 = e.H1, h2 = e.H2, h3 = e.H3, h4 = e.H4, h5 = e.H5, capa = e.Capa;
        double bf = bs - be - bd;                                                      // C37
        double hv = h1 + h2 + h3 + h4 + h5;                                            // C49
        double h = hv + hs + capa;                                                     // C50
        S("C37", bf); S("C49", hv); S("C50", h);

        // ---------------- cordoalhas (C147:G152)
        var c = e.Cord;
        double C147 = e.Cob + 1 + c[0].Phi / 20;
        double C148 = C147 + 4;
        double C149 = C148 + 4;
        double F147 = Cordoalhas[c[0].Phi] * c[0].N, F148 = Cordoalhas[c[1].Phi] * c[1].N, F149 = Cordoalhas[c[2].Phi] * c[2].N;
        double G147 = F147 * 15.2 * e.FatPi, G148 = F148 * 15.2 * e.FatPi, G149 = F149 * 15.2 * e.FatPi;
        double asp = F147 + F148 + F149;                                               // F150
        double yp = D(F147 * C147 + F148 * C148 + F149 * C149, asp);                    // C150
        double G150 = G147 + G148 + G149;
        double C152 = (e.Cob + 1 + e.CordSup.Phi / 20) * -1;
        double F152 = Cordoalhas[e.CordSup.Phi] * e.CordSup.N;
        double G152 = F152 * 15.2 * e.FatPs;
        S("C147", C147); S("C148", C148); S("C149", C149); S("F147", F147); S("F148", F148); S("F149", F149);
        S("G147", G147); S("G148", G148); S("G149", G149); S("F150", asp); S("C150", yp); S("G150", G150);
        S("C152", C152); S("F152", F152); S("G152", G152);

        // ---------------- barras (C181:F186)
        var b = e.Barras;
        double F181 = AreaBarra(b[0].Phi) * b[0].N, F182 = AreaBarra(b[1].Phi) * b[1].N, F183 = AreaBarra(b[2].Phi) * b[2].N;
        double as_i = F181 + F182 + F183;                                              // F184
        double ys = as_i > 0 ? D(F181 * b[0].Ys + F182 * b[1].Ys + F183 * b[2].Ys, as_i) : 0;   // C184
        double ys_s = (e.Cob + 0.8 + e.BarraSup.Phi / 20) * -1;                        // C186
        double as_s = AreaBarra(e.BarraSup.Phi) * e.BarraSup.N;                        // F186
        S("F181", F181); S("F182", F182); S("F183", F183); S("F184", as_i); S("C184", ys); S("C186", ys_s); S("F186", as_s);

        // ---------------- seção pré-moldada (C83:C94)
        double a1 = bw * h1;                                                           // C83
        double a2 = (ba + bw) * h2 / 2;                                                // C84
        double a3 = ba * h3;                                                           // C85
        double a4 = (bs + ba) * h4 / 2;                                                // C86
        double a5 = bs * h5;                                                           // C87
        double ac = a1 + a2 + a3 + a4 + a5;                                            // C88
        double cg1 = h1 / 2;                                                           // E83
        double cg2 = h1 + D(h2 * (2 * ba + bw), 3 * (ba + bw));                         // E84
        double cg3 = h1 + h2 + h3 / 2;                                                 // E85
        double cg4 = hv - h5 - D(h4 * (2 * ba + bs), 3 * (ba + bs));                    // E86
        double cg5 = hv - h5 / 2;                                                      // E87
        double cg = D(a1 * cg1 + a2 * cg2 + a3 * cg3 + a4 * cg4 + a5 * cg5 + as_i * (fat_i - 1) * ys
                      + as_s * (fat_i - 1) * (hv + ys_s), ac + (fat_i - 1) * (as_i + as_s));   // C90
        double G83 = bw * P(h1, 3) / 12 + a1 * P(cg - cg1, 2);
        double G84 = D(P(h2, 3) * (P(bw, 2) + 4 * bw * ba + P(ba, 2)), 36 * (bw + ba)) + a2 * P(cg - cg2, 2);
        double G85 = ba * P(h3, 3) / 12 + a3 * P(cg - cg3, 2);
        double G86 = D(P(h4, 3) * (P(bs, 2) + 4 * bs * ba + P(ba, 2)), 36 * (bs + ba)) + a4 * P(cg - cg4, 2);
        double G87 = bs * P(h5, 3) / 12 + a5 * P(cg - cg5, 2);
        double G88 = as_i * (fat_i - 1) * P(cg - ys, 2) + as_s * (fat_i - 1) * P(hv + ys_s - cg, 2);
        double ix = G83 + G84 + G85 + G86 + G87 + G88;                                 // C91
        double ws = D(ix, hv - cg);                                                    // C93
        double wi = D(ix, cg);                                                         // C94
        S("C83", a1); S("C84", a2); S("C85", a3); S("C86", a4); S("C87", a5); S("C88", ac);
        S("E83", cg1); S("E84", cg2); S("E85", cg3); S("E86", cg4); S("E87", cg5); S("C90", cg);
        S("G83", G83); S("G84", G84); S("G85", G85); S("G86", G86); S("G87", G87); S("G88", G88);
        S("C91", ix); S("C93", ws); S("C94", wi);

        // ---------------- seção composta (C96:C108)
        double b_capa_eq = e.BCapa * fat_cp;                                           // C96
        double bf_eq = bf * fat_cp;                                                    // C97
        double a_capa = b_capa_eq * capa;                                              // C99
        double cg_capa = h - capa / 2;                                                 // E99
        double a_sup = bf_eq * hs;                                                     // C100
        double cg_sup = h - capa - hs / 2;                                             // E100
        double ac_f = ac + a_capa + a_sup;                                             // C101
        double cg_f = D(ac * cg + a_capa * cg_capa + a_sup * cg_sup, ac_f);             // C103
        double G99 = b_capa_eq * P(capa, 3) / 12 + a_capa * P(cg_capa - cg_f, 2);
        double G100 = bf_eq * P(hs, 3) / 12 + a_sup * P(cg_sup - cg_f, 2);
        double ix_f = ix + ac * P(cg_f - cg, 2) + G99 + G100;                          // C104
        double ws_f = D(ix_f, h - cg_f);                                               // C106
        double ws_f1 = D(ix_f, hv - cg_f);                                             // C107
        double wi_f = D(ix_f, cg_f);                                                   // C108
        S("C96", b_capa_eq); S("C97", bf_eq); S("C99", a_capa); S("E99", cg_capa); S("C100", a_sup); S("E100", cg_sup);
        S("C101", ac_f); S("C103", cg_f); S("G99", G99); S("G100", G100); S("C104", ix_f);
        S("C106", ws_f); S("C107", ws_f1); S("C108", wi_f);

        // ---------------- taxa protendida (C155)
        double TXp = D((asp + F152) * 0.782 * 10000, ac);
        S("C155", TXp);

        // ---------------- cargas (C77, C110:C116)
        double C77 = 1200 * 0.2 * e.HPar / 1000;
        double pp_viga = 2.5 * ac / 10000;                                             // C110
        double vao = e.Vao;
        double C111 = (pp_viga * P(vao, 2) / 8) * 100000;
        double E111 = (pp_viga * P(vao, 2) / 8) * 100;
        double g1 = (pp_e * e.VaoLajeE + pp_d * e.VaoLajeD) / 2000 + pp_viga + e.ScG1;                               // C112
        double g2 = (E63 * e.VaoLajeE + E64 * e.VaoLajeD) / 2000 + (hs + capa) * bf * 2.5 / 10000;                  // C113
        double g3 = (e.RevE * (e.VaoLajeE + bf / 100) + e.RevD * (e.VaoLajeD + bf / 100)) / 2000 + C77 + e.ScG2;    // C114
        double qm = e.Qm;                                                                                            // C115
        double q = (e.AcdE * (e.VaoLajeE + bf / 100) + e.AcdD * (e.VaoLajeD + bf / 100)) / 2000 + e.ScQ;           // C116
        if (!Psi.TryGetValue(e.Uso, out var psi)) throw new ArgumentException($"uso inválido: {e.Uso} (E122/G122 = \"erro\")");
        var (psi1, psi2) = psi;                                                                                      // E122, G122
        S("C77", C77); S("C110", pp_viga); S("C111", C111); S("E111", E111); S("C112", g1); S("C113", g2);
        S("C114", g3); S("C115", qm); S("C116", q); S("E122", psi1); S("G122", psi2);

        // ---------------- ELU (109–116)
        double N109 = (g1 + g2 + qm) * P(vao, 2) / 8;
        double N110 = N109 * 1000 * 100;
        double m_e = EngasteElu(e.EngE, e.EngD, g3 + q, vao);                          // N112
        double m_d = EngasteElu(e.EngD, e.EngE, g3 + q, vao);                          // N113
        double Q112 = D(m_e - m_d + 0.7 * (g3 + q) * P(vao, 2), vao);
        double Q113 = D(-m_e + m_d + 0.7 * (g3 + q) * P(vao, 2), vao);
        double Q114 = vao * (1.3 * g1 + 1.4 * g2) / 2;
        var dElu = CalcDiagrama(vao, m_e, Q112, 1.3 * g1 + 1.4 * g2, Q114, g3 + q, 0.7);
        var pts = Ativas(e);                                                           // M2 (extensão)
        double Msd, Q116;
        if (pts.Count > 0)
        {
            var pd = pts.Select(p => (1.3 * p.G1 + 1.4 * (p.G2 + p.Q), p.X)).ToList();
            Msd = MaxSoma(dElu.MPos, MPontuais(Xs(vao), vao, pd));
            double RpE = 0, RpD = 0;
            foreach (var (P, a) in pd) RpE += P * (vao - a) / vao;
            foreach (var (P, a) in pd) RpD += P * a / vao;
            Q116 = Math.Max(Q112 + RpE, Q113 + RpD) + Q114;                                 // Vsd com as pontuais
            S("PONT_RE", RpE); S("PONT_RD", RpD);
        }
        else
        {
            Msd = dElu.MPos.Max();                                                     // N114
            Q116 = Math.Max(Q112, Q113) + Q114;                                         // Vsd
        }
        // informativos (fórmulas mortas da planilha): largura colaborante máxima da capa — referência do b.capa
        double soma109 = 0;
        foreach (var mn in dElu.MNeg) soma109 += mn == 0 ? vao / 100 : 0;
        double DT109 = soma109 * 20 + bf;
        double H52 = DT109 >= 0 ? Math.Floor(DT109) : Math.Ceiling(DT109);
        double H51 = (H52 - bf) / 2;
        S("DT109", DT109); S("H52", H52); S("H51", H51);
        S("N109", N109); S("N110", N110); S("N112", m_e); S("N113", m_d); S("Q112", Q112); S("Q113", Q113);
        S("Q114", Q114); S("N114", Msd); S("Q116", Q116);

        // ---------------- ELS (CQP 124–128, CF 130–134, CR 136–140)
        double g12 = g1 + g2;                                                          // D125/D131/D137
        (double Max, double Ne, double Nd, double Re2, double Re1) Els(double cargaHip, double psi)
        {
            double n_e = Engaste(e.EngE, e.EngD, cargaHip, vao);
            double n_d = Engaste(e.EngD, e.EngE, cargaHip, vao);
            double r_e2 = D(n_e - n_d + cargaHip * P(vao, 2) / 2, vao);               // Q125
            double r_e1 = vao * g12 / 2;                                              // Q127
            var dg = CalcDiagrama(vao, n_e, r_e2, g12, r_e1, cargaHip, 0.5);
            if (pts.Count > 0)   // M2: G1 + G2 + ψ·Q, biapoiada
                return (MaxSoma(dg.MPos, MPontuais(Xs(vao), vao, pts.Select(p => (p.G1 + p.G2 + p.Q * psi, p.X)).ToList())),
                        n_e, n_d, r_e2, r_e1);
            return (dg.MPos.Max(), n_e, n_d, r_e2, r_e1);
        }
        double D126 = g3 + q * psi2, D132 = g3 + q * psi1, D138 = g3 + q;
        var cqp = Els(D126, psi2);
        var cf = Els(D132, psi1);
        var cr = Els(D138, 1.0);
        double D128 = cqp.Max * 1000 * 100, D134 = cf.Max * 1000 * 100, D140 = cr.Max * 1000 * 100;
        S("D125", g12); S("D126", D126); S("D132", D132); S("D138", D138);
        S("N125", cqp.Ne); S("N126", cqp.Nd); S("Q125", cqp.Re2); S("Q127", cqp.Re1); S("N127", cqp.Max);
        S("N131", cf.Ne); S("N132", cf.Nd); S("Q131", cf.Re2); S("Q133", cf.Re1); S("N133", cf.Max);
        S("N137", cr.Ne); S("N138", cr.Nd); S("Q137", cr.Re2); S("Q139", cr.Re1); S("N139", cr.Max);
        S("D127", cqp.Max); S("D128", D128); S("D133", cf.Max); S("D134", D134); S("D139", cr.Max); S("D140", D140);

        // ---------------- protensão (C158:C176, N158:N162)
        double N158 = D(e.Acomodacao / 1000, e.Pista);
        double N159 = -(15.2 * e.FatPi) * N158;
        // SI1: sem o termo do cabo superior — reproduzido como está
        double N160 = -acs_j * (D(G150 + G152, ac) + D(G150 * P(cg - yp, 2), ix) - D(E111 * (cg - yp), ix));
        double N161 = N159 + N160;
        double N162 = D(N161, -(15.2 * e.FatPi));
        double dpi = N162;                                                             // C163
        double C158 = (1 - dpi) * G150;
        double C159 = cg - yp;
        double C160 = (1 - dpi) * G152;
        double C161 = hv - cg + C152;
        double H160 = -12 * fctmj;
        double H161 = 7 * fckj;
        double C164 = (C158 * C159 - C160 * C161) / 100;
        double mpi = C164 * 1000 * 100;                                                // C166
        double H163 = D((C158 + C160) * 1000, ac) - D(mpi, ws) + D(C111, ws);
        double H164 = D((C158 + C160) * 1000, ac) + D(mpi, wi) - D(C111, wi);
        double C167 = D((C158 + C160) * 1000, ac) - D(mpi, ws);
        double C168 = D((C158 + C160) * 1000, ac) + D(mpi, wi);
        double C169 = e.Pf - dpi;                                                      // SI2
        double C170 = C158 * (1 - C169) * 1000;
        double C171 = C160 * (1 - C169) * 1000;
        double mpf = C170 * C159 - C171 * C161;                                        // C172
        double C175 = D(C170 + C171, ac) - D(mpf, ws);
        double C176 = D(C170 + C171, ac) + D(mpf, wi);
        S("N158", N158); S("N159", N159); S("N160", N160); S("N161", N161); S("N162", N162); S("C163", dpi);
        S("C158", C158); S("C159", C159); S("C160", C160); S("C161", C161); S("H160", H160); S("H161", H161);
        S("C164", C164); S("C166", mpi); S("H163", H163); S("H164", H164); S("C167", C167); S("C168", C168);
        S("C169", C169); S("C170", C170); S("C171", C171); S("C172", mpf); S("C175", C175); S("C176", C176);

        // ---------------- taxa longitudinal (C188) — SI4: h.v/10
        double TXs = D((as_i + as_s + hv / 10) * 0.785 * 10000, ac);
        S("C188", TXs);

        // ---------------- montagem (C193:C201)
        double C193 = N110;
        double C194 = D(C193, ws);
        double C195 = D(-C193, wi);
        double C197 = 7 * e.FckMt;
        double C198 = e.SinfLimMt;
        double C200 = C167 + C194;
        double C201 = C168 + C195;
        S("C193", C193); S("C194", C194); S("C195", C195); S("C197", C197); S("C198", C198); S("C200", C200); S("C201", C201);

        // ---------------- ELS em serviço (C209:H221)
        double C209, H209;
        if (e.Caa is "I" or "II") { C209 = D128; H209 = D134; }
        else if (e.Caa is "III" or "IV") { C209 = D134; H209 = D140; }
        else throw new ArgumentException($"CAA inválida: {e.Caa} (Erro CAA)");
        double C210 = SubExcel(C209, C193), H210 = SubExcel(H209, C193);   // regra do Excel (SL2: sem laje dá 0 exato)
        double C211 = D(C210, ws_f), H211 = D(H210, ws_f);
        double C212 = D(C210, ws_f1), H212 = D(H210, ws_f1);
        double C213 = D(-C210, wi_f), H213 = D(-H210, wi_f);
        double C215 = 5 * fck, H215 = C215;
        double C216 = e.SinfLimElsd;
        double H216 = -fctf * 10;
        double C218 = C211, H218 = H211, C219 = C212, H219 = H212;
        double C220 = C175 + C194 + C212;
        double H220 = C175 + C194 + H212;
        double C221 = C176 + C195 + C213;
        double H221 = C176 + C195 + H213;
        S("C209", C209); S("H209", H209); S("C210", C210); S("H210", H210); S("C211", C211); S("H211", H211);
        S("C212", C212); S("H212", H212); S("C213", C213); S("H213", H213); S("C215", C215); S("H215", H215);
        S("C216", C216); S("H216", H216); S("C218", C218); S("H218", H218); S("C219", C219); S("H219", H219);
        S("C220", C220); S("H220", H220); S("C221", C221); S("H221", H221);

        // ---------------- ELU flexão (C241:C302, G259:H276)
        double H259 = capa * e.BCapa;
        double rcc_cp = H259 * fcd_cp * 8.5;                                           // H260
        double H261 = bf * hs;
        double rcc_sup = H261 * fcd_cp * 8.5;                                          // H262
        double H263 = a5;
        double rcc5 = H263 * fcd * 8.5;                                                // H264
        double H265 = a4;
        double rcc4 = H265 * fcd * 8.5;                                                // H266
        double H270 = D(bs - ba, h4);                                                  // fat.a.3

        double Y(double rt)                                                            // C267 / C287
        {
            if (rt <= rcc_cp) return D(D(rt, 8.5 * fcd_cp), e.BCapa);
            if (rt <= rcc_cp + rcc_sup) return capa + D(D(rt - rcc_cp, 8.5 * fcd_cp), bf);
            if (rt <= rcc_cp + rcc_sup + rcc5) return capa + hs + D(D(rt - rcc_cp - rcc_sup, 8.5 * fcd), bs);
            if (rt <= rcc_cp + rcc_sup + rcc5 + rcc4)
            {
                double disc = P(bs, 2) - 2 * H270 * D(rt - rcc_cp - rcc_sup - rcc5, 8.5 * fcd);
                if (disc < 0) throw new ArgumentException("#NUM! (raiz negativa no bloco de compressão da mísula, C267/C287)");
                return capa + hs + h5 + D(bs - P(disc, 0.5), H270);
            }
            return capa + hs + h5 + h4 + D(D(rt - rcc_cp - rcc_sup - rcc5 - rcc4, 8.5 * fcd), ba);
        }

        double Mru(double rt, double y, double ysEq, double mr1, double mr2, double mr3, double mr4)   // C272 / C292
        {
            if (y <= capa) return rt * (h - ysEq - y / 2);
            if (y <= capa + hs) return mr1 + (rt - rcc_cp) * (h - ysEq - capa - (y - capa) / 2);
            if (y <= capa + hs + h5) return mr1 + mr2 + (rt - rcc_cp - rcc_sup) * (hv - ysEq - (y - capa - hs) / 2);
            if (y <= capa + hs + h5 + h4)
                return mr1 + mr2 + mr3 + (rt - rcc_cp - rcc_sup - rcc5) * (hv - ysEq - h5 - (y - capa - hs - h5) / 2);
            return mr1 + mr2 + mr3 + mr4 + (rt - rcc_cp - rcc_sup - rcc5 - rcc4)
                   * (hv - ysEq - h5 - h4 - (y - capa - hs - h5 - h4) / 2);
        }

        // domínio 3
        double C261 = asp * fpyd * 10;
        double C262 = as_i * fyd * 10;                                                 // SI5
        double rt3 = C261 + C262;                                                      // C263
        double ys3 = D(C261 * yp + C262 * ys, C261 + C262);                            // C264
        double y3 = Y(rt3);                                                            // C267
        double x3 = y3 / 0.8;                                                          // C268
        double C270 = D(3.5 * (h - x3 - ys3), x3);
        double mr1 = rcc_cp * (cg_capa - ys3);                                         // H273
        double mr2 = rcc_sup * (cg_sup - ys3);                                         // H274
        double mr3 = rcc5 * (cg5 - ys3);                                               // H275
        double mr4 = rcc4 * (cg4 - ys3);                                               // H276
        double C272 = Mru(rt3, y3, ys3, mr1, mr2, mr3, mr4);
        double C273 = C272 / 100 / 1000;
        // domínio 2 (pré-alongamento) — SI3: usa %pf
        double C278 = D(0.9 * G150 * (1 - e.Pf), asp * 2);
        double C280 = fpyd + (fptd - fpyd) * C278 / 25;
        double C281 = C280 * asp * 10;
        double C282 = as_i * 4347;
        double rt2 = C281 + C282;                                                      // C283
        double ys2 = D(C281 * yp + C282 * ys, C281 + C282);                            // C284
        double y2 = Y(rt2);                                                            // C287
        double x2 = y2 / 0.8;                                                          // C288
        double C290 = D(10 * x2, h - ys2 - x2);
        double C292 = Mru(rt2, y2, ys2, mr1, mr2, mr3, mr4);
        double C293 = C292 / 100 / 1000;
        double MRU = C270 <= 10 ? C273 : (C290 <= 3.5 ? C293 : C273);                  // C301
        double H284 = C270 <= 10 ? x3 : x2;
        double H285 = h - ys3;
        double H286 = D(H284, H285);
        S("C241", Msd); S("H259", H259); S("H260", rcc_cp); S("H261", H261); S("H262", rcc_sup); S("H263", H263);
        S("H264", rcc5); S("H265", H265); S("H266", rcc4); S("H270", H270); S("C261", C261); S("C262", C262);
        S("C263", rt3); S("C264", ys3); S("C267", y3); S("C268", x3); S("C270", C270);
        S("H273", mr1); S("H274", mr2); S("H275", mr3); S("H276", mr4); S("C272", C272); S("C273", C273);
        S("C278", C278); S("C280", C280); S("C281", C281); S("C282", C282); S("C283", rt2); S("C284", ys2);
        S("C287", y2); S("C288", x2); S("C290", C290); S("C292", C292); S("C293", C293);
        S("C301", MRU); S("C302", D(MRU, Msd)); S("H284", H284); S("H285", H285); S("H286", H286);

        // ---------------- cisalhamento (C309:C334) — SI7
        double vsd = Q116;                                                             // C309
        double av2 = 1 - fck / 250;                                                    // C311
        double VRd2 = 0.27 * av2 * ((10 * fcd) * (ba * (hv - yp)) + (10 * fcd_cp) * (ba * (hs + capa))) / 1000;   // C313
        double Vc0 = 0.6 * ((fcti * 10 / 1.3) * ba * (hv - yp) + (fcti * 10 / 1.4) * ((hs + capa) * ba)) / 1000;  // C317
        double Vsw = vsd - Vc0;                                                        // C320
        double Asw_calc = Vsw > 0 ? D(Vsw * 100, 0.9 * (h - yp) * 5 / 1.15) : 0;       // C322
        double rsw = 0.2 * fctm / 500;                                                 // C323
        double Asw_min = rsw * ba * 100;                                               // C324
        double Asw = Asw_calc > Asw_min ? Asw_calc : Asw_min;                          // C327
        double c_est = (2 * (h + ba)) / 100;                                           // C330
        double c_est_abas = 2.3 * (bw + bs + h1 + h5) / 100;                           // C331
        double peso = (D(Asw, e.NRam) * c_est + 3.35 * c_est_abas) * 0.782;            // C332
        double TXasw = D(peso, ac / 100 / 100);                                        // C334
        S("C309", vsd); S("C311", av2); S("C313", VRd2); S("C317", Vc0); S("C320", Vsw); S("C322", Asw_calc);
        S("C323", rsw); S("C324", Asw_min); S("C327", Asw); S("C330", c_est); S("C331", c_est_abas);
        S("C332", peso); S("C334", TXasw);

        // ---------------- resumo (C339:C345)
        double TX_passiva = TXs + TXasw;
        double TX_prot = TXp;
        S("C339", TX_passiva); S("C341", TX_prot); S("C343", ac / 100 / 100); S("C345", vao);

        // verificações (booleanos sempre; textos só no modo completo)
        bool okJ163 = H163 >= H160, okJ164 = H164 <= H161, okE200 = C200 <= C197, okE201 = C201 >= C198;
        bool okE218 = C218 <= C215, okE219 = C219 <= C215, okE220 = C220 <= C215, okE221 = C221 >= C216;
        bool okJ218 = H218 <= H215, okJ219 = H219 <= H215, okJ220 = H220 <= H215, okJ221 = H221 >= H216;
        bool dominio = !(H286 > 0.45) && (C270 <= 10 || C290 <= 3.5);   // B295 começa com "Para a armadura imposta a seção"
        var checks = new Dictionary<string, bool>(15)
        {
            ["ato_sup"] = okJ163, ["ato_inf"] = okJ164, ["montagem_sup"] = okE200, ["montagem_inf"] = okE201,
            ["elsd_sup_capa"] = okE218, ["elsd_sup_pre"] = okE219, ["elsd_sup_pre_total"] = okE220, ["elsd_inf"] = okE221,
            ["elsf_sup_capa"] = okJ218, ["elsf_sup_pre"] = okJ219, ["elsf_sup_pre_total"] = okJ220, ["elsf_inf"] = okJ221,
            ["dominio"] = dominio, ["elu_flexao"] = MRU > Msd, ["elu_biela"] = VRd2 > vsd,
        };
        IReadOnlyDictionary<string, string> textos = _semTextos;
        if (completo)
        {
            const string ok = "Tensão ok", ex = "Excede";
            string txtDom = H286 > 0.45 ? "Para a armadura imposta, o x/d é superior a 0,45 apresentando ruptura frágil"
                : C270 <= 10 ? "Para a armadura imposta a seção da viga se encontra no domínio III de ruptura"
                : C290 <= 3.5 ? "Para a armadura imposta a seção da viga se encontra no domínio II de ruptura"
                : "ERRO de domínio, verificar situação";
            textos = new Dictionary<string, string>
            {
                ["J163"] = okJ163 ? ok : ex, ["J164"] = okJ164 ? ok : ex, ["E200"] = okE200 ? ok : ex, ["E201"] = okE201 ? ok : ex,
                ["E218"] = okE218 ? ok : ex, ["E219"] = okE219 ? ok : ex, ["E220"] = okE220 ? ok : ex, ["E221"] = okE221 ? ok : ex,
                ["J218"] = okJ218 ? ok : ex, ["J219"] = okJ219 ? ok : ex, ["J220"] = okJ220 ? ok : ex, ["J221"] = okJ221 ? ok : ex,
                ["B295"] = txtDom,
                ["B304"] = MRU > Msd ? "A viga está atendendo as condições de segurança para o momento solicitante." : "Redimensionar",
                ["B315"] = VRd2 > vsd ? "A biela comprimida resiste ao esforço cortente solicitante de cálculo." : "Redimensionar!",
            };
        }

        return new ResultadoVPI
        {
            Msd = Msd, MRU = MRU, Vsd = vsd, VRd2 = VRd2, TxPassiva = TX_passiva, TxProt = TX_prot,
            C221 = C221, H = h, Hv = hv, Ac = ac, BCapaMax = H52, Checks = checks, Textos = textos, Celulas = R,
        };
    }
}
