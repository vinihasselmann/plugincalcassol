using System.Globalization;
using Cassol.Dimensionamento.Core.Catalogo;
using static Cassol.Dimensionamento.Core.Vigas.VPL.TabelasVPL;

namespace Cassol.Dimensionamento.Core.Vigas.VPL;

/// <summary>Seção candidata. Tipo: "fixa" (catálogo) | "modelada" (fora do catálogo) | "estendida" (P13).</summary>
public sealed record SecaoL(string Nome, double Bw, double Bf, double H, string Tipo = "fixa");

/// <summary>Distribuição de cordoalhas e barras nas 3 camadas inferiores.</summary>
public sealed record LayoutVPL(int[] Cord, int[] Barras, double[] PhiBarras)
{
    public int NCord => Cord[0] + Cord[1] + Cord[2];

    public int Estagio =>
        Cord[2] + Barras[2] > 0 ? 3 : Cord[1] + Barras[1] > 0 ? 2 : 1;
}

/// <summary>Resultado do dimensionamento de uma viga (engine/vpl_otimizador.py::Resultado).</summary>
public sealed class ResultadoOtimizacao
{
    public bool Passou { get; internal set; }
    /// <summary>"CA" (sem protensão) | "CP" (protendida) | "" (não calculou).</summary>
    public string Modo { get; internal set; } = "";
    public SecaoL? Secao { get; internal set; }
    public EntradaVPL? Entrada { get; internal set; }
    public ResultadoVPL? Calc { get; internal set; }
    public LayoutVPL? Layout { get; internal set; }
    public string SecaoOriginal { get; internal set; } = "";
    /// <summary>"aumentar/reduzir seção para …" ou o motivo de não passar.</summary>
    public string Mensagem { get; internal set; } = "";
    public List<string> SecoesTestadas { get; } = new();
    public List<string> Avisos { get; } = new();
    /// <summary>Só quando não passa: a melhor tentativa COM cordoalhas (verificações da planilha ok
    /// primeiro, depois maior MRU/Msd), para mostrar por que a protensão também não resolveu.</summary>
    public (SecaoL Secao, LayoutVPL Layout, ResultadoVPL Calc)? MelhorComProtensao { get; internal set; }
}

/// <summary>
/// Otimizador VP-L — porte fiel de engine/vpl_otimizador.py (regras do app existente sobre o MotorVPL,
/// docs/03 R1–R12). A ordem de geração dos layouts e a pontuação lexicográfica decidem empates;
/// o cálculo pode rodar em paralelo, mas a escolha é feita numa varredura sequencial na ordem original.
/// </summary>
public static class OtimizadorVPL
{
    public const string AvisoAtoSup = "σsup no ato da protensão excede (J112) — verificação dispensada (decisão do usuário 2026-12-07)";

    public static readonly IReadOnlyDictionary<int, (int C1, int C2, int C3)> MaxCamada =
        new Dictionary<int, (int, int, int)>
        {
            [25] = (4, 5, 4), [30] = (6, 7, 6), [40] = (8, 9, 8), [50] = (10, 11, 10),
        };

    /// <summary>Capa com que o catálogo L foi desenhado (hsup = laje + 5).</summary>
    public const double CapaCatalogo = 5.0;

    /// <summary>Formatação "{x:g}" do Python (6 algarismos significativos, sem zeros à direita).</summary>
    internal static string G(double x) => x.ToString("G6", CultureInfo.InvariantCulture);

    public static string Rotulo(double h, double hinf, double bw) => $"L{G(h)}/{G(hinf)}x{G(bw)}";

    private static double Hsup(EntradaVPL b) => Laje(b.Laje).Espessura + b.Capa;   // planilha: hinf = h - capa - lp

