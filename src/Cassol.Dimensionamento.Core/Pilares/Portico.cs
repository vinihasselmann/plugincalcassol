namespace Cassol.Dimensionamento.Core.Pilares;

// Pórtico plano (fase PI5; referência = engine/portico.py, golden tests/golden/portico_casos.json) — substitui o Ftool.
// 1. Solver: método dos deslocamentos, barras de Euler-Bernoulli com rótulas por condensação estática, apoios por grau
//    de liberdade, cargas nodais e uniformes em direção global.
// 2. Pórtico Cassol (RP3/RP4/RP6/RP11–RP13): pilares engastados (altura livre, seção real), topos ligados por bielas
//    rotuladas (telhas W; seção "GENERICO" do Ftool), vento 80 kgf/m² × faixa × 0,7 / 0,4 nos dois sentidos.
// Modelo em kN e m (como o Ftool); resultados em tf e tf·m com g = 9,81.
// Esforços de extremidade (eixo local i → j; pilar: i = base, j = topo): N, V, M agindo NA barra, M anti-horário +.
// P-Calc: Mx base = M_i e Mx topo = M_j do pilar.

public sealed record NoPortico(double X, double Y, bool ApoioX = false, bool ApoioY = false, bool ApoioRz = false)
{
    public bool Apoio(int comp) => comp switch { 0 => ApoioX, 1 => ApoioY, _ => ApoioRz };
}

public sealed record BarraPortico(int I, int J, double E, double A, double In, bool RotulaI = false, bool RotulaJ = false,
    string Nome = "");

public sealed record CargaNo(int No, double Fx = 0.0, double Fy = 0.0, double Mz = 0.0);

/// <summary>Carga uniforme ao longo da barra, em direção GLOBAL, por metro de barra (kN/m).</summary>
public sealed record CargaBarra(int Barra, double Qx = 0.0, double Qy = 0.0);

public sealed class ResultadoPortico
{
    /// <summary>Por nó (ux, uy, rz).</summary>
    public List<double[]> Deslocamentos = new();
    /// <summary>Por nó (só nos apoios ≠ 0).</summary>
    public List<double[]> Reacoes = new();
    /// <summary>Por barra: Ni, Vi, Mi, Nj, Vj, Mj (local).</summary>
    public List<double[]> Extremidades = new();
}

public static class SolverPortico
{
    private static (double[,] k, double[] fe) KLocal(BarraPortico b, double L, double qx, double qy)
    {
        double EA = b.E * b.A, EI = b.E * b.In;
        var k = new double[6, 6];
        k[0, 0] = k[3, 3] = EA / L;
        k[0, 3] = k[3, 0] = -EA / L;
        double c = EI / Math.Pow(L, 3);
        var kb = new double[,]
        {
            { 12 * c, 6 * L * c, -12 * c, 6 * L * c },
            { 6 * L * c, 4 * L * L * c, -6 * L * c, 2 * L * L * c },
            { -12 * c, -6 * L * c, 12 * c, -6 * L * c },
            { 6 * L * c, 2 * L * L * c, -6 * L * c, 4 * L * L * c },
        };
        int[] idx = { 1, 2, 4, 5 };
        for (int a = 0; a < 4; a++)
            for (int bb = 0; bb < 4; bb++)
                k[idx[a], idx[bb]] = kb[a, bb];
        var fe = new[] { -qx * L / 2, -qy * L / 2, -qy * L * L / 12, -qx * L / 2, -qy * L / 2, qy * L * L / 12 };
        // condensação estática das rotações liberadas (rótula = momento nulo na extremidade)
        var liberadas = new List<int>();
        if (b.RotulaI) liberadas.Add(2);
        if (b.RotulaJ) liberadas.Add(5);
        foreach (int r in liberadas)
        {
            double krr = k[r, r];
            if (krr == 0.0) continue;
            var col = new double[6];
            var lin = new double[6];
            for (int a = 0; a < 6; a++)
            {
                col[a] = k[a, r];
                lin[a] = k[r, a];
            }
            double fr = fe[r];
            for (int a = 0; a < 6; a++)
            {
                for (int m = 0; m < 6; m++) k[a, m] -= col[a] * lin[m] / krr;
                fe[a] -= col[a] * fr / krr;
            }
            for (int a = 0; a < 6; a++)
            {
                k[r, a] = 0.0;
                k[a, r] = 0.0;
            }
            fe[r] = 0.0;
        }
        return (k, fe);
    }

    private static double[,] T(double c, double s)
    {
        var t = new double[6, 6];
        foreach (int o in new[] { 0, 3 })
        {
            t[o, o] = c;
            t[o, o + 1] = s;
            t[o + 1, o] = -s;
            t[o + 1, o + 1] = c;
            t[o + 2, o + 2] = 1.0;
        }
        return t;
    }

