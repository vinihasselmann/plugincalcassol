using System.Globalization;
using Cassol.Dimensionamento.Core.Pilares.PCalc;

namespace Cassol.Dimensionamento.Core.Pilares;

// Otimizador dos pilares (fase PI5; referência = engine/pilar_otimizador.py, golden tests/golden/pilar_otimizador_casos.json).
// Fluxo manual: pórtico (Ftool) → REV.09 (Fz) → P-Calc (arranjo de menor custo) → TAXA-CA; seção que não arma → próxima
// (RP8/RP14: formas de 5 em 5 cm, menor face ≥ bw das vigas). Seção (b, h) em m: h = no plano do pórtico (RP13) = hy do P-Calc; b = hx.

/// <summary>Seção do pilar: b fora do plano, h no plano do pórtico (m); nome "bxh" em cm.</summary>
public sealed record SecaoPilar(string Nome, double B, double H)
{
    public double Area => B * H;
}

/// <summary>RP14 (PQ17, usuário 2026-12-10): formas de 5 em 5 cm; menor face ≥ 20 cm e ≥ bw das vigas que apoiam no pilar;
/// dimensão máxima do plugin (editável).
/// RP15 (usuário, 2026-12-10): a seção só "arma" com TAXA-CA ≤ teto (padrão 250 kg/m³, editável).
/// RP16 (usuário, 2026-12-10): λ = √12·l/dim ≤ λmáx nas duas direções e lado maior ≤ proporção × menor (null = sem limite).</summary>
/// <remarks>PQ25 (usuário, 2026-12-10): de 10 em 10 cm como a SEÇÃO_PILAR da planilha, seção mínima 30x40 (menor face ≥ 30,
/// lado maior ≥ <see cref="LadoMaiorMinCm"/>) — era 5 em 5 a partir de 20x20 (o golden guarda a regra antiga).</remarks>
public sealed record RegraSecoes(double FaceMinCm = 30.0, int DimMaxCm = 100, int PassoCm = 10,
    double TetoTaxa = OtimizadorPilar.TetoTaxa, double? LambdaMax = OtimizadorPilar.LambdaMax,
    double? ProporcaoMax = OtimizadorPilar.ProporcaoMax, double? LadoMaiorMinCm = OtimizadorPilar.LadoMaiorMin)
{
    public RegraSecoes ComBw(double bwVigasCm) => this with { FaceMinCm = Math.Max(FaceMinCm, bwVigasCm) };
}

public sealed record OpcaoResumo(double? Fi, string? Obs, double? Area);

public sealed class ResultadoSecao
{
    public SecaoPilar Secao = null!;
    public bool Arma;
    public string Motivo = "";
    public double? Fi;
    public int? NLadoX, NLadoY;
    public int NBarras;
    public double AreaAs, Rho;
    public double? Taxa, FsMin;
    public string Obs = "";
    public List<OpcaoResumo> Opcoes = new();
    /// <summary>Barras [x, y, As, Ø] do arranjo escolhido (para a janela/memorial).</summary>
    public List<double[]>? Barras;
}

public sealed class ResultadoPilar
{
    public string Nome = "";
    public SecaoPilar Atual = null!;
    public List<double[]> Esforcos = new();
    public List<ResultadoSecao> Tentativas = new();
    public ResultadoSecao? Final => Tentativas.FirstOrDefault(t => t.Arma);
    public bool Trocou => Final != null && Final.Secao != Atual;
    /// <summary>AM-P1: seção escolhida pelo projetista (não otimizada).</summary>
    public bool Manual;
    public List<string> Avisos = new();
}

public sealed record PilarDoPortico(SecaoPilar Secao, EntradaPilar Levantamento, RegraSecoes? Regra = null);

public sealed class ResultadoDimPortico
{
    public int Iteracoes;
    public List<SecaoPilar> Secoes = new();
    public List<ResultadoPilar> Pilares = new();
    /// <summary>(Fz máx, Fz mín) da última rodada.</summary>
    public List<(double FzMax, double FzMin)> Fz = new();
    public ResultadoPorticoCassol Portico = null!;
}

/// <summary>Grupo de seção única (marca de tipo) e se o pilar tem a SEÇÃO-Largura no plano do pórtico (b ↔ h trocados).</summary>
public sealed record GrupoSecao(string Chave, bool Gira);

