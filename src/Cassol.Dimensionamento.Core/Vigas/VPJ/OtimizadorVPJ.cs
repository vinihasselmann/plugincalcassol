using System.Globalization;

namespace Cassol.Dimensionamento.Core.Vigas.VPJ;

/// <summary>Parâmetros do otimizador da calha J — mesmos padrões de engine/vpj_otimizador.py::ConfigJ.</summary>
public sealed record ConfigOtimizadorJ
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
    public double BwMin { get; init; } = 30.0;
    public double BwMax { get; init; } = 70.0;
    public double HMin { get; init; } = 40.0;
    public double HMax { get; init; } = 150.0;
    public double Passo { get; init; } = 5.0;
    /// <summary>QC14 (proposta): parede no topo do canal ≥ 8 cm.</summary>
    public double ParedeMin { get; init; } = 8.0;
    /// <summary>QC14 (proposta): maciço abaixo do canal ≥ 25 cm.</summary>
    public double HinfMin { get; init; } = 25.0;
    /// <summary>Calcula as combinações de uma seção em paralelo (não altera o resultado).</summary>
    public bool Paralelo { get; init; } = true;
}

/// <summary>Seção da calha: bw × h (h = lado MENOR — RCL1) e o lado maior.</summary>
public sealed record SecaoJ(double Bw, double H, double HMaior, string Tipo = "passo")
{
    public string Nome => $"J{OtimizadorVPJ.G(Bw)}x{OtimizadorVPJ.G(H)}";
    /// <summary>Nome do tipo na família CASSOL-PREO-Viga-J (Renumerar D9): J{altura}-{largura}x{lado menor}cm.</summary>
    public string TipoRevit => $"J{OtimizadorVPJ.G(Math.Max(H, HMaior))}-{OtimizadorVPJ.G(Bw)}x{OtimizadorVPJ.G(H)}cm";
}

public sealed record LayoutVPJ(int[] Cord, int[] Barras, double[] PhiBarras)
{
    public int NCord => Cord[0] + Cord[1] + Cord[2];
    public int Estagio => Cord[2] + Barras[2] > 0 ? 3 : Cord[1] + Barras[1] > 0 ? 2 : 1;
}

public sealed class ResultadoOtimizacaoJ
{
    public bool Passou { get; internal set; }
    public string Modo { get; internal set; } = "";
    public SecaoJ? Secao { get; internal set; }
    public string SecaoOriginal { get; internal set; } = "";
    public EntradaVPJ? Entrada { get; internal set; }
    public ResultadoVPJ? Calc { get; internal set; }
    public LayoutVPJ? Layout { get; internal set; }
    public string Mensagem { get; internal set; } = "";
    public List<string> SecoesTestadas { get; } = new();
    public List<string> Avisos { get; } = new();
}

/// <summary>
/// Otimizador da calha J — porte fiel de engine/vpj_otimizador.py (regras RCL5–RCL7, docs/18-plano-VPJ.md). Arquivo próprio:
/// nada do otimizador da L é usado (layouts, aprovação e pontuação são cópias das regras da L com os limites da J).
/// </summary>
public static class OtimizadorVPJ
{
    public const string AvisoAtoSup = "σsup no ato da protensão excede (J112) — verificação dispensada (decisão do usuário 2026-12-07)";
    public const string AvisoTorcao = "torção (laje de um lado só) não verificada — como na planilha (RCL9)";

    /// <summary>J1 (2026-12-09): RCL9 — carga de laje só num dos lados (o outro "0" ou vão 0) → aviso de torção.</summary>
    public static bool LajeDeUmLadoSo(EntradaVPJ b)
    {
        static bool Tem(string m, double v) => m != "0" && v > 0;
        return Tem(b.LajeE, b.VaoLajeE) != Tem(b.LajeD, b.VaoLajeD);
    }

