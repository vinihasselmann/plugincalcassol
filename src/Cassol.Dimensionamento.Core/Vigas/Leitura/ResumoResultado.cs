using System.Globalization;
using Cassol.Dimensionamento.Core.Vigas.VPL;

namespace Cassol.Dimensionamento.Core.Vigas.Leitura;

public enum StatusLinha { Pendente, Passa, NaoPassa, Erro }

/// <summary>Cor da linha na janela de dimensionamento: vermelho = não passou/erro; laranja = troca de seção ou aviso.</summary>
public enum DestaqueLinha { Nenhum, Laranja, Vermelho }

/// <summary>Uma linha da tabela de dimensionamento (texto pronto para a UI; sem WPF).</summary>
public sealed record ResumoResultado
{
    public StatusLinha Status { get; init; }
    public DestaqueLinha Destaque { get; init; }
    public string StatusTexto => Status switch
    {
        StatusLinha.Passa => "PASSA", StatusLinha.NaoPassa => "NÃO PASSA", StatusLinha.Erro => "ERRO", _ => "—",
    };
    /// <summary>Laje do pior caso (cenário escolhido).</summary>
    public string LajeEscolhida { get; init; } = "";
    public string SecaoFinal { get; init; } = "";
    public bool TrocouSecao { get; init; }
    /// <summary>"SEM protensão" | "COM protensão" | "".</summary>
    public string Protensao { get; init; } = "";
    /// <summary>Cordoalhas Ø12,7 por camada, ex. "6 / 2 / 0".</summary>
    public string Cordoalhas { get; init; } = "";
    /// <summary>Barras inferiores por camada, ex. "2Ø25 + 2Ø20".</summary>
    public string Barras { get; init; } = "";
    public double? C143 { get; init; }
    public double? H140 { get; init; }
    public double? TaxaCA { get; init; }
    public double? TaxaCP { get; init; }
    public double? MruMsd { get; init; }
    public double? Custo { get; init; }
    /// <summary>"aumentar/reduzir seção para …", motivo de não passar ou erro.</summary>
    public string Mensagem { get; init; } = "";
    /// <summary>Não passou: por que a tentativa exibida reprova (e a melhor com protensão, se for outra).</summary>
    public IReadOnlyList<string> Motivos { get; init; } = Array.Empty<string>();
    /// <summary>Avisos que pedem atenção (sem os informativos).</summary>
    public IReadOnlyList<string> Avisos { get; init; } = Array.Empty<string>();
    /// <summary>Todos os avisos, inclusive os informativos (histograma de comprimentos, piso in loco ignorado).</summary>
    public IReadOnlyList<string> TodosAvisos { get; init; } = Array.Empty<string>();

    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Aviso só informativo (não pinta a linha de laranja).</summary>
    public static bool Informativo(string aviso) =>
        aviso.StartsWith("comprimentos diferentes", StringComparison.Ordinal) ||
        (aviso.StartsWith("viga ", StringComparison.Ordinal) && aviso.Contains("do outro lado ignorado", StringComparison.Ordinal)) ||
        aviso.StartsWith("pior caso:", StringComparison.Ordinal);

    /// <summary>Por que a marca não pode ser dimensionada; null se está pronta.</summary>
    public static string? MotivoNaoPronto(GrupoViga g) =>
        g.EntradaBase is null ? "seção incompleta no modelo (ver avisos)"
        : g.EntradaBase.Vao <= 0 ? "sem vão de cálculo — informar nas entradas"
        : g.Cenarios.Count == 0 ? "sem laje LP — informar nas entradas"
        : !g.Cenarios.Any(c => !c.Incompativel) ? "só lajes incompatíveis com o assento — separar a marca ou corrigir o modelo"
        : null;

    /// <summary>Linha antes do dimensionamento: pendente, ou ERRO se a marca não está pronta.</summary>
    public static ResumoResultado Inicial(GrupoViga g) =>
        MotivoNaoPronto(g) is { } m ? DeErro(g, m) : Montar(StatusLinha.Pendente, "", AvisosGrupo(g));