    // ------------------------------------------------------------------------
    // Seções candidatas (R1, R12)
    // ------------------------------------------------------------------------
    public static (List<SecaoL> Secoes, List<string> Avisos) SequenciaSecoes(
        EntradaVPL b, CatalogoSecoes? catalogo = null, ConfigOtimizador? cfg = null)
    {
        cfg ??= new ConfigOtimizador();
        catalogo ??= CatalogoSecoes.Padrao;
        double lp = Laje(b.Laje).Espessura;
        double hsup = Hsup(b);
        var chaveModelada = (b.H, b.Bw);
        var cands = new Dictionary<(double H, double Bw), SecaoL>
        {
            [chaveModelada] = new SecaoL(Rotulo(b.H, b.H - hsup, b.Bw), b.Bw, b.Bf, b.H, "modelada"),
        };
        SecaoCatalogoL? topo = null;
        foreach (var s in catalogo.LFixa)
        {
            if (Math.Abs(s.Hsup - (lp + CapaCatalogo)) < 1e-6 && Math.Abs(s.Bw - b.Bw) < 1e-6
                && s.H <= cfg.LHCatalogoMax + 1e-9)
            {
                double h = s.Hinf + hsup;
                string nome = Math.Abs(b.Capa - CapaCatalogo) < 1e-9 ? s.Nome : Rotulo(h, s.Hinf, s.Bw);
                cands[(h, s.Bw)] = new SecaoL(nome, s.Bw, s.Bf, h);
                if (topo is null || s.Hinf > topo.Hinf) topo = s;
            }
        }
        if (topo is not null && cfg.LPassoExtra > 0)
        {
            double hinf = topo.Hinf + cfg.LPassoExtra;
            while (hinf + hsup <= cfg.LHMax + 1e-9)
            {
                double h = hinf + hsup;
                cands.TryAdd((h, topo.Bw), new SecaoL(Rotulo(h, hinf, topo.Bw), topo.Bw, topo.Bf, h, "estendida"));
                hinf += cfg.LPassoExtra;
            }
        }
        var avisos = new List<string>();
        if (cands[chaveModelada].Tipo == "modelada")
            avisos.Add($"Seção modelada {cands[chaveModelada].Nome} não existe no catálogo L para laje " +
                       $"{b.Laje} com capa {G(b.Capa)} cm (testada assim mesmo)");
        // sorted(key=(h·bw, (h, bw))) — ordenação estável como no Python
        var ordem = cands.OrderBy(kv => kv.Key.H * kv.Key.Bw).ThenBy(kv => kv.Key.H).ThenBy(kv => kv.Key.Bw)
                         .Select(kv => kv.Value).ToList();
        return (ordem, avisos);
    }

    // ------------------------------------------------------------------------
    // Distribuições em camadas (R3–R6) — mesma ordem de geração do app
    // ------------------------------------------------------------------------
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

