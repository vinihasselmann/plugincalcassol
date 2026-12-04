using System.Globalization;

namespace Cassol.Dimensionamento.Core.Compatibilizar;

/// <summary>Tipologias que recebem laje (R não muda nada — CA2).</summary>
public enum TipologiaCA { L, T, I }

/// <summary>Laje (piso) detectada num lado da viga. Unidades: cm.</summary>
public sealed record LajeCA(string Rotulo, string Modelo, double? EstruturaCm, double? CapaCm, long TipoPisoId = 0);

/// <summary>Uma peça (instância) de viga L/T/I lida do modelo.</summary>
public sealed record PecaCA
{
    public long Id { get; init; }
    public long TipoId { get; init; }
    public string NomeTipo { get; init; } = "";
    public string Marca { get; init; } = "";
    public TipologiaCA Tipologia { get; init; }
    /// <summary>Valor atual do parâmetro de apoio: L = ASSENTO-Altura; T/I = SOLIDARIZAÇÃO-Altura.</summary>
    public double? AlturaAtualCm { get; init; }
    /// <summary>SEÇÃO-Altura (só a L usa: o assento tem que caber na altura total — CA-a).</summary>
    public double? SecaoAlturaCm { get; init; }
    public LajeCA? Esquerda { get; init; }
    public LajeCA? Direita { get; init; }
    public bool Ambiguo { get; init; }
    /// <summary>T/I: SOLIDARIZAÇÃO-Largura atual (CA7).</summary>
    public double? LarguraAtualCm { get; init; }
    /// <summary>T/I: largura que a solidarização deve ter = bw (T) / ba (I) (CA7); null na L.</summary>
    public double? LarguraAlvoCm { get; init; }
}

/// <summary>Uma linha da compatibilização = um TIPO de viga (CA3: altera o tipo atual).</summary>
public sealed record LinhaCA(
    long TipoId, string NomeTipo, string Marca, TipologiaCA Tipologia, string Parametro,
    double? Atual, double? Novo, IReadOnlyList<long> Pecas, string Lajes, IReadOnlySet<long> TiposPiso,
    IReadOnlyList<string> Avisos, string? Erro)
{
    /// <summary>Vai mudar a altura (nos dois sentidos — CA-c).</summary>
    public bool MudaAltura => Erro is null && Novo is double n && (Atual is not double a || Math.Abs(n - a) > Compatibilizador.Tol);
    /// <summary>Vai mudar SOLIDARIZAÇÃO-Largura (T/I, CA7).</summary>
    public bool MudaLargura => LarguraNova is double n && (LarguraAtual is not double a || Math.Abs(n - a) > Compatibilizador.Tol);
    /// <summary>Alguma coisa muda no tipo.</summary>
    public bool Muda => MudaAltura || MudaLargura;
    /// <summary>hinf resultante da L (h − assento novo); null nas outras.</summary>
    public double? HinfNovo { get; init; }
    public double? LarguraAtual { get; init; }
    /// <summary>bw (T) / ba (I) — só quando o tipo tem SOLIDARIZAÇÃO-Largura; null na L.</summary>
    public double? LarguraNova { get; init; }
}

/// <summary>
/// "Compatibilizar altura do assento" (docs/14-compatibilizar-assento.md). Regra:
/// altura exigida por lado = camada estrutural do piso (ou a espessura nominal LPxx, se não houver camada) + capa;
/// por peça = maior dos dois lados (CA5); por tipo = maior entre as peças (pior caso, com aviso se divergirem).
/// L → ASSENTO-Altura (mantém SEÇÃO-Altura — CA-a); T/I → SOLIDARIZAÇÃO-Altura (CA2). Só pisos LPxx contam.
/// Não toca em nenhum motor/otimizador/leitura existente (CA6).
/// </summary>
public static class Compatibilizador
{
    public const double Tol = 0.05;
    public const string ParamL = "ASSENTO-Altura";
    public const string ParamTI = "SOLIDARIZAÇÃO-Altura";
    public const string ParamLargura = "SOLIDARIZAÇÃO-Largura";
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    public static string Parametro(TipologiaCA t) => t == TipologiaCA.L ? ParamL : ParamTI;

