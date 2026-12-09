using System.Globalization;
using System.Text.Json;
using static Cassol.Dimensionamento.Core.Vigas.VPI.TabelasVPI;

namespace Cassol.Dimensionamento.Core.Vigas.VPI;

/// <summary>Configuração do otimizador VP-I (engine/vpi_otimizador.py::ConfigI — regras RI1–RI10, docs/03).</summary>
public sealed record ConfigOtimizadorI
{
    public double FaixaMin { get; init; } = -10.0;                       // RI2 (2026-12-09: −10…+10, era −5…+5; editável na janela)
    public double FaixaMax { get; init; } = 10.0;
    public double PhiCord { get; init; } = 12.7;                         // RI5
    public double[] PhiBarraInf { get; init; } = { 10.0, 12.5, 16.0, 20.0, 25.0 };
    public double[] YsBarras { get; init; } = { 5.0, 12.0, 18.0 };       // RI6
    public int NCordSup { get; init; } = 2;
    public double PhiCordSup { get; init; } = 9.5;
    public int NBarraSup { get; init; } = 2;
    public double PhiBarraSup { get; init; } = 10.0;
    public string[] Checks { get; init; } =
    {
        /* "ato_sup" (J112) dispensada 2026-12-07 (usuário) — só aviso */ "ato_inf", "montagem_sup", "montagem_inf",
        "elsd_sup_capa", "elsd_sup_pre", "elsd_sup_pre_total",
        "elsf_sup_capa", "elsf_sup_pre", "elsf_sup_pre_total",
        "elu_flexao", "elu_biela", "dominio",
    };
    public double MruMsdMin { get; init; } = 1.10;
    public double TaxaPassivaMax { get; init; } = 200.0;
    public double TaxaPassivaMaxSemProtensao { get; init; } = 160.0;
    public double TaxaProtendidaMax { get; init; } = 50.0;               // I14 (2026-12-03): 50 na I; L/T seguem 40
    /// <summary>Calcula os layouts de cada seção em paralelo (a escolha continua sequencial).</summary>
    public bool Paralelo { get; init; } = true;
}

/// <summary>Seção I candidata. Tipo: "catalogo" | "modelada" (fora do catálogo). TipoRevit = nome do tipo na família
/// CASSOL-PREO-Viga-I (catálogo; "" na modelada).</summary>
public sealed record SecaoI(string Nome, string Forma, double Bs, double Bw, double Ba, double H1, double H2, double H3,
                            double H4, double H5, double H, double Area, string Tipo = "catalogo", string TipoRevit = "")
{
    public (double, double, double, double, double, double, double, double) Geometria => (Bs, Bw, Ba, H1, H2, H3, H4, H5);
}

/// <summary>Distribuição de cordoalhas e barras nas 3 camadas inferiores.</summary>
public sealed record LayoutVPI(int[] Cord, int[] Barras, double[] PhiBarras)
{
    public int NCord => Cord[0] + Cord[1] + Cord[2];
    public int Estagio => Cord[2] + Barras[2] > 0 ? 3 : Cord[1] + Barras[1] > 0 ? 2 : 1;
}

/// <summary>Resultado do dimensionamento de uma viga I (engine/vpi_otimizador.py::ResultadoI).</summary>
public sealed class ResultadoOtimizacaoI
{
    public bool Passou { get; internal set; }
    public string Modo { get; internal set; } = "";
    public SecaoI? Secao { get; internal set; }
    public EntradaVPI? Entrada { get; internal set; }
    public ResultadoVPI? Calc { get; internal set; }
    public LayoutVPI? Layout { get; internal set; }
    public string SecaoOriginal { get; internal set; } = "";
    public string Mensagem { get; internal set; } = "";
    public List<string> SecoesTestadas { get; } = new();
    public List<string> Avisos { get; } = new();
}

/// <summary>
/// Otimizador VP-I — porte fiel de engine/vpi_otimizador.py. Independente dos otimizadores da VP-L e da VP-T
/// (a parte igual foi copiada). Catálogo próprio: engine/catalogo_vpi.json embutido no assembly.
/// Cálculo em paralelo; escolha sequencial na ordem original.
/// </summary>
public static class OtimizadorVPI
{
    public const string AvisoAtoSup = "σsup no ato da protensão excede (J112) — verificação dispensada (decisão do usuário 2026-12-07)";

    public static readonly IReadOnlyDictionary<int, (int C1, int C2, int C3)> MaxCamada =
        new Dictionary<int, (int, int, int)> { [40] = (8, 9, 8), [50] = (10, 11, 10), [55] = (10, 11, 10) };

