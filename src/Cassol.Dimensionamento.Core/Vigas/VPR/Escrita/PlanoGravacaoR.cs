using System.Globalization;
using System.Text;
using Cassol.Dimensionamento.Core.Vigas.Escrita;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPR.Leitura;

namespace Cassol.Dimensionamento.Core.Vigas.VPR.Escrita;

/// <summary>O que gravar no modelo para uma marca R aprovada (R4a). A família R é paramétrica: o tipo novo é uma
/// duplicata com SEÇÃO-Largura = <see cref="Bw"/> e SEÇÃO-Altura = <see cref="H"/>.</summary>
public sealed record AlteracaoMarcaR
{
    public string Marca { get; init; } = "";
    public IReadOnlyList<long> Instancias { get; init; } = Array.Empty<long>();
    public IReadOnlyList<string> TiposAtuais { get; init; } = Array.Empty<string>();
    public string SecaoAntes { get; init; } = "";
    public string SecaoDepois { get; init; } = "";
    public bool TrocaSecao { get; init; }
    public double Bw { get; init; }
    public double H { get; init; }
    public string NomeTipoNovo { get; init; } = "";
    public double TaxaCACalculada { get; init; }
    public double TaxaCPCalculada { get; init; }
    public double TaxaCA { get; init; }
    public double TaxaCP { get; init; }
}

/// <summary>Plano de gravação e log CSV da R (log próprio, como T/I).</summary>
public static class PlanoGravacaoR
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Nome do tipo novo (como L/T/I): "R{h}-{bw}x{h}cm-{marca}" (padrão da família CASSOL-PREO-Viga-R).</summary>
    public static string NomeTipo(SecaoR secao, string marca) =>
        secao.TipoRevit + (AgrupadorVigas.MarcaVazia(marca) ? "" : $"-{marca.Trim()}");

    /// <summary>Plano da marca; null se não passou (só linhas PASSA são gravadas).</summary>
    public static AlteracaoMarcaR? Montar(GrupoVigaR g, ResultadoGrupoR rg)
    {
        var r = rg.Resultado;
        if (r is null || !r.Passou || r.Secao is null || r.Calc is null) return null;
        bool troca = r.SecaoOriginal.Length > 0 && r.Secao.Nome != r.SecaoOriginal;
        return new AlteracaoMarcaR
        {
            Marca = g.Marca,
            Instancias = g.Instancias.Select(v => v.Id).ToList(),
            TiposAtuais = g.Instancias.Select(v => v.NomeTipo).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList(),
            SecaoAntes = r.SecaoOriginal, SecaoDepois = r.Secao.Nome, TrocaSecao = troca,
            Bw = r.Secao.Bw, H = r.Secao.H,
            NomeTipoNovo = troca ? NomeTipo(r.Secao, g.Marca) : "",
            TaxaCACalculada = r.Calc.TxPassiva, TaxaCPCalculada = r.Calc.TxProt,
            TaxaCA = PlanoGravacao.ArredondarCA(r.Calc.TxPassiva),
            TaxaCP = r.Modo == "CP" ? PlanoGravacao.ArredondarCP(r.Calc.TxProt) : 0,   // só barras: 0,01 cord. fictícia → TAXA-CP 0
        };
    }

    public const string CabecalhoCsv =
        "data;marca;pecas;tipo_antes;tipo_depois;tipo_criado;secao_antes;secao_depois;" +
        "taxa_ca_antes;taxa_ca_depois;taxa_ca_calculada;taxa_cp_antes;taxa_cp_depois;taxa_cp_calculada;avisos";

    private static string Csv(string s) => s.IndexOfAny(new[] { ';', '"', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    private static string N(double? v) => v is double d ? d.ToString("0.###", Inv) : "";

    public static string LinhaCsv(DateTime quando, AlteracaoMarcaR a, string tipoDepois, bool criado,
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
