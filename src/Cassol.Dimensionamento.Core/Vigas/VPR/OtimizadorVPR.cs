using System.Globalization;

namespace Cassol.Dimensionamento.Core.Vigas.VPR;

/// <summary>Parâmetros do otimizador da R — mesmos padrões de engine/vpr_otimizador.py::ConfigR.</summary>
public sealed record ConfigOtimizadorR
{
    public double TolC143 { get; init; } = 10.0;
    public double PhiCord { get; init; } = 12.7;
    public double[] PhiBarraInf { get; init; } = { 10.0, 12.5, 16.0, 20.0, 25.0 };
    public double[] YsBarras { get; init; } = { 5.0, 12.0, 18.0 };
    public int NCordSup { get; init; } = 2;
    public double PhiCordSup { get; init; } = 9.5;
    public int NBarraSup { get; init; } = 2;
    public double PhiBarraSup { get; init; } = 10.0;
    public string[] Checks { get; init; } =
    {
        /* "ato_sup" (J112) dispensada 2026-12-07 (usuário) — só aviso */ "ato_inf", "montagem_sup", "montagem_inf", "elsd_sup", "elsf_sup", "elu_flexao", "elu_biela", "dominio",
    };
    public double MruMsdMin { get; init; } = 1.10;
    public double TaxaPassivaMax { get; init; } = 200.0;
    public double TaxaPassivaMaxSemProtensao { get; init; } = 160.0;
    public double TaxaProtendidaMax { get; init; } = 40.0;
    public double BwMin { get; init; } = 20.0;   // 2026-12-03: bw mínimo da R = 20 (usuário; antes 15)
    public double BwMax { get; init; } = 50.0;
    public double HMin { get; init; } = 30.0;
    public double HMax { get; init; } = 120.0;
    public double Passo { get; init; } = 5.0;
    public double BwMinProtensao { get; init; } = 25.0;
    /// <summary>Calcula as combinações de uma seção em paralelo (não altera o resultado).</summary>
    public bool Paralelo { get; init; } = true;
}

/// <summary>Seção retangular da R (bw × h, cm).</summary>
public sealed record SecaoR(double Bw, double H)
{
    public string Nome => $"R{OtimizadorVPR.G(Bw)}x{OtimizadorVPR.G(H)}";
    public string TipoRevit => $"R{OtimizadorVPR.G(H)}-{OtimizadorVPR.G(Bw)}x{OtimizadorVPR.G(H)}cm";
}

public sealed record LayoutVPR(int[] Cord, int[] Barras, double[] PhiBarras)
{
    public int NCord => Cord[0] + Cord[1] + Cord[2];
    public int Estagio => Cord[2] + Barras[2] > 0 ? 3 : Cord[1] + Barras[1] > 0 ? 2 : 1;
}

public sealed class ResultadoOtimizacaoR
{
    public bool Passou { get; internal set; }
    public string Modo { get; internal set; } = "";
    /// <summary>Seção final (gravada).</summary>
    public SecaoR? Secao { get; internal set; }
    /// <summary>1ª seção que passou (antes de igualar a altura à maior L).</summary>
    public SecaoR? SecaoEstrutural { get; internal set; }
    public string SecaoOriginal { get; internal set; } = "";
    public double? HAlvo { get; internal set; }
    public EntradaVPR? Entrada { get; internal set; }
    public ResultadoVPR? Calc { get; internal set; }
    public LayoutVPR? Layout { get; internal set; }
    public string Mensagem { get; internal set; } = "";
    public List<string> SecoesTestadas { get; } = new();
    public List<string> Avisos { get; } = new();
}

/// <summary>
/// Otimizador da R — porte fiel de engine/vpr_otimizador.py (regras RR1–RR8, docs/10-plano-VPR.md). Arquivo próprio:
/// nada do otimizador da L é usado (layouts e pontuação são cópias das regras da L com os limites da R).
/// </summary>
public static class OtimizadorVPR
{
    public const string AvisoAtoSup = "σsup no ato da protensão excede (J112) — verificação dispensada (decisão do usuário 2026-12-07)";
    private static void AvisoAto(ResultadoOtimizacaoR res)
    {
        if (res.Calc is { } c && !c.Check("ato_sup") && !res.Avisos.Contains(AvisoAtoSup)) res.Avisos.Add(AvisoAtoSup);
    }

