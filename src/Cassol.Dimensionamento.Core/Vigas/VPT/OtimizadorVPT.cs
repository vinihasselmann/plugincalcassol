using System.Globalization;
using Cassol.Dimensionamento.Core.Catalogo;
using static Cassol.Dimensionamento.Core.Vigas.VPT.TabelasVPT;

namespace Cassol.Dimensionamento.Core.Vigas.VPT;

/// <summary>Configuração do otimizador VP-T (engine/vpt_otimizador.py::ConfigT — regras RT1–RT10, docs/03).</summary>
public sealed record ConfigOtimizadorT
{
    public double TolFaixa { get; init; } = 10.0;                       // RT2
    public double PhiCord { get; init; } = 12.7;                        // RT5
    public double[] PhiBarraInf { get; init; } = { 10.0, 12.5, 16.0, 20.0, 25.0 };
    public double[] YsBarras { get; init; } = { 5.0, 12.0, 18.0 };
    public int NCordSup { get; init; } = 2;                             // RT6 / T7b
    public double PhiCordSup { get; init; } = 9.5;
    public int NBarraSup { get; init; } = 2;                            // RT6 (planilha T)
    public double PhiBarraSup { get; init; } = 12.5;
    public string[] Checks { get; init; } =
    {
        /* "ato_sup" (J112) dispensada 2026-12-07 (usuário) — só aviso */ "ato_inf", "montagem_sup", "montagem_inf",
        "elsd_sup_capa", "elsd_sup_pre", "elsd_sup_pre_total",
        "elsf_sup_capa", "elsf_sup_pre", "elsf_sup_pre_total",
        "elu_flexao", "elu_biela", "dominio",
    };
    public double MruMsdMin { get; init; } = 1.10;
    public double TaxaPassivaMax { get; init; } = 200.0;               // limites_taxas.T
    public double TaxaPassivaMaxSemProtensao { get; init; } = 160.0;
    public double TaxaProtendidaMax { get; init; } = 40.0;
    /// <summary>Calcula os layouts de cada seção em paralelo (a escolha continua sequencial).</summary>
    public bool Paralelo { get; init; } = true;
}

/// <summary>Seção T candidata. Tipo: "catalogo" | "modelada" (fora do catálogo).</summary>
public sealed record SecaoT(string Nome, double Bw, double Hinf, double H3, double H, double Area, string Tipo = "catalogo");

/// <summary>Distribuição de cordoalhas e barras nas 3 camadas inferiores.</summary>
public sealed record LayoutVPT(int[] Cord, int[] Barras, double[] PhiBarras)
{
    public int NCord => Cord[0] + Cord[1] + Cord[2];
    public int Estagio => Cord[2] + Barras[2] > 0 ? 3 : Cord[1] + Barras[1] > 0 ? 2 : 1;
}

/// <summary>Resultado do dimensionamento de uma viga T (engine/vpt_otimizador.py::ResultadoT).</summary>
public sealed class ResultadoOtimizacaoT
{
    public bool Passou { get; internal set; }
    public string Modo { get; internal set; } = "";
    public SecaoT? Secao { get; internal set; }
    public EntradaVPT? Entrada { get; internal set; }
    public ResultadoVPT? Calc { get; internal set; }
    public LayoutVPT? Layout { get; internal set; }
    public string SecaoOriginal { get; internal set; } = "";
    public string Mensagem { get; internal set; } = "";
    public List<string> SecoesTestadas { get; } = new();
    public List<string> Avisos { get; } = new();
}

/// <summary>
/// Otimizador VP-T — porte fiel de engine/vpt_otimizador.py. Independente do otimizador da VP-L (a parte igual
/// foi copiada, não compartilhada — a VP-L é intocável). Cálculo em paralelo; escolha sequencial na ordem original.
/// </summary>
public static class OtimizadorVPT
{
    public const string AvisoCapaZero = "Viga sem laje dos dois lados com capa 0: calculada com capa simbólica 0,001 cm " +
                                        "(a planilha T divide por zero com capa 0 — docs/19 SL-e)";
    public const string AvisoAtoSup = "σsup no ato da protensão excede (J112) — verificação dispensada (decisão do usuário 2026-12-07)";

    public static readonly IReadOnlyDictionary<int, (int C1, int C2, int C3)> MaxCamada =
        new Dictionary<int, (int, int, int)> { [25] = (4, 5, 4), [30] = (6, 7, 6), [40] = (8, 9, 8), [50] = (10, 11, 10) };

    public const double Misula = 10.0;

    internal static string G(double x) => x.ToString("G6", CultureInfo.InvariantCulture);
    private static string F1(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);
    private static string F3(double v) => v.ToString("0.000", CultureInfo.InvariantCulture);