    private static double[] Mul(double[,] a, double[] v)
    {
        var r = new double[a.GetLength(0)];
        for (int i = 0; i < r.Length; i++)
        {
            double s = 0.0;
            for (int m = 0; m < v.Length; m++) s += a[i, m] * v[m];
            r[i] = s;
        }
        return r;
    }

    private static double[] MulT(double[,] a, double[] v)
    {
        var r = new double[a.GetLength(1)];
        for (int i = 0; i < r.Length; i++)
        {
            double s = 0.0;
            for (int m = 0; m < v.Length; m++) s += a[m, i] * v[m];
            r[i] = s;
        }
        return r;
    }

    /// <summary>Eliminação de Gauss com pivotamento parcial.</summary>
    private static double[] ResolverSistema(double[][] K, double[] F)
    {
        int n = F.Length;
        var A = new double[n][];
        for (int r = 0; r < n; r++)
        {
            A[r] = new double[n + 1];
            Array.Copy(K[r], A[r], n);
            A[r][n] = F[r];
        }
        for (int col = 0; col < n; col++)
        {
            int piv = col;
            for (int r = col + 1; r < n; r++)
                if (Math.Abs(A[r][col]) > Math.Abs(A[piv][col])) piv = r;
            if (Math.Abs(A[piv][col]) < 1e-300)
                throw new InvalidOperationException("Pórtico instável (matriz singular) — confira apoios e rótulas.");
            (A[col], A[piv]) = (A[piv], A[col]);
            double p = A[col][col];
            for (int r = col + 1; r < n; r++)
            {
                double f = A[r][col] / p;
                if (f == 0.0) continue;
                var Ar = A[r];
                var Ac = A[col];
                for (int m = col; m <= n; m++) Ar[m] -= f * Ac[m];
            }
        }
        var x = new double[n];
        for (int r = n - 1; r >= 0; r--)
        {
            double s = 0.0;
            for (int m = r + 1; m < n; m++) s += A[r][m] * x[m];
            x[r] = (A[r][n] - s) / A[r][r];
        }
        return x;
    }

    public static ResultadoPortico Resolver(IReadOnlyList<NoPortico> nos, IReadOnlyList<BarraPortico> barras,
        IEnumerable<CargaNo>? cargasNos = null, IEnumerable<CargaBarra>? cargasBarras = null)
    {
        int n = nos.Count, ndof = 3 * n;
        var K = new double[ndof][];
        for (int i = 0; i < ndof; i++) K[i] = new double[ndof];
        var F = new double[ndof];
        var cn = cargasNos?.ToList() ?? new List<CargaNo>();
        foreach (var c in cn)
        {
            F[3 * c.No] += c.Fx;
            F[3 * c.No + 1] += c.Fy;
            F[3 * c.No + 2] += c.Mz;
        }
        var qBarra = new Dictionary<int, double[]>();
        foreach (var c in cargasBarras ?? Enumerable.Empty<CargaBarra>())
        {
            if (!qBarra.TryGetValue(c.Barra, out var q)) qBarra[c.Barra] = q = new double[2];
            q[0] += c.Qx;
            q[1] += c.Qy;
        }
        var dados = new List<(int[] d, double[,] k, double[,] t, double[] fe)>();
        for (int ib = 0; ib < barras.Count; ib++)
        {
            var b = barras[ib];
            double xi = nos[b.I].X, yi = nos[b.I].Y, xj = nos[b.J].X, yj = nos[b.J].Y;
            double L = double.Hypot(xj - xi, yj - yi);
            double c = (xj - xi) / L, s = (yj - yi) / L;
            var qg = qBarra.TryGetValue(ib, out var qq) ? qq : new double[2];
            var (k, fe) = KLocal(b, L, c * qg[0] + s * qg[1], -s * qg[0] + c * qg[1]);
            var t = T(c, s);
            var kt = new double[6, 6];
            for (int a = 0; a < 6; a++)
                for (int bb = 0; bb < 6; bb++)
                {
                    double sm = 0.0;
                    for (int m = 0; m < 6; m++) sm += k[a, m] * t[m, bb];
                    kt[a, bb] = sm;
                }
            var kg = new double[6, 6];
            for (int a = 0; a < 6; a++)
                for (int bb = 0; bb < 6; bb++)
                {
                    double sm = 0.0;
                    for (int m = 0; m < 6; m++) sm += t[m, a] * kt[m, bb];
                    kg[a, bb] = sm;
                }
            var feg = MulT(t, fe);
            int[] d = { 3 * b.I, 3 * b.I + 1, 3 * b.I + 2, 3 * b.J, 3 * b.J + 1, 3 * b.J + 2 };
            for (int a = 0; a < 6; a++)
            {
                F[d[a]] -= feg[a]; // cargas equivalentes nos nós = − reações de engastamento
                for (int bb = 0; bb < 6; bb++) K[d[a]][d[bb]] += kg[a, bb];
            }
            dados.Add((d, k, t, fe));
        }
        // graus de liberdade sem rigidez (rotação de nó só com barras rotuladas) → travados
        var livres = new List<int>();
        for (int g = 0; g < ndof; g++)
        {
            if (nos[g / 3].Apoio(g % 3)) continue;
            if (K[g].All(v => v == 0.0) && F[g] == 0.0) continue;
            livres.Add(g);
        }
        var Kl = livres.Select(a => livres.Select(bb => K[a][bb]).ToArray()).ToArray();
        var Fl = livres.Select(a => F[a]).ToArray();
        var ul = ResolverSistema(Kl, Fl);
        var U = new double[ndof];
        for (int i = 0; i < livres.Count; i++) U[livres[i]] = ul[i];
        var res = new ResultadoPortico();
        var R = new double[ndof];
        foreach (var (d, k, t, fe) in dados)
        {
            var ulb = Mul(t, d.Select(g => U[g]).ToArray());
            var ku = Mul(k, ulb);
            var f = new double[6];
            for (int a = 0; a < 6; a++) f[a] = ku[a] + fe[a];
            res.Extremidades.Add(f);
            var fg = MulT(t, f);
            for (int a = 0; a < 6; a++) R[d[a]] += fg[a];
        }
        foreach (var c in cn)
        {
            R[3 * c.No] -= c.Fx;
            R[3 * c.No + 1] -= c.Fy;
            R[3 * c.No + 2] -= c.Mz;
        }
        for (int i = 0; i < n; i++)
        {
            res.Reacoes.Add(Enumerable.Range(0, 3).Select(m => nos[i].Apoio(m) ? R[3 * i + m] : 0.0).ToArray());
            res.Deslocamentos.Add(new[] { U[3 * i], U[3 * i + 1], U[3 * i + 2] });
        }
        return res;
    }
}

