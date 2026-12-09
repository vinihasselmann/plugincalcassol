using System.Globalization;
using System.Text.Json;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using static Cassol.Dimensionamento.Core.Vigas.Leitura.AgrupadorVigas;

namespace Cassol.Dimensionamento.Core.Vigas.VPT.Leitura;

// Pilha da VP-T (etapa T7a, opção C — docs/06). Usa SEM ALTERAR os tipos/helpers da L: LajeLida, PadroesProjeto,
// AgrupadorVigas.Moda/MarcaVazia/EspessuraNominal/F. Nada aqui muda resultado da VP-L.

/// <summary>Uma instância de viga T lida do modelo (cm). Esquerda/direita seguem o sentido da curva no Revit.</summary>
public sealed record VigaLidaT
{
    public long Id { get; init; }
    public string Marca { get; init; } = "";
    public string NomeTipo { get; init; } = "";
    public double? Hp { get; init; }                 // SEÇÃO-Altura (altura pré-moldada, h.p)
    public double? Bw { get; init; }                 // ALMA-Largura
    public double? H3 { get; init; }                 // MESA SUPERIOR-Altura
    public double? H2 { get; init; }                 // ABA SUPERIOR-Altura (mísula)
    public double? Hc { get; init; }                 // EXTENSÃO DA ALMA-Altura
    public double? SolidarizacaoAltura { get; init; }
    /// <summary>SOLIDARIZAÇÃO-Largura — deve ser = ALMA-Largura (bw) (usuário 2026-12-04, docs/14 §CA7).</summary>
    public double? SolidarizacaoLargura { get; init; }
    public double? ComprimentoCm { get; init; }      // PEÇA-Comprimento
    public LajeLida? LajeEsquerda { get; init; }
    public LajeLida? LajeDireita { get; init; }
    public string StatusPisos { get; init; } = "OK";
    public string MensagemPisos { get; init; } = "";

    /// <summary>hinf (h.1) = SEÇÃO-Altura − ABA SUPERIOR-Altura − MESA SUPERIOR-Altura.</summary>
    public double? Hinf => Hp is double h && H2 is double m && H3 is double t ? h - m - t : null;
}

/// <summary>Cenário de lajes de uma marca: o par (esquerda, direita) apoiado por <see cref="NPecas"/> peças.
/// <see cref="Incompleto"/> = falta a laje de um lado (peça de borda) — o projetista informa na janela.</summary>
public sealed record CenarioT(LajeLida? LajeE, LajeLida? LajeD, int NPecas, EntradaVPT Entrada,
                              IReadOnlyList<string> Avisos, bool Incompleto = false)
{
    public string Rotulo => $"{LajeE?.Rotulo ?? "(sem laje)"} | {LajeD?.Rotulo ?? "(sem laje)"}";
}

/// <summary>Grupo de vigas T com a mesma Marca de tipo.</summary>
public sealed class GrupoVigaT
{
    public required string Marca { get; init; }
    public string Rotulo => Marca.Length == 0 ? "(sem marca)" : Marca;
    public required IReadOnlyList<VigaLidaT> Instancias { get; init; }
    public required IReadOnlyList<(double Cm, int N)> Histograma { get; init; }
    public double? VaoCm { get; init; }
    public VigaLidaT? Secao { get; init; }
    /// <summary>Seção + vão + padrões, sem lajes. null se a seção está incompleta no modelo.</summary>
    public EntradaVPT? EntradaBase { get; init; }
    public required IReadOnlyList<CenarioT> Cenarios { get; init; }
    public required IReadOnlyList<string> Avisos { get; init; }
    public bool Pronto => EntradaBase is { Vao: > 0 } && Cenarios.Any(c => !c.Incompleto);
}

/// <summary>Padrões da VP-T (config/padroes_vpt.json) — só os campos próprios da T; obra vem de PadroesProjeto.</summary>
public sealed record PadroesVPT
{
    public const string NomeArquivo = "padroes_vpt.json";
    public EntradaVPT Fixos { get; init; } = new();

    public static PadroesVPT CarregarArquivo(string caminho) => Carregar(File.ReadAllText(caminho));

