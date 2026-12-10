namespace Cassol.Dimensionamento.Core.LajeAlveolar;

/// <summary>Ponto em planta (cm).</summary>
public readonly record struct P2(double X, double Y);

/// <summary>Pegada de uma viga em planta, cortada na altura da laje (um ou mais polígonos, cm).</summary>
public sealed record PegadaViga(long Id, IReadOnlyList<IReadOnlyList<P2>> Poligonos);

/// <summary>Um comprimento de peça: trecho livre entre duas vigas numa linha de varredura (cm, no sistema girado).</summary>
public sealed record TrechoVao(double Comprimento, double Y, long VigaInicio, long VigaFim)
{
    /// <summary>Ponto médio do trecho no sistema do modelo (cm, sem girar) — para localizar o trecho no Revit.</summary>
    public P2? Meio { get; init; }
}

/// <summary>Resultado da medição do vão de um piso.</summary>
public sealed class MedicaoVao
{
    /// <summary>Maior comprimento de peça (cm) — vão de cálculo do piso (RJ2). Null = nenhum trecho entre duas vigas.</summary>
    public double? VaoCm { get; init; }
    /// <summary>Direção do vão em planta (graus, 0–180) = perpendicular às vigas de apoio.</summary>
    public double DirecaoGraus { get; init; }
    /// <summary>Comprimentos (arredondados a 1 cm) e nº de linhas de varredura com esse comprimento, do maior para o menor.</summary>
    public required IReadOnlyList<(double Cm, int N)> Histograma { get; init; }
    public required IReadOnlyList<TrechoVao> Trechos { get; init; }
    public int Linhas { get; init; }
    /// <summary>Trechos livres que terminam sem viga numa ponta (borda, parede, furo) — ignorados (J16).</summary>
    public int TrechosIgnorados { get; init; }
    /// <summary>Trechos entre duas vigas que aparecem em menos de MinLinhas linhas (linha passando num pilar/junta) — descartados.</summary>
    public int TrechosIsolados { get; init; }
    /// <summary>Vigas usadas como apoio (alinhadas com a direção dominante) / vigas descartadas (outra direção).</summary>
    public int VigasApoio { get; init; }
    public int VigasOutraDirecao { get; init; }
    /// <summary>Comprimento de peça mais frequente (cm; o que aparece em mais linhas). Null = nada medido.</summary>
    public double? VaoPredominanteCm { get; init; }
    /// <summary>Um trecho com o vão máximo (onde ele está e entre quais vigas).</summary>
    public TrechoVao? TrechoMaximo { get; init; }
    /// <summary>
    /// Vão máximo fora do padrão (2026-12-10, 30.360): bem maior que o predominante (&gt; FatorForaDoPadrao ×) e só numa
    /// faixa estreita do piso (&lt; FracaoForaDoPadrao das linhas) — típico de viga de apoio faltando no modelo. Só alerta:
    /// o vão de cálculo continua o máximo (RJ2).
    /// </summary>
    public bool VaoForaDoPadrao { get; init; }
    /// <summary>Largura (cm) da faixa do piso com trechos fora do padrão (nº de linhas × passo).</summary>
    public double LarguraForaDoPadraoCm { get; init; }
    public required IReadOnlyList<string> Avisos { get; init; }
}

/// <summary>
/// Vão de cálculo de uma laje LP medido na geometria (J7, docs/12 §Vão de cálculo). Sem Revit: recebe o contorno do piso
/// (laços; furos pela regra par-ímpar) e as pegadas das vigas cortadas no meio da espessura da LP, tudo em planta (cm).
///  1. direção das vigas de apoio = direção dominante (soma dos comprimentos das pegadas); vão = perpendicular;
///  2. gira tudo para o vão ficar no eixo x;
///  3. linhas de varredura (passo) em y: trechos do piso menos as pegadas das vigas de apoio = trechos livres;
///  4. trecho com viga nas DUAS pontas (tolerância) = comprimento de peça; os outros são ignorados (J16);
///  5. vão = maior comprimento de peça.
/// </summary>
public static class VaoGeometrico
{
    public const double PassoPadraoCm = 25;
    public const double TolPadraoCm = 2;
    /// <summary>Trechos menores que isto são lascas de modelagem (ignorados sem contar).</summary>
    public const double TrechoMinimoCm = 30;
    /// <summary>Viga com eixo a mais que isto da direção dominante não é apoio.</summary>
    public const double TolAnguloGraus = 10;

    /// <summary>Um comprimento só vale se o mesmo par de vigas o repete em pelo menos isto de linhas (3 × 25 = 75 cm).</summary>
    public const int MinLinhasPadrao = 3;

    /// <summary>Vão máximo &gt; isto × o predominante, em menos de FracaoForaDoPadrao das linhas → alerta "fora do padrão".</summary>
    public const double FatorForaDoPadrao = 1.3;
    public const double FracaoForaDoPadrao = 0.2;

    /// <summary>Medição vazia com um aviso (piso que não dá para medir — ex.: inclinado).</summary>
    public static MedicaoVao SemMedicao(string aviso) => Vazio(0, new List<string> { aviso });

