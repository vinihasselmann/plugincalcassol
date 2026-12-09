using System.Globalization;
using Cassol.Dimensionamento.Core.Vigas.Leitura;

namespace Cassol.Dimensionamento.Core.Vigas.VPJ.Leitura;

/// <summary>Resultado da marca J (um cenário só: a entrada da janela).</summary>
public sealed record ResultadoGrupoJ(ResultadoOtimizacaoJ? Resultado, IReadOnlyList<string> Avisos);

/// <summary>Dimensiona uma marca J com o otimizador da J (RCL5–RCL7).</summary>
public static class DimensionadorGrupoJ
{
    /// <summary>Tetos da tipologia "J" aplicados à config.</summary>
    public static ConfigOtimizadorJ ComLimites(ConfigOtimizadorJ cfg, LimitesTaxa lim) => cfg with
    {
        TaxaPassivaMax = lim.PassivaMax, TaxaPassivaMaxSemProtensao = lim.PassivaMaxSemProtensao, TaxaProtendidaMax = lim.ProtendidaMax,
    };

    public static ResultadoGrupoJ Dimensionar(GrupoVigaJ grupo, ConfigOtimizadorJ? cfg = null)
    {
        if (!grupo.Pronto || grupo.EntradaBase is not { } e)
            return new ResultadoGrupoJ(null, new[] { ResumoResultadoJ.MotivoNaoPronto(grupo) ?? "marca não pronta" });
        return new ResultadoGrupoJ(OtimizadorVPJ.Dimensionar(e, cfg), Array.Empty<string>());
    }
}

/// <summary>Linha da tabela de dimensionamento da J (texto pronto para a UI). Reusa StatusLinha/DestaqueLinha da L.</summary>
public sealed record ResumoResultadoJ
{
    public StatusLinha Status { get; init; }
    public DestaqueLinha Destaque { get; init; }
    public string StatusTexto => Status switch
    {
        StatusLinha.Passa => "PASSA", StatusLinha.NaoPassa => "NÃO PASSA", StatusLinha.Erro => "ERRO", _ => "—",
    };
    public string SecaoFinal { get; init; } = "";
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
        || aviso.StartsWith("cobertura:", StringComparison.Ordinal)
        || aviso.StartsWith("lajes lidas do modelo:", StringComparison.Ordinal)
        || aviso.StartsWith("viga U: canal em degrau", StringComparison.Ordinal)
        || aviso.StartsWith("nenhuma laje LP detectada apoiada na calha", StringComparison.Ordinal)
        || aviso == OtimizadorVPJ.AvisoTorcao;

    public static string? MotivoNaoPronto(GrupoVigaJ g) =>
        g.EntradaBase is null ? "seção/canal incompletos no modelo (ver avisos)"
        : g.EntradaBase.Vao <= 0 ? "sem vão de cálculo — informar nas entradas"
        : null;

    public static ResumoResultadoJ Inicial(GrupoVigaJ g) =>
        MotivoNaoPronto(g) is { } m ? DeErro(g, m) : Montar(StatusLinha.Pendente, "", g.Avisos.ToList());

    public static ResumoResultadoJ DeErro(GrupoVigaJ g, string erro) => Montar(StatusLinha.Erro, erro, g.Avisos.ToList());

    public static ResumoResultadoJ De(GrupoVigaJ g, ResultadoGrupoJ rg)
    {
        var todos = g.Avisos.Concat(rg.Avisos).ToList();
        if (rg.Resultado is not { } r) return Montar(StatusLinha.Erro, rg.Avisos.FirstOrDefault() ?? "sem resultado", todos);
        todos.AddRange(r.Avisos.Where(a => a != r.Mensagem));
        var status = r.Passou ? StatusLinha.Passa : StatusLinha.NaoPassa;
        bool trocou = r.Secao is not null && r.SecaoOriginal.Length > 0 && r.Secao.TipoRevit != r.SecaoOriginal;
        var linha = Montar(status, r.Mensagem, todos, trocou);
        return linha with
        {
            SecaoFinal = r.Secao?.TipoRevit ?? "",
            Protensao = r.Modo switch { "CP" => "COM protensão", "CA" => "SEM protensão", _ => "" },
            Cordoalhas = r.Layout is { } L ? (L.NCord > 0 ? string.Join(" / ", L.Cord) : "—") : "",
            Barras = r.Layout is { } L2 ? TextoBarras(L2) : "",
            BarrasCamadas = r.Layout is { } L3 ? TextoBarrasCamadas(L3) : "",
            C143 = r.Calc?.C143, H140 = r.Calc?.H140, TaxaCA = r.Calc?.TxPassiva, TaxaCP = r.Calc?.TxProt,
            MruMsd = r.Calc is { Msd: > 0 } c ? c.MRU / c.Msd : null, Mru = r.Calc?.MRU, Msd = r.Calc?.Msd,
            CelulasPlanilha = r.Entrada is { } en ? Celulas(en) : Array.Empty<string>(),
        };
    }

    public static string TextoBarras(LayoutVPJ L) =>
        string.Join(" + ", L.Barras.Select((n, i) => (n, i)).Where(t => t.n > 0).Select(t => $"{t.n}Ø{L.PhiBarras[t.i].ToString("0.#", Br)}"));

    public static string TextoBarrasCamadas(LayoutVPJ L) =>
        string.Join(" / ", L.Barras.Select((n, i) => n > 0 ? $"{n}Ø{L.PhiBarras[i].ToString("0.#", Br)}" : "—"));

    /// <summary>Entradas da solução nas células da planilha VP-J, para conferir à mão.</summary>
    public static List<string> Celulas(EntradaVPJ e)
    {
        string T(double v) => v.ToString("0.###", Br);
        var l = new List<string>
        {
            $"C32 h (lado menor) = {T(e.H)}   C29 bw = {T(e.Bw)}   K41 lado maior = {T(e.HMaior)}   C3 vão = {T(e.Vao)} m",
            $"K38 larg. topo = {T(e.CanalTopo)}   K39 larg. fundo = {T(e.CanalFundo)}   K40 profund. = {T(e.CanalProf)} cm",
            $"C39 laje esq. = {e.LajeE}   F39 rev = {T(e.RevE)}   G39 acd = {T(e.AcdE)}   H39 vão = {T(e.VaoLajeE)} m",
            $"C41 laje dir. = {e.LajeD}   F41 rev = {T(e.RevD)}   G41 acd = {T(e.AcdD)}   H41 vão = {T(e.VaoLajeD)} m   K43 capa das lajes = {T(e.CapaLaje)} cm",
            $"K44 SC-G1 = {T(e.ScG1)}   K45 SC-G2 = {T(e.ScG2)}   K46 SC-Q = {T(e.ScQ)} tf/m   C47 parede = {T(e.HPar)} m   B81 uso = {e.Uso}",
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

    private static ResumoResultadoJ Montar(StatusLinha st, string msg, List<string> todos, bool trocou = false)
    {
        todos = todos.Distinct().ToList();
        var atencao = todos.Where(a => !Informativo(a)).ToList();
        var destaque = st is StatusLinha.NaoPassa or StatusLinha.Erro ? DestaqueLinha.Vermelho
                     : st == StatusLinha.Passa && (trocou || atencao.Count > 0) ? DestaqueLinha.Laranja
                     : DestaqueLinha.Nenhum;
        return new ResumoResultadoJ { Status = st, Destaque = destaque, Mensagem = msg, TrocouSecao = trocou, Avisos = atencao, TodosAvisos = todos };
    }
}
