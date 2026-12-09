using System.Globalization;
using Cassol.Dimensionamento.Core.Catalogo;
using Cassol.Dimensionamento.Core.Vigas.Leitura;

namespace Cassol.Dimensionamento.Core.Vigas.VPT.Leitura;

public sealed record AvaliacaoCenarioT(CenarioT Cenario, ResultadoOtimizacaoT Resultado);

public sealed record ResultadoGrupoT(IReadOnlyList<AvaliacaoCenarioT> Avaliacoes, AvaliacaoCenarioT? Escolhido,
                                     IReadOnlyList<string> Avisos);

/// <summary>Pior caso entre os pares de lajes da marca (mesma regra P18 da L), com conferência cruzada.</summary>
public static class DimensionadorGrupoT
{
    /// <summary>Tetos de taxa da tipologia "T" (padroes_projeto.json + arquivo do usuário) aplicados à config.</summary>
    public static ConfigOtimizadorT ComLimites(ConfigOtimizadorT cfg, LimitesTaxa lim) => cfg with
    {
        TaxaPassivaMax = lim.PassivaMax, TaxaPassivaMaxSemProtensao = lim.PassivaMaxSemProtensao, TaxaProtendidaMax = lim.ProtendidaMax,
    };

    /// <summary>&lt; 0 se a é mais exigente: não passou &gt; maior h &gt; maior área &gt; maior taxa CP &gt; maior taxa CA.</summary>
    public static int CompararExigencia(ResultadoOtimizacaoT a, ResultadoOtimizacaoT b)
    {
        int c = a.Passou.CompareTo(b.Passou);
        if (c != 0) return c;
        c = -(a.Secao?.H ?? 0).CompareTo(b.Secao?.H ?? 0);
        if (c != 0) return c;
        c = -(a.Secao?.Area ?? 0).CompareTo(b.Secao?.Area ?? 0);
        if (c != 0) return c;
        c = -(a.Calc?.TxProt ?? 0).CompareTo(b.Calc?.TxProt ?? 0);
        if (c != 0) return c;
        return -(a.Calc?.TxPassiva ?? 0).CompareTo(b.Calc?.TxPassiva ?? 0);
    }

    public static ResultadoGrupoT Dimensionar(GrupoVigaT grupo, ConfigOtimizadorT? cfg = null, CatalogoSecoes? catalogo = null)
    {
        cfg ??= new ConfigOtimizadorT();
        var avals = grupo.Cenarios.Where(c => !c.Incompleto)
                         .Select(c => new AvaliacaoCenarioT(c, OtimizadorVPT.Dimensionar(c.Entrada, cfg, catalogo))).ToList();
        if (avals.Count == 0) return new ResultadoGrupoT(avals, null, new[] { "sem par de lajes completo para dimensionar" });
        var escolhido = avals.Select((a, i) => (a, i))
                             .OrderBy(t => t.a.Resultado, Comparer<ResultadoOtimizacaoT>.Create(CompararExigencia))
                             .ThenBy(t => t.i).First().a;
        var avisos = new List<string>();
        if (avals.Count > 1)
        {
            avisos.Add($"pior caso: {escolhido.Cenario.Rotulo}");
            var r = escolhido.Resultado;
            if (r.Secao is not null && r.Layout is not null)
                foreach (var outro in avals.Where(a => !ReferenceEquals(a, escolhido)))
                    if (!Atende(outro.Cenario.Entrada, r.Secao, r.Layout, cfg))
                        avisos.Add($"a solução de {escolhido.Cenario.Rotulo} ({r.Secao.Nome}) NÃO atende {outro.Cenario.Rotulo} — conferir");
        }
        return new ResultadoGrupoT(avals, escolhido, avisos);
    }

    public static bool Atende(EntradaVPT cenario, SecaoT secao, LayoutVPT layout, ConfigOtimizadorT cfg)
    {
        try
        {
            var r = MotorVPT.Calcular(OtimizadorVPT.Montar(cenario, secao, layout, cfg));
            return OtimizadorVPT.Aprovado(r, layout, cfg);
        }
        catch (Exception ex) when (ex is DivideByZeroException or ArgumentException or KeyNotFoundException)
        {
            return false;
        }
    }
}

