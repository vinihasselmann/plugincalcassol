using System.Globalization;
using Cassol.Dimensionamento.Core.Vigas.Leitura;

namespace Cassol.Dimensionamento.Core.Vigas.VPR.Leitura;

/// <summary>Resultado da marca R (um cenário só: a entrada da janela).</summary>
public sealed record ResultadoGrupoR(ResultadoOtimizacaoR? Resultado, IReadOnlyList<string> Avisos);

/// <summary>Dimensiona uma marca R com o otimizador da R (RR1–RR8) e a altura da maior L (RR5).</summary>
public static class DimensionadorGrupoR
{
    /// <summary>Tetos da tipologia "R" aplicados à config.</summary>
    public static ConfigOtimizadorR ComLimites(ConfigOtimizadorR cfg, LimitesTaxa lim) => cfg with
    {
        TaxaPassivaMax = lim.PassivaMax, TaxaPassivaMaxSemProtensao = lim.PassivaMaxSemProtensao, TaxaProtendidaMax = lim.ProtendidaMax,
    };

    /// <summary>
    /// RR5: altura da maior viga L do projeto (peça inteira, h pré-moldado), DEPOIS de dimensionada. Por marca L: a seção
    /// dimensionada se passou; senão a modelada. null = sem viga L.
    /// </summary>
    public static double? AlturaMaiorL(IEnumerable<(double? HModelada, double? HDimensionada)> marcasL)
    {
        var hs = marcasL.Select(m => m.HDimensionada ?? m.HModelada).Where(h => h is > 0).Select(h => h!.Value).ToList();
        return hs.Count == 0 ? null : hs.Max();
    }

    /// <summary>hAlvo = altura (pré-moldada) da maior viga L do projeto, depois de dimensionada; null = sem L.</summary>
    public static ResultadoGrupoR Dimensionar(GrupoVigaR grupo, ConfigOtimizadorR? cfg = null, double? hAlvo = null)
    {
        if (grupo.EntradaBase is not { Vao: > 0 } e)
            return new ResultadoGrupoR(null, new[] { ResumoResultadoR.MotivoNaoPronto(grupo) ?? "marca não pronta" });
        var avisos = new List<string>();
        avisos.Add(hAlvo is double h ? $"altura de referência (maior L do projeto): {AgrupadorVigas.F(h)} cm"
                                     : "sem viga L no projeto — altura da R não igualada");
        return new ResultadoGrupoR(OtimizadorVPR.Dimensionar(e, cfg, hAlvo), avisos);
    }
}