    public static PadroesVPT Carregar(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var v = doc.RootElement.TryGetProperty("viga", out var x) ? x : default;
        var d = new EntradaVPT();
        double N(string campo, double padrao) =>
            v.ValueKind == JsonValueKind.Object && v.TryGetProperty(campo, out var c) &&
            c.TryGetProperty("valor", out var val) && val.ValueKind == JsonValueKind.Number ? val.GetDouble() : padrao;
        return new PadroesVPT
        {
            Fixos = d with
            {
                Cob = N("cob", d.Cob), BCapa = N("b_capa", d.BCapa), Hc = N("hc", d.Hc), EngE = N("eng_e", 0), EngD = N("eng_d", 0),
                FatPi = N("fat_pi", d.FatPi), FatPs = N("fat_ps", d.FatPs), Pf = N("pf", d.Pf), Pista = N("pista", d.Pista),
                Acomodacao = N("acomodacao", d.Acomodacao), FckMt = N("fck_mt", d.FckMt), SinfLimMt = N("sinf_lim_mt", d.SinfLimMt),
                SinfLimElsd = N("sinf_lim_elsd", d.SinfLimElsd), NRam = N("n_ram", d.NRam), Frete = N("frete", d.Frete),
            },
        };
    }

    /// <summary>Entrada-base da T: fixos da T + obra (CAA, fck, fckj, fck capa, uso, parede) do padroes_projeto.json.</summary>
    public EntradaVPT Base(PadroesProjeto obra) => Fixos with
    {
        Caa = obra.Base.Caa, Fck = obra.Base.Fck, Fckj = obra.Base.Fckj, FckCp = obra.Base.FckCp,
        Uso = obra.Base.Uso, HPar = obra.Base.HPar, RevE = obra.Rev, RevD = obra.Rev,
    };
}

/// <summary>
/// Agrupamento das vigas T por Marca de tipo (regras da L adaptadas, docs/06 §T7): vão = moda de PEÇA-Comprimento
/// (mesma função da L); seção = tipo mais frequente; cenário = PAR de lajes (esq., dir.) de cada peça — pares
/// diferentes → pior caso (P18); peça com laje de um lado só → cenário incompleto (projetista informa o outro lado).
/// </summary>
public static class AgrupadorVigasT
{
    private const double Tol = 0.05;

    /// <summary>Laje LP de um lado; piso não LP ou ambíguo → null com aviso.</summary>
    private static LajeLida? LajeLado(LajeLida? l, string lado, VigaLidaT v, List<string> avisos)
    {
        if (l is null) return null;
        if (!l.ModeloValido)
        {
            avisos.Add($"viga {v.Id}: piso {l.Rotulo} ({lado}) com Modelo \"{l.Modelo}\" — não é LP; lado tratado como sem laje");
            return null;
        }
        return l;
    }

    /// <summary>Par canônico de lajes da instância (ordem pelo rótulo: o cálculo da T é simétrico nas lajes).</summary>
    public static (LajeLida? A, LajeLida? B) ParDaInstancia(VigaLidaT v, List<string> avisos)
    {
        if (v.StatusPisos == "AMBIGUO") avisos.Add($"viga {v.Id}: laje ambígua ({v.MensagemPisos})");
        var e = LajeLado(v.LajeEsquerda, "esquerda", v, avisos);
        var d = LajeLado(v.LajeDireita, "direita", v, avisos);
        if (e is null && d is null) { avisos.Add($"viga {v.Id}: sem laje LP apoiada ({v.StatusPisos})"); return (null, null); }
        if (e is null || d is null)
            avisos.Add($"viga {v.Id}: T com laje só de um lado ({(e ?? d)!.Rotulo}) — informar a laje do outro lado nas entradas");
        if (e is not null && d is not null && string.CompareOrdinal(e.Rotulo, d.Rotulo) > 0) (e, d) = (d, e);
        if (e is null) (e, d) = (d, null);
        return (e, d);
    }

    /// <param name="cargasW">P2 (2026-12-09): peças da marca → SC-G1/SC-G2/SC-Q vindas das telhas W apoiadas (pior peça), ou null.</param>
    public static List<GrupoVigaT> Agrupar(IEnumerable<VigaLidaT> vigas, PadroesProjeto obra, PadroesVPT pt,
                                           Func<IReadOnlyList<long>, Telhas.CargaTelhasW?>? cargasW = null)
    {
        var grupos = new List<GrupoVigaT>();
        foreach (var g in vigas.GroupBy(v => MarcaVazia(v.Marca) ? "" : v.Marca.Trim())
                               .OrderBy(g => g.Key.Length == 0 ? 1 : 0).ThenBy(g => g.Key, StringComparer.Ordinal))
            grupos.Add(Montar(g.Key, g.ToList(), obra, pt, cargasW));
        return grupos;
    }