/// <summary>Um pilar do corte.</summary>
public sealed record PilarPortico(
    string Nome,
    double X,                   // m (posição no corte)
    double Altura,              // m — altura LIVRE (tramo)
    double B,                   // m — dimensão fora do plano do pórtico
    double H,                   // m — dimensão no plano do pórtico (RP13: seção real)
    double YBase = 0.0,
    double CargaTopo = 0.0,     // tf, vertical para baixo
    double MomentoTopo = 0.0,   // tf·m, excentricidade das vigas do plano (RP6), anti-horário +
    double? FaixaVento = null); // m — faixa própria do pilar (RP3, 2026-12-10); null = a do pórtico

public sealed class EntradaPortico
{
    public const double G = 9.81;               // kN por tf (o do .ftl)
    public const double EC50 = 3.7e7;           // kN/m² — material "C50" do .ftl
    public const double AVigaFtool = 0.01;      // m² — seção "GENERICO" (1 × 0,01 m) das bielas (RP12)
    public static readonly double IVigaFtool = 0.01 * Math.Pow(1.0, 3) / 12.0;

    public List<PilarPortico> Pilares = new();
    public double FaixaVento = 9.0;             // m — LMAX (maior distância entre pórticos)
    public double PressaoVento = 80.0;          // kgf/m²
    public double CoefBarlavento = 0.7;
    public double CoefSotavento = 0.4;
    public double E = EC50;
    public double AViga = AVigaFtool;
    public double IViga = IVigaFtool;
    /// <summary>1º pilar (menor x) é de fachada — recebe vento (RP3, 2026-12-10).</summary>
    public bool VentoInicio = true;
    /// <summary>Último pilar é de fachada.</summary>
    public bool VentoFim = true;

    /// <summary>Cópia com outros pilares (mesmos parâmetros de vento e material).</summary>
    public EntradaPortico ComPilares(List<PilarPortico> pilares) => new()
    {
        Pilares = pilares, FaixaVento = FaixaVento, PressaoVento = PressaoVento, CoefBarlavento = CoefBarlavento,
        CoefSotavento = CoefSotavento, E = E, AViga = AViga, IViga = IViga, VentoInicio = VentoInicio, VentoFim = VentoFim,
    };