    public static ResumoResultado DeErro(GrupoViga g, string erro) =>
        Montar(StatusLinha.Erro, erro, AvisosGrupo(g));

    /// <summary>Linha a partir do resultado do DimensionadorGrupo.</summary>
    public static ResumoResultado De(GrupoViga g, ResultadoGrupo rg, ConfigOtimizador? cfg = null)
    {
        cfg ??= new ConfigOtimizador();
        var todos = AvisosGrupo(g).Concat(rg.Avisos).ToList();
        if (rg.Escolhido is not { } esc)
            return Montar(StatusLinha.Erro, rg.Avisos.FirstOrDefault() ?? "sem resultado", todos);

        var r = esc.Resultado;
        todos.AddRange(r.Avisos.Where(a => a != r.Mensagem));
        var status = r.Passou ? StatusLinha.Passa : StatusLinha.NaoPassa;
        bool trocou = r.Secao is not null && r.SecaoOriginal.Length > 0 && r.Secao.Nome != r.SecaoOriginal;
        var linha = Montar(status, r.Mensagem, todos, trocou);
        var motivos = new List<string>();
        if (!r.Passou && r.Calc is { } rc && r.Layout is { } rl)
        {
            motivos.Add($"tentativa exibida {r.Secao?.Nome} {(rl.NCord > 0 ? "COM" : "SEM")} protensão " +
                        $"(cord {string.Join("/", rl.Cord)}, barras {TextoBarras(rl)}): " +
                        string.Join("; ", OtimizadorVPL.MotivosReprovacao(rc, rl, cfg)));
            if (rl.NCord == 0 && r.MelhorComProtensao is { } mp)
                motivos.Add($"melhor tentativa COM protensão {mp.Secao.Nome} (cord {string.Join("/", mp.Layout.Cord)}, " +
                            $"barras {TextoBarras(mp.Layout)}): " + string.Join("; ", OtimizadorVPL.MotivosReprovacao(mp.Calc, mp.Layout, cfg)));
            else if (rl.NCord == 0)
                motivos.Add("nenhuma combinação com cordoalhas pôde ser calculada");
        }
        return linha with
        {
            Motivos = motivos,
            LajeEscolhida = esc.Cenario.Laje.Rotulo,
            SecaoFinal = r.Secao?.Nome ?? "",
            Protensao = r.Modo switch { "CP" => "COM protensão", "CA" => "SEM protensão", _ => "" },
            Cordoalhas = r.Layout is { } L ? string.Join(" / ", L.Cord) : "",
            Barras = r.Layout is { } L2 ? TextoBarras(L2) : "",
            C143 = r.Calc?.C143, H140 = r.Calc?.H140,
            TaxaCA = r.Calc?.TxPassiva, TaxaCP = r.Calc?.TxProt,
            MruMsd = r.Calc is { Msd: > 0 } c ? c.MRU / c.Msd : null,
            Custo = r.Calc?.Custo,
        };
    }

    public static string TextoBarras(LayoutVPL L) =>
        string.Join(" + ", L.Barras.Select((n, i) => (n, i)).Where(t => t.n > 0)
                             .Select(t => $"{t.n}Ø{L.PhiBarras[t.i].ToString("0.#", Br)}"));

    private static List<string> AvisosGrupo(GrupoViga g) =>
        g.Avisos.Concat(g.Cenarios.Where(c => !c.Incompativel).SelectMany(c => c.Avisos)).ToList();

    private static ResumoResultado Montar(StatusLinha st, string msg, List<string> todos, bool trocou = false)
    {
        todos = todos.Distinct().ToList();
        var atencao = todos.Where(a => !Informativo(a)).ToList();
        var destaque = st is StatusLinha.NaoPassa or StatusLinha.Erro ? DestaqueLinha.Vermelho
                     : st == StatusLinha.Passa && (trocou || atencao.Count > 0) ? DestaqueLinha.Laranja
                     : DestaqueLinha.Nenhum;
        return new ResumoResultado
        {
            Status = st, Destaque = destaque, Mensagem = msg, TrocouSecao = trocou, Avisos = atencao, TodosAvisos = todos,
        };
    }
}
