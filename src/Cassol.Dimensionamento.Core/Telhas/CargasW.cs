namespace Cassol.Dimensionamento.Core.Telhas;

/// <summary>Carga distribuída que as telhas W passam para uma viga (tf/m) — para SC-G1/SC-G2/SC-Q — e o texto do aviso.</summary>
public sealed record CargaTelhasW(double G1, double G2, double Q, string Texto);

/// <summary>
/// Auto-preenchimento pelas W (2026-12-09, pedido do usuário — parte do P2, por enquanto só na viga I; docs/20): a reação de cada W
/// (planilha REAÇÃO, cargas padrão, vão = PEÇA-Comprimento da própria W, tipo = prefixo do nome) entra na viga em que a ponta apoia.
/// Por viga: em cada lado, a maior reação entre as W daquele lado; os dois lados somam. Por marca: o pior (maior) de cada componente
/// entre as peças com W.
/// </summary>
public static class CargasW
{
    public static ReacaoW? Reacao(TelhaLidaW w)
    {
        if (w.ComprimentoCm is not > 0 || MotorTelhaW.Tabela(w.Tipo) is null) return null;
        return MotorTelhaW.Calcular(new EntradaW { Vao = w.ComprimentoCm.Value / 100.0, Tipo = w.Tipo });
    }

    /// <summary>Viga → (G1, G2, Q, nº de W, lados, tipos).</summary>
    public static Dictionary<long, (double G1, double G2, double Q, int NW, int Lados, string Tipos)> PorViga(IEnumerable<TelhaLidaW> telhas)
    {
        var porLado = new Dictionary<(long Viga, int Lado), (double G1, double G2, double Q, int N, HashSet<string> Tipos)>();
        foreach (var w in telhas)
        {
            if (Reacao(w) is not { } r) continue;
            foreach (var a in w.Apoios)
            {
                var k = (a.VigaId, a.Lado);
                var (g1, g2, q, n, tipos) = porLado.TryGetValue(k, out var x) ? x : (0, 0, 0, 0, new HashSet<string>());
                tipos.Add(w.Tipo);
                porLado[k] = (Math.Max(g1, r.C16), Math.Max(g2, r.C17), Math.Max(q, r.C18), n + 1, tipos);
            }
        }
        return porLado.GroupBy(kv => kv.Key.Viga).ToDictionary(g => g.Key, g => (
            g.Sum(x => x.Value.G1), g.Sum(x => x.Value.G2), g.Sum(x => x.Value.Q), g.Sum(x => x.Value.N), g.Count(),
            string.Join("/", g.SelectMany(x => x.Value.Tipos).Distinct().OrderBy(t => t, StringComparer.Ordinal))));
    }

    /// <summary>Pior caso entre as peças da marca que recebem W; null se nenhuma recebe.</summary>
    public static CargaTelhasW? PorMarca(IEnumerable<long> pecas, IReadOnlyDictionary<long, (double G1, double G2, double Q, int NW, int Lados, string Tipos)> porViga)
    {
        var l = pecas.Where(porViga.ContainsKey).Select(id => porViga[id]).ToList();
        if (l.Count == 0) return null;
        double g1 = l.Max(x => x.G1), g2 = l.Max(x => x.G2), q = l.Max(x => x.Q);
        int lados = l.Max(x => x.Lados);
        string tipos = string.Join("/", l.SelectMany(x => x.Tipos.Split('/')).Distinct().OrderBy(t => t, StringComparer.Ordinal));
        return new CargaTelhasW(g1, g2, q,
            $"cobertura: SC-G1/SC-G2/SC-Q = {F(g1)} / {F(g2)} / {F(q)} tf/m vindas das telhas W apoiadas ({tipos}, {lados} lado(s), " +
            $"{l.Count} peça(s) da marca; planilha REAÇÃO, cargas padrão) — editáveis nas entradas");
    }

    private static string F(double v) => v.ToString("0.###", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"));
}
