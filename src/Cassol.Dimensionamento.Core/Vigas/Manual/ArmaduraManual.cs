using System.Collections.Concurrent;
using System.Globalization;

namespace Cassol.Dimensionamento.Core.Vigas.Manual;

/// <summary>
/// Armadura digitada pelo projetista (ajuste manual, docs/22 — AM-V0): cordoalhas Ø12,7 e barras (nº + Ø) nas 3 camadas
/// inferiores. A armadura superior não é digitável (R6: 2 Ø9,5 com protensão + 2 barras — vem da config da tipologia).
/// </summary>
public sealed record ArmaduraManual(int[] Cord, int[] Barras, double[] PhiBarras)
{
    public int NCord => Cord.Sum();
    public int NBarras => Barras.Sum();

    public static ArmaduraManual De(int[] cord, int[] barras, double[] phiBarras) =>
        new((int[])cord.Clone(), (int[])barras.Clone(), (double[])phiBarras.Clone());

    public override string ToString()
    {
        static string F(double x) => x.ToString("0.#", CultureInfo.GetCultureInfo("pt-BR"));
        var partes = new List<string>();
        for (int i = 0; i < 3; i++)
        {
            var c = new List<string>();
            if (Cord[i] > 0) c.Add($"{Cord[i]} cord.");
            if (Barras[i] > 0) c.Add($"{Barras[i]} Ø{F(PhiBarras[i])}");
            if (c.Count > 0) partes.Add($"cam. {i + 1}: {string.Join(" + ", c)}");
        }
        return string.Join(" | ", partes);
    }
}

/// <summary>
/// Resultado da avaliação de uma solução manual. <see cref="Resultado"/> é o mesmo objeto que o otimizador da tipologia
/// devolve (janela, gravação e memorial usam sem mudança), com <c>Passou</c> = aprovação completa da combinação.
/// </summary>
public sealed class AvaliacaoManual<TRes> where TRes : class
{
    /// <summary>Null quando a armadura viola as regras de detalhamento (AM2) — não calcula nem grava.</summary>
    public TRes? Resultado { get; init; }
    /// <summary>AM2: regras de detalhamento violadas (impedem gravar). Vazia = armadura válida.</summary>
    public IReadOnlyList<string> ErrosDetalhamento { get; init; } = Array.Empty<string>();
    /// <summary>AM1: por que não passa (verificações, faixa, MRU/Msd, tetos de taxa) — grava com aviso.</summary>
    public IReadOnlyList<string> Motivos { get; init; } = Array.Empty<string>();
    public bool Passa { get; init; }
    public double? TaxaPassiva { get; init; }
    public double? TaxaProtendida { get; init; }

    public bool Valida => ErrosDetalhamento.Count == 0 && Resultado is not null;
}