    public static MedicaoVao Medir(IReadOnlyList<IReadOnlyList<P2>> contornoPiso, IReadOnlyList<PegadaViga> vigas,
                                   double passoCm = PassoPadraoCm, double tolCm = TolPadraoCm, int minLinhas = MinLinhasPadrao)
    {
        var avisos = new List<string>();
        var loops = contornoPiso.Where(l => l.Count >= 3).ToList();
        if (loops.Count == 0)
            return Vazio(0, avisos.Append("piso sem contorno").ToList());

        // 1. direção de cada viga = aresta mais longa das pegadas
        var dirs = new List<(PegadaViga V, double Ang, double Comp)>();
        foreach (var v in vigas)
        {
            (double ang, double comp) = (0, 0);
            foreach (var pol in v.Poligonos)
                for (int i = 0; i < pol.Count; i++)
                {
                    var a = pol[i]; var b = pol[(i + 1) % pol.Count];
                    double c = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
                    if (c > comp) (ang, comp) = (Norm180(Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI), c);
                }
            if (comp > 0) dirs.Add((v, ang, comp));
        }
        if (dirs.Count == 0)
            return Vazio(0, avisos.Append("nenhuma viga cortando a laje").ToList());

        // direção dominante: maior soma de comprimentos numa janela de ±TolAnguloGraus
        double angViga = dirs.Select(d => d.Ang)
            .OrderByDescending(a0 => dirs.Where(d => DifAng(d.Ang, a0) <= TolAnguloGraus).Sum(d => d.Comp)).First();
        angViga = MediaAng(dirs.Where(d => DifAng(d.Ang, angViga) <= TolAnguloGraus).Select(d => (d.Ang, d.Comp)).ToList());
        var apoio = dirs.Where(d => DifAng(d.Ang, angViga) <= TolAnguloGraus).Select(d => d.V).ToList();
        double dirVao = Norm180(angViga + 90);

        // 2. gira para o vão ficar em x
        double t = -dirVao * Math.PI / 180, ct = Math.Cos(t), st = Math.Sin(t);
        P2 R(P2 p) => new(p.X * ct - p.Y * st, p.X * st + p.Y * ct);
        P2 Volta(double x, double y) => new(x * ct + y * st, -x * st + y * ct);      // inversa de R
        var piso = loops.Select(l => l.Select(R).ToList()).ToList();
        var vg = apoio.Select(v => (v.Id, Pols: v.Poligonos.Select(pl => pl.Select(R).ToList()).ToList())).ToList();

        double y0 = piso.SelectMany(l => l).Min(p => p.Y), y1 = piso.SelectMany(l => l).Max(p => p.Y);
        var trechos = new List<TrechoVao>();
        int ignorados = 0, linhas = 0;
        // 3. varredura (desloca 0,013 cm para não cair exatamente em vértices)
        for (double y = y0 + passoCm / 2 + 0.013; y < y1; y += passoCm)
        {
            linhas++;
            var faixasPiso = Intervalos(piso, y);
            if (faixasPiso.Count == 0) continue;
            var faixasVigas = new List<(double A, double B, long Id)>();
            foreach (var (id, pols) in vg)
                foreach (var (a, b) in Intervalos(pols, y))
                    faixasVigas.Add((a, b, id));
            faixasVigas.Sort((p, q) => p.A.CompareTo(q.A));

            foreach (var (a, b) in faixasPiso)
                foreach (var (s, e, vi, vf) in Subtrair(a, b, faixasVigas, tolCm))
                {
                    if (e - s < TrechoMinimoCm) continue;
                    // 4. só trechos entre duas vigas diferentes
                    if (vi is long i0 && vf is long i1 && i0 != i1) trechos.Add(new TrechoVao(e - s, y, i0, i1) { Meio = Volta((s + e) / 2, y) });
                    else ignorados++;
                }
        }

        // 5. trecho isolado (o mesmo par de vigas e comprimento em menos de MinLinhas linhas) = linha que passou onde as
        //    vigas são interrompidas (pilar, junta) — não é peça (uma peça tem 125 cm de largura ≈ 5 linhas). Descartado.
        var validos = trechos.GroupBy(x => (x.VigaInicio, x.VigaFim, L: Math.Round(x.Comprimento)))
                             .Where(g => g.Count() >= minLinhas).SelectMany(g => g).ToList();
        int isolados = trechos.Count - validos.Count;
        var hist = validos.GroupBy(x => Math.Round(x.Comprimento, MidpointRounding.AwayFromZero))
                          .Select(g => (Cm: g.Key, N: g.Count())).OrderByDescending(h => h.Cm).ToList();
        if (validos.Count == 0) avisos.Add("nenhum trecho com viga nas duas pontas");
        if (isolados > 0) avisos.Add($"{isolados} trecho(s) isolado(s) descartado(s) (linha passando onde as vigas são interrompidas)");
        if (dirs.Count > apoio.Count) avisos.Add($"{dirs.Count - apoio.Count} viga(s) em outra direção não contam como apoio");

        // vão fora do padrão: máximo bem maior que o predominante e só numa faixa estreita (viga faltando no modelo?)
        double? vaoMax = validos.Count > 0 ? validos.Max(x => x.Comprimento) : null;
        // trecho representativo: a linha do meio da faixa com o vão máximo (± 1 cm)
        var faixaMax = vaoMax is double vx ? validos.Where(x => x.Comprimento >= vx - 1).OrderBy(x => x.Y).ToList() : new List<TrechoVao>();
        TrechoVao? tMax = faixaMax.Count > 0 ? faixaMax[faixaMax.Count / 2] : null;
        double? predominante = hist.Count > 0 ? hist.OrderByDescending(h => h.N).ThenByDescending(h => h.Cm).First().Cm : null;
        bool fora = false; double larguraFora = 0;
        if (vaoMax is double vm && predominante is double pd && vm > FatorForaDoPadrao * pd)
        {
            int nFora = validos.Count(x => x.Comprimento > FatorForaDoPadrao * pd);
            fora = nFora < FracaoForaDoPadrao * validos.Count;
            larguraFora = nFora * passoCm;
            if (fora)
                avisos.Add($"vão máximo {Math.Round(vm)} cm só numa faixa de ≈ {Math.Round(larguraFora)} cm de largura — o vão predominante é " +
                           $"{Math.Round(pd)} cm: provável viga de apoio faltando no modelo; conferir (ou digitar o vão)");
        }
        return new MedicaoVao
        {
            VaoCm = vaoMax, VaoPredominanteCm = predominante, TrechoMaximo = tMax, VaoForaDoPadrao = fora, LarguraForaDoPadraoCm = larguraFora,
            DirecaoGraus = dirVao, Histograma = hist, Trechos = validos, Linhas = linhas, TrechosIgnorados = ignorados,
            TrechosIsolados = isolados, VigasApoio = apoio.Count, VigasOutraDirecao = dirs.Count - apoio.Count, Avisos = avisos,
        };
    }