    private static GrupoVigaT Montar(string marca, List<VigaLidaT> inst, PadroesProjeto obra, PadroesVPT pt,
                                     Func<IReadOnlyList<long>, Telhas.CargaTelhasW?>? cargasW)
    {
        var avisos = new List<string>();
        if (marca.Length == 0)
            avisos.Add($"{inst.Count} viga(s) com Marca de tipo vazia ou \"0\" — preencha a marca no tipo");

        var porTipo = inst.GroupBy(v => (v.NomeTipo, v.Hp, v.Bw, v.H3, v.H2, v.Hc))
                          .OrderByDescending(t => t.Count()).ThenBy(t => t.Key.NomeTipo, StringComparer.Ordinal).ToList();
        var secao = porTipo[0].First();
        if (porTipo.Count > 1)
            avisos.Add($"marca com {porTipo.Count} tipos diferentes ({string.Join(", ", porTipo.Select(t => $"{t.Key.NomeTipo} ×{t.Count()}"))}) — usando {secao.NomeTipo}");
        var faltando = new List<string>();
        if (secao.Hp is null) faltando.Add("SEÇÃO-Altura");
        if (secao.Bw is null) faltando.Add("ALMA-Largura");
        if (secao.H3 is null) faltando.Add("MESA SUPERIOR-Altura");
        if (secao.H2 is null) faltando.Add("ABA SUPERIOR-Altura");
        if (faltando.Count > 0) avisos.Add($"tipo {secao.NomeTipo}: {string.Join(", ", faltando)} ausente(s)");
        if (secao.H2 is double m && Math.Abs(m - OtimizadorVPT.Misula) > Tol)
            avisos.Add($"tipo {secao.NomeTipo}: mísula (ABA SUPERIOR-Altura) {F(m)} ≠ 10 cm do catálogo T — conferir a forma");
        if (secao.Hc is double hc && Math.Abs(hc) > Tol)
            avisos.Add($"tipo {secao.NomeTipo}: EXTENSÃO DA ALMA-Altura {F(hc)} ≠ 0 — o cálculo usa 0 (RT9)");
        if (secao.SolidarizacaoLargura is double sl && secao.Bw is double bwS && Math.Abs(sl - bwS) > Tol)   // CA7
            avisos.Add($"tipo {secao.NomeTipo}: SOLIDARIZAÇÃO-Largura {F(sl)} ≠ bw {F(bwS)} cm — ajustada para o bw ao gravar a marca (Aplicar) ou no Compatibilizar assento");

        var comps = inst.Where(v => v.ComprimentoCm is > 0).Select(v => v.ComprimentoCm!.Value).ToList();
        double? vao = Moda(comps, out var hist, out var faixas);
        if (comps.Count < inst.Count) avisos.Add($"{inst.Count - comps.Count} viga(s) sem PEÇA-Comprimento");
        if (vao is null) avisos.Add("sem PEÇA-Comprimento — informar o vão na janela");
        if (hist.Count > 1)
            avisos.Add($"comprimentos diferentes: {string.Join("; ", faixas.Select(t => $"{t.N}× até {F(t.Cm)}"))} cm (faixas de {F(ToleranciaVaoCm)} cm) → vão de cálculo {F(vao!.Value)} cm (moda)");

        EntradaVPT? baseE = null;
        if (faltando.Count == 0)
            baseE = pt.Base(obra) with
            {
                Vao = (vao ?? 0) / 100.0, Bw = secao.Bw!.Value, H1 = secao.Hinf!.Value, H2 = secao.H2!.Value,
                H3 = secao.H3!.Value, Hc = 0,
            };
        if (baseE is not null && cargasW?.Invoke(inst.Select(v => v.Id).ToList()) is { } cw)
        {
            baseE = baseE with { ScG1 = cw.G1, ScG2 = cw.G2, ScQ = cw.Q };   // P2: vale em todos os cenários (editável)
            avisos.Add(cw.Texto);
        }

        var pares = inst.Select(v => ParDaInstancia(v, avisos)).ToList();
        var cenarios = new List<CenarioT>();
        if (baseE is not null)
            foreach (var grp in pares.Where(p => p.A is not null)
                                     .GroupBy(p => (p.A!.Rotulo, p.B?.Rotulo ?? ""))
                                     .OrderByDescending(x => x.Count()).ThenBy(x => x.Key.Item1, StringComparer.Ordinal)
                                     .ThenBy(x => x.Key.Item2, StringComparer.Ordinal))
                cenarios.Add(Cenario(grp.First().A!, grp.First().B, grp.Count(), baseE, secao, obra));
        var completos = cenarios.Where(c => !c.Incompleto).ToList();
        if (completos.Count > 1)
            avisos.Add($"marca apoia {completos.Count} pares de lajes diferentes ({string.Join(", ", completos.Select(c => $"{c.Rotulo} ×{c.NPecas}"))}) — dimensiona pelo pior caso");
        if (baseE is not null && cenarios.Count == 0)
            avisos.Add("nenhuma laje LP detectada — informar as lajes na janela");

        return new GrupoVigaT
        {
            Marca = marca, Instancias = inst, Histograma = hist, VaoCm = vao, Secao = secao,
            EntradaBase = baseE, Cenarios = cenarios, Avisos = avisos,
        };
    }

