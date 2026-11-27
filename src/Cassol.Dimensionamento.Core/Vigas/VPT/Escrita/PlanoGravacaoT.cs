using System.Globalization;
using System.Text;
using Cassol.Dimensionamento.Core.Vigas.Escrita;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPT.Leitura;

namespace Cassol.Dimensionamento.Core.Vigas.VPT.Escrita;

/// <summary>O que gravar no modelo para uma marca T aprovada (T7, decisões 2026-11-27).</summary>
public sealed record AlteracaoMarcaT
{
    public string Marca { get; init; } = "";
    public IReadOnlyList<long> Instancias { get; init; } = Array.Empty<long>();
    public IReadOnlyList<string> TiposAtuais { get; init; } = Array.Empty<string>();
    public string SecaoAntes { get; init; } = "";
    public string SecaoDepois { get; init; } = "";
    public bool TrocaSecao { get; init; }
    /// <summary>Seção nova (cm): SEÇÃO-Altura (h pré-moldado), ALMA-Largura, MESA SUPERIOR-Altura; hinf só no nome.</summary>
    public double Hp { get; init; }
    public double Bw { get; init; }
    public double H3 { get; init; }
    public double Hinf { get; init; }
    /// <summary>T{h}-{bw}x{hinf}cm-{marca} (T10).</summary>
    public string NomeTipoNovo { get; init; } = "";
    public double TaxaCACalculada { get; init; }
    public double TaxaCPCalculada { get; init; }
    public double TaxaCA { get; init; }
    public double TaxaCP { get; init; }
}

/// <summary>Plano de gravação e log CSV da T (log próprio — decisão 2026-11-27).</summary>
public static class PlanoGravacaoT
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static string G(double v) => Math.Round(v, 2).ToString("0.##", Inv);

    /// <summary>"T45-40x25cm-V02" — mesmo padrão dos tipos da família CASSOL-PREO-Viga-T.</summary>
    public static string NomeTipo(double hp, double bw, double hinf, string marca) =>
        $"T{G(hp)}-{G(bw)}x{G(hinf)}cm" + (AgrupadorVigas.MarcaVazia(marca) ? "" : $"-{marca.Trim()}");

    /// <summary>Plano da marca; null se o pior caso não passou (só linhas PASSA são gravadas).</summary>
    public static AlteracaoMarcaT? Montar(GrupoVigaT g, ResultadoGrupoT rg)
    {
        var r = rg.Escolhido?.Resultado;
        if (r is null || !r.Passou || r.Secao is null || r.Calc is null) return null;
        bool troca = r.SecaoOriginal.Length > 0 && r.Secao.Nome != r.SecaoOriginal;
        var s = r.Secao;
        return new AlteracaoMarcaT
        {
            Marca = g.Marca,
            Instancias = g.Instancias.Select(v => v.Id).ToList(),
            TiposAtuais = g.Instancias.Select(v => v.NomeTipo).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList(),
            SecaoAntes = r.SecaoOriginal, SecaoDepois = s.Nome, TrocaSecao = troca,
            Hp = s.H, Bw = s.Bw, H3 = s.H3, Hinf = s.Hinf,
            NomeTipoNovo = troca ? NomeTipo(s.H, s.Bw, s.Hinf, g.Marca) : "",
            TaxaCACalculada = r.Calc.TxPassiva, TaxaCPCalculada = r.Calc.TxProt,
            TaxaCA = PlanoGravacao.ArredondarCA(r.Calc.TxPassiva), TaxaCP = PlanoGravacao.ArredondarCP(r.Calc.TxProt),
        };
    }

    public const string CabecalhoCsv =
        "data;marca;pecas;tipo_antes;tipo_depois;tipo_criado;secao_antes;secao_depois;" +
        "taxa_ca_antes;taxa_ca_depois;taxa_ca_calculada;taxa_cp_antes;taxa_cp_depois;taxa_cp_calculada;avisos";

    private static string Csv(string s) => s.IndexOfAny(new[] { ';', '"', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    private static string N(double? v) => v is double d ? d.ToString("0.###", Inv) : "";

    public static string LinhaCsv(DateTime quando, AlteracaoMarcaT a, string tipoDepois, bool criado,
                                  double? caAntes, double? cpAntes, IEnumerable<string> avisos) =>
        string.Join(";", new[]
        {
            quando.ToString("yyyy-MM-dd HH:mm:ss", Inv), Csv(a.Marca), a.Instancias.Count.ToString(Inv),
            Csv(string.Join(" | ", a.TiposAtuais)), Csv(tipoDepois), criado ? "sim" : "não", Csv(a.SecaoAntes), Csv(a.SecaoDepois),
            N(caAntes), N(a.TaxaCA), N(a.TaxaCACalculada), N(cpAntes), N(a.TaxaCP), N(a.TaxaCPCalculada),
            Csv(string.Join(" | ", avisos)),
        });

    public static void AcrescentarLog(string caminho, IEnumerable<string> linhas)
    {
        bool novo = !File.Exists(caminho);
        var sb = new StringBuilder();
        if (novo) sb.AppendLine(CabecalhoCsv);
        foreach (var l in linhas) sb.AppendLine(l);
        File.AppendAllText(caminho, sb.ToString(), new UTF8Encoding(novo));
    }
}
