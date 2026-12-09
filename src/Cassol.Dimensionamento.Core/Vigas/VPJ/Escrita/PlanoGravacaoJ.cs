using System.Globalization;
using System.Text;
using Cassol.Dimensionamento.Core.Vigas.Escrita;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPJ.Leitura;

namespace Cassol.Dimensionamento.Core.Vigas.VPJ.Escrita;

/// <summary>O que gravar no modelo para uma marca J aprovada (CL5). Família J paramétrica: o tipo novo é uma duplicata com
/// SEÇÃO-Largura, SEÇÃO-Altura do Lado Menor/Maior, CALHA-Largura do Topo/Fundo e CALHA-Altura do Fundo (= lado menor −
/// profundidade do canal, para manter o canal).</summary>
public sealed record AlteracaoMarcaJ
{
    public string Marca { get; init; } = "";
    public IReadOnlyList<long> Instancias { get; init; } = Array.Empty<long>();
    public IReadOnlyList<string> TiposAtuais { get; init; } = Array.Empty<string>();
    public string SecaoAntes { get; init; } = "";
    public string SecaoDepois { get; init; } = "";
    public bool TrocaSecao { get; init; }
    public double Bw { get; init; }
    public double HMenor { get; init; }
    public double HMaior { get; init; }
    public double CanalTopo { get; init; }
    public double CanalFundo { get; init; }
    public double AlturaFundo { get; init; }
    public string NomeTipoNovo { get; init; } = "";
    public double TaxaCACalculada { get; init; }
    public double TaxaCPCalculada { get; init; }
    public double TaxaCA { get; init; }
    public double TaxaCP { get; init; }
    /// <summary>U1: viga U — grava SEÇÃO-Largura/SEÇÃO-Altura e o canal em degrau (CALHA-Largura do Topo/Meio/Fundo,
    /// CALHA-Profundidade, CALHA-Profundidade da Borda); nome "U{h}-{bw}x{h}cm". Na U, <see cref="CanalFundo"/> = fundo real.</summary>
    public bool EhU { get; init; }
    public double CanalMeio { get; init; }
    public double CanalProf { get; init; }
    public double CanalProfBorda { get; init; }
}

/// <summary>Plano de gravação e log CSV da J (log próprio, como T/I/R).</summary>
public static class PlanoGravacaoJ
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Nome do tipo novo: "J{h}-{bw}x{lado menor}cm-{marca}" (padrão da família CASSOL-PREO-Viga-J; Renumerar D9).</summary>
    public static string NomeTipo(SecaoJ secao, string marca, bool ehU = false) =>
        TipoRevit(secao, ehU) + (AgrupadorVigas.MarcaVazia(marca) ? "" : $"-{marca.Trim()}");

    /// <summary>U1: "U{h}-{bw}x{h}cm" (família CASSOL-PREO-Viga-U) em vez de "J…".</summary>
    public static string TipoRevit(SecaoJ secao, bool ehU) => ehU ? "U" + secao.TipoRevit[1..] : secao.TipoRevit;

    /// <summary>Plano da marca; null se não passou (só linhas PASSA são gravadas).</summary>
    public static AlteracaoMarcaJ? Montar(GrupoVigaJ g, ResultadoGrupoJ rg)
    {
        var r = rg.Resultado;
        if (r is null || !r.Passou || r.Secao is null || r.Calc is null || r.Entrada is null) return null;
        var e = r.Entrada;
        var s = g.Secao;
        var u = g.DegrauU;
        bool canalMudou = s is not null && (g.EhU
            ? u is not null && (s.CanalTopo != e.CanalTopo || s.CanalProf != e.CanalProf || s.LarguraMeio != u.Meio || s.CanalFundo != u.Fundo || s.ProfBorda != u.ProfBorda)
            : s.CanalTopo != e.CanalTopo || s.CanalFundo != e.CanalFundo || s.CanalProf != e.CanalProf);
        bool troca = (r.SecaoOriginal.Length > 0 && r.Secao.TipoRevit != r.SecaoOriginal) || canalMudou;
        return new AlteracaoMarcaJ
        {
            Marca = g.Marca,
            Instancias = g.Instancias.Select(v => v.Id).ToList(),
            TiposAtuais = g.Instancias.Select(v => v.NomeTipo).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList(),
            SecaoAntes = g.EhU && r.SecaoOriginal.StartsWith('J') ? "U" + r.SecaoOriginal[1..] : r.SecaoOriginal,
            SecaoDepois = TipoRevit(r.Secao, g.EhU), TrocaSecao = troca, EhU = g.EhU,
            Bw = r.Secao.Bw, HMenor = r.Secao.H, HMaior = r.Secao.HMaior,
            CanalTopo = e.CanalTopo, CanalFundo = g.EhU && u is not null ? u.Fundo : e.CanalFundo, AlturaFundo = r.Secao.H - e.CanalProf,
            CanalMeio = u?.Meio ?? 0, CanalProf = e.CanalProf, CanalProfBorda = u?.ProfBorda ?? 0,
            NomeTipoNovo = troca ? NomeTipo(r.Secao, g.Marca, g.EhU) : "",
            TaxaCACalculada = r.Calc.TxPassiva, TaxaCPCalculada = r.Calc.TxProt,
            TaxaCA = PlanoGravacao.ArredondarCA(r.Calc.TxPassiva),
            TaxaCP = r.Modo == "CP" ? PlanoGravacao.ArredondarCP(r.Calc.TxProt) : 0,
        };
    }

    public const string CabecalhoCsv =
        "data;marca;pecas;tipo_antes;tipo_depois;tipo_criado;secao_antes;secao_depois;" +
        "taxa_ca_antes;taxa_ca_depois;taxa_ca_calculada;taxa_cp_antes;taxa_cp_depois;taxa_cp_calculada;avisos";

    private static string Csv(string s) => s.IndexOfAny(new[] { ';', '"', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    private static string N(double? v) => v is double d ? d.ToString("0.###", Inv) : "";

    public static string LinhaCsv(DateTime quando, AlteracaoMarcaJ a, string tipoDepois, bool criado,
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