    internal static CenarioT Cenario(LajeLida a, LajeLida? b, int n, EntradaVPT baseE, VigaLidaT secao, PadroesProjeto obra)
    {
        var av = new List<string>();
        double CapaDe(LajeLida l)
        {
            if (l.CapaCm is null) av.Add($"{l.Rotulo}: camada de capa não encontrada — usando {F(obra.CapaSeAusente)} cm");
            return l.CapaCm ?? obra.CapaSeAusente;
        }
        double capa = CapaDe(a);
        if (b is not null)
        {
            double cb = CapaDe(b);
            if (Math.Abs(cb - capa) > Tol) av.Add($"capas diferentes ({a.Rotulo} {F(capa)} × {b.Rotulo} {F(cb)} cm) — usando a maior");
            capa = Math.Max(capa, cb);
        }
        foreach (var l in new[] { a, b }.Where(l => l is not null).Cast<LajeLida>())
            if (l.EstruturaCm is double s && Math.Abs(s - EspessuraNominal(l.Modelo)) > Tol)
                av.Add($"{l.Rotulo}: camada estrutural {F(s)} cm ≠ {l.Modelo}");
        // P19 (análogo): SOLIDARIZAÇÃO-Altura ≈ maior laje + capa
        if (b is not null && secao.SolidarizacaoAltura is double sol)
        {
            double esp = Math.Max(EspessuraNominal(a.Modelo), EspessuraNominal(b.Modelo));
            if (Math.Abs(sol - (esp + capa)) > Tol)
                av.Add($"SOLIDARIZAÇÃO-Altura {F(sol)} ≠ maior laje + capa = {F(esp + capa)} cm — conferir a forma");
        }

        (double Vao, double Rev, double Acd) Lado(LajeLida l)
        {
            double rev = obra.Rev, acd = obra.Base.Acd;
            if (l.SobrecargaTotal is double tot)
            {
                acd = tot - rev;
                if (acd < 0) { av.Add($"{l.Rotulo}: LAJE-Sobrecarga {F(tot)} < revestimento {F(rev)} — acidental = 0"); acd = 0; }
            }
            else av.Add($"{l.Rotulo}: LAJE-Sobrecarga ausente — acidental padrão {F(acd)} kgf/m²");
            double vl = obra.Base.VaoLaje;
            if (l.VaoLajeCm is > 0) vl = l.VaoLajeCm.Value / 100.0;
            else av.Add($"{l.Rotulo}: LAJE-Vão ausente — padrão {F(vl * 100)} cm");
            return (vl, rev, acd);
        }
        var la = Lado(a);
        var e = baseE with { LajeE = a.Modelo, VaoLajeE = la.Vao, RevE = la.Rev, AcdE = la.Acd, Capa = Math.Round(capa, 2) };
        if (b is not null)
        {
            var lb = Lado(b);
            e = e with { LajeD = b.Modelo, VaoLajeD = lb.Vao, RevD = lb.Rev, AcdD = lb.Acd };
        }
        else
            e = e with { LajeD = "", VaoLajeD = 0 };
        return new CenarioT(a, b, n, e, av, Incompleto: b is null);
    }
}