/// <summary>Linha da tabela de dimensionamento da T (texto pronto para a UI). Reusa StatusLinha/DestaqueLinha da L.</summary>
public sealed record ResumoResultadoT
{
    public StatusLinha Status { get; init; }
    public DestaqueLinha Destaque { get; init; }
    public string StatusTexto => Status switch
    {
        StatusLinha.Passa => "PASSA", StatusLinha.NaoPassa => "NÃO PASSA", StatusLinha.Erro => "ERRO", _ => "—",
    };
    public string LajesEscolhidas { get; init; } = "";
    public string SecaoFinal { get; init; } = "";
    public bool TrocouSecao { get; init; }
    public string Protensao { get; init; } = "";
    public string Cordoalhas { get; init; } = "";
    public string Barras { get; init; } = "";
    public string BarrasCamadas { get; init; } = "";
    public double? C228 { get; init; }
    public double? H223 { get; init; }
    public double? TaxaCA { get; init; }
    public double? TaxaCP { get; init; }
    public double? MruMsd { get; init; }
    public double? Mru { get; init; }
    public double? Msd { get; init; }
    public double? Custo { get; init; }
    public IReadOnlyList<string> CelulasPlanilha { get; init; } = Array.Empty<string>();
    public string Mensagem { get; init; } = "";
    public IReadOnlyList<string> Motivos { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> Avisos { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> TodosAvisos { get; init; } = Array.Empty<string>();

    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    public static bool Informativo(string aviso) =>
        aviso.StartsWith("comprimentos diferentes", StringComparison.Ordinal) || aviso.StartsWith("pior caso:", StringComparison.Ordinal)
        || aviso.StartsWith("cobertura:", StringComparison.Ordinal);

    public static string? MotivoNaoPronto(GrupoVigaT g) =>
        g.EntradaBase is null ? "seção incompleta no modelo (ver avisos)"
        : g.EntradaBase.Vao <= 0 ? "sem vão de cálculo — informar nas entradas"
        : g.Cenarios.Count == 0 ? "sem laje LP — informar nas entradas"
        : !g.Cenarios.Any(c => !c.Incompleto) ? "T com laje só de um lado — informar a outra laje nas entradas"
        : null;

    public static ResumoResultadoT Inicial(GrupoVigaT g) =>
        MotivoNaoPronto(g) is { } m ? DeErro(g, m) : Montar(StatusLinha.Pendente, "", AvisosGrupo(g));

    public static ResumoResultadoT DeErro(GrupoVigaT g, string erro) => Montar(StatusLinha.Erro, erro, AvisosGrupo(g));

    public static ResumoResultadoT De(GrupoVigaT g, ResultadoGrupoT rg, ConfigOtimizadorT? cfg = null)
    {
        cfg ??= new ConfigOtimizadorT();
        var todos = AvisosGrupo(g).Concat(rg.Avisos).ToList();
        if (rg.Escolhido is not { } esc) return Montar(StatusLinha.Erro, rg.Avisos.FirstOrDefault() ?? "sem resultado", todos);
        var r = esc.Resultado;
        todos.AddRange(r.Avisos.Where(a => a != r.Mensagem));
        var status = r.Passou ? StatusLinha.Passa : StatusLinha.NaoPassa;
        bool trocou = r.Secao is not null && r.SecaoOriginal.Length > 0 && r.Secao.Nome != r.SecaoOriginal;
        var linha = Montar(status, r.Mensagem, todos, trocou);
        var motivos = new List<string>();
        if (!r.Passou && r.Calc is { } rc && r.Layout is { } rl)
            motivos.Add($"tentativa exibida {r.Secao?.Nome} {(rl.NCord > 0 ? "COM" : "SEM")} protensão " +
                        $"(cord {string.Join("/", rl.Cord)}, barras {TextoBarras(rl)}): " +
                        string.Join("; ", OtimizadorVPT.MotivosReprovacao(rc, rl, cfg)));
        return linha with
        {
            Motivos = motivos,
            LajesEscolhidas = esc.Cenario.Rotulo,
            SecaoFinal = r.Secao?.Nome ?? "",
            Protensao = r.Modo switch { "CP" => "COM protensão", "CA" => "SEM protensão", _ => "" },
            Cordoalhas = r.Layout is { } L ? string.Join(" / ", L.Cord) : "",
            Barras = r.Layout is { } L2 ? TextoBarras(L2) : "",
            BarrasCamadas = r.Layout is { } L3 ? TextoBarrasCamadas(L3) : "",
            C228 = r.Calc?.C228, H223 = r.Calc?.H223, TaxaCA = r.Calc?.TxPassiva, TaxaCP = r.Calc?.TxProt,
            MruMsd = r.Calc is { Msd: > 0 } c ? c.MRU / c.Msd : null, Mru = r.Calc?.MRU, Msd = r.Calc?.Msd, Custo = r.Calc?.Custo,
            CelulasPlanilha = r.Entrada is { } en ? Celulas(en) : Array.Empty<string>(),
        };
    }

    public static string TextoBarras(LayoutVPT L) =>
        string.Join(" + ", L.Barras.Select((n, i) => (n, i)).Where(t => t.n > 0).Select(t => $"{t.n}Ø{L.PhiBarras[t.i].ToString("0.#", Br)}"));

    public static string TextoBarrasCamadas(LayoutVPT L) =>
        string.Join(" / ", L.Barras.Select((n, i) => n > 0 ? $"{n}Ø{L.PhiBarras[i].ToString("0.#", Br)}" : "—"));

    /// <summary>Entradas da solução nas células da planilha VP-T (docs/02-planilha-VPT.md), para conferir à mão.</summary>
    public static List<string> Celulas(EntradaVPT e)
    {
        string T(double v) => v.ToString("0.###", Br);
        var l = new List<string>
        {
            $"C38 bw = {T(e.Bw)}   C39 h.1 = {T(e.H1)}   C40 h.2 = {T(e.H2)}   C41 h.3 = {T(e.H3)}   C42 hc = {T(e.Hc)}   C46 capa = {T(e.Capa)}   C47 b.capa = {T(e.BCapa)}",
            $"C6 vão = {T(e.Vao)} m   C67 {e.LajeE} (vão {T(e.VaoLajeE)} m, rev {T(e.RevE)}, acd {T(e.AcdE)})   C68 {e.LajeD} (vão {T(e.VaoLajeD)} m, rev {T(e.RevD)}, acd {T(e.AcdD)})",
            $"C71 eng.e = {T(e.EngE)}   C72 eng.d = {T(e.EngD)}   C81 parede = {T(e.HPar)} m   B128 uso = {e.Uso}",
        };
        for (int i = 0; i < 3; i++)
            l.Add($"D{153 + i}:E{153 + i} cordoalhas camada {i + 1} = {T(e.Cord[i].N)} Ø{T(e.Cord[i].Phi)}");
        l.Add($"D158:E158 cordoalha sup. (CABO EQ.) = {T(e.CordSup.N)} Ø{T(e.CordSup.Phi)}");
        for (int i = 0; i < 3; i++)
            l.Add($"C{188 + i}:E{188 + i} barras camada {i + 1} = ys {T(e.Barras[i].Ys)} cm, {T(e.Barras[i].N)} Ø{T(e.Barras[i].Phi)}" +
                  (e.Barras[i].N == 0 ? "   (zerar a camada)" : ""));
        l.Add($"D193:E193 barra sup. (BARRA SUP.) = {T(e.BarraSup.N)} Ø{T(e.BarraSup.Phi)}");
        return l;
    }

    private static List<string> AvisosGrupo(GrupoVigaT g) =>
        g.Avisos.Concat(g.Cenarios.Where(c => !c.Incompleto).SelectMany(c => c.Avisos)).ToList();

    private static ResumoResultadoT Montar(StatusLinha st, string msg, List<string> todos, bool trocou = false)
    {
        todos = todos.Distinct().ToList();
        var atencao = todos.Where(a => !Informativo(a)).ToList();
        var destaque = st is StatusLinha.NaoPassa or StatusLinha.Erro ? DestaqueLinha.Vermelho
                     : st == StatusLinha.Passa && (trocou || atencao.Count > 0) ? DestaqueLinha.Laranja
                     : DestaqueLinha.Nenhum;
        return new ResumoResultadoT { Status = st, Destaque = destaque, Mensagem = msg, TrocouSecao = trocou, Avisos = atencao, TodosAvisos = todos };
    }
}