    public static readonly IReadOnlyDictionary<int, (int C1, int C2, int C3)> MaxCamada = new Dictionary<int, (int, int, int)>
    {
        [15] = (2, 2, 2), [20] = (2, 2, 2), [25] = (4, 5, 4), [30] = (6, 7, 6), [35] = (6, 7, 6),
        [40] = (8, 9, 8), [45] = (8, 9, 8), [50] = (10, 11, 10),
    };
    public const double CordZero = 0.01;     // na camada 2 (RR7)

    internal static string G(double x) => x.ToString("G6", CultureInfo.InvariantCulture);
    private static string F1(double x) => x.ToString("0.0", CultureInfo.InvariantCulture);

    // ---------------------------------------------------------------- seções (RR1)
    private static List<double> Faixa(double a, double b, double passo)
    {
        int n = (int)Math.Floor((b - a) / passo + 1e-9);
        return Enumerable.Range(0, n + 1).Select(i => a + i * passo).ToList();
    }

    public static List<SecaoR> SequenciaSecoes(ConfigOtimizadorR cfg)
    {
        var l = new List<SecaoR>();
        foreach (var bw in Faixa(cfg.BwMin, cfg.BwMax, cfg.Passo))
            foreach (var h in Faixa(cfg.HMin, cfg.HMax, cfg.Passo))
                l.Add(new SecaoR(bw, h));
        return l.OrderBy(s => s.Bw * s.H).ThenBy(s => s.Bw).ToList();     // estável, como sorted() do Python
    }

    // ---------------------------------------------------------------- layouts (cópia das regras da L)
    private static IEnumerable<(int Nb, int Nc)> ParesCamada(int limite)
    {
        for (int total = 1; total <= limite; total++)
            for (int nb = 0; nb <= total; nb++)
            {
                int nc = total - nb;
                if (nb == 1 || nc == 1) continue;
                yield return (nb, nc);
            }
    }

    public static bool LayoutValido(int[] cord, int[] barras)
    {
        for (int i = 0; i < 3; i++)
        {
            if (cord[i] == 1) return false;
            if (barras[i] == 1 || barras[i] % 2 != 0) return false;
        }
        if (cord[1] > 0 && cord[0] == 0) return false;
        if (cord[2] > 0 && (cord[0] == 0 || cord[1] == 0)) return false;
        return true;
    }

    public static IReadOnlyList<LayoutVPR> Layouts(double bw, ConfigOtimizadorR? cfg = null)
    {
        cfg ??= new ConfigOtimizadorR();
        var (m1, m2, m3) = MaxCamada[(int)Math.Round(bw, MidpointRounding.ToEven)];
        bool prot = bw >= cfg.BwMinProtensao;
        var vistos = new HashSet<string>();
        var saida = new List<LayoutVPR>();

        void Emitir(int[] cord, int[] barras, double[] phis)
        {
            if (!prot && (cord[0] != 0 || cord[1] != 0 || cord[2] != 0)) return;
            if (!LayoutValido(cord, barras)) return;
            var chave = string.Join("|", Enumerable.Range(0, 3).Select(i =>
                $"{cord[i]},{(cord[i] != 0 ? cfg.PhiCord : 0).ToString("R", CultureInfo.InvariantCulture)}," +
                $"{barras[i]},{(barras[i] != 0 ? phis[i] : 0).ToString("R", CultureInfo.InvariantCulture)}"));
            if (!vistos.Add(chave)) return;
            saida.Add(new LayoutVPR((int[])cord.Clone(), (int[])barras.Clone(), (double[])phis.Clone()));
        }

        foreach (int estagio in new[] { 1, 2, 3 })
            foreach (var d1 in cfg.PhiBarraInf)
                foreach (var d2 in cfg.PhiBarraInf)
                    foreach (var d3 in cfg.PhiBarraInf)
                    {
                        var phis = new[] { d1, d2, d3 };
                        for (int nb1 = 2; nb1 <= m1; nb1++)
                            for (int nc1 = 0; nc1 <= m1 - nb1; nc1 += 2)
                            {
                                Emitir(new[] { nc1, 0, 0 }, new[] { nb1, 0, 0 }, phis);
                                if (estagio == 1 || nb1 + nc1 < m1) continue;
                                foreach (var (nb2, nc2) in ParesCamada(m2))
                                {
                                    Emitir(new[] { nc1, nc2, 0 }, new[] { nb1, nb2, 0 }, phis);
                                    if (estagio == 2 || nb2 + nc2 < m2) continue;
                                    foreach (var (nb3, nc3) in ParesCamada(m3))
                                        Emitir(new[] { nc1, nc2, nc3 }, new[] { nb1, nb2, nb3 }, phis);
                                }
                            }
                    }
        return saida;
    }