    private static MedicaoVao Vazio(double dir, List<string> avisos) => new()
    {
        VaoCm = null, DirecaoGraus = dir, Histograma = Array.Empty<(double, int)>(), Trechos = Array.Empty<TrechoVao>(), Avisos = avisos,
    };

    /// <summary>Interseção da reta horizontal y com polígonos (regra par-ímpar) → intervalos [a,b] em x.</summary>
    internal static List<(double A, double B)> Intervalos(IEnumerable<IReadOnlyList<P2>> pols, double y)
    {
        var xs = new List<double>();
        foreach (var pol in pols)
            for (int i = 0; i < pol.Count; i++)
            {
                var p = pol[i]; var q = pol[(i + 1) % pol.Count];
                if ((p.Y <= y && y < q.Y) || (q.Y <= y && y < p.Y))
                    xs.Add(p.X + (y - p.Y) * (q.X - p.X) / (q.Y - p.Y));
            }
        xs.Sort();
        var r = new List<(double, double)>();
        for (int i = 0; i + 1 < xs.Count; i += 2) r.Add((xs[i], xs[i + 1]));
        return r;
    }

    /// <summary>
    /// Trecho do piso [a,b] menos a união das faixas das vigas (ordenadas por A). Cada trecho livre vem com a viga de cada
    /// ponta: a viga que o cortou ou, na borda do piso, uma viga ENCOSTADA (termina/começa a até tol da borda — piso
    /// desenhado até a face da viga). Null = ponta sem viga (borda, parede, furo).
    /// </summary>
    internal static List<(double S, double E, long? Ini, long? Fim)> Subtrair(double a, double b,
        IReadOnlyList<(double A, double B, long Id)> faixas, double tol)
    {
        var r = new List<(double, double, long?, long?)>();
        double cur = a;
        long? ini = faixas.Where(f => f.B >= a - tol && f.B <= a + tol && f.A < a).Select(f => (long?)f.Id).FirstOrDefault();
        foreach (var f in faixas)
        {
            if (f.B <= cur) continue;
            if (f.A >= b)
            {
                break;
            }
            if (f.A > cur) r.Add((cur, f.A, ini, f.Id));
            if (f.B > cur) { cur = f.B; ini = f.Id; }
            if (cur >= b) break;
        }
        if (cur < b)
        {
            long? fim = faixas.Where(f => f.A >= b - tol && f.A <= b + tol && f.B > b).Select(f => (long?)f.Id).FirstOrDefault();
            r.Add((cur, b, ini, fim));
        }
        return r;
    }

    private static double Norm180(double a) { a %= 180; return a < 0 ? a + 180 : a; }
    private static double DifAng(double a, double b) { double d = Math.Abs(Norm180(a) - Norm180(b)); return Math.Min(d, 180 - d); }

    /// <summary>Média ponderada de ângulos com período 180° (dobra o ângulo).</summary>
    private static double MediaAng(IReadOnlyList<(double Ang, double Peso)> l)
    {
        double sx = 0, sy = 0;
        foreach (var (a, w) in l) { sx += w * Math.Cos(2 * a * Math.PI / 180); sy += w * Math.Sin(2 * a * Math.PI / 180); }
        return Norm180(Math.Atan2(sy, sx) * 180 / Math.PI / 2);
    }
}