/// <summary>Regras de detalhamento R3–R7 (docs/03), obrigatórias no ajuste manual (AM2).</summary>
public static class RegrasDetalhamento
{
    /// <summary>
    /// Erros legíveis da armadura. A regra que vale é a do otimizador (o arranjo tem de estar na lista que ele gera para a
    /// largura — ver <see cref="Contem"/>); estas mensagens explicam o porquê.
    /// </summary>
    public static List<string> Erros(ArmaduraManual a, (int C1, int C2, int C3) max, IReadOnlyCollection<double> phiPermitidos,
                                     bool protensaoPermitida, string limiteDe)
    {
        var e = new List<string>();
        if (a.Cord.Length != 3 || a.Barras.Length != 3 || a.PhiBarras.Length != 3)
        {
            e.Add("a armadura tem de ter as 3 camadas inferiores");
            return e;
        }
        if (a.Cord.Any(x => x < 0) || a.Barras.Any(x => x < 0)) { e.Add("quantidades negativas"); return e; }
        int[] m = { max.C1, max.C2, max.C3 };
        for (int i = 0; i < 3; i++)
            if (a.Cord[i] + a.Barras[i] > m[i])
                e.Add($"camada {i + 1}: {a.Cord[i] + a.Barras[i]} peças (cordoalhas + barras) > limite {m[i]} ({limiteDe}) — R3");
        if (a.Barras[0] < 2) e.Add("camada 1 precisa de pelo menos 2 barras — R4");
        for (int i = 0; i < 3; i++)
        {
            if (a.Cord[i] == 1) e.Add($"camada {i + 1}: nunca 1 cordoalha numa camada — R4");
            if (a.Barras[i] % 2 != 0) e.Add($"camada {i + 1}: barras em número par — R4");
        }
        if (a.Cord[0] % 2 != 0) e.Add("camada 1: cordoalhas em número par — R4");
        if (a.Cord[1] > 0 && a.Cord[0] == 0) e.Add("cordoalha na camada 2 exige cordoalha na camada 1 — R3");
        if (a.Cord[2] > 0 && (a.Cord[0] == 0 || a.Cord[1] == 0)) e.Add("cordoalha na camada 3 exige cordoalhas nas camadas 1 e 2 — R3");
        if (a.Cord[1] + a.Barras[1] > 0 && a.Cord[0] + a.Barras[0] < m[0])
            e.Add($"camada 2 só com a camada 1 completa ({m[0]} peças) — R3");
        if (a.Cord[2] + a.Barras[2] > 0 && a.Cord[1] + a.Barras[1] < m[1])
            e.Add($"camada 3 só com a camada 2 completa ({m[1]} peças) — R3");
        for (int i = 0; i < 3; i++)
            if (a.Barras[i] > 0 && !phiPermitidos.Any(p => Math.Abs(p - a.PhiBarras[i]) < 1e-9))
                e.Add($"camada {i + 1}: Ø{a.PhiBarras[i].ToString("0.#", CultureInfo.InvariantCulture)} fora das bitolas permitidas " +
                      $"({string.Join("; ", phiPermitidos.Select(p => p.ToString("0.#", CultureInfo.InvariantCulture)))}) — R5");
        if (!protensaoPermitida && a.NCord > 0) e.Add("protensão não permitida nesta largura");
        return e;
    }

    /// <summary>Chave do arranjo (Ø só onde há barra) — mesma normalização dos otimizadores.</summary>
    public static string Chave(int[] cord, int[] barras, double[] phis) =>
        string.Join(";", Enumerable.Range(0, 3).Select(i =>
            $"{cord[i]},{barras[i]},{(barras[i] != 0 ? phis[i] : 0).ToString("R", CultureInfo.InvariantCulture)}"));

    private static readonly ConcurrentDictionary<string, HashSet<string>> _conjuntos = new();

    /// <summary>O arranjo está entre os que o otimizador gera (chaveCache identifica tipologia + largura + config)?</summary>
    public static bool Contem(string chaveCache, Func<IEnumerable<(int[] Cord, int[] Barras, double[] Phis)>> gerar, ArmaduraManual a) =>
        _conjuntos.GetOrAdd(chaveCache, _ => gerar().Select(l => Chave(l.Cord, l.Barras, l.Phis)).ToHashSet())
                  .Contains(Chave(a.Cord, a.Barras, a.PhiBarras));

    internal static string R(double x) => x.ToString("R", CultureInfo.InvariantCulture);
    internal static string Phis(IEnumerable<double> l) => string.Join(",", l.Select(R));

    /// <summary>Erros finais: os legíveis; se nenhum mas o arranjo não é gerado pelo otimizador, um erro genérico.</summary>
    internal static List<string> Validar(ArmaduraManual a, (int, int, int) max, IReadOnlyCollection<double> phis, bool prot,
                                         string limiteDe, string chaveCache,
                                         Func<IEnumerable<(int[] Cord, int[] Barras, double[] Phis)>> gerar)
    {
        var e = Erros(a, max, phis, prot, limiteDe);
        if (e.Count == 0 && !Contem(chaveCache, gerar, a)) e.Add("combinação fora das regras de detalhamento do otimizador");
        return e;
    }
}