    private const string RecursoCatalogo = "Cassol.Dimensionamento.Core.catalogo_vpi.json";

    internal static string G(double x) => x.ToString("G6", CultureInfo.InvariantCulture);
    private static string F1(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);
    private static string F3(double v) => v.ToString("0.000", CultureInfo.InvariantCulture);

    private static readonly Lazy<IReadOnlyList<SecaoI>> _catalogo = new(() =>
    {
        using var s = typeof(OtimizadorVPI).Assembly.GetManifestResourceStream(RecursoCatalogo)
                      ?? throw new InvalidOperationException($"Recurso {RecursoCatalogo} não encontrado");
        return LerCatalogo(s);
    });

    /// <summary>Seções do catálogo I (formas 1, 3, 4 e 6 — engine/catalogo_vpi.json).</summary>
    public static IReadOnlyList<SecaoI> CatalogoI => _catalogo.Value;

    public static IReadOnlyList<SecaoI> LerCatalogo(Stream json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("I").EnumerateArray().Select(s => new SecaoI(
            s.GetProperty("nome").GetString()!, s.GetProperty("forma").GetString()!,
            s.GetProperty("bs").GetDouble(), s.GetProperty("bw").GetDouble(), s.GetProperty("ba").GetDouble(),
            s.GetProperty("h1").GetDouble(), s.GetProperty("h2").GetDouble(), s.GetProperty("h3").GetDouble(),
            s.GetProperty("h4").GetDouble(), s.GetProperty("h5").GetDouble(),
            s.GetProperty("h").GetDouble(), s.GetProperty("area").GetDouble(), "catalogo",
            s.TryGetProperty("tipo_revit", out var tr) ? tr.GetString() ?? "" : "")).ToList();
    }

    private static double AreaPre(double bs, double bw, double ba, double h1, double h2, double h3, double h4, double h5) =>
        (bw * h1 + (bw + ba) / 2 * h2 + ba * h3 + (ba + bs) / 2 * h4 + bs * h5) / 1e4;

    /// <summary>A seção modelada: a do catálogo com a mesma geometria, senão "modelada" (fora do catálogo).</summary>
    public static SecaoI SecaoDaEntrada(EntradaVPI b, IReadOnlyList<SecaoI>? catalogo = null)
    {
        var g = (b.Bs, b.Bw, b.Ba, b.H1, b.H2, b.H3, b.H4, b.H5);
        foreach (var s in catalogo ?? CatalogoI)
            if (s.Geometria == g) return s;
        double h = b.H1 + b.H2 + b.H3 + b.H4 + b.H5;
        return new SecaoI($"I-{G(h)}x{G(b.Bw)}", "modelada", b.Bs, b.Bw, b.Ba, b.H1, b.H2, b.H3, b.H4, b.H5, h,
                          AreaPre(b.Bs, b.Bw, b.Ba, b.H1, b.H2, b.H3, b.H4, b.H5), "modelada");
    }

    /// <summary>RI1: modelada + I do catálogo com o mesmo b, qualquer forma, por (h, área, nome).</summary>
    public static (List<SecaoI> Secoes, List<string> Avisos) SequenciaSecoes(EntradaVPI b, IReadOnlyList<SecaoI>? catalogo = null)
    {
        catalogo ??= CatalogoI;
        var chaves = new List<(double, double, double, double, double, double, double, double)>();
        var cands = new Dictionary<(double, double, double, double, double, double, double, double), SecaoI>();
        foreach (var s in catalogo)
        {
            if (Math.Abs(s.Bw - b.Bw) < 1e-6)
            {
                if (!cands.ContainsKey(s.Geometria)) chaves.Add(s.Geometria);
                cands[s.Geometria] = s;
            }
        }
        var avisos = new List<string>();
        var mod = SecaoDaEntrada(b, catalogo);
        if (mod.Tipo == "modelada")
        {
            if (!cands.ContainsKey(mod.Geometria)) chaves.Add(mod.Geometria);
            cands[mod.Geometria] = mod;
            avisos.Add($"Seção modelada {mod.Nome} não existe no catálogo I (testada assim mesmo)");
        }
        var ordem = chaves.Select(k => cands[k]).OrderBy(s => s.H).ThenBy(s => s.Area)
                          .ThenBy(s => s.Nome, StringComparer.Ordinal).ToList();
        return (ordem, avisos);
    }

    // ------------------------------------------------------------------ layouts (RI3–RI5)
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

