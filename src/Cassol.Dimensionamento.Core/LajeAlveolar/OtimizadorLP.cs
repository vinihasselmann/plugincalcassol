using System.Globalization;

namespace Cassol.Dimensionamento.Core.LajeAlveolar;

/// <summary>Resultado de uma Marca de tipo de laje (porte de lp_otimizador.ResultadoLP).</summary>
public sealed class ResultadoMarcaLP
{
    public required string Marca { get; init; }
    public required string Lp { get; init; }
    public double Vao { get; init; }
    public double Sc { get; init; }
    public double Capa { get; init; }
    public bool Passou { get; init; }
    public required string Escolha { get; init; }
    public int? NCabos { get; init; }
    public double? Diametro { get; init; }
    public double Q { get; init; }
    public double Msd { get; init; }
    public double Vsd { get; init; }
    public List<string> Motivos { get; } = new();
    public string? SugestaoLp { get; internal set; }
    public string? SugestaoEscolha { get; internal set; }
    public int? SugestaoNCabos { get; internal set; }
    public double? SugestaoDiametro { get; internal set; }
    public double AssentoAtual { get; init; }
    public double? AssentoSugerido { get; internal set; }
    public List<string> Avisos { get; } = new();
    public required IReadOnlyList<double> Vaos { get; init; }
    /// <summary>JA3/JA4: solução com alvéolos preenchidos na fábrica (só quando NÃO PASSA pela tabela).</summary>
    public SolucaoAlveolosLP? Alveolos { get; internal set; }
    /// <summary>JK2: continuidade simples (bloco N:V; só quando NÃO PASSA pela tabela).</summary>
    public SolucaoContinuidadeLP? Continuidade { get; internal set; }

    public string Mensagem =>
        Passou ? $"{Lp}: {Escolha}"
        : SugestaoLp is not null
            ? $"{Lp} NÃO PASSA ({string.Join(", ", Motivos)}) — sugestão: {SugestaoLp} {SugestaoEscolha}, " +
              $"assento das vigas {OtimizadorLP.G(AssentoAtual)} → {OtimizadorLP.G(AssentoSugerido!.Value)} cm"
            : $"{Lp} NÃO PASSA ({string.Join(", ", Motivos)}) — nenhuma LP mais espessa passa";
}

/// <summary>
/// Otimizador / decisão da laje LP (etapa J6) — porte de engine/lp_otimizador.py (golden tests/golden/otimizador_lp_casos.json).
/// Regras RJ1–RJ7 (docs/03 §Laje LP): maior vão da marca; 3 configurações da planilha; não passa → motivo + sugestão da
/// próxima LP mais espessa que passa + assento das vigas (LP + capa); alternativas: continuidade simples (JK) e alvéolos (JA/JC).
/// </summary>
public static class OtimizadorLP
{
    public const string AvisoContinuidade =
        "continuidade simples (P1 no apoio, bloco N:V da planilha) não resolve — a continuidade aumenta a " +
        "cortante; só ajuda quando falta momento";
    public const string AvisoNbr =
        "NÃO PASSA também pela calculadora NBR 14861 (PREENCHIM+CONT) com alvéolos preenchidos e a continuidade " +
        "informada (γM,A/γM,B)";

    /// <summary>Python f"{x:g}" (6 algarismos significativos, sem zeros à direita).</summary>
    internal static string G(double x) => x.ToString("G6", CultureInfo.InvariantCulture);

    /// <summary>Python f"{x:.0f}" (meio para par, como o Python em valores binários exatos).</summary>
    internal static string F0(double x) => Math.Round(x, MidpointRounding.ToEven).ToString("F0", CultureInfo.InvariantCulture);

    /// <summary>'LP26,5' → 26.5 (cm).</summary>
    public static double Espessura(string lp) =>
        double.Parse(MotorLP.NormalizarLp(lp)[2..].Replace(',', '.'), CultureInfo.InvariantCulture);

    /// <summary>Assento das vigas que recebem a laje = espessura da LP + capa.</summary>
    public static double Assento(string lp, double capa) => Espessura(lp) + capa;