    public static string Rotulo(double h, double hinf, double bw) => $"T{G(h)}/{G(hinf)}x{G(bw)}";

    private static double AreaPre(double bw, double hinf, double h3)
    {
        double bs = bw + 40;
        return (bw * hinf + (bw + bs) / 2 * Misula + bs * h3) / 1e4;
    }

    /// <summary>Seções T do catálogo (engine/catalogo_secoes.json → "T"), lidas do JSON bruto do catálogo.</summary>
    public static IReadOnlyList<SecaoT> CatalogoT(CatalogoSecoes? catalogo = null)
    {
        var raiz = (catalogo ?? CatalogoSecoes.Padrao).Bruto.RootElement.GetProperty("T");
        return raiz.EnumerateArray().Select(s => new SecaoT(
            s.GetProperty("nome").GetString()!, s.GetProperty("bw").GetDouble(), s.GetProperty("hinf").GetDouble(),
            s.GetProperty("h_mesa").GetDouble(), s.GetProperty("h").GetDouble(), s.GetProperty("area").GetDouble())).ToList();
    }

    /// <summary>RT1: modelada + T do catálogo com o mesmo bw, por (h, área, hinf).</summary>
    public static (List<SecaoT> Secoes, List<string> Avisos) SequenciaSecoes(EntradaVPT b, CatalogoSecoes? catalogo = null)
    {
        // dicionário ordenado por inserção, como o dict do Python
        var chaves = new List<(double, double)>();
        var cands = new Dictionary<(double, double), SecaoT>();
        foreach (var s in CatalogoT(catalogo))
        {
            if (Math.Abs(s.Bw - b.Bw) < 1e-6)
            {
                var k = (s.Hinf, s.H3);
                if (!cands.ContainsKey(k)) chaves.Add(k);
                cands[k] = s;
            }
        }
        var avisos = new List<string>();
        var kMod = (b.H1, b.H3);
        if (!cands.ContainsKey(kMod) || Math.Abs(b.H2 - Misula) > 1e-9)
        {
            double hMod = b.H1 + b.H2 + b.H3;
            if (!cands.ContainsKey(kMod)) chaves.Add(kMod);
            cands[kMod] = new SecaoT(Rotulo(hMod, b.H1, b.Bw), b.Bw, b.H1, b.H3, hMod, AreaPre(b.Bw, b.H1, b.H3), "modelada");
            avisos.Add($"Seção modelada {cands[kMod].Nome} não existe no catálogo T (testada assim mesmo)");
        }
        var ordem = chaves.Select(k => cands[k]).OrderBy(s => s.H).ThenBy(s => s.Area).ThenBy(s => s.Hinf).ToList();
        return (ordem, avisos);
    }

    // ------------------------------------------------------------------ layouts (RT3–RT5)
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

