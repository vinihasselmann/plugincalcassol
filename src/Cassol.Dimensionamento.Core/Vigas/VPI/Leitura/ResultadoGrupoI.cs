using System.Globalization;
using Cassol.Dimensionamento.Core.Vigas.Leitura;

namespace Cassol.Dimensionamento.Core.Vigas.VPI.Leitura;

public sealed record AvaliacaoCenarioI(CenarioI Cenario, ResultadoOtimizacaoI Resultado);

public sealed record ResultadoGrupoI(IReadOnlyList<AvaliacaoCenarioI> Avaliacoes, AvaliacaoCenarioI? Escolhido,
                                     IReadOnlyList<string> Avisos);

/// <summary>Pior caso entre os pares de lajes da marca (mesma regra P18 da L/T), com conferência cruzada.</summary>
public static class DimensionadorGrupoI
{
    /// <summary>Tetos da I (<see cref="PadroesVPI.LimitesEfetivos"/>) aplicados à config.</summary>
    public static ConfigOtimizadorI ComLimites(ConfigOtimizadorI cfg, LimitesTaxa lim) => cfg with
    {
        TaxaPassivaMax = lim.PassivaMax, TaxaPassivaMaxSemProtensao = lim.PassivaMaxSemProtensao, TaxaProtendidaMax = lim.ProtendidaMax,
    };

    /// <summary>&lt; 0 se a é mais exigente: não passou &gt; maior h &gt; maior área &gt; maior taxa CP &gt; maior taxa CA.</summary>
    public static int CompararExigencia(ResultadoOtimizacaoI a, ResultadoOtimizacaoI b)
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

    public static ResultadoGrupoI Dimensionar(GrupoVigaI grupo, ConfigOtimizadorI? cfg = null)
    {
        cfg ??= new ConfigOtimizadorI();
        if (grupo.Bloqueio is not null)
            return new ResultadoGrupoI(Array.Empty<AvaliacaoCenarioI>(), null, new[] { grupo.Bloqueio });
        var avals = grupo.Cenarios.Where(c => !c.Incompleto)
                         .Select(c => new AvaliacaoCenarioI(c, OtimizadorVPI.Dimensionar(c.Entrada, cfg))).ToList();
        if (avals.Count == 0) return new ResultadoGrupoI(avals, null, new[] { "sem par de lajes completo para dimensionar" });
        var escolhido = avals.Select((a, i) => (a, i))
                             .OrderBy(t => t.a.Resultado, Comparer<ResultadoOtimizacaoI>.Create(CompararExigencia))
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
        return new ResultadoGrupoI(avals, escolhido, avisos);
    }

    public static bool Atende(EntradaVPI cenario, SecaoI secao, LayoutVPI layout, ConfigOtimizadorI cfg)
    {
        try
        {
            var r = MotorVPI.Calcular(OtimizadorVPI.Montar(cenario, secao, layout, cfg));
            return OtimizadorVPI.Aprovado(r, layout, cfg);
        }
        catch (Exception ex) when (ex is DivideByZeroException or ArgumentException or KeyNotFoundException)
        {
            return false;
        }
    }
}