    /// <summary>Layouts na ordem do app (estágio 1, 2, 3 × Ø por camada), sem repetição.</summary>
    public static IReadOnlyList<LayoutVPL> Layouts(double bw, ConfigOtimizador? cfg = null)
    {
        cfg ??= new ConfigOtimizador();
        var (m1, m2, m3) = MaxCamada[(int)Math.Round(bw, MidpointRounding.ToEven)];
        var vistos = new HashSet<string>();
        var saida = new List<LayoutVPL>();

        void Emitir(int[] cord, int[] barras, double[] phis)
        {
            if (!LayoutValido(cord, barras)) return;
            var chave = string.Join(";", Enumerable.Range(0, 3).Select(i =>
                $"{cord[i]},{(cord[i] != 0 ? cfg.PhiCord : 0).ToString("R", CultureInfo.InvariantCulture)}," +
                $"{barras[i]},{(barras[i] != 0 ? phis[i] : 0).ToString("R", CultureInfo.InvariantCulture)}"));
            if (!vistos.Add(chave)) return;
            saida.Add(new LayoutVPL(cord, barras, phis));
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

    public static EntradaVPL Montar(EntradaVPL b, SecaoL sec, LayoutVPL L, ConfigOtimizador cfg)
    {
        double c1 = L.NCord > 0 ? L.Cord[0] : CordZero;
        return b with
        {
            Bw = sec.Bw, Bf = sec.Bf, H = sec.H,
            Cord = new[] { new CamadaCord(c1, cfg.PhiCord), new CamadaCord(L.Cord[1], cfg.PhiCord),
                           new CamadaCord(L.Cord[2], cfg.PhiCord) },
            CordSup = new CamadaCord(L.NCord > 0 ? cfg.NCordSup : 0, cfg.PhiCordSup),
            Barras = Enumerable.Range(0, 3).Select(i => new CamadaBarra(cfg.YsBarras[i], L.Barras[i], L.PhiBarras[i])).ToArray(),
            BarraSup = new CamadaBarra(0, cfg.NBarraSup, cfg.PhiBarraSup),
        };
    }

    // ------------------------------------------------------------------------
    // Avaliação (R9) e pontuação (R10)
    // ------------------------------------------------------------------------
    public static double DistanciaFaixa(ResultadoVPL r, ConfigOtimizador cfg)
    {
        double lo = r.H140 - cfg.TolC143, hi = r.H140 + cfg.TolC143;
        if (lo <= r.C143 && r.C143 <= hi) return 0.0;
        return Math.Min(Math.Abs(r.C143 - lo), Math.Abs(r.C143 - hi));
    }

    /// <summary>Verificações da planilha (sem E143/J143) — equivale ao status PASSA do app.</summary>
    public static bool EstruturalOk(ResultadoVPL r, ConfigOtimizador cfg)
    {
        foreach (var k in cfg.Checks) if (!r.Check(k)) return false;
        return true;
    }

    public static bool Aprovado(ResultadoVPL r, LayoutVPL L, ConfigOtimizador cfg) =>
        EstruturalOk(r, cfg)
        && r.TxPassiva <= cfg.TaxaPassivaMax
        && r.TxProt <= cfg.TaxaProtendidaMax
        && (L.NCord > 0 || r.TxPassiva <= cfg.TaxaPassivaMaxSemProtensao)
        && r.MRU / r.Msd >= cfg.MruMsdMin
        && DistanciaFaixa(r, cfg) == 0;

    /// <summary>Célula da planilha de cada verificação (para mensagens).</summary>
    public static readonly IReadOnlyDictionary<string, string> CelulaCheck = new Dictionary<string, string>
    {
        ["ato_sup"] = "ato, fibra sup. (J112)", ["ato_inf"] = "ato, fibra inf. (J113)",
        ["montagem_sup"] = "montagem sup. (E131)", ["montagem_inf"] = "montagem inf. (E132)",
        ["elsd_sup"] = "ELS-D sup. (E142)", ["elsd_inf"] = "ELS-D inf. (E143)",
        ["elsf_sup"] = "ELS-F sup. (J142)", ["elsf_inf"] = "ELS-F inf. (J143)",
        ["elu_flexao"] = "ELU flexão (B203)", ["elu_biela"] = "ELU biela (B212)", ["dominio"] = "domínio (B195)",
    };

    /// <summary>
    /// Por que uma combinação não é aprovada (lista vazia = aprovada) — mesmos critérios de
    /// <see cref="Aprovado"/>, em texto. Só para relatório; não interfere na escolha.
    /// </summary>
    public static List<string> MotivosReprovacao(ResultadoVPL r, LayoutVPL L, ConfigOtimizador cfg)
    {
        var m = new List<string>();
        foreach (var k in cfg.Checks)
            if (!r.Check(k)) m.Add($"não verifica {(CelulaCheck.TryGetValue(k, out var c) ? c : k)}");
        if (r.TxPassiva > cfg.TaxaPassivaMax) m.Add($"taxa CA {G1(r.TxPassiva)} > {G(cfg.TaxaPassivaMax)}");
        if (L.NCord == 0 && r.TxPassiva > cfg.TaxaPassivaMaxSemProtensao)
            m.Add($"taxa CA {G1(r.TxPassiva)} > {G(cfg.TaxaPassivaMaxSemProtensao)} (sem protensão)");
        if (r.TxProt > cfg.TaxaProtendidaMax) m.Add($"taxa CP {G1(r.TxProt)} > {G(cfg.TaxaProtendidaMax)}");
        if (r.MRU / r.Msd < cfg.MruMsdMin) m.Add($"MRU/Msd {(r.MRU / r.Msd).ToString("0.00", CultureInfo.InvariantCulture)} < {G(cfg.MruMsdMin)}");
        if (DistanciaFaixa(r, cfg) > 0)
            m.Add($"C143 {G1(r.C143)} fora da faixa H140 {G1(r.H140)} ± {G(cfg.TolC143)}");
        return m;
    }

    private static string G1(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);

    /// <summary>Tupla de pontuação (menor = melhor), comparada lexicograficamente como no Python.</summary>
    public static double[] Pontuacao(ResultadoVPL r, LayoutVPL L, ConfigOtimizador cfg)
    {
        int nBarras = L.Barras[0] + L.Barras[1] + L.Barras[2];
        double phiMin = 0;
        bool achou = false;
        for (int i = 0; i < 3; i++)
            if (L.Barras[i] > 0 && (!achou || L.PhiBarras[i] < phiMin)) { phiMin = L.PhiBarras[i]; achou = true; }
        double dMru = Math.Abs(r.MRU / r.Msd - cfg.MruMsdMin);
        double txProt = L.NCord > 0 ? r.TxProt : double.PositiveInfinity;   // app: "taxa or inf"
        // 2026-12-07 (usuário): MENOS BARRAS primeiro (bitola maior em vez de muitas barras finas), depois MENOS CORDOALHAS; o resto
        // desempata (taxa passiva escolhe a mais leve entre as de mesma quantidade). Antes (app): estágio → nº de barras → …
        return new[] { nBarras, L.NCord, L.Estagio, DistanciaFaixa(r, cfg), L.Cord[2], r.TxPassiva, txProt, dMru, phiMin };
    }

    /// <summary>Comparação de tuplas do Python: elemento a elemento; prefixo menor vence.</summary>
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

    /// <summary>Pontuação de reserva (Python: (0 se passa nas verificações senão 1, −MRU/Msd)).</summary>
    private static (double A, double B) PontReserva(ResultadoVPL? r, ConfigOtimizador cfg) =>
        r is null ? (1.0, 0.0) : (EstruturalOk(r, cfg) ? 0.0 : 1.0, -(r.MRU / r.Msd));

    private static bool Menor((double A, double B) x, (double A, double B) y) =>
        x.A < y.A || (x.A == y.A && x.B < y.B);

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, IReadOnlyList<LayoutVPL>> _cacheLayouts = new();

    /// <summary>Layouts em cache por (bw, Ø) — a lista é só leitura e compartilhada.</summary>
    internal static IReadOnlyList<LayoutVPL> LayoutsCache(double bw, ConfigOtimizador cfg) =>
        _cacheLayouts.GetOrAdd(
            $"{bw.ToString("R", CultureInfo.InvariantCulture)}|{cfg.PhiCord.ToString("R", CultureInfo.InvariantCulture)}|" +
            string.Join(",", cfg.PhiBarraInf.Select(x => x.ToString("R", CultureInfo.InvariantCulture))),
            _ => Layouts(bw, cfg));

    private static string MensagemTroca(SecaoL original, SecaoL escolhida)
    {
        if (escolhida.Nome == original.Nome) return "";
        string acao = escolhida.H * escolhida.Bw < original.H * original.Bw ? "reduzir" : "aumentar";
        return $"{acao} seção para {escolhida.Nome}";
    }

    private static ResultadoVPL? CalcularOuNulo(EntradaVPL e)
    {
        try
        {
            return MotorVPL.Calcular(e);
        }
        catch (Exception ex) when (ex is DivideByZeroException or ArgumentException)
        {
            return null;   // Python: except (ZeroDivisionError, ValueError)
        }
    }

    // ------------------------------------------------------------------------
    // Dimensionamento
    // ------------------------------------------------------------------------
    public static ResultadoOtimizacao Dimensionar(EntradaVPL b, ConfigOtimizador? cfg = null,
                                                  CatalogoSecoes? catalogo = null)
    {
        cfg ??= new ConfigOtimizador();
        var res = new ResultadoOtimizacao();
        if (!(b.Capa >= 0))                          // capa livre (2026-12-07: trava 5/7/10 removida); só não pode ser negativa
        {
            res.Mensagem = $"Capa {G(b.Capa)} cm inválida (negativa)";
            res.Avisos.Add(res.Mensagem);
            return res;
        }
        if (!MaxCamada.ContainsKey((int)Math.Round(b.Bw, MidpointRounding.ToEven)))
        {
            res.Mensagem = $"bw {G(b.Bw)} sem limites de camada cadastrados";
            res.Avisos.Add(res.Mensagem);
            return res;
        }

        var (seq, avisos) = SequenciaSecoes(b, catalogo, cfg);
        res.Avisos.AddRange(avisos);
        var original = seq.First(s => s.H == b.H && s.Bw == b.Bw);
        res.SecaoOriginal = original.Nome;
        var todos = LayoutsCache(b.Bw, cfg);

        // reserva: melhor resultado qualquer; melhorEstr: passa nas verificações mas não nas regras.
        // A entrada (EntradaVPL) não é guardada: Montar é determinístico e é refeito só para a escolhida.
        (SecaoL Sec, ResultadoVPL? R, LayoutVPL L, (double A, double B) P)? reserva = null;
        (double[] P, SecaoL Sec, ResultadoVPL R, LayoutVPL L)? melhorEstr = null;
        (SecaoL Sec, ResultadoVPL R, LayoutVPL L, (double A, double B) P)? melhorCp = null;   // só relatório
        var calcs = new ResultadoVPL?[todos.Count];

        foreach (var sec in seq)
        {
            res.SecoesTestadas.Add(sec.Nome);
            // cálculo (pode ser paralelo) …
            if (cfg.Paralelo)
                Parallel.For(0, todos.Count, i => calcs[i] = CalcularOuNulo(Montar(b, sec, todos[i], cfg)));
            else
                for (int i = 0; i < todos.Count; i++)
                    calcs[i] = CalcularOuNulo(Montar(b, sec, todos[i], cfg));

            // … escolha sempre sequencial, na ordem original (empates = primeiro gerado)
            (double[] P, SecaoL Sec, ResultadoVPL R, LayoutVPL L)? melhor = null;
            for (int i = 0; i < todos.Count; i++)
            {
                var L = todos[i];
                var r = calcs[i];
                var pr = PontReserva(r, cfg);
                if (reserva is null || Menor(pr, reserva.Value.P))
                    reserva = (sec, r, L, pr);
                if (r is null) continue;
                if (L.NCord > 0 && (melhorCp is null || Menor(pr, melhorCp.Value.P)))
                    melhorCp = (sec, r, L, pr);
                if (EstruturalOk(r, cfg))
                {
                    var p = Pontuacao(r, L, cfg);
                    if (melhorEstr is null || CompararTuplas(p, melhorEstr.Value.P) < 0)
                        melhorEstr = (p, sec, r, L);
                    if (Aprovado(r, L, cfg) && (melhor is null || CompararTuplas(p, melhor.Value.P) < 0))
                        melhor = (p, sec, r, L);
                }
            }
            if (melhor is { } m)
            {
                res.Passou = true;
                res.Modo = m.L.NCord > 0 ? "CP" : "CA";
                (res.Secao, res.Entrada, res.Calc, res.Layout) = (m.Sec, Montar(b, m.Sec, m.L, cfg), m.R, m.L);
                res.Mensagem = MensagemTroca(original, m.Sec);
                if (!m.R.Check("ato_sup") && !res.Avisos.Contains(AvisoAtoSup)) res.Avisos.Add(AvisoAtoSup);   // J112 dispensada (2026-12-07)
                if (m.Sec.Tipo == "estendida")
                    res.Avisos.Add($"{m.Sec.Nome} é uma L estendida acima do catálogo (altura de " +
                                   $"{G(cfg.LPassoExtra)} em {G(cfg.LPassoExtra)} cm) — conferir a forma");
                return res;
            }
        }

        if (melhorEstr is { } me)
            (res.Secao, res.Entrada, res.Calc, res.Layout) = (me.Sec, Montar(b, me.Sec, me.L, cfg), me.R, me.L);
        else if (reserva is { } rs)
            (res.Secao, res.Entrada, res.Calc, res.Layout) = (rs.Sec, Montar(b, rs.Sec, rs.L, cfg), rs.R, rs.L);
        res.Modo = res.Layout is null ? "" : res.Layout.NCord > 0 ? "CP" : "CA";
        if (melhorCp is { } mc) res.MelhorComProtensao = (mc.Sec, mc.L, mc.R);
        res.Mensagem = $"Nenhuma seção cadastrada passou com taxa CA <= {G(cfg.TaxaPassivaMax)} e taxa CP " +
                       $"<= {G(cfg.TaxaProtendidaMax)}, MRU/Msd >= {G(cfg.MruMsdMin)} e " +
                       $"H140 - {G(cfg.TolC143)} <= C143 <= H140 + {G(cfg.TolC143)}.";
        res.Avisos.Add(res.Mensagem);
        return res;
    }
}
