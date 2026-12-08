using System.Globalization;
using Cassol.Dimensionamento.Core.LajeAlveolar;
using Cassol.Dimensionamento.Core.Vigas.VPI;
using Cassol.Dimensionamento.Core.Vigas.VPL;
using Cassol.Dimensionamento.Core.Vigas.VPR;
using Cassol.Dimensionamento.Core.Vigas.VPT;

namespace Cassol.Dimensionamento.Core.Memorial;

public enum TipologiaMemorial { L, T, I, R, LP }

/// <summary>Dados da aba "Plugin" do memorial e da linha do resumo.</summary>
public sealed record InfoMemorial
{
    public string Obra { get; init; } = "";
    public string Marca { get; init; } = "";
    public int NPecas { get; init; }
    public string Secao { get; init; } = "";
    public string Laje { get; init; } = "";
    public double? VaoM { get; init; }
    public string ArmaduraAtiva { get; init; } = "";
    public string ArmaduraPassiva { get; init; } = "";
    public double? TaxaCP { get; init; }
    public double? TaxaCA { get; init; }
    public string Resultado { get; init; } = "";
    public IReadOnlyList<string> Avisos { get; init; } = Array.Empty<string>();
    /// <summary>O que a planilha não representa (ex.: cargas pontuais da T/I — extensão do plugin).</summary>
    public IReadOnlyList<string> Observacoes { get; init; } = Array.Empty<string>();
    /// <summary>Vigas apoiadas nesta viga: "V01: X=4,50 m; G1=…; G2=…; Q=… tf" (2026-12-07, só informativo).</summary>
    public IReadOnlyList<string> VigasApoiadas { get; init; } = Array.Empty<string>();
    public string Versao { get; init; } = "";
    public DateTime Data { get; init; } = DateTime.Now;
}

/// <summary>Uma célula de entrada da planilha: número ou texto.</summary>
public readonly record struct CelulaEntrada(string Celula, double? Numero, string? Texto)
{
    public static CelulaEntrada N(string c, double v) => new(c, v, null);
    public static CelulaEntrada T(string c, string v) => new(c, null, v);
}

/// <summary>
/// Memoriais = a própria planilha Cassol preenchida (docs/15-memoriais.md, ME1–ME4). Células de entrada = as dos validadores
/// (tests/validar_excel*.py, conferidas no Excel); planilhas-modelo embutidas (as mesmas de referencias/). Só lê as entradas
/// finais (motores/otimizadores não são tocados).
/// </summary>
public static class Memoriais
{
    public const string AbaPlugin = "Plugin";
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    public static readonly IReadOnlyDictionary<string, string> UsoTexto = new Dictionary<string, string>
    {
        ["residencial"] = "Locais em que não há predominancia de pesos de equipamentos que permaneçam fixos por longos periodos de tempo, nem de elevadas concentrações de pessoas.",
        ["comercial"] = "Locais em que há predominancia de pesos de equipamentos que permaneçam fixos por longos periodos de tempo, ou de elevadas concentrações de pessoas.",
        ["garagem"] = "Bibliotecas, arquivos, oficinas e garagens.",
    };

    public static string Aba(TipologiaMemorial t) => t switch
    {
        TipologiaMemorial.L or TipologiaMemorial.R => "VP-L",
        TipologiaMemorial.T => "Viga T Protendida",
        TipologiaMemorial.I => "Viga Protendida I",
        _ => "Plan1",
    };

    private static string Recurso(TipologiaMemorial t) => t switch
    {
        TipologiaMemorial.L or TipologiaMemorial.R => "Cassol.Dimensionamento.Core.modelo_vpl.xlsx",
        TipologiaMemorial.T => "Cassol.Dimensionamento.Core.modelo_vpt.xlsx",
        TipologiaMemorial.I => "Cassol.Dimensionamento.Core.modelo_vpi.xlsx",
        _ => "Cassol.Dimensionamento.Core.modelo_lp.xlsx",
    };