    public static EntradaVPR Montar(EntradaVPR b, SecaoR sec, LayoutVPR L, ConfigOtimizadorR cfg)
    {
        var cord = L.NCord > 0
            ? new[] { new CamadaCordR(L.Cord[0], cfg.PhiCord), new CamadaCordR(L.Cord[1], cfg.PhiCord), new CamadaCordR(L.Cord[2], cfg.PhiCord) }
            : new[] { new CamadaCordR(0, cfg.PhiCord), new CamadaCordR(CordZero, cfg.PhiCord), new CamadaCordR(0, cfg.PhiCord) };
        return b with
        {
            Bw = sec.Bw, Bf = sec.Bw, H = sec.H, Cord = cord,
            CordSup = new CamadaCordR(L.NCord > 0 ? cfg.NCordSup : 0, cfg.PhiCordSup),
            Barras = Enumerable.Range(0, 3).Select(i => new CamadaBarraR(cfg.YsBarras[i], L.Barras[i], L.PhiBarras[i])).ToArray(),
            BarraSup = new CamadaBarraR(0, cfg.NBarraSup, cfg.PhiBarraSup),
        };
    }

    // ---------------------------------------------------------------- aprovação (RR2/RR4) e pontuação
    public static ConfigOtimizadorR ConfigSoBarras(ConfigOtimizadorR cfg) => cfg with
    {
        Checks = cfg.Checks.Where(k => k != "montagem_inf").ToArray(), TolC143 = double.PositiveInfinity,
    };

    public static double DistanciaFaixa(ResultadoVPR r, ConfigOtimizadorR cfg)
    {
        double lo = r.H140 - cfg.TolC143, hi = r.H140 + cfg.TolC143;
        if (lo <= r.C143 && r.C143 <= hi) return 0.0;
        return Math.Min(Math.Abs(r.C143 - lo), Math.Abs(r.C143 - hi));
    }

    public static bool EstruturalOk(ResultadoVPR r, ConfigOtimizadorR cfg)
    {
        foreach (var k in cfg.Checks) if (!r.Check(k)) return false;
        return true;
    }

    public static bool Aprovado(ResultadoVPR r, LayoutVPR L, ConfigOtimizadorR cfg) =>
        EstruturalOk(r, cfg)
        && r.TxPassiva <= cfg.TaxaPassivaMax
        && r.TxProt <= cfg.TaxaProtendidaMax
        && (L.NCord > 0 || r.TxPassiva <= cfg.TaxaPassivaMaxSemProtensao)
        && r.MRU / r.Msd >= cfg.MruMsdMin
        && DistanciaFaixa(r, cfg) == 0;

    public static List<string> MotivosReprovacao(ResultadoVPR? r, LayoutVPR? L, ConfigOtimizadorR cfg)
    {
        if (r is null) return new() { "cálculo inválido (#DIV/0! ou #NUM! na planilha)" };
        var m = cfg.Checks.Where(k => !r.Check(k)).Select(k => $"verificação {k} da planilha").ToList();
        if (r.TxPassiva > cfg.TaxaPassivaMax) m.Add($"taxa CA {F1(r.TxPassiva)} > {G(cfg.TaxaPassivaMax)}");
        if (L is not null && L.NCord == 0 && r.TxPassiva > cfg.TaxaPassivaMaxSemProtensao)
            m.Add($"taxa CA {F1(r.TxPassiva)} > {G(cfg.TaxaPassivaMaxSemProtensao)} (sem protensão)");
        if (r.TxProt > cfg.TaxaProtendidaMax) m.Add($"taxa CP {F1(r.TxProt)} > {G(cfg.TaxaProtendidaMax)}");
        if (r.MRU / r.Msd < cfg.MruMsdMin)
            m.Add($"MRU/Msd {(r.MRU / r.Msd).ToString("0.00", CultureInfo.InvariantCulture)} < {G(cfg.MruMsdMin)}");
        if (DistanciaFaixa(r, cfg) > 0) m.Add($"C143 {F1(r.C143)} fora da faixa H140 {F1(r.H140)} ± {G(cfg.TolC143)}");
        return m;
    }