/// <summary>Linha da tabela de dimensionamento da R (texto pronto para a UI). Reusa StatusLinha/DestaqueLinha da L.</summary>
public sealed record ResumoResultadoR
{
    public StatusLinha Status { get; init; }
    public DestaqueLinha Destaque { get; init; }
    public string StatusTexto => Status switch
    {
        StatusLinha.Passa => "PASSA", StatusLinha.NaoPassa => "NÃO PASSA", StatusLinha.Erro => "ERRO", _ => "—",
    };
    public string SecaoFinal { get; init; } = "";
    public string SecaoEstrutural { get; init; } = "";
    public bool TrocouSecao { get; init; }
    public string Protensao { get; init; } = "";
    public string Cordoalhas { get; init; } = "";
    public string Barras { get; init; } = "";
    public string BarrasCamadas { get; init; } = "";
    public double? C143 { get; init; }
    public double? H140 { get; init; }
    public double? TaxaCA { get; init; }
    public double? TaxaCP { get; init; }
    public double? MruMsd { get; init; }
    public double? Mru { get; init; }
    public double? Msd { get; init; }
    public IReadOnlyList<string> CelulasPlanilha { get; init; } = Array.Empty<string>();
    public string Mensagem { get; init; } = "";
    public IReadOnlyList<string> Avisos { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> TodosAvisos { get; init; } = Array.Empty<string>();

    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    public static bool Informativo(string aviso) =>
        aviso.StartsWith("comprimentos diferentes", StringComparison.Ordinal)
        || aviso.StartsWith("altura de referência", StringComparison.Ordinal)
        || aviso.StartsWith("laje ", StringComparison.Ordinal)
        || aviso.StartsWith("só barras: σinf", StringComparison.Ordinal);

    public static string? MotivoNaoPronto(GrupoVigaR g) =>
        g.EntradaBase is null ? "seção incompleta no modelo (ver avisos)"
        : g.EntradaBase.Vao <= 0 ? "sem vão de cálculo — informar nas entradas"
        : null;

    public static ResumoResultadoR Inicial(GrupoVigaR g) =>
        MotivoNaoPronto(g) is { } m ? DeErro(g, m) : Montar(StatusLinha.Pendente, "", g.Avisos.ToList());

    public static ResumoResultadoR DeErro(GrupoVigaR g, string erro) => Montar(StatusLinha.Erro, erro, g.Avisos.ToList());

    public static ResumoResultadoR De(GrupoVigaR g, ResultadoGrupoR rg)
    {
        var todos = g.Avisos.Concat(rg.Avisos).ToList();
        if (rg.Resultado is not { } r) return Montar(StatusLinha.Erro, rg.Avisos.FirstOrDefault() ?? "sem resultado", todos);
        todos.AddRange(r.Avisos.Where(a => a != r.Mensagem));
        var status = r.Passou ? StatusLinha.Passa : StatusLinha.NaoPassa;
        bool trocou = r.Secao is not null && r.SecaoOriginal.Length > 0 && r.Secao.Nome != r.SecaoOriginal;
        var linha = Montar(status, r.Passou ? r.Mensagem : r.Mensagem, todos, trocou);
        return linha with
        {
            SecaoFinal = r.Secao?.Nome ?? "",
            SecaoEstrutural = r.SecaoEstrutural?.Nome ?? "",
            Protensao = r.Modo switch { "CP" => "COM protensão", "CA" => "SEM protensão", _ => "" },
            Cordoalhas = r.Layout is { } L ? (L.NCord > 0 ? string.Join(" / ", L.Cord) : "—") : "",
            Barras = r.Layout is { } L2 ? TextoBarras(L2) : "",
            BarrasCamadas = r.Layout is { } L3 ? TextoBarrasCamadas(L3) : "",
            C143 = r.Calc?.C143, H140 = r.Calc?.H140, TaxaCA = r.Calc?.TxPassiva, TaxaCP = r.Calc?.TxProt,
            MruMsd = r.Calc is { Msd: > 0 } c ? c.MRU / c.Msd : null, Mru = r.Calc?.MRU, Msd = r.Calc?.Msd,
            CelulasPlanilha = r.Entrada is { } en ? Celulas(en) : Array.Empty<string>(),
        };
    }

    public static string TextoBarras(LayoutVPR L) =>
        string.Join(" + ", L.Barras.Select((n, i) => (n, i)).Where(t => t.n > 0).Select(t => $"{t.n}Ø{L.PhiBarras[t.i].ToString("0.#", Br)}"));

    public static string TextoBarrasCamadas(LayoutVPR L) =>
        string.Join(" / ", L.Barras.Select((n, i) => n > 0 ? $"{n}Ø{L.PhiBarras[i].ToString("0.#", Br)}" : "—"));

    /// <summary>Entradas da solução nas células da planilha da L (aba VP-L), para conferir à mão como a V11.</summary>
    public static List<string> Celulas(EntradaVPR e)
    {
        string T(double v) => v.ToString("0.###", Br);
        var l = new List<string>
        {
            $"C32 h = {T(e.H)}   C29 bw = {T(e.Bw)}   C30 bf = {T(e.Bf)}   C33 capa = {T(e.Capa)}   C3 vão = {T(e.Vao)} m",
            $"C39 laje = {e.Laje}   H39 vão laje = {T(e.VaoLaje)} m   F39 rev = {T(e.Rev)}   G39 acd = {T(e.Acd)}   C47 parede = {T(e.HPar)} m   B81 uso = {e.Uso}",
        };
        for (int i = 0; i < 3; i++)
            l.Add($"D{96 + i}:E{96 + i} cordoalhas camada {i + 1} = {T(e.Cord[i].N)} Ø{T(e.Cord[i].Phi)}");
        l.Add($"D101:E101 cordoalha sup. (CABO EQ.) = {T(e.CordSup.N)} Ø{T(e.CordSup.Phi)}");
        for (int i = 0; i < 3; i++)
            l.Add($"C{148 + i}:E{148 + i} barras camada {i + 1} = ys {T(e.Barras[i].Ys)} cm, {T(e.Barras[i].N)} Ø{T(e.Barras[i].Phi)}" +
                  (e.Barras[i].N == 0 ? "   (zerar a camada)" : ""));
        l.Add($"D153:E153 barra sup. = {T(e.BarraSup.N)} Ø{T(e.BarraSup.Phi)}");
        return l;
    }

    private static ResumoResultadoR Montar(StatusLinha st, string msg, List<string> todos, bool trocou = false)
    {
        todos = todos.Distinct().ToList();
        var atencao = todos.Where(a => !Informativo(a)).ToList();
        var destaque = st is StatusLinha.NaoPassa or StatusLinha.Erro ? DestaqueLinha.Vermelho
                     : st == StatusLinha.Passa && (trocou || atencao.Count > 0) ? DestaqueLinha.Laranja
                     : DestaqueLinha.Nenhum;
        return new ResumoResultadoR { Status = st, Destaque = destaque, Mensagem = msg, TrocouSecao = trocou, Avisos = atencao, TodosAvisos = todos };
    }
}