    /// <summary>"LP26,5" → 26,5; null se não é LP.</summary>
    public static double? EspessuraNominal(string? modelo)
    {
        var m = (modelo ?? "").Trim();
        if (!m.StartsWith("LP", StringComparison.OrdinalIgnoreCase)) return null;
        return double.TryParse(m[2..].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v > 0 ? v : null;
    }

    /// <summary>Altura exigida pela laje (estrutura + capa), ou null se o piso não é LP.</summary>
    public static double? AlturaLaje(LajeCA l, double capaPadrao, ICollection<string>? avisos = null)
    {
        var nominal = EspessuraNominal(l.Modelo);
        if (nominal is null) return null;
        double esp = l.EstruturaCm ?? nominal.Value;
        if (l.EstruturaCm is null) avisos?.Add($"{l.Rotulo}: sem camada Estrutura — usando {F(esp)} cm de {l.Modelo}");
        double capa = l.CapaCm ?? capaPadrao;
        if (l.CapaCm is null) avisos?.Add($"{l.Rotulo}: camada de capa não encontrada — usando {F(capaPadrao)} cm");
        return Math.Round(esp + capa, 2);
    }

    public static List<LinhaCA> Montar(IEnumerable<PecaCA> pecas, double capaPadrao)
    {
        var saida = new List<LinhaCA>();
        foreach (var g in pecas.GroupBy(p => p.TipoId).OrderBy(g => g.First().Tipologia).ThenBy(g => g.First().Marca, StringComparer.Ordinal)
                               .ThenBy(g => g.First().NomeTipo, StringComparer.Ordinal))
        {
            var p0 = g.First();
            var av = new List<string>();
            var avSet = new HashSet<string>();
            void Av(string s) { if (avSet.Add(s)) av.Add(s); }

            var porPeca = new List<(long Id, double Alt)>();
            var rotulos = new SortedSet<string>(StringComparer.Ordinal);
            var tiposPiso = new HashSet<long>();
            int semLaje = 0;
            foreach (var p in g)
            {
                if (p.Ambiguo) Av($"peça {p.Id}: laje ambígua num dos lados — conferir");
                var lados = new List<(LajeCA L, double A)>();
                foreach (var l in new[] { p.Esquerda, p.Direita })
                {
                    if (l is null) continue;
                    var tmp = new List<string>();
                    if (AlturaLaje(l, capaPadrao, tmp) is not double a) continue;
                    foreach (var s in tmp) Av(s);
                    lados.Add((l, a));
                    rotulos.Add($"{l.Rotulo} {l.Modelo}");
                    if (l.TipoPisoId != 0) tiposPiso.Add(l.TipoPisoId);
                }
                if (lados.Count == 0) { semLaje++; continue; }
                if (lados.Count == 2 && Math.Abs(lados[0].A - lados[1].A) > Tol)
                    Av($"lajes de alturas diferentes nos dois lados ({lados[0].L.Rotulo} {F(lados[0].A)} × {lados[1].L.Rotulo} {F(lados[1].A)} cm) " +
                       "— usada a maior (aba dupla: futuro)");
                porPeca.Add((p.Id, lados.Max(x => x.A)));
            }
            if (semLaje > 0 && porPeca.Count > 0) Av($"{semLaje} peça(s) sem laje LP apoiada — não pesam no valor");

            string param = Parametro(p0.Tipologia);
            string lajes = string.Join(", ", rotulos);
            var ids = g.Select(p => p.Id).ToList();
            // CA7 — largura da solidarização = bw (T) / ba (I), independente das lajes
            double? largAtual = p0.Tipologia == TipologiaCA.L ? null : p0.LarguraAtualCm;
            double? largNova = p0.Tipologia == TipologiaCA.L || p0.LarguraAtualCm is null ? null : p0.LarguraAlvoCm;
            if (p0.Tipologia != TipologiaCA.L && p0.LarguraAlvoCm is null) Av("sem a largura da alma — SOLIDARIZAÇÃO-Largura não conferida");
            if (porPeca.Count == 0)
            {
                Av("nenhuma laje LP detectada nas peças — altura não muda");
                saida.Add(new LinhaCA(g.Key, p0.NomeTipo, p0.Marca, p0.Tipologia, param, p0.AlturaAtualCm, null, ids, lajes, tiposPiso, av, null)
                          { LarguraAtual = largAtual, LarguraNova = largNova });
                continue;
            }
            var distintos = porPeca.Select(x => x.Alt).Distinct().OrderBy(x => x).ToList();
            double novo = distintos.Max();
            if (distintos.Count > 1 && distintos[^1] - distintos[0] > Tol)
                Av($"peças do tipo com lajes diferentes ({string.Join(" / ", distintos.Select(F))} cm) — usada a maior (pior caso)");

            var atuais = g.Select(p => p.AlturaAtualCm).Distinct().ToList();
            double? atual = atuais.Count == 1 ? atuais[0] : g.Select(p => p.AlturaAtualCm).Max();
            string? erro = null;
            double? hinf = null;
            if (p0.Tipologia == TipologiaCA.L)
            {
                if (p0.SecaoAlturaCm is not double h) erro = "sem SEÇÃO-Altura";
                else if (novo >= h - Tol) erro = $"assento {F(novo)} cm não cabe na altura total {F(h)} cm — trocar a seção à mão";
                else hinf = Math.Round(h - novo, 2);
            }
            if (atual is null) Av($"{param} sem valor no tipo");
            saida.Add(new LinhaCA(g.Key, p0.NomeTipo, p0.Marca, p0.Tipologia, param, atual, novo, ids, lajes, tiposPiso, av, erro)
                      { HinfNovo = hinf, LarguraAtual = largAtual, LarguraNova = largNova });
        }
        return saida;
    }

    public static string F(double v) => v.ToString("0.##", Br);
}