    /// <summary>Planilha-modelo embutida da tipologia.</summary>
    public static byte[] Modelo(TipologiaMemorial t)
    {
        using var s = typeof(Memoriais).Assembly.GetManifestResourceStream(Recurso(t))
                      ?? throw new InvalidOperationException($"planilha-modelo {t} não embutida");
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    // ---------------- JC5: memorial pela calculadora NBR (PREENCHIM+CONT) ----------------
    private static string RecursoNbr(string lp) => MotorLP.NormalizarLp(lp) switch
    {
        "LP20" => "Cassol.Dimensionamento.Core.modelo_lp20_nbr.xlsx",
        "LP26,5" => "Cassol.Dimensionamento.Core.modelo_lp265_nbr.xlsx",
        var x => throw new ArgumentException($"calculadora NBR só para LP20/LP26,5 (recebido {x})"),
    };

    /// <summary>A planilha da calculadora NBR desta LP está embutida? (fica fora do git — só no build do PC da empresa).</summary>
    public static bool TemModeloNbr(string lp) =>
        NbrLP.Secoes.Contains(MotorLP.NormalizarLp(lp))
        && typeof(Memoriais).Assembly.GetManifestResourceInfo(RecursoNbr(lp)) is not null;

    /// <summary>Usuário 2026-12-08: laje que só passa pela calculadora (alvéolos/continuidade) → o memorial é a planilha
    /// PREENCHIM+CONT preenchida com as entradas da verificação aprovada (mesmo processo da planilha simples).</summary>
    public static byte[] GerarNbr(VerificacaoNbrLP v, InfoMemorial info)
    {
        using var s = typeof(Memoriais).Assembly.GetManifestResourceStream(RecursoNbr(v.Lp))
                      ?? throw new InvalidOperationException($"planilha da calculadora NBR ({v.Lp}) não embutida neste build");
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        using var p = PlanilhaXlsx.Abrir(ms.ToArray());
        string aba = p.Abas.First(a => a.StartsWith("Calculadora", StringComparison.Ordinal));
        var celulas = v.Entradas.Select(kv => CelulaEntrada.N(kv.Key.StartsWith("C!", StringComparison.Ordinal) ? kv.Key[2..]
                                                                   : throw new InvalidOperationException($"entrada fora da Calculadora: {kv.Key}"), kv.Value));
        return Preencher(p, aba, celulas, TipologiaMemorial.LP, info);
    }

    private static string Uso(string uso) =>
        UsoTexto.TryGetValue(uso, out var t) ? t : throw new ArgumentException($"uso desconhecido: {uso}");

    // ---------------- células por tipologia ----------------
    public static List<CelulaEntrada> Celulas(EntradaVPL e)
    {
        var c = new List<CelulaEntrada>
        {
            CelulaEntrada.T("C2", e.Caa), CelulaEntrada.N("C3", e.Vao), CelulaEntrada.N("C4", e.Fck), CelulaEntrada.N("C5", e.Fckj),
            CelulaEntrada.N("C6", e.FckCp), CelulaEntrada.N("C7", e.Cob), CelulaEntrada.N("C10", e.Es), CelulaEntrada.N("C15", e.AlfaT),
            CelulaEntrada.N("C29", e.Bw), CelulaEntrada.N("C30", e.Bf), CelulaEntrada.N("C31", e.BCapa), CelulaEntrada.N("C32", e.H),
            CelulaEntrada.N("C33", e.Capa), CelulaEntrada.N("C34", e.Hs),
            CelulaEntrada.T("C39", e.Laje), CelulaEntrada.N("F39", e.Rev), CelulaEntrada.N("G39", e.Acd), CelulaEntrada.N("H39", e.VaoLaje),
            CelulaEntrada.N("C47", e.HPar), CelulaEntrada.T("B81", Uso(e.Uso)),
            CelulaEntrada.N("C103", e.FatPi), CelulaEntrada.N("C109", e.Dpi), CelulaEntrada.N("C112", e.Dps), CelulaEntrada.N("H128", e.FckMt),
            CelulaEntrada.N("C243", e.Frete),
        };
        Pontuais(c, e.Pontuais.Select(p => (p.X, p.G1, p.G2, p.Q)).ToList());
        Cord(c, 96, e.Cord.Select(k => (k.N, k.Phi)).ToList(), "D101", "E101", (e.CordSup.N, e.CordSup.Phi));
        Barras(c, 148, e.Barras.Select(b => (b.Ys, b.N, b.Phi)).ToList(), "D153", "E153", (e.BarraSup.N, e.BarraSup.Phi));
        return c;
    }

    /// <summary>R = planilha da L; a linha "sem laje" é o número 0 na planilha (tests/validar_excel_vpr.py).</summary>
    public static List<CelulaEntrada> Celulas(EntradaVPR e)
    {
        var c = new List<CelulaEntrada>
        {
            CelulaEntrada.T("C2", e.Caa), CelulaEntrada.N("C3", e.Vao), CelulaEntrada.N("C4", e.Fck), CelulaEntrada.N("C5", e.Fckj),
            CelulaEntrada.N("C6", e.FckCp), CelulaEntrada.N("C7", e.Cob), CelulaEntrada.N("C10", e.Es), CelulaEntrada.N("C15", e.AlfaT),
            CelulaEntrada.N("C29", e.Bw), CelulaEntrada.N("C30", e.Bf), CelulaEntrada.N("C31", e.BCapa), CelulaEntrada.N("C32", e.H),
            CelulaEntrada.N("C33", e.Capa), CelulaEntrada.N("C34", e.Hs),
            e.Laje == "0" ? CelulaEntrada.N("C39", 0) : CelulaEntrada.T("C39", e.Laje),
            CelulaEntrada.N("F39", e.Rev), CelulaEntrada.N("G39", e.Acd), CelulaEntrada.N("H39", e.VaoLaje),
            CelulaEntrada.N("C47", e.HPar), CelulaEntrada.T("B81", Uso(e.Uso)),
            CelulaEntrada.N("C103", e.FatPi), CelulaEntrada.N("C109", e.Dpi), CelulaEntrada.N("C112", e.Dps), CelulaEntrada.N("H128", e.FckMt),
            CelulaEntrada.N("C243", e.Frete),
        };
        Pontuais(c, e.Pontuais.Select(p => (p.X, p.G1, p.G2, p.Q)).ToList());
        Cord(c, 96, e.Cord.Select(k => (k.N, k.Phi)).ToList(), "D101", "E101", (e.CordSup.N, e.CordSup.Phi));
        Barras(c, 148, e.Barras.Select(b => (b.Ys, b.N, b.Phi)).ToList(), "D153", "E153", (e.BarraSup.N, e.BarraSup.Phi));
        return c;
    }

    public static List<CelulaEntrada> Celulas(EntradaVPT e)
    {
        var c = new List<CelulaEntrada>
        {
            CelulaEntrada.T("C5", e.Caa), CelulaEntrada.N("C6", e.Vao), CelulaEntrada.N("C7", e.Fck), CelulaEntrada.N("C8", e.Fckj),
            CelulaEntrada.N("C9", e.FckCp), CelulaEntrada.N("C10", e.Cob), CelulaEntrada.N("C13", e.Es), CelulaEntrada.N("C18", e.AlfaT),
            CelulaEntrada.N("C38", e.Bw), CelulaEntrada.N("C39", e.H1), CelulaEntrada.N("C40", e.H2), CelulaEntrada.N("C41", e.H3),
            CelulaEntrada.N("C42", e.Hc), CelulaEntrada.N("C46", e.Capa), CelulaEntrada.N("C47", e.BCapa),
            CelulaEntrada.T("C67", e.LajeE), CelulaEntrada.N("F67", e.RevE), CelulaEntrada.N("G67", e.AcdE), CelulaEntrada.N("H67", e.VaoLajeE),
            CelulaEntrada.T("C68", e.LajeD), CelulaEntrada.N("F68", e.RevD), CelulaEntrada.N("G68", e.AcdD), CelulaEntrada.N("H68", e.VaoLajeD),
            CelulaEntrada.N("C71", e.EngE), CelulaEntrada.N("C72", e.EngD), CelulaEntrada.N("C81", e.HPar), CelulaEntrada.N("C124", e.Qm),
            CelulaEntrada.T("B128", Uso(e.Uso)),
            CelulaEntrada.N("N158", e.FatPs), CelulaEntrada.N("C160", e.FatPi), CelulaEntrada.N("M162", e.Pista),
            CelulaEntrada.N("M163", e.Acomodacao), CelulaEntrada.N("C180", e.Pf),
            CelulaEntrada.N("H204", e.FckMt), CelulaEntrada.N("C205", e.SinfLimMt), CelulaEntrada.N("C223", e.SinfLimElsd),
            CelulaEntrada.N("C334", e.NRam), CelulaEntrada.N("C354", e.Frete),
        };
        Cord(c, 153, e.Cord.Select(k => (k.N, k.Phi)).ToList(), "D158", "E158", (e.CordSup.N, e.CordSup.Phi));
        Barras(c, 188, e.Barras.Select(b => (b.Ys, b.N, b.Phi)).ToList(), "D193", "E193", (e.BarraSup.N, e.BarraSup.Phi));
        return c;
    }

    public static List<CelulaEntrada> Celulas(EntradaVPI e)
    {
        var c = new List<CelulaEntrada>
        {
            CelulaEntrada.T("C5", e.Caa), CelulaEntrada.N("C6", e.Vao), CelulaEntrada.N("C7", e.Fck), CelulaEntrada.N("C8", e.Fckj),
            CelulaEntrada.N("C9", e.FckCp), CelulaEntrada.N("C10", e.Cob), CelulaEntrada.N("C13", e.Es), CelulaEntrada.N("C19", e.AlfaSec),
            CelulaEntrada.N("C41", e.Bs), CelulaEntrada.N("C42", e.Bw), CelulaEntrada.N("C43", e.Ba),
            CelulaEntrada.N("C44", e.H1), CelulaEntrada.N("C45", e.H2), CelulaEntrada.N("C46", e.H3), CelulaEntrada.N("C47", e.H4),
            CelulaEntrada.N("C48", e.H5), CelulaEntrada.N("C51", e.Capa), CelulaEntrada.N("C52", e.BCapa),
            CelulaEntrada.N("C56", e.ScG1), CelulaEntrada.N("C57", e.ScG2), CelulaEntrada.N("C58", e.ScQ),
            CelulaEntrada.T("C63", e.LajeE), CelulaEntrada.N("F63", e.RevE), CelulaEntrada.N("G63", e.AcdE), CelulaEntrada.N("H63", e.VaoLajeE),
            CelulaEntrada.T("C64", e.LajeD), CelulaEntrada.N("F64", e.RevD), CelulaEntrada.N("G64", e.AcdD), CelulaEntrada.N("H64", e.VaoLajeD),
            CelulaEntrada.N("C67", e.EngE), CelulaEntrada.N("C68", e.EngD), CelulaEntrada.N("C76", e.HPar), CelulaEntrada.N("C115", e.Qm),
            CelulaEntrada.T("B121", Uso(e.Uso)),
            CelulaEntrada.N("O152", e.FatPs), CelulaEntrada.N("C154", e.FatPi), CelulaEntrada.N("N156", e.Pista),
            CelulaEntrada.N("N157", e.Acomodacao), CelulaEntrada.N("C173", e.Pf),
            CelulaEntrada.N("H197", e.FckMt), CelulaEntrada.N("C198", e.SinfLimMt), CelulaEntrada.N("C216", e.SinfLimElsd),
            CelulaEntrada.N("C329", e.NRam),
        };
        Cord(c, 147, e.Cord.Select(k => (k.N, k.Phi)).ToList(), "D152", "E152", (e.CordSup.N, e.CordSup.Phi));
        Barras(c, 181, e.Barras.Select(b => (b.Ys, b.N, b.Phi)).ToList(), "D186", "E186", (e.BarraSup.N, e.BarraSup.Phi));
        return c;
    }

    public static List<CelulaEntrada> Celulas(EntradaLP e) => new()
    {
        CelulaEntrada.N("L3", e.Sc), CelulaEntrada.N("L4", e.Vao), CelulaEntrada.N("L5", e.Capa),
    };

    private static void Pontuais(List<CelulaEntrada> c, IReadOnlyList<(double X, double G1, double G2, double Q)> p)
    {
        if (p.Count > 2) throw new ArgumentException("a planilha tem 2 linhas de cargas pontuais (C44:F45)");
        for (int k = 0; k < 2; k++)
        {
            var v = k < p.Count ? p[k] : default;
            int r = 44 + k;
            c.Add(CelulaEntrada.N($"C{r}", v.X)); c.Add(CelulaEntrada.N($"D{r}", v.G1));
            c.Add(CelulaEntrada.N($"E{r}", v.G2)); c.Add(CelulaEntrada.N($"F{r}", v.Q));
        }
    }

    private static void Cord(List<CelulaEntrada> c, int linha, IReadOnlyList<(double N, double Phi)> cam, string cSupN, string cSupPhi,
                             (double N, double Phi) sup)
    {
        for (int k = 0; k < cam.Count; k++) { c.Add(CelulaEntrada.N($"D{linha + k}", cam[k].N)); c.Add(CelulaEntrada.N($"E{linha + k}", cam[k].Phi)); }
        c.Add(CelulaEntrada.N(cSupN, sup.N)); c.Add(CelulaEntrada.N(cSupPhi, sup.Phi));
    }

    private static void Barras(List<CelulaEntrada> c, int linha, IReadOnlyList<(double Ys, double N, double Phi)> cam, string cSupN,
                               string cSupPhi, (double N, double Phi) sup)
    {
        for (int k = 0; k < cam.Count; k++)
        {
            c.Add(CelulaEntrada.N($"C{linha + k}", cam[k].Ys)); c.Add(CelulaEntrada.N($"D{linha + k}", cam[k].N));
            c.Add(CelulaEntrada.N($"E{linha + k}", cam[k].Phi));
        }
        c.Add(CelulaEntrada.N(cSupN, sup.N)); c.Add(CelulaEntrada.N(cSupPhi, sup.Phi));
    }

    // ---------------- geração ----------------
    /// <summary>Copia a planilha-modelo, escreve as células, acrescenta a aba "Plugin" e marca o recálculo ao abrir.</summary>
    public static byte[] Gerar(TipologiaMemorial t, IEnumerable<CelulaEntrada> celulas, InfoMemorial info)
    {
        using var p = PlanilhaXlsx.Abrir(Modelo(t));
        return Preencher(p, Aba(t), celulas, t, info);
    }

    private static byte[] Preencher(PlanilhaXlsx p, string aba, IEnumerable<CelulaEntrada> celulas, TipologiaMemorial t, InfoMemorial info)
    {
        foreach (var c in celulas)
        {
            if (p.TemFormula(aba, c.Celula))
                throw new InvalidOperationException($"{aba}!{c.Celula} tem fórmula na planilha-modelo — não é célula de entrada");
            if (c.Texto is not null) p.Definir(aba, c.Celula, c.Texto);
            else p.Definir(aba, c.Celula, c.Numero!.Value);
        }
        p.AdicionarAba(AbaPlugin, LinhasPlugin(t, info), new double[] { 26, 110 });
        p.RecalcularAoAbrir();
        return p.Bytes();
    }

    public static byte[] Gerar(EntradaVPL e, InfoMemorial info) => Gerar(TipologiaMemorial.L, Celulas(e), info);
    public static byte[] Gerar(EntradaVPR e, InfoMemorial info) => Gerar(TipologiaMemorial.R, Celulas(e), info);
    public static byte[] Gerar(EntradaVPT e, InfoMemorial info) => Gerar(TipologiaMemorial.T, Celulas(e), Com(info, Pontuais(e.Pontuais.Select(x => (x.X, x.G1, x.G2, x.Q)))));
    public static byte[] Gerar(EntradaVPI e, InfoMemorial info) => Gerar(TipologiaMemorial.I, Celulas(e), Com(info, Pontuais(e.Pontuais.Select(x => (x.X, x.G1, x.G2, x.Q)))));
    public static byte[] Gerar(EntradaLP e, InfoMemorial info) => Gerar(TipologiaMemorial.LP, Celulas(e), info);

    /// <summary>T/I: cargas pontuais são extensão do plugin (a planilha não tem) — vira observação no memorial.</summary>
    public static string? Pontuais(IEnumerable<(double X, double G1, double G2, double Q)> p)
    {
        var ativas = p.Where(x => x.G1 != 0 || x.G2 != 0 || x.Q != 0).ToList();
        if (ativas.Count == 0) return null;
        return "Cargas pontuais consideradas pelo plugin e NÃO representadas nesta planilha (extensão do plugin, convenção da L, " +
               "biapoiada): " + string.Join("; ", ativas.Select(x => $"x = {F(x.X)} m: g1 {F(x.G1)} / g2 {F(x.G2)} / q {F(x.Q)} tf")) +
               ". Os esforços e verificações da planilha ficam SEM essas cargas — o resultado do plugin as inclui.";
    }

    private static InfoMemorial Com(InfoMemorial i, string? obs) => obs is null ? i : i with { Observacoes = i.Observacoes.Append(obs).ToList() };

    private static List<IReadOnlyList<object?>> LinhasPlugin(TipologiaMemorial t, InfoMemorial i)
    {
        var l = new List<IReadOnlyList<object?>>
        {
            new object?[] { "Memorial gerado pelo plugin Cassol Dimensionamento (Revit)" },
            new object?[] { "Os valores da planilha são recalculados pelo Excel ao abrir o arquivo." },
            Array.Empty<object?>(),
            new object?[] { "Obra", i.Obra },
            new object?[] { "Marca", i.Marca },
            new object?[] { "Tipologia", t == TipologiaMemorial.LP ? "Laje LP" : $"Viga {t}" + (t == TipologiaMemorial.R ? " (planilha da L)" : "") },
            new object?[] { "Peças", i.NPecas },
            new object?[] { "Seção", i.Secao },
            new object?[] { t == TipologiaMemorial.LP ? "LP / SC" : "Laje(s)", i.Laje },
            new object?[] { "Vão de cálculo (m)", i.VaoM is double v ? v : null },
            new object?[] { t == TipologiaMemorial.LP ? "Cabos" : "Armadura ativa", i.ArmaduraAtiva },
            new object?[] { "Armadura passiva", i.ArmaduraPassiva },
            new object?[] { "Taxa CP (kg/m³)", i.TaxaCP is double cp ? cp : null },
            new object?[] { t == TipologiaMemorial.LP ? "Taxa CA (kg/m², continuidade)" : "Taxa CA (kg/m³)", i.TaxaCA is double ca ? ca : null },
            new object?[] { "Resultado do plugin", i.Resultado },
            new object?[] { "Data", i.Data.ToString("dd/MM/yyyy HH:mm", Br) },
            new object?[] { "Versão do plugin", i.Versao },
        };
        if (i.Observacoes.Count > 0)
        {
            l.Add(Array.Empty<object?>());
            l.Add(new object?[] { "ATENÇÃO" });
            l.AddRange(i.Observacoes.Select(o => (IReadOnlyList<object?>)new object?[] { "", o }));
        }
        if (i.Avisos.Count > 0)
        {
            l.Add(Array.Empty<object?>());
            l.Add(new object?[] { "Avisos" });
            l.AddRange(i.Avisos.Select(a => (IReadOnlyList<object?>)new object?[] { "", a }));
        }
        return l;
    }

    // ---------------- textos de armadura ----------------
    public static string F(double v) => v.ToString("0.##", Br);

    private static string Fio(double n, double phi) => $"{F(Math.Round(n))}Ø{F(phi)}";

    /// <summary>"6Ø12,7 + 3Ø12,7 · sup. 2Ø9,5" (camadas com &lt; 0,5 cordoalha = vazias: CORD_ZERO e o 0,01 da R).</summary>
    public static string TextoAtiva(IEnumerable<(double N, double Phi)> camadas, (double N, double Phi) sup)
    {
        var inf = camadas.Where(c => c.N >= 0.5).Select(c => Fio(c.N, c.Phi)).ToList();
        string s = inf.Count == 0 ? "sem protensão" : string.Join(" + ", inf);
        if (sup.N >= 0.5) s += $" · sup. {Fio(sup.N, sup.Phi)}";
        return s;
    }

    /// <summary>"2Ø16 (ys 5) + 2Ø12,5 (ys 12) · sup. 2Ø10".</summary>
    public static string TextoPassiva(IEnumerable<(double Ys, double N, double Phi)> camadas, (double N, double Phi) sup)
    {
        var inf = camadas.Where(c => c.N >= 0.5).Select(c => $"{Fio(c.N, c.Phi)} (ys {F(c.Ys)})").ToList();
        string s = inf.Count == 0 ? "—" : string.Join(" + ", inf);
        if (sup.N >= 0.5) s += $" · sup. {Fio(sup.N, sup.Phi)}";
        return s;
    }

    public static (string Ativa, string Passiva) Armaduras(EntradaVPL e) =>
        (TextoAtiva(e.Cord.Select(c => (c.N, c.Phi)), (e.CordSup.N, e.CordSup.Phi)),
         TextoPassiva(e.Barras.Select(b => (b.Ys, b.N, b.Phi)), (e.BarraSup.N, e.BarraSup.Phi)));
    public static (string Ativa, string Passiva) Armaduras(EntradaVPR e) =>
        (TextoAtiva(e.Cord.Select(c => (c.N, c.Phi)), (e.CordSup.N, e.CordSup.Phi)),
         TextoPassiva(e.Barras.Select(b => (b.Ys, b.N, b.Phi)), (e.BarraSup.N, e.BarraSup.Phi)));
    public static (string Ativa, string Passiva) Armaduras(EntradaVPT e) =>
        (TextoAtiva(e.Cord.Select(c => (c.N, c.Phi)), (e.CordSup.N, e.CordSup.Phi)),
         TextoPassiva(e.Barras.Select(b => (b.Ys, b.N, b.Phi)), (e.BarraSup.N, e.BarraSup.Phi)));
    public static (string Ativa, string Passiva) Armaduras(EntradaVPI e) =>
        (TextoAtiva(e.Cord.Select(c => (c.N, c.Phi)), (e.CordSup.N, e.CordSup.Phi)),
         TextoPassiva(e.Barras.Select(b => (b.Ys, b.N, b.Phi)), (e.BarraSup.N, e.BarraSup.Phi)));

    // ---------------- resumo ----------------
    public sealed record LinhaResumo(TipologiaMemorial Tipologia, InfoMemorial Info, string Arquivo);

    public static readonly string[] CabecalhoResumo =
    {
        "Marca", "Tipologia", "Peças", "Seção", "Vão (m)", "Laje(s) / LP", "Armadura ativa / cabos", "Armadura passiva",
        "Taxa CP (kg/m³)", "Taxa CA (kg/m³)", "Resultado", "Arquivo", "Avisos / observações",
        "Vigas apoiadas (reação característica no apoio; x a partir do início da viga no Revit)",
    };

    public static byte[] Resumo(string obra, IEnumerable<LinhaResumo> linhas, string versao, DateTime data)
    {
        var l = new List<IReadOnlyList<object?>> { CabecalhoResumo };
        foreach (var r in linhas)
        {
            var i = r.Info;
            l.Add(new object?[]
            {
                i.Marca, r.Tipologia == TipologiaMemorial.LP ? "LP" : r.Tipologia.ToString(), i.NPecas, i.Secao,
                i.VaoM is double v ? v : null, i.Laje, i.ArmaduraAtiva, i.ArmaduraPassiva,
                i.TaxaCP is double cp ? Math.Round(cp, 2) : null, i.TaxaCA is double ca ? Math.Round(ca, 2) : null,
                i.Resultado, r.Arquivo, string.Join(" · ", i.Observacoes.Concat(i.Avisos)),
                string.Join(" | ", i.VigasApoiadas),
            });
        }
        l.Add(Array.Empty<object?>());
        l.Add(new object?[] { $"Obra: {obra} · gerado em {data.ToString("dd/MM/yyyy HH:mm", Br)} · plugin v{versao}" });
        return PlanilhaXlsx.Nova("Resumo", l, new double[] { 10, 9, 7, 24, 9, 22, 30, 40, 14, 14, 16, 30, 80, 90 });
    }

    /// <summary>Número da marca para o nome do arquivo: "V05" → "05", "LA01" → "01", "V100" → "100"; sem dígitos → a marca.</summary>
    public static string NumeroMarca(string marca)
    {
        string m = (marca ?? "").Trim();
        var d = System.Text.RegularExpressions.Regex.Match(m, @"\d+(?!.*\d)");
        return d.Success ? d.Value : m.Length > 0 ? m : "00";
    }

    private static string Dim(double v) => v.ToString("00.##", Br);

    private static string Seguro(string nome)
    {
        foreach (char ch in Path.GetInvalidFileNameChars()) nome = nome.Replace(ch, '_');
        return nome;
    }

    /// <summary>Nome do memorial de viga (usuário 2026-12-04, ME6): "VIGA XX - VPX YYXZZ.xlsx" — XX = número da marca,
    /// VPX = VPL/VPT/VPI/VPR, YY = largura da base (bw; I: mesa inferior), ZZ = altura total pré-moldada.
    /// Ex.: "VIGA 01 - VPI 50X90.xlsx" (I3-90x50), "VIGA 05 - VPL 40X70.xlsx".</summary>
    public static string NomeArquivoViga(string marca, TipologiaMemorial t, double largura, double altura) =>
        Seguro($"VIGA {NumeroMarca(marca)} - VP{t} {Dim(largura)}X{Dim(altura)}.xlsx");

    /// <summary>Nome do memorial de laje (ME6): "LAJE XX - LPXX SCXXXX LMÁX=XX,XXM.xlsx" — LMÁX = vão de cálculo (maior vão da
    /// marca), em m com 2 casas. Ex.: "LAJE 01 - LP26,5 SC2000 LMÁX=07,80M.xlsx".</summary>
    public static string NomeArquivoLaje(string marca, string lp, double sc, double vaoM) =>
        Seguro($"LAJE {NumeroMarca(marca)} - {lp.Trim().Replace('.', ',')} SC{sc.ToString("0.##", Br)} LMÁX={vaoM.ToString("00.00", Br)}M.xlsx");
}