    public static IReadOnlyList<LayoutVPT> Layouts(double bw, ConfigOtimizadorT? cfg = null)
    {
        cfg ??= new ConfigOtimizadorT();
        var (m1, m2, m3) = MaxCamada[(int)Math.Round(bw, MidpointRounding.ToEven)];
        var vistos = new HashSet<string>();
        var lista = new List<LayoutVPT>();

        void Emitir(int[] cord, int[] barras, double[] phis)
        {
            if (!LayoutValido(cord, barras)) return;
            var chave = string.Join("|", Enumerable.Range(0, 3).Select(i =>
                $"{cord[i]},{(cord[i] != 0 ? cfg.PhiCord : 0).ToString("R", CultureInfo.InvariantCulture)}," +
                $"{barras[i]},{(barras[i] != 0 ? phis[i] : 0).ToString("R", CultureInfo.InvariantCulture)}"));
            if (!vistos.Add(chave)) return;
            lista.Add(new LayoutVPT((int[])cord.Clone(), (int[])barras.Clone(), (double[])phis.Clone()));
        }

        for (int estagio = 1; estagio <= 3; estagio++)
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
        return lista;
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, IReadOnlyList<LayoutVPT>> _cacheLayouts = new();

    private static IReadOnlyList<LayoutVPT> LayoutsCache(double bw, ConfigOtimizadorT cfg) =>
        _cacheLayouts.GetOrAdd(
            $"{bw.ToString("R", CultureInfo.InvariantCulture)}|{cfg.PhiCord.ToString("R", CultureInfo.InvariantCulture)}|" +
            string.Join(",", cfg.PhiBarraInf.Select(x => x.ToString("R", CultureInfo.InvariantCulture))),
            _ => Layouts(bw, cfg));

    public static EntradaVPT Montar(EntradaVPT b, SecaoT sec, LayoutVPT L, ConfigOtimizadorT cfg)
    {
        double c1 = L.NCord > 0 ? L.Cord[0] : CordZero;
        return b with
        {
            Bw = sec.Bw, H1 = sec.Hinf, H2 = Misula, H3 = sec.H3, Hc = 0,
            Cord = new[] { new CamadaCordT(c1, cfg.PhiCord), new CamadaCordT(L.Cord[1], cfg.PhiCord), new CamadaCordT(L.Cord[2], cfg.PhiCord) },
            CordSup = new CamadaCordT(L.NCord > 0 ? cfg.NCordSup : 0, cfg.PhiCordSup),
            Barras = Enumerable.Range(0, 3).Select(i => new CamadaBarraT(cfg.YsBarras[i], L.Barras[i], L.PhiBarras[i])).ToArray(),
            BarraSup = new CamadaBarraT(0, cfg.NBarraSup, cfg.PhiBarraSup),
        };
    }

    // ------------------------------------------------------------------ avaliação (RT7) e pontuação (RT8)
    public static double DistanciaFaixa(ResultadoVPT r, ConfigOtimizadorT cfg)
    {
        double lo = r.H223 - cfg.TolFaixa, hi = r.H223 + cfg.TolFaixa;
        if (lo <= r.C228 && r.C228 <= hi) return 0.0;
        return Math.Min(Math.Abs(r.C228 - lo), Math.Abs(r.C228 - hi));
    }

    public static bool EstruturalOk(ResultadoVPT r, ConfigOtimizadorT cfg) => cfg.Checks.All(k => r.Checks[k]);

    public static bool Aprovado(ResultadoVPT r, LayoutVPT L, ConfigOtimizadorT cfg) =>
        EstruturalOk(r, cfg)
        && r.TxPassiva <= cfg.TaxaPassivaMax
        && r.TxProt <= cfg.TaxaProtendidaMax
        && (L.NCord > 0 || r.TxPassiva <= cfg.TaxaPassivaMaxSemProtensao)
        && r.MRU / r.Msd >= cfg.MruMsdMin
        && DistanciaFaixa(r, cfg) == 0;

    public static List<string> MotivosReprovacao(ResultadoVPT? r, LayoutVPT? L, ConfigOtimizadorT cfg)
    {
        if (r is null) return new() { "cálculo inválido (#DIV/0! ou #NUM! na planilha)" };
        var m = cfg.Checks.Where(k => !r.Checks[k]).Select(k => $"verificação {k} da planilha").ToList();
        if (r.TxPassiva > cfg.TaxaPassivaMax) m.Add($"taxa passiva {F1(r.TxPassiva)} > {G(cfg.TaxaPassivaMax)}");
        if (L is not null && L.NCord == 0 && r.TxPassiva > cfg.TaxaPassivaMaxSemProtensao)
            m.Add($"taxa passiva sem protensão {F1(r.TxPassiva)} > {G(cfg.TaxaPassivaMaxSemProtensao)}");
        if (r.TxProt > cfg.TaxaProtendidaMax) m.Add($"taxa protendida {F1(r.TxProt)} > {G(cfg.TaxaProtendidaMax)}");
        if (r.MRU / r.Msd < cfg.MruMsdMin) m.Add($"MRU/Msd {F3(r.MRU / r.Msd)} < {G(cfg.MruMsdMin)}");
        if (DistanciaFaixa(r, cfg) > 0) m.Add($"C228 {F1(r.C228)} fora de H223 ± {G(cfg.TolFaixa)} ({F1(r.H223)})");
        return m;
    }

    public static double[] Pontuacao(ResultadoVPT r, LayoutVPT L, ConfigOtimizadorT cfg)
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

    private static (double A, double B) PontReserva(ResultadoVPT? r, ConfigOtimizadorT cfg) =>
        r is null ? (1.0, 0.0) : (EstruturalOk(r, cfg) ? 0.0 : 1.0, -(r.MRU / r.Msd));

    private static bool Menor((double A, double B) x, (double A, double B) y) => x.A < y.A || (x.A == y.A && x.B < y.B);

    private static string MensagemTroca(SecaoT original, SecaoT escolhida)
    {
        if (escolhida.Nome == original.Nome) return "";
        bool menor = escolhida.H < original.H || (escolhida.H == original.H && escolhida.Area < original.Area);
        return $"{(menor ? "reduzir" : "aumentar")} seção para {escolhida.Nome}";
    }

    private static ResultadoVPT? CalcularOuNulo(EntradaVPT e)
    {
        try { return MotorVPT.Calcular(e); }
        catch (Exception ex) when (ex is DivideByZeroException or ArgumentException) { return null; }
    }

    // ------------------------------------------------------------------ dimensionamento
    public static ResultadoOtimizacaoT Dimensionar(EntradaVPT b, ConfigOtimizadorT? cfg = null, CatalogoSecoes? catalogo = null)
    {
        cfg ??= new ConfigOtimizadorT();
        var res = new ResultadoOtimizacaoT();
        if (!(b.Capa >= 0))                          // capa livre (2026-12-07: trava 5/7/10 removida); só não pode ser negativa
        {
            res.Mensagem = $"Capa {G(b.Capa)} cm inválida (negativa)";
            res.Avisos.Add(res.Mensagem);
            return res;
        }
        if (b.LajeE == "0" && b.LajeD == "0" && b.Capa == 0)   // SL-e (docs/19): capa simbólica — capa 0 divide por zero
        {
            b = b with { Capa = TabelasVPT.CapaZero };
            res.Avisos.Add(AvisoCapaZero);
        }
        if (!MaxCamada.ContainsKey((int)Math.Round(b.Bw, MidpointRounding.ToEven)))
        {
            res.Mensagem = $"bw {G(b.Bw)} sem limites de camada cadastrados";
            res.Avisos.Add(res.Mensagem);
            return res;
        }

        var (seq, avisos) = SequenciaSecoes(b, catalogo);
        res.Avisos.AddRange(avisos);
        var original = seq.First(s => s.Hinf == b.H1 && s.H3 == b.H3);
        res.SecaoOriginal = original.Nome;
        var todos = LayoutsCache(b.Bw, cfg);

        (SecaoT Sec, ResultadoVPT? R, LayoutVPT L, (double A, double B) P)? reserva = null;
        (double[] P, SecaoT Sec, ResultadoVPT R, LayoutVPT L)? melhorEstr = null;
        var calcs = new ResultadoVPT?[todos.Count];

        foreach (var sec in seq)
        {
            res.SecoesTestadas.Add(sec.Nome);
            if (cfg.Paralelo)
                Parallel.For(0, todos.Count, i => calcs[i] = CalcularOuNulo(Montar(b, sec, todos[i], cfg)));
            else
                for (int i = 0; i < todos.Count; i++) calcs[i] = CalcularOuNulo(Montar(b, sec, todos[i], cfg));

            (double[] P, SecaoT Sec, ResultadoVPT R, LayoutVPT L)? melhor = null;
            for (int i = 0; i < todos.Count; i++)
            {
                var L = todos[i];
                var r = calcs[i];
                var pr = PontReserva(r, cfg);
                if (reserva is null || Menor(pr, reserva.Value.P)) reserva = (sec, r, L, pr);
                if (r is null) continue;
                if (EstruturalOk(r, cfg))
                {
                    var p = Pontuacao(r, L, cfg);
                    if (melhorEstr is null || CompararTuplas(p, melhorEstr.Value.P) < 0) melhorEstr = (p, sec, r, L);
                    if (Aprovado(r, L, cfg) && (melhor is null || CompararTuplas(p, melhor.Value.P) < 0)) melhor = (p, sec, r, L);
                }
            }
            if (melhor is { } m)
            {
                res.Passou = true;
                res.Modo = m.L.NCord > 0 ? "CP" : "CA";
                (res.Secao, res.Entrada, res.Calc, res.Layout) = (m.Sec, Montar(b, m.Sec, m.L, cfg), m.R, m.L);
                res.Mensagem = MensagemTroca(original, m.Sec);
                if (!m.R.Checks["ato_sup"] && !res.Avisos.Contains(AvisoAtoSup)) res.Avisos.Add(AvisoAtoSup);   // J112 dispensada (2026-12-07)
                return res;
            }
        }

        if (melhorEstr is { } me)
            (res.Secao, res.Entrada, res.Calc, res.Layout) = (me.Sec, Montar(b, me.Sec, me.L, cfg), me.R, me.L);
        else if (reserva is { } rs)
            (res.Secao, res.Entrada, res.Calc, res.Layout) = (rs.Sec, Montar(b, rs.Sec, rs.L, cfg), rs.R, rs.L);
        res.Modo = res.Layout is null ? "" : res.Layout.NCord > 0 ? "CP" : "CA";
        var motivos = MotivosReprovacao(res.Calc, res.Layout, cfg);
        res.Mensagem = $"Nenhuma seção T do catálogo (bw {G(b.Bw)}) passou com taxa CA <= {G(cfg.TaxaPassivaMax)} " +
                       $"e taxa CP <= {G(cfg.TaxaProtendidaMax)}, MRU/Msd >= {G(cfg.MruMsdMin)} e " +
                       $"H223 - {G(cfg.TolFaixa)} <= C228 <= H223 + {G(cfg.TolFaixa)}.";
        res.Avisos.Add(res.Mensagem);
        if (motivos.Count > 0) res.Avisos.Add("Melhor tentativa reprova por: " + string.Join("; ", motivos));
        return res;
    }
}