    private static void AvisoAto(ResultadoOtimizacaoJ res)
    {
        if (res.Calc is { } c && !c.Check("ato_sup") && !res.Avisos.Contains(AvisoAtoSup)) res.Avisos.Add(AvisoAtoSup);
    }

    public static readonly IReadOnlyDictionary<int, (int C1, int C2, int C3)> MaxCamada = new Dictionary<int, (int, int, int)>
    {
        [30] = (6, 7, 6), [35] = (6, 7, 6), [40] = (8, 9, 8), [45] = (8, 9, 8), [50] = (10, 11, 10), [55] = (10, 11, 10),
        [60] = (12, 13, 12), [65] = (12, 13, 12), [70] = (14, 15, 14),
    };

    internal static string G(double x) => x.ToString("G6", CultureInfo.InvariantCulture);

    // ---------------------------------------------------------------- seções (RCL5)
    private static List<double> Faixa(double a, double b, double passo)
    {
        int n = (int)Math.Floor((b - a) / passo + 1e-9);
        return Enumerable.Range(0, n + 1).Select(i => a + i * passo).ToList();
    }

    private static int Arred(double x) => (int)Math.Round(x, MidpointRounding.ToEven);

    public static bool GeometriaOk(EntradaVPJ b, double bw, double h, ConfigOtimizadorJ cfg) =>
        (bw - b.CanalTopo) / 2 >= cfg.ParedeMin - 1e-9
        && h - b.Capa - b.CanalProf >= cfg.HinfMin - 1e-9
        && MaxCamada.ContainsKey(Arred(bw));

