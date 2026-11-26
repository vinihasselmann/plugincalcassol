using System.Globalization;
using System.Text;
using Cassol.Dimensionamento.Core.Vigas.Leitura;

namespace Cassol.Dimensionamento.Core.Vigas.Escrita;

/// <summary>
/// O que gravar no modelo para uma Marca de tipo aprovada (etapa 7). Taxas já arredondadas como no
/// CassolPreCalc; seção nova só quando o otimizador trocou a seção.
/// </summary>
public sealed record AlteracaoMarca
{
    public string Marca { get; init; } = "";
    /// <summary>Ids das instâncias da marca (todas são trocadas de tipo — decisão 2026-11-26).</summary>
    public IReadOnlyList<long> Instancias { get; init; } = Array.Empty<long>();
    /// <summary>Instâncias sob laje incompatível com o assento (trocadas também; vão para o log como aviso).</summary>
    public IReadOnlyList<long> Incompativeis { get; init; } = Array.Empty<long>();
    /// <summary>Nomes dos tipos atuais das instâncias.</summary>
    public IReadOnlyList<string> TiposAtuais { get; init; } = Array.Empty<string>();
    public string SecaoAntes { get; init; } = "";
    public string SecaoDepois { get; init; } = "";
    public bool TrocaSecao { get; init; }
    /// <summary>Seção nova (cm) — só com <see cref="TrocaSecao"/>.</summary>
    public double H { get; init; }
    public double Bw { get; init; }
    public double Bf { get; init; }
    public double Hinf { get; init; }
    /// <summary>ASSENTO-Altura = h − hinf.</summary>
    public double AssentoAltura => H - Hinf;
    /// <summary>ASSENTO-Largura = bw − bf (dente).</summary>
    public double AssentoLargura => Bw - Bf;
    /// <summary>Nome do tipo de destino quando troca a seção (L{h}-{bw}x{hinf}cm-{marca}).</summary>
    public string NomeTipoNovo { get; init; } = "";
    public double TaxaCACalculada { get; init; }
    public double TaxaCPCalculada { get; init; }
    /// <summary>Gravadas: CA ao múltiplo de 5, CP ao inteiro (meio para cima).</summary>
    public double TaxaCA { get; init; }
    public double TaxaCP { get; init; }
}

/// <summary>Montagem do plano de gravação e do log CSV — regras da etapa 7 (PROMPTS.md, decisões 2026-11-26).</summary>
public static class PlanoGravacao
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>TAXA-CA: múltiplo de 5, meio para cima (CassolPreCalc / revit_taxas_dynamo).</summary>
    public static double ArredondarCA(double v) => Math.Floor(v / 5.0 + 0.5) * 5.0;

    /// <summary>TAXA-CP: inteiro, meio para cima.</summary>
    public static double ArredondarCP(double v) => Math.Floor(v + 0.5);

    private static string G(double v) => Math.Round(v, 2).ToString("0.##", Inv);

    /// <summary>Nome do tipo no padrão do modelo: "L75-40x50cm-V05" (h, bw, hinf; ponto decimal como "L90-40x58.5cm").</summary>
    public static string NomeTipo(double h, double bw, double hinf, string marca) =>
        $"L{G(h)}-{G(bw)}x{G(hinf)}cm" + (AgrupadorVigas.MarcaVazia(marca) ? "" : $"-{marca.Trim()}");

    /// <summary>Instâncias cuja laje LP é de um cenário incompatível (P22).</summary>
    public static List<long> InstanciasIncompativeis(GrupoViga g)
    {
        var incompat = g.Cenarios.Where(c => c.Incompativel).Select(c => c.Laje.Rotulo).ToHashSet();
        if (incompat.Count == 0) return new List<long>();
        var lixo = new List<string>();
        return g.Instancias.Where(v => AgrupadorVigas.LajesDaInstancia(v, lixo).Any(l => incompat.Contains(l.Rotulo)))
                           .Select(v => v.Id).ToList();
    }

    /// <summary>Plano da marca; null se o pior caso não passou (só linhas PASSA são gravadas).</summary>
    public static AlteracaoMarca? Montar(GrupoViga g, ResultadoGrupo rg)
    {
        var r = rg.Escolhido?.Resultado;
        if (r is null || !r.Passou || r.Secao is null || r.Calc is null) return null;
        bool troca = r.SecaoOriginal.Length > 0 && r.Secao.Nome != r.SecaoOriginal;
        double hinf = r.Calc["hinf"];   // C51 = h − capa − laje (tabela da planilha)
        return new AlteracaoMarca
        {
            Marca = g.Marca,
            Instancias = g.Instancias.Select(v => v.Id).ToList(),
            Incompativeis = InstanciasIncompativeis(g),
            TiposAtuais = g.Instancias.Select(v => v.NomeTipo).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList(),
            SecaoAntes = r.SecaoOriginal,
            SecaoDepois = r.Secao.Nome,
            TrocaSecao = troca,
            H = r.Secao.H, Bw = r.Secao.Bw, Bf = r.Secao.Bf, Hinf = hinf,
            NomeTipoNovo = troca ? NomeTipo(r.Secao.H, r.Secao.Bw, hinf, g.Marca) : "",
            TaxaCACalculada = r.Calc.TxPassiva, TaxaCPCalculada = r.Calc.TxProt,
            TaxaCA = ArredondarCA(r.Calc.TxPassiva), TaxaCP = ArredondarCP(r.Calc.TxProt),
        };
    }

    // ------------------------------------------------------------------ log CSV
    public const string CabecalhoCsv =
        "data;marca;pecas;tipo_antes;tipo_depois;tipo_criado;secao_antes;secao_depois;" +
        "taxa_ca_antes;taxa_ca_depois;taxa_ca_calculada;taxa_cp_antes;taxa_cp_depois;taxa_cp_calculada;" +
        "pecas_incompativeis;avisos";

    private static string Csv(string s) =>
        s.IndexOfAny(new[] { ';', '"', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;

    private static string N(double? v) => v is double d ? d.ToString("0.###", Inv) : "";

    /// <summary>Uma linha do log (separador ";", ponto decimal).</summary>
    public static string LinhaCsv(DateTime quando, AlteracaoMarca a, string tipoDepois, bool criado,
                                  double? caAntes, double? cpAntes, IEnumerable<string> avisos) =>
        string.Join(";", new[]
        {
            quando.ToString("yyyy-MM-dd HH:mm:ss", Inv), Csv(a.Marca), a.Instancias.Count.ToString(Inv),
            Csv(string.Join(" | ", a.TiposAtuais)), Csv(tipoDepois), criado ? "sim" : "não",
            Csv(a.SecaoAntes), Csv(a.SecaoDepois),
            N(caAntes), N(a.TaxaCA), N(a.TaxaCACalculada), N(cpAntes), N(a.TaxaCP), N(a.TaxaCPCalculada),
            string.Join(" ", a.Incompativeis), Csv(string.Join(" | ", avisos)),
        });

    /// <summary>Acrescenta ao log (cria com cabeçalho; UTF-8 com BOM para o Excel).</summary>
    public static void AcrescentarLog(string caminho, IEnumerable<string> linhas)
    {
        bool novo = !File.Exists(caminho);
        var sb = new StringBuilder();
        if (novo) sb.AppendLine(CabecalhoCsv);
        foreach (var l in linhas) sb.AppendLine(l);
        File.AppendAllText(caminho, sb.ToString(), new UTF8Encoding(novo));
    }
}
