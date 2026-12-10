using System.Globalization;
using Cassol.Dimensionamento.Core.Vigas.VPI;
using Cassol.Dimensionamento.Core.Vigas.VPJ;
using Cassol.Dimensionamento.Core.Vigas.VPL;
using Cassol.Dimensionamento.Core.Vigas.VPR;
using Cassol.Dimensionamento.Core.Vigas.VPT;

namespace Cassol.Dimensionamento.Core.Vigas.Apoios;

// Vigas apoiadas em vigas (pedido do usuário 2026-12-07): para cada viga, lista as vigas que se apoiam nela com a posição x e
// a REAÇÃO CARACTERÍSTICA (G1, G2, Q em tf) da viga apoiada naquele apoio — só INFORMATIVO (texto na janela de entradas e no
// "Resumo memoriais"); o projetista digita nas cargas pontuais se quiser. Nada aqui entra nos motores/otimizadores.

/// <summary>Ponto em cm (coordenadas do modelo).</summary>
public readonly record struct P3(double X, double Y, double Z);

/// <summary>Uma peça de viga: eixo (LocationCurve) em cm, largura e faixa de cota (bounding box) em cm.</summary>
public sealed record PecaGeo(long Id, string Tipologia, string Marca, P3 Inicio, P3 Fim, double LarguraCm, double ZBaseCm, double ZTopoCm);

/// <summary>A peça <c>IdApoiada</c> tem a extremidade (início ou fim do eixo) apoiada na peça <c>IdApoio</c>, a <c>XM</c> metros
/// do início do eixo da peça de apoio.</summary>
public sealed record ApoioViga(long IdApoiada, bool NoInicio, long IdApoio, double XM);

/// <summary>Cargas distribuídas características da viga (tf/m), como a planilha as separa, + vão (m) e cargas pontuais (tf).
/// G1 = permanente com 1,3; G2 = permanente com 1,4; Q = acidental (1,4).</summary>
public sealed record CargasViga(double G1, double G2, double Q, double VaoM, IReadOnlyList<(double X, double G1, double G2, double Q)> Pontuais)
{
    public static CargasViga Vazia(double vao) => new(0, 0, 0, vao, Array.Empty<(double, double, double, double)>());
}

/// <summary>Reação característica num apoio (tf).</summary>
public readonly record struct Reacao(double G1, double G2, double Q)
{
    /// <summary>Reação de cálculo com a combinação das planilhas (1,3·G1 + 1,4·(G2 + Q)).</summary>
    public double Calculo => 1.3 * G1 + 1.4 * (G2 + Q);
}