    public static double[] Pontuacao(ResultadoVPR r, LayoutVPR L, ConfigOtimizadorR cfg)
    {
        int nBarras = L.Barras[0] + L.Barras[1] + L.Barras[2];
        double phiMin = 0;
        bool achou = false;
        for (int i = 0; i < 3; i++)
            if (L.Barras[i] > 0 && (!achou || L.PhiBarras[i] < phiMin)) { phiMin = L.PhiBarras[i]; achou = true; }
        double dMru = Math.Abs(r.MRU / r.Msd - cfg.MruMsdMin);
        double txProt = L.NCord > 0 ? r.TxProt : double.PositiveInfinity;
        // 2026-12-07 (usuário): MENOS BARRAS primeiro (bitola maior em vez de muitas barras finas), depois MENOS CORDOALHAS; o resto
        // desempata (taxa passiva escolhe a mais leve entre as de mesma quantidade). Antes (app): estágio → nº de barras → …
        return new[] { nBarras, L.NCord, L.Estagio, DistanciaFaixa(r, cfg), L.Cord[2], r.TxPassiva, txProt, dMru, phiMin };
    }

    public static int CompararTuplas(double[] a, double[] b)
    {
        int n = Math.Min(a.Length, b.Length);
        for (int i = 0; i < n; i++)
        {
            int c = a[i].CompareTo(b[i]);
            if (c != 0) return c;
        }
        return a.Length.CompareTo(b.Length);
    }

    // ---------------------------------------------------------------- dimensionamento
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (IReadOnlyList<LayoutVPR> Ca, IReadOnlyList<LayoutVPR> Cp)> _cache = new();

    private static (IReadOnlyList<LayoutVPR> Ca, IReadOnlyList<LayoutVPR> Cp) LayoutsCache(double bw, ConfigOtimizadorR cfg) =>
        _cache.GetOrAdd($"{bw.ToString("R", CultureInfo.InvariantCulture)}|{cfg.PhiCord.ToString("R", CultureInfo.InvariantCulture)}|" +
                        string.Join(",", cfg.PhiBarraInf.Select(x => x.ToString("R", CultureInfo.InvariantCulture))) +
                        $"|{cfg.BwMinProtensao.ToString("R", CultureInfo.InvariantCulture)}",
            _ =>
            {
                var todos = Layouts(bw, cfg);
                return (todos.Where(L => L.NCord == 0).ToList(), todos.Where(L => L.NCord > 0).ToList());
            });

    private static ResultadoVPR? CalcularOuNulo(EntradaVPR e)
    {
        try { return MotorVPR.Calcular(e); }
        catch (Exception ex) when (ex is DivideByZeroException or ArgumentException) { return null; }
    }

    private static (EntradaVPR E, ResultadoVPR R, LayoutVPR L)? Melhor(EntradaVPR b, SecaoR sec, IReadOnlyList<LayoutVPR> lays,
                                                                        ConfigOtimizadorR cfgAp, ConfigOtimizadorR cfg)
    {
        var calcs = new ResultadoVPR?[lays.Count];
        if (cfg.Paralelo) Parallel.For(0, lays.Count, i => calcs[i] = CalcularOuNulo(Montar(b, sec, lays[i], cfg)));
        else for (int i = 0; i < lays.Count; i++) calcs[i] = CalcularOuNulo(Montar(b, sec, lays[i], cfg));
        (double[] P, ResultadoVPR R, LayoutVPR L)? melhor = null;
        for (int i = 0; i < lays.Count; i++)
        {
            if (calcs[i] is not { } r || !Aprovado(r, lays[i], cfgAp)) continue;
            var p = Pontuacao(r, lays[i], cfgAp);
            if (melhor is null || CompararTuplas(p, melhor.Value.P) < 0) melhor = (p, r, lays[i]);
        }
        return melhor is { } m ? (Montar(b, sec, m.L, cfg), m.R, m.L) : null;
    }