    /// <summary>Seções de 5 em 5 que cabem o canal + a modelada, por largura e depois altura (QC15).</summary>
    public static List<SecaoJ> SequenciaSecoes(EntradaVPJ b, ConfigOtimizadorJ? cfg = null)
    {
        cfg ??= new ConfigOtimizadorJ();
        double delta = b.HMaior - b.H;
        var cands = new Dictionary<(double, double), SecaoJ>();
        var ordem = new List<(double, double)>();
        foreach (var bw in Faixa(cfg.BwMin, cfg.BwMax, cfg.Passo))
            foreach (var h in Faixa(cfg.HMin, cfg.HMax, cfg.Passo))
                if (GeometriaOk(b, bw, h, cfg) && cands.TryAdd((bw, h), new SecaoJ(bw, h, h + delta))) ordem.Add((bw, h));
        if (GeometriaOk(b, b.Bw, b.H, cfg) && cands.TryAdd((b.Bw, b.H), new SecaoJ(b.Bw, b.H, b.HMaior, "modelada")))
            ordem.Add((b.Bw, b.H));
        return ordem.Select(k => cands[k]).OrderBy(s => s.Bw).ThenBy(s => s.H).ToList();   // estável, como sorted()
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

    public static IReadOnlyList<LayoutVPJ> Layouts(double bw, ConfigOtimizadorJ? cfg = null)
    {
        cfg ??= new ConfigOtimizadorJ();
        var (m1, m2, m3) = MaxCamada[Arred(bw)];
        var vistos = new HashSet<string>();
        var saida = new List<LayoutVPJ>();

        void Emitir(int[] cord, int[] barras, double[] phis)
        {
            if (!LayoutValido(cord, barras)) return;
            var chave = string.Join("|", Enumerable.Range(0, 3).Select(i =>
                $"{cord[i]},{(cord[i] != 0 ? cfg.PhiCord : 0).ToString("R", CultureInfo.InvariantCulture)}," +
                $"{barras[i]},{(barras[i] != 0 ? phis[i] : 0).ToString("R", CultureInfo.InvariantCulture)}"));
            if (!vistos.Add(chave)) return;
            saida.Add(new LayoutVPJ((int[])cord.Clone(), (int[])barras.Clone(), (double[])phis.Clone()));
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

    public static EntradaVPJ Montar(EntradaVPJ b, SecaoJ sec, LayoutVPJ L, ConfigOtimizadorJ cfg)
    {
        double c1 = L.NCord > 0 ? L.Cord[0] : TabelasVPJ.CordZero;
        return b with
        {
            Bw = sec.Bw, H = sec.H, HMaior = sec.HMaior,
            Cord = new[] { new CamadaCordJ(c1, cfg.PhiCord), new CamadaCordJ(L.Cord[1], cfg.PhiCord), new CamadaCordJ(L.Cord[2], cfg.PhiCord) },
            CordSup = new CamadaCordJ(L.NCord > 0 ? cfg.NCordSup : 0, cfg.PhiCordSup),
            Barras = Enumerable.Range(0, 3).Select(i => new CamadaBarraJ(cfg.YsBarras[i], L.Barras[i], L.PhiBarras[i])).ToArray(),
            BarraSup = new CamadaBarraJ(0, cfg.NBarraSup, cfg.PhiBarraSup),
        };
    }

    // ---------------------------------------------------------------- aprovação (RCL7) e pontuação
    public static double DistanciaFaixa(ResultadoVPJ r, ConfigOtimizadorJ cfg)
    {
        double lo = r.H140 - cfg.TolC143, hi = r.H140 + cfg.TolC143;
        if (lo <= r.C143 && r.C143 <= hi) return 0.0;
        return Math.Min(Math.Abs(r.C143 - lo), Math.Abs(r.C143 - hi));
    }

    public static bool EstruturalOk(ResultadoVPJ r, ConfigOtimizadorJ cfg)
    {
        foreach (var k in cfg.Checks) if (!r.Check(k)) return false;
        return true;
    }

    public static bool Aprovado(ResultadoVPJ r, LayoutVPJ L, ConfigOtimizadorJ cfg) =>
        EstruturalOk(r, cfg)
        && r.TxPassiva <= cfg.TaxaPassivaMax
        && r.TxProt <= cfg.TaxaProtendidaMax
        && (L.NCord > 0 || r.TxPassiva <= cfg.TaxaPassivaMaxSemProtensao)
        && r.MRU / r.Msd >= cfg.MruMsdMin
        && DistanciaFaixa(r, cfg) == 0;

    public static double[] Pontuacao(ResultadoVPJ r, LayoutVPJ L, ConfigOtimizadorJ cfg)
    {
        int nBarras = L.Barras[0] + L.Barras[1] + L.Barras[2];
        double phiMin = 0;
        bool achou = false;
        for (int i = 0; i < 3; i++)
            if (L.Barras[i] > 0 && (!achou || L.PhiBarras[i] < phiMin)) { phiMin = L.PhiBarras[i]; achou = true; }
        double dMru = Math.Abs(r.MRU / r.Msd - cfg.MruMsdMin);
        double txProt = L.NCord > 0 ? r.TxProt : double.PositiveInfinity;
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
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, IReadOnlyList<LayoutVPJ>> _cache = new();

    private static IReadOnlyList<LayoutVPJ> LayoutsCache(double bw, ConfigOtimizadorJ cfg) =>
        _cache.GetOrAdd($"{Arred(bw)}|{cfg.PhiCord.ToString("R", CultureInfo.InvariantCulture)}|" +
                        string.Join(",", cfg.PhiBarraInf.Select(x => x.ToString("R", CultureInfo.InvariantCulture))),
            _ => Layouts(bw, cfg));

    private static ResultadoVPJ? CalcularOuNulo(EntradaVPJ e)
    {
        try { return MotorVPJ.Calcular(e); }
        catch (Exception ex) when (ex is DivideByZeroException or ArgumentException) { return null; }
    }

    private static string MensagemTroca(SecaoJ? original, SecaoJ final)
    {
        if (original is null || (original.Bw == final.Bw && original.H == final.H)) return "";
        return $"{(final.Bw * final.H < original.Bw * original.H ? "reduzir" : "aumentar")} seção para {final.TipoRevit}";
    }

    /// <summary>b = entrada da marca (vão, canal, lajes, SC, concreto…; Bw/H/HMaior = seção modelada).</summary>
    public static ResultadoOtimizacaoJ Dimensionar(EntradaVPJ b, ConfigOtimizadorJ? cfg = null)
    {
        cfg ??= new ConfigOtimizadorJ();
        var res = new ResultadoOtimizacaoJ();
        SecaoJ? original = b.Bw > 0 && b.H > 0 ? new SecaoJ(b.Bw, b.H, b.HMaior, "modelada") : null;
        res.SecaoOriginal = original?.TipoRevit ?? "";
        if (LajeDeUmLadoSo(b)) res.Avisos.Add(AvisoTorcao);
        if (original is not null && !GeometriaOk(b, b.Bw, b.H, cfg))
            res.Avisos.Add($"seção modelada {original.TipoRevit} fora da geometria mínima (parede ≥ {G(cfg.ParedeMin)}, " +
                           $"maciço ≥ {G(cfg.HinfMin)} cm ou bw sem limites de camada) — não testada");
        var seq = SequenciaSecoes(b, cfg);
        if (seq.Count == 0)
        {
            res.Mensagem = "Nenhuma seção J cabe o canal informado (parede/maciço mínimos).";
            res.Avisos.Add(res.Mensagem);
            return res;
        }

        (double[] P, SecaoJ S, ResultadoVPJ R, LayoutVPJ L)? melhorEstr = null;
        foreach (var sec in seq)
        {
            res.SecoesTestadas.Add(sec.Nome);
            var lays = LayoutsCache(sec.Bw, cfg);
            var calcs = new ResultadoVPJ?[lays.Count];
            if (cfg.Paralelo) Parallel.For(0, lays.Count, i => calcs[i] = CalcularOuNulo(Montar(b, sec, lays[i], cfg)));
            else for (int i = 0; i < lays.Count; i++) calcs[i] = CalcularOuNulo(Montar(b, sec, lays[i], cfg));
            (double[] P, ResultadoVPJ R, LayoutVPJ L)? melhor = null;
            for (int i = 0; i < lays.Count; i++)
            {
                if (calcs[i] is not { } r || !EstruturalOk(r, cfg)) continue;
                var p = Pontuacao(r, lays[i], cfg);
                if (melhorEstr is null || CompararTuplas(p, melhorEstr.Value.P) < 0) melhorEstr = (p, sec, r, lays[i]);
                if (Aprovado(r, lays[i], cfg) && (melhor is null || CompararTuplas(p, melhor.Value.P) < 0)) melhor = (p, r, lays[i]);
            }
            if (melhor is { } m)
            {
                res.Passou = true;
                res.Modo = m.L.NCord > 0 ? "CP" : "CA";
                res.Secao = sec;
                res.Entrada = Montar(b, sec, m.L, cfg);
                res.Calc = m.R;
                res.Layout = m.L;
                res.Mensagem = MensagemTroca(original, sec);
                AvisoAto(res);
                return res;
            }
        }

        if (melhorEstr is { } me)
        {
            res.Secao = me.S;
            res.Entrada = Montar(b, me.S, me.L, cfg);
            res.Calc = me.R;
            res.Layout = me.L;
            res.Modo = me.L.NCord > 0 ? "CP" : "CA";
        }
        res.Mensagem = $"Nenhuma seção J (bw {G(cfg.BwMin)}–{G(cfg.BwMax)}, h {G(cfg.HMin)}–{G(cfg.HMax)}) passou com taxa CA " +
                       $"<= {G(cfg.TaxaPassivaMax)} e taxa CP <= {G(cfg.TaxaProtendidaMax)}, MRU/Msd >= {G(cfg.MruMsdMin)} e " +
                       $"H140 - {G(cfg.TolC143)} <= C143 <= H140 + {G(cfg.TolC143)}.";
        res.Avisos.Add(res.Mensagem);
        return res;
    }
}