public static class ApoiosVigas
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Folga lateral além da meia largura da viga de apoio (o eixo da apoiada costuma terminar no eixo ou na face).</summary>
    public const double FolgaLateralCm = 30;
    /// <summary>Folga vertical em torno da faixa de cota da viga de apoio.</summary>
    public const double FolgaVerticalCm = 30;
    /// <summary>Extremidade a menos disso do início/fim da viga de apoio = nó de pilar (as duas se apoiam no pilar), não carga.</summary>
    public const double MargemExtremosCm = 25;

    /// <summary>
    /// Detecta, em planta, cada extremidade de viga que cai sobre outra viga: projeção no eixo da viga de apoio dentro do vão
    /// (longe dos extremos), distância lateral ≤ meia largura + folga, cota dentro da faixa da viga de apoio ± folga, vigas não
    /// paralelas e a outra ponta da apoiada se afastando. Se mais de uma viga serve, fica a de menor distância lateral.
    /// </summary>
    public static IReadOnlyList<ApoioViga> Detectar(IReadOnlyList<PecaGeo> pecas)
    {
        var r = new List<ApoioViga>();
        foreach (var a in pecas)
        {
            var (ua, la) = Direcao(a);
            if (la < 1) continue;
            foreach (bool noInicio in new[] { true, false })
            {
                var p = noInicio ? a.Inicio : a.Fim;
                var outra = noInicio ? a.Fim : a.Inicio;
                ApoioViga? melhor = null;
                double melhorD = double.MaxValue;
                foreach (var b in pecas)
                {
                    if (b.Id == a.Id) continue;
                    var (ub, lb) = Direcao(b);
                    if (lb < 1 || Math.Abs(ua.X * ub.X + ua.Y * ub.Y) > 0.95) continue;          // paralelas
                    double t = (p.X - b.Inicio.X) * ub.X + (p.Y - b.Inicio.Y) * ub.Y;
                    if (t < MargemExtremosCm || t > lb - MargemExtremosCm) continue;
                    double d = DistEixo(p, b, ub);
                    if (d > b.LarguraCm / 2 + FolgaLateralCm) continue;
                    if (p.Z < b.ZBaseCm - FolgaVerticalCm || p.Z > b.ZTopoCm + FolgaVerticalCm) continue;
                    if (DistEixo(outra, b, ub) <= d) continue;                                  // a apoiada tem de sair da viga
                    if (d < melhorD) { melhorD = d; melhor = new ApoioViga(a.Id, noInicio, b.Id, t / 100); }
                }
                if (melhor is not null) r.Add(melhor);
            }
        }
        return r;
    }

    private static ((double X, double Y) U, double L) Direcao(PecaGeo g)
    {
        double dx = g.Fim.X - g.Inicio.X, dy = g.Fim.Y - g.Inicio.Y, l = Math.Sqrt(dx * dx + dy * dy);
        return l < 1e-9 ? ((0, 0), 0) : ((dx / l, dy / l), l);
    }

    private static double DistEixo(P3 p, PecaGeo b, (double X, double Y) ub) =>
        Math.Abs((p.X - b.Inicio.X) * ub.Y - (p.Y - b.Inicio.Y) * ub.X);

    // ------------------------------------------------------------------ reações

    /// <summary>Reação característica de uma viga biapoiada no apoio do início (x = 0) ou do fim (x = vão) do seu eixo:
    /// carga distribuída · L/2 + cada pontual · (L − x)/L (início) ou x/L (fim), com x medido a partir do início.</summary>
    public static Reacao ReacaoNoApoio(CargasViga c, bool noInicio)
    {
        double l = c.VaoM;
        double g1 = c.G1 * l / 2, g2 = c.G2 * l / 2, q = c.Q * l / 2;
        if (l > 0)
            foreach (var p in c.Pontuais)
            {
                double f = noInicio ? (l - p.X) / l : p.X / l;
                g1 += p.G1 * f; g2 += p.G2 * f; q += p.Q * f;
            }
        return new Reacao(g1, g2, q);
    }

    /// <summary>Pior cenário (maior reação de cálculo) entre os cenários de laje da marca.</summary>
    public static Reacao? PiorReacao(IEnumerable<CargasViga> cenarios, bool noInicio) =>
        cenarios.Select(c => (Reacao?)ReacaoNoApoio(c, noInicio)).MaxBy(r => r!.Value.Calculo);

    // ------------------------------------------------------------------ cargas por tipologia (motores inalterados, só leitura)

    /// <summary>L: C77 (g1), C78 (g2), C79 (q).</summary>
    public static CargasViga Cargas(EntradaVPL e)
    {
        var v = MotorVPL.Calcular(e).Valores;
        return new CargasViga(v["g1"], v["g2"], v["q"], e.Vao, e.Pontuais.Select(p => (p.X, p.G1, p.G2, p.Q)).ToList());
    }

    /// <summary>R (cópia da L): C77, C78, C79.</summary>
    public static CargasViga Cargas(EntradaVPR e)
    {
        var v = MotorVPR.Calcular(e).Valores;
        return new CargasViga(v["g1"], v["g2"], v["q"], e.Vao, e.Pontuais.Select(p => (p.X, p.G1, p.G2, p.Q)).ToList());
    }

    /// <summary>T: C121 (g1, ×1,3), C122 + C123 (g2 + g3, ×1,4), C125 (q). qm (C124, montagem) não entra no ELU.
    /// Com engaste nas pontas a reação real difere (aviso no texto).</summary>
    public static CargasViga Cargas(EntradaVPT e)
    {
        var c = MotorVPT.Calcular(e, completo: true).Celulas!;
        return new CargasViga(c["C121"], c["C122"] + c["C123"], c["C125"], e.Vao, e.Pontuais.Select(p => (p.X, p.G1, p.G2, p.Q)).ToList());
    }

    /// <summary>I: C112 (g1), C113 + C114 (g2 + g3), C116 (q).</summary>
    public static CargasViga Cargas(EntradaVPI e)
    {
        var c = MotorVPI.Calcular(e, completo: true).Celulas!;
        return new CargasViga(c["C112"], c["C113"] + c["C114"], c["C116"], e.Vao, e.Pontuais.Select(p => (p.X, p.G1, p.G2, p.Q)).ToList());
    }

    /// <summary>J/U (cópia da L — PI4b, reação no pilar): g1, g2, q.</summary>
    public static CargasViga Cargas(EntradaVPJ e)
    {
        var v = MotorVPJ.Calcular(e).Valores;
        return new CargasViga(v["g1"], v["g2"], v["q"], e.Vao, e.Pontuais.Select(p => (p.X, p.G1, p.G2, p.Q)).ToList());
    }

    /// <summary>Cargas sem lançar exceção (entrada incompleta → null).</summary>
    public static CargasViga? Tentar(Func<CargasViga> f)
    {
        try { return f(); } catch { return null; }
    }

    // ------------------------------------------------------------------ texto

    public static string F(double v) => v.ToString("0.00", Br);

    /// <summary>"V01: X=4,50 m; G1=3,21 tf; G2=1,05 tf; Q=2,40 tf".</summary>
    public static string Texto(string marcaApoiada, double xM, Reacao r) =>
        $"{marcaApoiada}: X={F(xM)} m; G1={F(r.G1)} tf; G2={F(r.G2)} tf; Q={F(r.Q)} tf";
}