/// <summary>Linha da tabela de dimensionamento da I (texto pronto para a UI). Reusa StatusLinha/DestaqueLinha da L.</summary>
public sealed record ResumoResultadoI
{
    public StatusLinha Status { get; init; }
    public DestaqueLinha Destaque { get; init; }
    public string StatusTexto => Status switch
    {
        StatusLinha.Passa => "PASSA", StatusLinha.NaoPassa => "NÃO PASSA", StatusLinha.Erro => "ERRO", _ => "—",
    };
    public string LajesEscolhidas { get; init; } = "";
    public string SecaoFinal { get; init; } = "";
    public string Forma { get; init; } = "";
    public bool TrocouSecao { get; init; }
    public string Protensao { get; init; } = "";
    public string Cordoalhas { get; init; } = "";
    public string Barras { get; init; } = "";
    public string BarrasCamadas { get; init; } = "";
    /// <summary>σinf ELS-D (faixa RI2: −5 … +5).</summary>
    public double? C221 { get; init; }
    public double? TaxaCA { get; init; }
    public double? TaxaCP { get; init; }
    public double? MruMsd { get; init; }
    public double? Mru { get; init; }
    public double? Msd { get; init; }
    public IReadOnlyList<string> CelulasPlanilha { get; init; } = Array.Empty<string>();
    public string Mensagem { get; init; } = "";
    public IReadOnlyList<string> Motivos { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> Avisos { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> TodosAvisos { get; init; } = Array.Empty<string>();

    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    public static bool Informativo(string aviso) =>
        aviso.StartsWith("comprimentos diferentes", StringComparison.Ordinal) || aviso.StartsWith("pior caso:", StringComparison.Ordinal)
        || aviso.StartsWith("cobertura:", StringComparison.Ordinal);

    public static string? MotivoNaoPronto(GrupoVigaI g) =>
        g.Bloqueio is { } b ? $"{b} — não dimensionada"
        : g.EntradaBase is null ? "seção incompleta no modelo (ver avisos)"
        : g.EntradaBase.Vao <= 0 ? "sem vão de cálculo — informar nas entradas"
        : g.Cenarios.Count == 0 ? "sem laje LP — informar nas entradas"
        : !g.Cenarios.Any(c => !c.Incompleto) ? "I com laje só de um lado — informar a outra laje nas entradas"
        : null;

    public static ResumoResultadoI Inicial(GrupoVigaI g) =>
        MotivoNaoPronto(g) is { } m ? DeErro(g, m) : Montar(StatusLinha.Pendente, "", AvisosGrupo(g));

    public static ResumoResultadoI DeErro(GrupoVigaI g, string erro) => Montar(StatusLinha.Erro, erro, AvisosGrupo(g));

    public static ResumoResultadoI De(GrupoVigaI g, ResultadoGrupoI rg, ConfigOtimizadorI? cfg = null)
    {
        cfg ??= new ConfigOtimizadorI();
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
                        string.Join("; ", OtimizadorVPI.MotivosReprovacao(rc, rl, cfg)));
        return linha with
        {
            Motivos = motivos,
            LajesEscolhidas = esc.Cenario.Rotulo,
            SecaoFinal = r.Secao?.Nome ?? "",
            Forma = r.Secao?.Forma ?? "",
            Protensao = r.Modo switch { "CP" => "COM protensão", "CA" => "SEM protensão", _ => "" },
            Cordoalhas = r.Layout is { } L ? string.Join(" / ", L.Cord) : "",
            Barras = r.Layout is { } L2 ? TextoBarras(L2) : "",
            BarrasCamadas = r.Layout is { } L3 ? TextoBarrasCamadas(L3) : "",
            C221 = r.Calc?.C221, TaxaCA = r.Calc?.TxPassiva, TaxaCP = r.Calc?.TxProt,
            MruMsd = r.Calc is { Msd: > 0 } c ? c.MRU / c.Msd : null, Mru = r.Calc?.MRU, Msd = r.Calc?.Msd,
            CelulasPlanilha = r.Entrada is { } en ? Celulas(en) : Array.Empty<string>(),
        };
    }

    public static string TextoBarras(LayoutVPI L) =>
        string.Join(" + ", L.Barras.Select((n, i) => (n, i)).Where(t => t.n > 0).Select(t => $"{t.n}Ø{L.PhiBarras[t.i].ToString("0.#", Br)}"));

    public static string TextoBarrasCamadas(LayoutVPI L) =>
        string.Join(" / ", L.Barras.Select((n, i) => n > 0 ? $"{n}Ø{L.PhiBarras[i].ToString("0.#", Br)}" : "—"));

    /// <summary>Entradas da solução nas células da planilha VP-I (docs/02-planilha-VPI.md), para conferir à mão.</summary>
    public static List<string> Celulas(EntradaVPI e)
    {
        string T(double v) => v.ToString("0.###", Br);
        var l = new List<string>
        {
            $"C41 bs = {T(e.Bs)}   C42 bw = {T(e.Bw)}   C43 ba = {T(e.Ba)}   C44:C48 h = {T(e.H1)} / {T(e.H2)} / {T(e.H3)} / {T(e.H4)} / {T(e.H5)}   C51 capa = {T(e.Capa)}   C52 b.capa = {T(e.BCapa)}",
            $"C6 vão = {T(e.Vao)} m   C63 {e.LajeE} (vão {T(e.VaoLajeE)} m, rev {T(e.RevE)}, acd {T(e.AcdE)})   C64 {e.LajeD} (vão {T(e.VaoLajeD)} m, rev {T(e.RevD)}, acd {T(e.AcdD)})",
            $"C56 SC-G1 = {T(e.ScG1)}   C57 SC-G2 = {T(e.ScG2)}   C58 SC-Q = {T(e.ScQ)} tf/m   C67 eng.e = {T(e.EngE)}   C68 eng.d = {T(e.EngD)}   C76 parede = {T(e.HPar)} m   B121 uso = {e.Uso}",
        };
        for (int i = 0; i < 3; i++)
            l.Add($"D{147 + i}:E{147 + i} cordoalhas camada {i + 1} = {T(e.Cord[i].N)} Ø{T(e.Cord[i].Phi)}");
        l.Add($"D152:E152 cordoalha sup. (CABO S.) = {T(e.CordSup.N)} Ø{T(e.CordSup.Phi)}");
        for (int i = 0; i < 3; i++)
            l.Add($"C{181 + i}:E{181 + i} barras camada {i + 1} = ys {T(e.Barras[i].Ys)} cm, {T(e.Barras[i].N)} Ø{T(e.Barras[i].Phi)}" +
                  (e.Barras[i].N == 0 ? "   (zerar a camada)" : ""));
        l.Add($"D186:E186 barra sup. (BARRA SUP.) = {T(e.BarraSup.N)} Ø{T(e.BarraSup.Phi)}");
        return l;
    }

    private static List<string> AvisosGrupo(GrupoVigaI g) =>
        g.Avisos.Concat(g.Cenarios.Where(c => !c.Incompleto).SelectMany(c => c.Avisos)).ToList();

    private static ResumoResultadoI Montar(StatusLinha st, string msg, List<string> todos, bool trocou = false)
    {
        todos = todos.Distinct().ToList();
        var atencao = todos.Where(a => !Informativo(a)).ToList();
        var destaque = st is StatusLinha.NaoPassa or StatusLinha.Erro ? DestaqueLinha.Vermelho
                     : st == StatusLinha.Passa && (trocou || atencao.Count > 0) ? DestaqueLinha.Laranja
                     : DestaqueLinha.Nenhum;
        return new ResumoResultadoI { Status = st, Destaque = destaque, Mensagem = msg, TrocouSecao = trocou, Avisos = atencao, TodosAvisos = todos };
    }
}
