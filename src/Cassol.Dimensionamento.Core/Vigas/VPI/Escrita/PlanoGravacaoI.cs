using System.Globalization;
using System.Text;
using Cassol.Dimensionamento.Core.Vigas.Escrita;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPI.Leitura;

namespace Cassol.Dimensionamento.Core.Vigas.VPI.Escrita;

/// <summary>O que gravar no modelo para uma marca I aprovada (I7a).</summary>
public sealed record AlteracaoMarcaI
{
    public string Marca { get; init; } = "";
    public IReadOnlyList<long> Instancias { get; init; } = Array.Empty<long>();
    public IReadOnlyList<string> TiposAtuais { get; init; } = Array.Empty<string>();
    public string SecaoAntes { get; init; } = "";
    public string SecaoDepois { get; init; } = "";
    public string Forma { get; init; } = "";
    public bool TrocaSecao { get; init; }
    /// <summary>Geometria da seção nova (cm), na convenção da planilha (C41:C48). Os parâmetros Revit
    /// correspondentes são mapeados na I7b (I3/I13).</summary>
    public double Hp { get; init; }
    public double Bs { get; init; }
    public double Bw { get; init; }
    public double Ba { get; init; }
    public double H1 { get; init; }
    public double H2 { get; init; }
    public double H3 { get; init; }
    public double H4 { get; init; }
    public double H5 { get; init; }
    public string NomeTipoNovo { get; init; } = "";
    public double TaxaCACalculada { get; init; }
    public double TaxaCPCalculada { get; init; }
    public double TaxaCA { get; init; }
    public double TaxaCP { get; init; }
}

/// <summary>Plano de gravação e log CSV da I (log próprio, como a T).</summary>
public static class PlanoGravacaoI
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>
    /// Nome do tipo novo (I15, 2026-12-03 — como L/T): o nome do tipo da família CASSOL-PREO-Viga-I para a seção
    /// (catálogo, campo tipo_revit: "I{h}-{b}x{h}cm" ou "…_MS{h5}cm") + "-{marca}". Ex.: I1-80x50 → "I80-50x80cm-V01".
    /// Seção fora do catálogo (sem tipo_revit) → "I{h}-{b}x{h}cm-{marca}".
    /// </summary>
    public static string NomeTipo(SecaoI secao, string marca)
    {
        string baseNome = secao.TipoRevit.Length > 0 ? secao.TipoRevit
            : $"I{G(secao.H)}-{G(secao.Bw)}x{G(secao.H)}cm";
        return baseNome + (AgrupadorVigas.MarcaVazia(marca) ? "" : $"-{marca.Trim()}");
    }

    private static string G(double v) => Math.Round(v, 2).ToString("0.##", Inv);

    /// <summary>Plano da marca; null se o pior caso não passou (só linhas PASSA são gravadas).</summary>
    public static AlteracaoMarcaI? Montar(GrupoVigaI g, ResultadoGrupoI rg)
    {
        var r = rg.Escolhido?.Resultado;
        if (r is null || !r.Passou || r.Secao is null || r.Calc is null) return null;
        bool troca = r.SecaoOriginal.Length > 0 && r.Secao.Nome != r.SecaoOriginal;
        var s = r.Secao;
        return new AlteracaoMarcaI
        {
            Marca = g.Marca,
            Instancias = g.Instancias.Select(v => v.Id).ToList(),
            TiposAtuais = g.Instancias.Select(v => v.NomeTipo).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList(),
            SecaoAntes = r.SecaoOriginal, SecaoDepois = s.Nome, Forma = s.Forma, TrocaSecao = troca,
            Hp = s.H, Bs = s.Bs, Bw = s.Bw, Ba = s.Ba, H1 = s.H1, H2 = s.H2, H3 = s.H3, H4 = s.H4, H5 = s.H5,
            NomeTipoNovo = troca ? NomeTipo(s, g.Marca) : "",
            TaxaCACalculada = r.Calc.TxPassiva, TaxaCPCalculada = r.Calc.TxProt,
            TaxaCA = PlanoGravacao.ArredondarCA(r.Calc.TxPassiva), TaxaCP = PlanoGravacao.ArredondarCP(r.Calc.TxProt),
        };
    }

    public const string CabecalhoCsv =
        "data;marca;pecas;tipo_antes;tipo_depois;tipo_criado;secao_antes;secao_depois;" +
        "taxa_ca_antes;taxa_ca_depois;taxa_ca_calculada;taxa_cp_antes;taxa_cp_depois;taxa_cp_calculada;avisos";

    private static string Csv(string s) => s.IndexOfAny(new[] { ';', '"', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    private static string N(double? v) => v is double d ? d.ToString("0.###", Inv) : "";

    public static string LinhaCsv(DateTime quando, AlteracaoMarcaI a, string tipoDepois, bool criado,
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
