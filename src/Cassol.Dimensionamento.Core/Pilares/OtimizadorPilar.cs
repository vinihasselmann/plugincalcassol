using System.Globalization;
using System.Text.RegularExpressions;
using Cassol.Dimensionamento.Core.Pilares.PCalc;

namespace Cassol.Dimensionamento.Core.Pilares;

// Otimizador dos pilares (fase PI5; referência = engine/pilar_otimizador.py, golden tests/golden/pilar_otimizador_casos.json).
// Fluxo manual: pórtico (Ftool) → REV.09 (Fz) → P-Calc (arranjo de menor custo) → TAXA-CA; seção que não arma → próxima
// do catálogo (RP8, ordem PQ17). Seção (b, h) em m: h = no plano do pórtico (RP13) = hy do P-Calc; b = hx.

/// <summary>Seção do catálogo (BASES!SEÇÃO_PILAR): b fora do plano, h no plano do pórtico (m).</summary>
public sealed record SecaoPilar(string Nome, double B, double H)
{
    public double Area => B * H;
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
    public List<double[]> Esforcos = new();
    public List<ResultadoSecao> Tentativas = new();
    public ResultadoSecao? Final => Tentativas.FirstOrDefault(t => t.Arma);
    public bool Trocou => Final != null && Final.Secao != Tentativas[0].Secao;
}

public sealed record PilarDoPortico(SecaoPilar Secao, EntradaPilar Levantamento);

public sealed class ResultadoDimPortico
{
    public int Iteracoes;
    public List<SecaoPilar> Secoes = new();
    public List<ResultadoPilar> Pilares = new();
    /// <summary>(Fz máx, Fz mín) da última rodada.</summary>
    public List<(double FzMax, double FzMin)> Fz = new();
    public ResultadoPorticoCassol Portico = null!;
}

public static class OtimizadorPilar
{
    public const double FracaoMy = 0.10; // RP2

    /// <summary>2 casas, meio para longe do zero, sobre o valor com 15 algarismos (como digitado no P-Calc).</summary>
    public static double Arred2(double x)
    {
        var d = decimal.Parse(x.ToString("G15", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);
        return (double)Math.Round(d, 2, MidpointRounding.AwayFromZero);
    }

    private static double Round9(double x) => (double)Math.Round((decimal)x, 9, MidpointRounding.ToEven);

    /// <summary>Configuração do projeto P1 (RP1).</summary>
    public static ConfigPCalc ConfigCassol() => ConfigPCalc.PadraoCassol();

    private static readonly Regex ReRet = new(@"^(\d+)[xX](\d+)$", RegexOptions.CultureInvariant);

    /// <summary>Seções retangulares da BASES cujo nome bate com as dimensões, nas duas orientações, sem repetição.</summary>
    public static List<SecaoPilar> CatalogoRetangular(BasesPilares? bases = null)
    {
        var b = bases ?? BasesPilares.Padrao;
        var saida = new List<SecaoPilar>();
        var vistos = new HashSet<(int, int)>();
        foreach (var linha in b.SecaoPilar)
        {
            if (linha[0] is not string nome) continue;
            var m = ReRet.Match(nome);
            if (!m.Success) continue;
            int da = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            int db = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            double a = Convert.ToDouble(linha[1], CultureInfo.InvariantCulture);
            double bb = Convert.ToDouble(linha[2], CultureInfo.InvariantCulture);
            if (Math.Abs(a * 100 - da) > 1e-9 || Math.Abs(bb * 100 - db) > 1e-9) continue;
            foreach (var (x, y) in new[] { (da, db), (db, da) })
            {
                if (!vistos.Add((x, y))) continue;
                saida.Add(new SecaoPilar(nome, x / 100.0, y / 100.0));
            }
        }
        return saida;
    }

    /// <summary>PQ17: a atual primeiro; depois as do catálogo com b ≥ e h ≥ as atuais, por área (empate: maior h).</summary>
    public static List<SecaoPilar> Candidatas(SecaoPilar atual, IReadOnlyList<SecaoPilar>? catalogo = null)
    {
        var cat = catalogo ?? CatalogoRetangular();
        const double tol = 1e-9;
        var maiores = cat.Where(s => s.B >= atual.B - tol && s.H >= atual.H - tol &&
                                     !(Math.Abs(s.B - atual.B) < tol && Math.Abs(s.H - atual.H) < tol))
            .OrderBy(s => Round9(s.Area)).ThenBy(s => -s.H).ToList();
        return new[] { atual }.Concat(maiores).ToList();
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
        ConfigPCalc? config = null)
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
        bool arma = v.Resultados.FsMin >= 1.0 && erros.Count == 0;
        return new ResultadoSecao
        {
            Secao = secao, Arma = arma, Motivo = arma ? "" : (erros.Count > 0 ? string.Join("; ", erros) : "FS < 1"),
            Fi = esc.Fi, NLadoX = esc.NLadoX, NLadoY = esc.NLadoY, NBarras = esc.Barras.Count, AreaAs = area, Rho = rho,
            Taxa = LevantamentoPilar.TaxaCA(rho), FsMin = v.Resultados.FsMin, Obs = esc.Obs ?? "", Opcoes = resumo,
            Barras = esc.Barras,
        };
    }