    /// <summary>RR2: só barras (regras relaxadas); senão com protensão (regras normais).</summary>
    public static (string Modo, EntradaVPR E, ResultadoVPR R, LayoutVPR L)? TestarSecao(EntradaVPR b, SecaoR sec, ConfigOtimizadorR cfg)
    {
        var (ca, cp) = LayoutsCache(sec.Bw, cfg);
        if (Melhor(b, sec, ca, ConfigSoBarras(cfg), cfg) is { } m1) return ("CA", m1.E, m1.R, m1.L);
        if (cp.Count > 0 && Melhor(b, sec, cp, cfg, cfg) is { } m2) return ("CP", m2.E, m2.R, m2.L);
        return null;
    }

    private static string MensagemTroca(SecaoR? original, SecaoR final)
    {
        if (original is null || (original.Bw == final.Bw && original.H == final.H)) return "";
        return $"{(final.Bw * final.H < original.Bw * original.H ? "reduzir" : "aumentar")} seção para {final.Nome}";
    }

    /// <summary>b = entrada da marca (bw/h = seção modelada). hAlvo = altura da maior L do projeto (depois de dimensionada).</summary>
    public static ResultadoOtimizacaoR Dimensionar(EntradaVPR b, ConfigOtimizadorR? cfg = null, double? hAlvo = null)
    {
        cfg ??= new ConfigOtimizadorR();
        var res = new ResultadoOtimizacaoR { HAlvo = hAlvo };
        SecaoR? original = b.Bw > 0 && b.H > 0 ? new SecaoR(b.Bw, b.H) : null;
        res.SecaoOriginal = original?.Nome ?? "";

        (SecaoR Sec, (string Modo, EntradaVPR E, ResultadoVPR R, LayoutVPR L) T)? achou = null;
        foreach (var sec in SequenciaSecoes(cfg))
        {
            res.SecoesTestadas.Add(sec.Nome);
            if (TestarSecao(b, sec, cfg) is { } t) { achou = (sec, t); break; }
        }
        if (achou is null)
        {
            res.Mensagem = $"Nenhuma seção R (bw {G(cfg.BwMin)}–{G(cfg.BwMax)}, h {G(cfg.HMin)}–{G(cfg.HMax)}) passou com taxa CA " +
                           $"<= {G(cfg.TaxaPassivaMaxSemProtensao)} (só barras) ou com protensão (bw >= {G(cfg.BwMinProtensao)}).";
            res.Avisos.Add(res.Mensagem);
            return res;
        }

        var (secE, tE) = achou.Value;
        res.SecaoEstrutural = secE;
        SecaoR? final = secE;
        var tf = tE;
        if (hAlvo is double alvo && alvo > secE.H)        // RR5
        {
            final = null;
            // 2026-12-03 (usuário): na altura da maior L a largura é refeita do bw mínimo (não fica presa à estrutural)
            for (double bw = cfg.BwMin; bw <= cfg.BwMax + 1e-9; bw += cfg.Passo)
            {
                var s = new SecaoR(bw, alvo);
                res.SecoesTestadas.Add(s.Nome);
                if (TestarSecao(b, s, cfg) is { } tt) { final = s; tf = tt; break; }
            }
            if (final is null)
            {
                res.Secao = secE;
                (res.Modo, res.Entrada, res.Calc, res.Layout) = tE;
                res.Mensagem = $"não passou com h {G(alvo)} (altura da maior L) — mantida {secE.Nome}";
                res.Avisos.Add(res.Mensagem);
                res.Passou = true;
                AvisoAto(res);
                return res;
            }
            if (final.Bw != secE.Bw)
                res.Avisos.Add($"com h {G(alvo)} (maior L) a largura ficou {G(final.Bw)} (estrutural {secE.Nome})");
        }
        else if (hAlvo is double alvo2 && alvo2 < secE.H)
            res.Avisos.Add($"a R precisa de h {G(secE.H)} > altura da maior L ({G(alvo2)}) — mantida a altura da R");

        res.Passou = true;
        res.Secao = final;
        (res.Modo, res.Entrada, res.Calc, res.Layout) = tf;
        AvisoAto(res);
        var partes = new List<string>();
        if (final.H != secE.H) partes.Add($"altura igualada à maior L (estrutural {secE.Nome})");
        var troca = MensagemTroca(original, final);
        if (troca.Length > 0) partes.Add(troca);
        if (res.Modo == "CA" && !res.Calc!.Check("montagem_inf"))
            res.Avisos.Add("só barras: σinf na montagem não exigida (regra da R)");
        res.Mensagem = string.Join("; ", partes);
        return res;
    }
}