public static class OtimizadorPilar
{
    public const double FracaoMy = 0.10; // RP2
    public const double LadoMaiorMin = 40.0;   // PQ25: seção mínima 30x40
    public const double LambdaMax = 140.0;   // RP16 (PQ22: 120 → 140)
    public const double ProporcaoMax = 2.0;  // RP16
    public const double TetoTaxa = 250.0; // RP15 — kg/m³ (padrão; editável: LimitesPilares / config/padroes_pilares.json)

    /// <summary>2 casas, meio para longe do zero, sobre o valor com 15 algarismos (como digitado no P-Calc).</summary>
    public static double Arred2(double x)
    {
        var d = decimal.Parse(x.ToString("G15", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);
        return (double)Math.Round(d, 2, MidpointRounding.AwayFromZero);
    }

    private static double Round9(double x) => (double)Math.Round((decimal)x, 9, MidpointRounding.ToEven);

    /// <summary>Configuração do projeto P1 (RP1).</summary>
    public static ConfigPCalc ConfigCassol() => ConfigPCalc.PadraoCassol();

    public const double FaceMinAbsCm = 20.0;

    /// <summary>Seção "bxh" em cm (b fora do plano, h no plano do pórtico).</summary>
    public static SecaoPilar Secao(int bCm, int hCm) =>
        new(string.Create(CultureInfo.InvariantCulture, $"{bCm}x{hCm}"), bCm / 100.0, hCm / 100.0);

    /// <summary>λ = √12 · l / dim (seção retangular, l = altura livre — biapoiado, PC7).</summary>
    public static double Esbeltez(double dimCm, double alturaM) => Math.Sqrt(12.0) * alturaM * 100.0 / dimCm;

    /// <summary>RP14/RP16: todas as seções b × h da grade (as duas orientações) com a menor face ≥ face mín., λ ≤ λmáx nas
    /// duas direções (se <paramref name="alturaM"/>) e lado maior ≤ proporção × menor, da menor área para a maior (empate:
    /// maior h). <paramref name="minimo"/> (iterações do pórtico): só b ≥ e h ≥.</summary>
    public static List<SecaoPilar> Candidatas(RegraSecoes? regra = null, SecaoPilar? minimo = null, double? alturaM = null)
    {
        var r = regra ?? new RegraSecoes();
        double fmin = Math.Max(FaceMinAbsCm, r.FaceMinCm);
        int ini = (int)(Math.Ceiling(Math.Round(fmin, 9) / r.PassoCm) * r.PassoCm);
        var dims = new List<int>();
        for (int d = ini; d <= r.DimMaxCm; d += r.PassoCm) dims.Add(d);
        const double tol = 1e-9;
        var saida = new List<SecaoPilar>();
        foreach (int b in dims)
            foreach (int h in dims)
            {
                if (r.ProporcaoMax is double pm && Math.Max(b, h) > pm * Math.Min(b, h) + tol) continue;
                if (r.LadoMaiorMinCm is double lmin && Math.Max(b, h) < lmin - tol) continue;
                if (r.LambdaMax is double lm && alturaM is double l && Esbeltez(Math.Min(b, h), l) > lm + tol) continue;
                var s = Secao(b, h);
                if (minimo != null && !(s.B >= minimo.B - tol && s.H >= minimo.H - tol)) continue;
                saida.Add(s);
            }
        // OrderBy é estável, como o sort do Python
        return saida.OrderBy(s => Round9(s.Area)).ThenBy(s => -s.H).ToList();
    }

    /// <summary>[N, Mx topo, My topo, Mx base, My base] × 2 combinações (tf, tf·m; compressão negativa).</summary>
    public static List<double[]> EsforcosPCalc(double fzMax, double fzMin, double mTopo, double mBase)
    {
        double mt = Arred2(mTopo), mb = Arred2(mBase);
        double myt = Arred2(FracaoMy * mTopo), myb = Arred2(FracaoMy * mBase);
        return new List<double[]>
        {
            new[] { -Arred2(fzMax), mt, myt, mb, myb },
            new[] { -Arred2(fzMin), mt, myt, mb, myb },
        };
    }

    public static DadosPCalc DadosPCalc(SecaoPilar secao, double alturaTramo, IEnumerable<double[]> esforcos,
        ConfigPCalc? config = null, IEnumerable<double[]>? barras = null)
    {
        var cfg = config?.Clonar() ?? ConfigCassol();
        var sec = SecaoPCalc.Retangular(Round9(secao.B * 100), Round9(secao.H * 100), 1, Round9(alturaTramo * 100));
        return new DadosPCalc(cfg, sec, barras ?? Enumerable.Empty<double[]>(), esforcos);
    }

    public static ResultadoSecao AvaliarSecao(SecaoPilar secao, double alturaTramo, List<double[]> esforcos,
        ConfigPCalc? config = null, double tetoTaxa = TetoTaxa)
    {
        var d = MotorPCalc.Dimensionar(DadosPCalc(secao, alturaTramo, esforcos, config));
        var opcoes = d.Resultados.ResultadoAs!;
        var resumo = opcoes.Select(o => new OpcaoResumo(o.Fi, o.Obs, o.Barras == null ? null : o.AreaAs)).ToList();
        var esc = opcoes[d.Resultados.ICustoMin];
        if (esc.Barras == null)
        {
            var motivos = opcoes.Select(o => o.Obs).Where(s => !string.IsNullOrEmpty(s)).Distinct()
                .OrderBy(s => s, StringComparer.Ordinal).ToList();
            return new ResultadoSecao
            {
                Secao = secao, Arma = false, Motivo = motivos.Count > 0 ? string.Join("; ", motivos) : "nenhum Ø arma",
                Opcoes = resumo,
            };
        }
        var v = MotorPCalc.Verificar(DadosPCalc(secao, alturaTramo, esforcos, config, esc.Barras));
        var erros = new List<string>();
        for (int i = 0; i < esforcos.Count; i++)
            foreach (var e in new[] { v.Erros.Nrd[i], v.Erros.Ord2[i], v.Erros.Ord2MMin[i] })
                if (!string.IsNullOrEmpty(e)) erros.Add(e);
        double area = 0.0;
        foreach (var b in esc.Barras) area += b[2];
        double rho = area / v.Secao.AreaAc;
        double taxa = LevantamentoPilar.TaxaCA(rho);
        bool passa = v.Resultados.FsMin >= 1.0 && erros.Count == 0;
        bool arma = passa && taxa <= tetoTaxa;
        string motivo = arma ? "" : !passa ? (erros.Count > 0 ? string.Join("; ", erros) : "FS < 1")
            : string.Create(CultureInfo.InvariantCulture, $"TAXA {taxa:G} > teto {tetoTaxa:G} kg/m³");
        return new ResultadoSecao
        {
            Secao = secao, Arma = arma, Motivo = motivo,
            Fi = esc.Fi, NLadoX = esc.NLadoX, NLadoY = esc.NLadoY, NBarras = esc.Barras.Count, AreaAs = area, Rho = rho,
            Taxa = taxa, FsMin = v.Resultados.FsMin, Obs = esc.Obs ?? "", Opcoes = resumo,
            Barras = esc.Barras,
        };
    }

    /// <summary>RP8/RP14: candidatas da menor área para a maior; a 1ª que arma vence (pode reduzir a seção modelada).
    /// <paramref name="paralelo"/> &gt; 1 avalia em lotes em paralelo — o resultado é o mesmo da ordem sequencial (a lista
    /// de tentativas para na 1ª que arma).</summary>
    public static ResultadoPilar Otimizar(string nome, SecaoPilar atual, double alturaTramo, List<double[]> esforcos,
        ConfigPCalc? config = null, RegraSecoes? regra = null, SecaoPilar? minimo = null, int paralelo = 1,
        CancellationToken cancelar = default)
    {
        var r = new ResultadoPilar { Nome = nome, Atual = atual, Esforcos = esforcos };
        var cand = Candidatas(regra, minimo, alturaTramo);
        double teto = (regra ?? new RegraSecoes()).TetoTaxa;
        int lote = Math.Max(1, paralelo);
        for (int i = 0; i < cand.Count; i += lote)
        {
            cancelar.ThrowIfCancellationRequested();
            var grupo = cand.Skip(i).Take(lote).ToList();
            var res = new ResultadoSecao[grupo.Count];
            if (grupo.Count == 1) res[0] = AvaliarSecao(grupo[0], alturaTramo, esforcos, config, teto);
            else Parallel.For(0, grupo.Count, new ParallelOptions { CancellationToken = cancelar },
                j => res[j] = AvaliarSecao(grupo[j], alturaTramo, esforcos, config, teto));
            foreach (var t in res)
            {
                r.Tentativas.Add(t);
                if (t.Arma) return r;
            }
        }
        return r;
    }

    /// <summary>AM-P1 (docs/22): seção escolhida pelo projetista — o P-Calc arma nela (arranjo de menor custo) e a TAXA sai
    /// dela. AM7: λ, proporção, face mínima e teto da TAXA viram AVISO (<see cref="ResultadoPilar.Avisos"/>), não reprovam;
    /// só "não arma" (nenhum Ø com FS ≥ 1) fica sem arranjo.</summary>
    public static ResultadoPilar Manual(string nome, SecaoPilar secao, double alturaTramo, List<double[]> esforcos,
        ConfigPCalc? config = null, RegraSecoes? regra = null)
    {
        var r = new ResultadoPilar { Nome = nome, Atual = secao, Esforcos = esforcos, Manual = true };
        var reg = regra ?? new RegraSecoes();
        var t = AvaliarSecao(secao, alturaTramo, esforcos, config, double.PositiveInfinity);
        r.Tentativas.Add(t);
        r.Avisos.AddRange(AvisosSecaoManual(secao, reg, alturaTramo));
        if (t.Arma && t.Taxa is double tx && tx > reg.TetoTaxa + 1e-9)
            r.Avisos.Add(string.Create(CultureInfo.InvariantCulture, $"TAXA {tx:G} acima do teto {reg.TetoTaxa:G} kg/m³ (seção manual — só aviso)"));
        return r;
    }

    /// <summary>AM7: o que a seção manual não respeita das regras do automático (RP14/RP16/PQ25).</summary>
    public static List<string> AvisosSecaoManual(SecaoPilar s, RegraSecoes regra, double alturaM)
    {
        var av = new List<string>();
        double b = s.B * 100, h = s.H * 100, menor = Math.Min(b, h), maior = Math.Max(b, h);
        string F(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);
        if (menor < Math.Max(FaceMinAbsCm, regra.FaceMinCm) - 1e-9)
            av.Add($"menor face {F(menor)} cm < mínimo {F(Math.Max(FaceMinAbsCm, regra.FaceMinCm))} cm (seção manual — só aviso)");
        if (regra.LadoMaiorMinCm is double lmin && maior < lmin - 1e-9)
            av.Add($"lado maior {F(maior)} cm < {F(lmin)} cm (seção mínima — só aviso)");
        if (regra.ProporcaoMax is double pm && maior > pm * menor + 1e-9)
            av.Add($"proporção {F(maior / menor)} > {F(pm)} (seção manual — só aviso)");
        if (regra.LambdaMax is double lm && Esbeltez(menor, alturaM) > lm + 1e-9)
            av.Add($"λ {F(Esbeltez(menor, alturaM))} > {F(lm)} (seção manual — só aviso)");
        return av;
    }

    /// <summary>AM6: lista da seção manual — de 10 em 10 cm (passo da regra), as duas faces de 20 até a dimensão máxima.</summary>
    public static List<SecaoPilar> ListaManual(RegraSecoes? regra = null)
    {
        var r = regra ?? new RegraSecoes();
        var l = new List<SecaoPilar>();
        for (int b = 20; b <= r.DimMaxCm; b += r.PassoCm)
            for (int h = 20; h <= r.DimMaxCm; h += r.PassoCm) l.Add(Secao(b, h));
        return l;
    }

    /// <summary>Aba do pilar com a seção trocada: B2 = nome e área = b·h (seções fora da BASES — RP14).</summary>
    public static EntradaPilar ComSecao(EntradaPilar lev, SecaoPilar s)
    {
        var c = lev.ComSecao(s.Nome);
        c.AreaSecao = s.Area;
        return c;
    }

    /// <summary>Mesma seção por grupo (marca de tipo): Largura = a maior do grupo, Altura = a maior (em termos do modelo; o pilar
    /// "girado" tem a Largura no plano do pórtico). Seções forçadas (manuais) entram no máximo e não mudam.</summary>
    public static List<SecaoPilar> Unificar(IReadOnlyList<SecaoPilar> secoes, IReadOnlyList<GrupoSecao?> grupos,
                                            IReadOnlyList<SecaoPilar?>? forcadas = null)
    {
        var saida = secoes.ToList();
        static (double L, double A) Modelo(SecaoPilar s, bool gira) => gira ? (s.H, s.B) : (s.B, s.H);
        foreach (var g in Enumerable.Range(0, secoes.Count).Where(k => grupos[k] is not null)
                     .GroupBy(k => grupos[k]!.Chave).Where(g => g.Count() > 1))
        {
            double lm = g.Max(k => Modelo(secoes[k], grupos[k]!.Gira).L), am = g.Max(k => Modelo(secoes[k], grupos[k]!.Gira).A);
            foreach (int k in g)
            {
                if (forcadas?[k] is not null) continue;
                int l = (int)Math.Round(lm * 100), a = (int)Math.Round(am * 100);
                saida[k] = grupos[k]!.Gira ? Secao(a, l) : Secao(l, a);
            }
        }
        return saida;
    }

    /// <summary>Pórtico (momentos) + REV.09 (Fz) + P-Calc por pilar, até as seções pararem de mudar.
    /// entrada.Pilares[k] e pilares[k] são o mesmo pilar; altura do tramo = entrada.Pilares[k].Altura. 1ª rodada: escolha
    /// livre (RP14, pode reduzir); da 2ª em diante a seção só cresce (b ≥ e h ≥ a anterior) — garante que termina.</summary>
    public static ResultadoDimPortico DimensionarPortico(EntradaPortico entrada, IReadOnlyList<PilarDoPortico> pilares,
        ObraPilares obra, ConfigPCalc? config = null, int maxIter = 10, int paralelo = 1,
        CancellationToken cancelar = default)
    {
        // fonte das cargas = REV.09 (aba do pilar com a seção da rodada)
        return DimensionarPortico(entrada, pilares.Select(p => p.Secao).ToList(), pilares.Select(p => p.Regra).ToList(),
            (k, s) =>
            {
                var lev = LevantamentoPilar.Calcular(ComSecao(pilares[k].Levantamento, s), obra);
                return (lev.FzMax, lev.FzMin);
            }, null, config, maxIter, paralelo, cancelar);
    }

    /// <summary>Mesma iteração com a fonte das cargas genérica (PI4b): <paramref name="fz"/>(k, seção) → (Fz máx, Fz mín);
    /// <paramref name="momentoTopo"/>(k, seção) → momento de excentricidade no topo (RP6), aplicado no pórtico.</summary>
    public static ResultadoDimPortico DimensionarPortico(EntradaPortico entrada, IReadOnlyList<SecaoPilar> secoesIniciais,
        IReadOnlyList<RegraSecoes?> regras, Func<int, SecaoPilar, (double FzMax, double FzMin)> fz,
        Func<int, SecaoPilar, double>? momentoTopo = null, ConfigPCalc? config = null, int maxIter = 10, int paralelo = 1,
        CancellationToken cancelar = default, Action<string>? progresso = null, IReadOnlyList<SecaoPilar?>? forcadas = null,
        IReadOnlyList<GrupoSecao?>? grupos = null)
    {
        var secoes = secoesIniciais.Select((s, k) => forcadas?[k] ?? s).ToList();
        for (int it = 1; it <= maxIter; it++)
        {
            var ent = entrada.ComPilares(entrada.Pilares.Select((pp, k) => pp with
            {
                B = secoes[k].B, H = secoes[k].H,
                MomentoTopo = momentoTopo?.Invoke(k, secoes[k]) ?? pp.MomentoTopo,
            }).ToList());
            var rp = PorticoCassol.Calcular(ent);
            var res = new ResultadoDimPortico { Iteracoes = it, Secoes = secoes, Portico = rp };
            var novas = new List<SecaoPilar>();
            for (int k = 0; k < ent.Pilares.Count; k++)
            {
                cancelar.ThrowIfCancellationRequested();
                var pp = ent.Pilares[k];
                progresso?.Invoke($"rodada {it}: {pp.Nome} ({k + 1}/{ent.Pilares.Count})");
                var (fzMax, fzMin) = fz(k, secoes[k]);
                res.Fz.Add((fzMax, fzMin));
                var esf = EsforcosPCalc(fzMax, fzMin, rp.Pior[k].MTopo, rp.Pior[k].MBase);
                var r = forcadas?[k] is { } fixa
                    ? Manual(pp.Nome, fixa, pp.Altura, esf, config, regras[k])
                    : Otimizar(pp.Nome, secoes[k], pp.Altura, esf, config, regras[k], it == 1 ? null : secoes[k], paralelo, cancelar);
                res.Pilares.Add(r);
                novas.Add(forcadas?[k] ?? r.Final?.Secao ?? secoes[k]);
            }
            // usuário 2026-12-11: pilares da MESMA marca de tipo têm a mesma seção → a maior (Largura e Altura do modelo) do grupo;
            // só termina quando cada pilar arma na seção do grupo (a rodada seguinte parte dela: b ≥ e h ≥)
            if (novas.SequenceEqual(secoes)) return res;
            secoes = grupos is null ? novas : Unificar(novas, grupos, forcadas);
        }
        throw new InvalidOperationException($"Pórtico: seções não estabilizaram em {maxIter} iterações.");
    }
}