    /// <summary>O `referencias/PÓRTICO 0X.ftl`: 3 pilares R-50x50 de 15,18 m em x = 0 / 24,46 / 48,92.</summary>
    public static EntradaPortico Portico0X() => new()
    {
        Pilares = new[] { 0.0, 24.46, 48.92 }.Select((x, k) => new PilarPortico($"P{k + 1}", x, 15.18, 0.5, 0.5)).ToList(),
    };
}

public sealed record EsforcosPilar(string Nome, string Caso, double N, double MBase, double MTopo, double VBase);

public sealed class ResultadoPorticoCassol
{
    public const string VentoIda = "vento →", VentoVolta = "vento ←";
    public Dictionary<string, List<EsforcosPilar>> Casos = new();
    /// <summary>Por pilar, o caso de maior |M base| (RP3).</summary>
    public List<EsforcosPilar> Pior = new();
    /// <summary>kN/m (barlavento, sotavento).</summary>
    public (double Barlavento, double Sotavento) QVento;
}

public static class PorticoCassol
{
    public static ResultadoPorticoCassol Calcular(EntradaPortico e)
    {
        const double G = EntradaPortico.G;
        var res = new ResultadoPorticoCassol();
        foreach (var (sentido, nomeCaso) in new[] { (1, ResultadoPorticoCassol.VentoIda), (-1, ResultadoPorticoCassol.VentoVolta) })
        {
            var nos = new List<NoPortico>();
            var barras = new List<BarraPortico>();
            var cn = new List<CargaNo>();
            var cb = new List<CargaBarra>();
            double qBase = e.PressaoVento * G / 1000.0 * e.FaixaVento;
            double qBar = qBase * e.CoefBarlavento;
            double qSot = qBase * e.CoefSotavento;
            var ordem = Enumerable.Range(0, e.Pilares.Count).OrderBy(k => e.Pilares[k].X).ToList();
            for (int k = 0; k < e.Pilares.Count; k++)
            {
                var p = e.Pilares[k];
                nos.Add(new NoPortico(p.X, p.YBase, true, true, true));
                nos.Add(new NoPortico(p.X, p.YBase + p.Altura));
                barras.Add(new BarraPortico(2 * k, 2 * k + 1, e.E, p.B * p.H, p.B * Math.Pow(p.H, 3) / 12.0, Nome: p.Nome));
                if (p.CargaTopo != 0.0) cn.Add(new CargaNo(2 * k + 1, Fy: -p.CargaTopo * G));
                if (p.MomentoTopo != 0.0) cn.Add(new CargaNo(2 * k + 1, Mz: p.MomentoTopo * G));
            }
            for (int i = 0; i + 1 < ordem.Count; i++)
                barras.Add(new BarraPortico(2 * ordem[i] + 1, 2 * ordem[i + 1] + 1, e.E, e.AViga, e.IViga, true, true, "viga"));
            if (ordem.Count >= 1)
            {
                // só o pilar de fachada recebe vento, com a faixa dele (RP3, 2026-12-10); padrão = comportamento antigo
                double QBase(int k) => e.PressaoVento * G / 1000.0 * (e.Pilares[k].FaixaVento ?? e.FaixaVento);
                int primeiro = sentido > 0 ? ordem[0] : ordem[^1];
                int ultimo = sentido > 0 ? ordem[^1] : ordem[0];
                bool expP = sentido > 0 ? e.VentoInicio : e.VentoFim;
                bool expU = sentido > 0 ? e.VentoFim : e.VentoInicio;
                if (expP) cb.Add(new CargaBarra(primeiro, Qx: sentido * (QBase(primeiro) * e.CoefBarlavento)));
                if (ultimo != primeiro && expU) cb.Add(new CargaBarra(ultimo, Qx: sentido * (QBase(ultimo) * e.CoefSotavento)));
            }
            res.QVento = (qBar, qSot);
            var r = SolverPortico.Resolver(nos, barras, cn, cb);
            var lista = new List<EsforcosPilar>();
            for (int k = 0; k < e.Pilares.Count; k++)
            {
                var x = r.Extremidades[k];
                lista.Add(new EsforcosPilar(e.Pilares[k].Nome, nomeCaso, x[0] / G, x[2] / G, x[5] / G, x[1] / G));
            }
            res.Casos[nomeCaso] = lista;
        }
        for (int k = 0; k < e.Pilares.Count; k++)
        {
            var a = res.Casos[ResultadoPorticoCassol.VentoIda][k];
            var b = res.Casos[ResultadoPorticoCassol.VentoVolta][k];
            res.Pior.Add(Math.Abs(b.MBase) > Math.Abs(a.MBase) * (1 + 1e-9) ? b : a); // empate → 1º sentido
        }
        return res;
    }
}