/// <summary>Uma marca lida (tipologia + marca) com as peças e as cargas de cada cenário de laje.</summary>
public sealed record MarcaApoios(string Tipologia, string Marca, IReadOnlyList<long> Ids, IReadOnlyList<CargasViga> Cargas, bool Engaste = false);

/// <summary>
/// Apoios viga-sobre-viga da obra: geometria detectada + cargas de cada marca. <see cref="Linhas"/> monta o texto de uma marca de
/// apoio; as cargas da marca apoiada podem ser trocadas pelas finais (seção dimensionada) via <c>finais</c>.
/// </summary>
public sealed class ApoiosObra
{
    private readonly Dictionary<long, MarcaApoios> _porPeca = new();
    private readonly Dictionary<(string, string), MarcaApoios> _porMarca = new();
    public IReadOnlyList<ApoioViga> Apoios { get; }

    public ApoiosObra(IEnumerable<MarcaApoios> marcas, IReadOnlyList<ApoioViga> apoios)
    {
        foreach (var m in marcas)
        {
            _porMarca[(m.Tipologia, m.Marca)] = m;
            foreach (var id in m.Ids) _porPeca[id] = m;
        }
        Apoios = apoios;
    }

    /// <summary>Uma linha por (marca apoiada, x, reação) sobre as peças da marca de apoio; " — n de N peças" quando nem todas
    /// as peças da marca recebem a carga. Vazio = nenhuma viga apoiada.</summary>
    public IReadOnlyList<string> Linhas(string tipologia, string marca, Func<string, string, IReadOnlyList<CargasViga>?>? finais = null)
    {
        if (!_porMarca.TryGetValue((tipologia, marca), out var apoio)) return Array.Empty<string>();
        var ids = apoio.Ids.ToHashSet();
        var itens = new List<(string Marca, double X, Reacao R, string Obs, long IdApoio)>();
        foreach (var a in Apoios.Where(a => ids.Contains(a.IdApoio)))
        {
            if (!_porPeca.TryGetValue(a.IdApoiada, out var apoiada)) continue;
            var cargas = finais?.Invoke(apoiada.Tipologia, apoiada.Marca) ?? apoiada.Cargas;
            if (ApoiosVigas.PiorReacao(cargas, a.NoInicio) is not Reacao r) continue;
            itens.Add((MarcaVisivel(apoiada.Marca), Math.Round(a.XM, 2), r, apoiada.Engaste ? " (engaste na apoiada: reação de viga biapoiada)" : "", a.IdApoio));
        }
        return itens
            .GroupBy(i => (i.Marca, i.X, G1: Math.Round(i.R.G1, 2), G2: Math.Round(i.R.G2, 2), Q: Math.Round(i.R.Q, 2), i.Obs))
            .OrderBy(g => g.Key.Marca, StringComparer.OrdinalIgnoreCase).ThenBy(g => g.Key.X)
            .Select(g =>
            {
                int n = g.Select(i => i.IdApoio).Distinct().Count();
                var i0 = g.First();
                return ApoiosVigas.Texto(g.Key.Marca, g.Key.X, i0.R) + g.Key.Obs +
                       (n < apoio.Ids.Count ? $" — {n} de {apoio.Ids.Count} peças" : "");
            })
            .ToList();
    }

    private static string MarcaVisivel(string m) => string.IsNullOrWhiteSpace(m) ? "(sem marca)" : m;
}