    public static IReadOnlyList<LayoutVPI> Layouts(double bw, ConfigOtimizadorI? cfg = null)
    {
        cfg ??= new ConfigOtimizadorI();
        var (m1, m2, m3) = MaxCamada[(int)Math.Round(bw, MidpointRounding.ToEven)];
        var vistos = new HashSet<string>();
        var lista = new List<LayoutVPI>();

        void Emitir(int[] cord, int[] barras, double[] phis)
        {
            if (!LayoutValido(cord, barras)) return;
            var chave = string.Join("|", Enumerable.Range(0, 3).Select(i =>
                $"{cord[i]},{(cord[i] != 0 ? cfg.PhiCord : 0).ToString("R", CultureInfo.InvariantCulture)}," +
                $"{barras[i]},{(barras[i] != 0 ? phis[i] : 0).ToString("R", CultureInfo.InvariantCulture)}"));
            if (!vistos.Add(chave)) return;
            lista.Add(new LayoutVPI((int[])cord.Clone(), (int[])barras.Clone(), (double[])phis.Clone()));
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

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, IReadOnlyList<LayoutVPI>> _cacheLayouts = new();

    private static IReadOnlyList<LayoutVPI> LayoutsCache(double bw, ConfigOtimizadorI cfg) =>
        _cacheLayouts.GetOrAdd(
            $"{bw.ToString("R", CultureInfo.InvariantCulture)}|{cfg.PhiCord.ToString("R", CultureInfo.InvariantCulture)}|" +
            string.Join(",", cfg.PhiBarraInf.Select(x => x.ToString("R", CultureInfo.InvariantCulture))),
            _ => Layouts(bw, cfg));

    public static EntradaVPI Montar(EntradaVPI b, SecaoI sec, LayoutVPI L, ConfigOtimizadorI cfg)
    {
        double c1 = L.NCord > 0 ? L.Cord[0] : CordZero;
        return b with
        {
            Bs = sec.Bs, Bw = sec.Bw, Ba = sec.Ba, H1 = sec.H1, H2 = sec.H2, H3 = sec.H3, H4 = sec.H4, H5 = sec.H5,
            Cord = new[] { new CamadaCordI(c1, cfg.PhiCord), new CamadaCordI(L.Cord[1], cfg.PhiCord), new CamadaCordI(L.Cord[2], cfg.PhiCord) },
            CordSup = new CamadaCordI(L.NCord > 0 ? cfg.NCordSup : 0, cfg.PhiCordSup),
            Barras = Enumerable.Range(0, 3).Select(i => new CamadaBarraI(cfg.YsBarras[i], L.Barras[i], L.PhiBarras[i])).ToArray(),
            BarraSup = new CamadaBarraI(0, cfg.NBarraSup, cfg.PhiBarraSup),
        };
    }

    // ------------------------------------------------------------------ avaliação (RI7) e pontuação (RI8)
    public static double DistanciaFaixa(ResultadoVPI r, ConfigOtimizadorI cfg)
    {
        double s = r.C221;
        if (cfg.FaixaMin <= s && s <= cfg.FaixaMax) return 0.0;
        return Math.Min(Math.Abs(s - cfg.FaixaMin), Math.Abs(s - cfg.FaixaMax));
    }

    public static bool EstruturalOk(ResultadoVPI r, ConfigOtimizadorI cfg) => cfg.Checks.All(k => r.Checks[k]);

    public static bool Aprovado(ResultadoVPI r, LayoutVPI L, ConfigOtimizadorI cfg) =>
        EstruturalOk(r, cfg)
        && r.TxPassiva <= cfg.TaxaPassivaMax
        && r.TxProt <= cfg.TaxaProtendidaMax
        && (L.NCord > 0 || r.TxPassiva <= cfg.TaxaPassivaMaxSemProtensao)
        && r.MRU / r.Msd >= cfg.MruMsdMin
        && DistanciaFaixa(r, cfg) == 0;

    public static List<string> MotivosReprovacao(ResultadoVPI? r, LayoutVPI? L, ConfigOtimizadorI cfg)
    {
        if (r is null) return new() { "cálculo inválido (#DIV/0! ou #NUM! na planilha)" };
        var m = cfg.Checks.Where(k => !r.Checks[k]).Select(k => $"verificação {k} da planilha").ToList();
        if (r.TxPassiva > cfg.TaxaPassivaMax) m.Add($"taxa passiva {F1(r.TxPassiva)} > {G(cfg.TaxaPassivaMax)}");
        if (L is not null && L.NCord == 0 && r.TxPassiva > cfg.TaxaPassivaMaxSemProtensao)
            m.Add($"taxa passiva sem protensão {F1(r.TxPassiva)} > {G(cfg.TaxaPassivaMaxSemProtensao)}");
        if (r.TxProt > cfg.TaxaProtendidaMax) m.Add($"taxa protendida {F1(r.TxProt)} > {G(cfg.TaxaProtendidaMax)}");
        if (r.MRU / r.Msd < cfg.MruMsdMin) m.Add($"MRU/Msd {F3(r.MRU / r.Msd)} < {G(cfg.MruMsdMin)}");
        if (DistanciaFaixa(r, cfg) > 0) m.Add($"C221 {F1(r.C221)} fora da faixa {G(cfg.FaixaMin)} … {G(cfg.FaixaMax)}");
        return m;
    }

    public static double[] Pontuacao(ResultadoVPI r, LayoutVPI L, ConfigOtimizadorI cfg)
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

    private static (double A, double B) PontReserva(ResultadoVPI? r, ConfigOtimizadorI cfg) =>
        r is null ? (1.0, 0.0) : (EstruturalOk(r, cfg) ? 0.0 : 1.0, -(r.MRU / r.Msd));

    private static bool Menor((double A, double B) x, (double A, double B) y) => x.A < y.A || (x.A == y.A && x.B < y.B);

    private static string MensagemTroca(SecaoI original, SecaoI escolhida)
    {
        if (escolhida.Nome == original.Nome) return "";
        bool menor = escolhida.H < original.H || (escolhida.H == original.H && escolhida.Area < original.Area);
        return $"{(menor ? "reduzir" : "aumentar")} seção para {escolhida.Nome}";
    }

    private static ResultadoVPI? CalcularOuNulo(EntradaVPI e)
    {
        try { return MotorVPI.Calcular(e); }
        catch (Exception ex) when (ex is DivideByZeroException or ArgumentException) { return null; }
    }

    // ------------------------------------------------------------------ dimensionamento
    public static ResultadoOtimizacaoI Dimensionar(EntradaVPI b, ConfigOtimizadorI? cfg = null, IReadOnlyList<SecaoI>? catalogo = null)
    {
        cfg ??= new ConfigOtimizadorI();
        catalogo ??= CatalogoI;
        var res = new ResultadoOtimizacaoI();
        if (!(b.Capa >= 0))                          // capa livre (2026-12-07: trava 5/7/10 removida); só não pode ser negativa
        {
            res.Mensagem = $"Capa {G(b.Capa)} cm inválida (negativa)";
            res.Avisos.Add(res.Mensagem);
            return res;
        }
        if (!MaxCamada.ContainsKey((int)Math.Round(b.Bw, MidpointRounding.ToEven)))
        {
            res.Mensagem = $"b {G(b.Bw)} (mesa inferior) sem limites de camada cadastrados";
            res.Avisos.Add(res.Mensagem);
            return res;
        }

        var (seq, avisos) = SequenciaSecoes(b, catalogo);
        res.Avisos.AddRange(avisos);
        var original = SecaoDaEntrada(b, catalogo);
        res.SecaoOriginal = original.Nome;
        var todos = LayoutsCache(b.Bw, cfg);

        (SecaoI Sec, ResultadoVPI? R, LayoutVPI L, (double A, double B) P)? reserva = null;
        (double[] P, SecaoI Sec, ResultadoVPI R, LayoutVPI L)? melhorEstr = null;
        var calcs = new ResultadoVPI?[todos.Count];

        foreach (var sec in seq)
        {
            res.SecoesTestadas.Add(sec.Nome);
            if (cfg.Paralelo)
                Parallel.For(0, todos.Count, i => calcs[i] = CalcularOuNulo(Montar(b, sec, todos[i], cfg)));
            else
                for (int i = 0; i < todos.Count; i++) calcs[i] = CalcularOuNulo(Montar(b, sec, todos[i], cfg));

            (double[] P, SecaoI Sec, ResultadoVPI R, LayoutVPI L)? melhor = null;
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
        res.Mensagem = $"Nenhuma seção I do catálogo (b {G(b.Bw)}) passou com taxa CA <= {G(cfg.TaxaPassivaMax)} " +
                       $"e taxa CP <= {G(cfg.TaxaProtendidaMax)}, MRU/Msd >= {G(cfg.MruMsdMin)} e " +
                       $"{G(cfg.FaixaMin)} <= C221 <= {G(cfg.FaixaMax)}.";
        res.Avisos.Add(res.Mensagem);
        if (motivos.Count > 0) res.Avisos.Add("Melhor tentativa reprova por: " + string.Join("; ", motivos));
        return res;
    }
}