    private static List<string> MotivosDe(string lp, EntradaLP e, ResultadoLinhaLP det)
    {
        var t = MotorLP.Tabelas[lp];
        var maior = t.Configs[t.Testadas.Min()];      // tabela da maior para a menor
        var (mMax, vMax) = MotorLP.MMaxVMax(t, maior, e);
        var m = new List<string>();
        if (det.Msd > mMax) m.Add($"momento {F0(det.Msd)} > {F0(mMax)} kgf·m/m ({maior.Texto})");
        if (det.Vsd > vMax) m.Add($"cortante {F0(det.Vsd)} > {F0(vMax)} kgf/m ({maior.Texto})");
        if (lp != "LP15" && e.Vao > t.VaoMax) m.Add($"vão {G(e.Vao)} > máximo {G(t.VaoMax)} m");
        if (m.Count == 0) m.Add("combinação das verificações");
        return m;
    }

    /// <summary>vaos = vão (m) de cada piso da marca, medido no modelo. Vale o maior (RJ2). gamaA/gamaB = engaste parcial nos
    /// apoios (continuidade, calculadora NBR — só LP20/LP26,5; 0 = biapoiada). p1 = continuidade simples (JK, kgf·m/m no apoio;
    /// null = automático, menor P1 que passa); fckCapa também vale para ela.</summary>
    public static ResultadoMarcaLP DimensionarMarca(string marca, string modelo, double sc, double capa, IReadOnlyCollection<double> vaos,
                                                    double gamaA = 0, double gamaB = 0, double? g3 = null, double? fckCapa = null,
                                                    bool autoContinuidade = false, double? p1 = null)
    {
        string lp = MotorLP.NormalizarLp(modelo);
        if (!MotorLP.Tabelas.ContainsKey(lp)) throw new KeyNotFoundException($"{marca}: LP desconhecida '{modelo}'");
        if (vaos.Count == 0) throw new ArgumentException($"{marca}: nenhum vão");
        double vao = vaos.Max();
        var e = new EntradaLP(sc, vao, capa, TabelaCapa: true);   // JQ10: tabela de esforços na capa real
        var r = MotorLP.Calcular(e);
        var det = r[lp];
        var res = new ResultadoMarcaLP
        {
            Marca = marca, Lp = lp, Vao = vao, Sc = sc, Capa = capa, Passou = det.Passou, Escolha = det.Escolha,
            NCabos = det.NCabos, Diametro = det.Diametro, Q = det.Q, Msd = det.Msd, Vsd = det.Vsd,
            AssentoAtual = Assento(lp, capa), Vaos = vaos.OrderByDescending(v => v).ToList(),
        };
        if (res.Passou) return res;
        res.Motivos.AddRange(MotivosDe(lp, e, det));
        foreach (var outra in MotorLP.OrdemLp.Skip(MotorLP.OrdemLp.ToList().IndexOf(lp) + 1))
        {
            if (!r[outra].Passou) continue;
            res.SugestaoLp = outra;
            res.SugestaoEscolha = r[outra].Escolha;
            res.SugestaoNCabos = r[outra].NCabos;
            res.SugestaoDiametro = r[outra].Diametro;
            res.AssentoSugerido = Assento(outra, capa);
            break;
        }
        res.Continuidade = ContinuidadeLP.Resolver(lp, e, p1, fckCapa);    // JK (J15: antes dos alvéolos)
        if (res.Continuidade is null) res.Avisos.Add(AvisoContinuidade);
        if (NbrLP.Secoes.Contains(lp))                                  // JC4: calculadora NBR (alvéolos + continuidade)
        {
            res.Alveolos = NbrLP.Resolver(lp, e, det, gamaA, gamaB, g3 ?? NbrLP.G3Padrao, fckCapa, autoContinuidade);   // g3/fck capa: padrão ou o do usuário
            if (res.Alveolos is null) res.Avisos.Add(AvisoNbr);
        }
        else
        {
            res.Alveolos = AlveolosLP.Resolver(lp, e, det);            // JA3 (J15: alternativa a aumentar a LP)
        }
        if (res.SugestaoLp is null) res.Avisos.Add("nenhuma LP mais espessa passa com este vão e sobrecarga");
        return res;
    }
}