    public static ResultadoPilar Otimizar(string nome, SecaoPilar atual, double alturaTramo, List<double[]> esforcos,
        ConfigPCalc? config = null, IReadOnlyList<SecaoPilar>? catalogo = null)
    {
        var r = new ResultadoPilar { Nome = nome, Esforcos = esforcos };
        foreach (var s in Candidatas(atual, catalogo))
        {
            var t = AvaliarSecao(s, alturaTramo, esforcos, config);
            r.Tentativas.Add(t);
            if (t.Arma) break;
        }
        return r;
    }

    /// <summary>Pórtico (momentos) + REV.09 (Fz) + P-Calc por pilar, até as seções pararem de mudar.
    /// entrada.Pilares[k] e pilares[k] são o mesmo pilar; altura do tramo = entrada.Pilares[k].Altura.</summary>
    public static ResultadoDimPortico DimensionarPortico(EntradaPortico entrada, IReadOnlyList<PilarDoPortico> pilares,
        ObraPilares obra, ConfigPCalc? config = null, IReadOnlyList<SecaoPilar>? catalogo = null, int maxIter = 10)
    {
        var secoes = pilares.Select(p => p.Secao).ToList();
        for (int it = 1; it <= maxIter; it++)
        {
            var ent = new EntradaPortico
            {
                Pilares = entrada.Pilares.Select((pp, k) => pp with { B = secoes[k].B, H = secoes[k].H }).ToList(),
                FaixaVento = entrada.FaixaVento, PressaoVento = entrada.PressaoVento,
                CoefBarlavento = entrada.CoefBarlavento, CoefSotavento = entrada.CoefSotavento,
                E = entrada.E, AViga = entrada.AViga, IViga = entrada.IViga,
            };
            var rp = PorticoCassol.Calcular(ent);
            var res = new ResultadoDimPortico { Iteracoes = it, Secoes = secoes, Portico = rp };
            var novas = new List<SecaoPilar>();
            for (int k = 0; k < ent.Pilares.Count; k++)
            {
                var pp = ent.Pilares[k];
                var lev = LevantamentoPilar.Calcular(pilares[k].Levantamento.ComSecao(secoes[k].Nome), obra);
                res.Fz.Add((lev.FzMax, lev.FzMin));
                var esf = EsforcosPCalc(lev.FzMax, lev.FzMin, rp.Pior[k].MTopo, rp.Pior[k].MBase);
                var r = Otimizar(pp.Nome, secoes[k], pp.Altura, esf, config, catalogo);
                res.Pilares.Add(r);
                novas.Add(r.Final?.Secao ?? secoes[k]);
            }
            if (novas.SequenceEqual(secoes)) return res;
            secoes = novas;
        }
        throw new InvalidOperationException($"Pórtico: seções não estabilizaram em {maxIter} iterações.");
    }
}
