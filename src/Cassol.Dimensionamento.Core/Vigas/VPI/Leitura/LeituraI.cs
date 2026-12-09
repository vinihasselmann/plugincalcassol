using System.Text.Json;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using static Cassol.Dimensionamento.Core.Vigas.Leitura.AgrupadorVigas;

namespace Cassol.Dimensionamento.Core.Vigas.VPI.Leitura;

// Pilha da VP-I (etapa I7a — mesma opção C da T, docs/06). Usa SEM ALTERAR os tipos/helpers da L: LajeLida,
// PadroesProjeto, LimitesTaxa, AgrupadorVigas.Moda/MarcaVazia/EspessuraNominal/F. Nada aqui muda resultado da L/T.
// Os nomes dos parâmetros Revit da família I ficam para a I7b (I3/I13 — ler a família no PC da empresa): aqui a
// viga já chega com a geometria da planilha (bs, bw, ba, h.1…h.5).

/// <summary>Uma instância de viga I lida do modelo (cm). Esquerda/direita seguem o sentido da curva no Revit.</summary>
public sealed record VigaLidaI
{
    public long Id { get; init; }
    public string Marca { get; init; } = "";
    public string NomeTipo { get; init; } = "";
    public double? Bs { get; init; }                 // mesa superior (C41)
    public double? Bw { get; init; }                 // mesa inferior = b do catálogo (C42)
    public double? Ba { get; init; }                 // alma (C43)
    public double? H1 { get; init; }                 // C44 mesa inferior
    public double? H2 { get; init; }                 // C45 mísula inferior
    public double? H3 { get; init; }                 // C46 alma
    public double? H4 { get; init; }                 // C47 mísula superior
    public double? H5 { get; init; }                 // C48 mesa superior
    public double? SolidarizacaoAltura { get; init; }
    /// <summary>SOLIDARIZAÇÃO-Largura — deve ser = ALMA-Largura (ba) (usuário 2026-12-04, docs/14 §CA7).</summary>
    public double? SolidarizacaoLargura { get; init; }
    public double? ComprimentoCm { get; init; }      // PEÇA-Comprimento
    public LajeLida? LajeEsquerda { get; init; }
    public LajeLida? LajeDireita { get; init; }
    public string StatusPisos { get; init; } = "OK";
    public string MensagemPisos { get; init; } = "";
    /// <summary>Seção que o plugin não dimensiona (ex.: forma 7, mesa com cavidade — RI1). null = dimensionável.</summary>
    public string? MotivoBloqueio { get; init; }

    /// <summary>Altura pré-moldada h.p = h.1 + … + h.5 (null se faltar algum trecho).</summary>
    public double? Hp => H1 is double a && H2 is double b && H3 is double c && H4 is double d && H5 is double e
        ? a + b + c + d + e : null;
}

/// <summary>Cenário de lajes de uma marca: o par (esquerda, direita) apoiado por <see cref="NPecas"/> peças.
/// <see cref="Incompleto"/> = falta a laje de um lado (peça de borda) — o projetista informa na janela.</summary>
public sealed record CenarioI(LajeLida? LajeE, LajeLida? LajeD, int NPecas, EntradaVPI Entrada,
                              IReadOnlyList<string> Avisos, bool Incompleto = false)
{
    public string Rotulo => $"{LajeE?.Rotulo ?? "(sem laje)"} | {LajeD?.Rotulo ?? "(sem laje)"}";
}

/// <summary>Grupo de vigas I com a mesma Marca de tipo.</summary>
public sealed class GrupoVigaI
{
    public required string Marca { get; init; }
    public string Rotulo => Marca.Length == 0 ? "(sem marca)" : Marca;
    public required IReadOnlyList<VigaLidaI> Instancias { get; init; }
    public required IReadOnlyList<(double Cm, int N)> Histograma { get; init; }
    public double? VaoCm { get; init; }
    public VigaLidaI? Secao { get; init; }
    /// <summary>Seção + vão + padrões, sem lajes. null se a seção está incompleta ou bloqueada.</summary>
    public EntradaVPI? EntradaBase { get; init; }
    public required IReadOnlyList<CenarioI> Cenarios { get; init; }
    public required IReadOnlyList<string> Avisos { get; init; }
    /// <summary>Motivo para não dimensionar (forma 7…); null = dimensionável.</summary>
    public string? Bloqueio { get; init; }
    public bool Pronto => Bloqueio is null && EntradaBase is { Vao: > 0 } && Cenarios.Any(c => !c.Incompleto);
}

/// <summary>Padrões da VP-I (config/padroes_vpi.json) — só os campos próprios da I; obra vem de PadroesProjeto.</summary>
public sealed record PadroesVPI
{
    public const string NomeArquivo = "padroes_vpi.json";
    public EntradaVPI Fixos { get; init; } = new() { BCapa = 40 };
    /// <summary>Tetos da I (I14: CP 50) — vencem o "I" de padroes_projeto.json.</summary>
    public LimitesTaxa Limites { get; init; } = new() { PassivaMax = 200, PassivaMaxSemProtensao = 160, ProtendidaMax = 50 };

    public static PadroesVPI CarregarArquivo(string caminho) => Carregar(File.ReadAllText(caminho));

    public static PadroesVPI Carregar(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var raiz = doc.RootElement;
        var v = raiz.TryGetProperty("viga", out var x) ? x : default;
        var d = new EntradaVPI();
        double N(string campo, double padrao) =>
            v.ValueKind == JsonValueKind.Object && v.TryGetProperty(campo, out var c) &&
            c.TryGetProperty("valor", out var val) && val.ValueKind == JsonValueKind.Number ? val.GetDouble() : padrao;
        var lim = new PadroesVPI().Limites;
        if (raiz.TryGetProperty("limites_taxas", out var lt) && lt.ValueKind == JsonValueKind.Object)
        {
            double L(string campo, double padrao) =>
                lt.TryGetProperty(campo, out var c) && c.ValueKind == JsonValueKind.Number ? c.GetDouble() : padrao;
            lim = new LimitesTaxa
            {
                PassivaMax = L("passiva_max", lim.PassivaMax),
                PassivaMaxSemProtensao = L("passiva_max_sem_protensao", lim.PassivaMaxSemProtensao),
                ProtendidaMax = L("protendida_max", lim.ProtendidaMax),
            };
        }
        return new PadroesVPI
        {
            Fixos = d with
            {
                Cob = N("cob", d.Cob), AlfaSec = N("alfa_sec", d.AlfaSec), BCapa = N("b_capa", 40),
                ScG1 = N("sc_g1", 0), ScG2 = N("sc_g2", 0), ScQ = N("sc_q", 0), EngE = N("eng_e", 0), EngD = N("eng_d", 0),
                Qm = N("qm", 0), FatPi = N("fat_pi", d.FatPi), FatPs = N("fat_ps", d.FatPs), Pf = N("pf", d.Pf),
                Pista = N("pista", d.Pista), Acomodacao = N("acomodacao", d.Acomodacao), FckMt = N("fck_mt", d.FckMt),
                SinfLimMt = N("sinf_lim_mt", d.SinfLimMt), SinfLimElsd = N("sinf_lim_elsd", d.SinfLimElsd), NRam = N("n_ram", d.NRam),
            },
            Limites = lim,
        };
    }

    /// <summary>Entrada-base da I: fixos da I + obra (CAA, fck, fckj, fck capa, uso, parede, rev).</summary>
    public EntradaVPI Base(PadroesProjeto obra) => Fixos with
    {
        Caa = obra.Base.Caa, Fck = obra.Base.Fck, Fckj = obra.Base.Fckj, FckCp = obra.Base.FckCp,
        Uso = obra.Base.Uso, HPar = obra.Base.HPar, RevE = obra.Rev, RevD = obra.Rev,
    };

    /// <summary>Tetos efetivos da I: os do arquivo do usuário, se ele mudou a "I"; senão os desta config (I14).</summary>
    public LimitesTaxa LimitesEfetivos(PadroesProjeto obra)
    {
        bool usuarioMudou = obra.LimitesTaxas.TryGetValue("I", out var u) &&
                            (!obra.LimitesTaxasObra.TryGetValue("I", out var o) || u != o);
        return usuarioMudou ? u! : Limites;
    }
}

/// <summary>
/// Agrupamento das vigas I por Marca de tipo (mesmas regras da T, docs/06 §T7): vão = moda de PEÇA-Comprimento;
/// seção = tipo mais frequente; cenário = PAR de lajes (esq., dir.) — pares diferentes → pior caso (P18); peça com
/// laje de um lado só → cenário incompleto. Forma 7 (MotivoBloqueio) → marca não dimensionada (RI1).
/// </summary>
public static class AgrupadorVigasI
{
    private const double Tol = 0.05;

    private static LajeLida? LajeLado(LajeLida? l, string lado, VigaLidaI v, List<string> avisos)
    {
        if (l is null) return null;
        if (!l.ModeloValido)
        {
            avisos.Add($"viga {v.Id}: piso {l.Rotulo} ({lado}) com Modelo \"{l.Modelo}\" — não é LP; lado tratado como sem laje");
            return null;
        }
        return l;
    }

    /// <summary>Par canônico de lajes da instância (ordem pelo rótulo: o cálculo da I é simétrico nas lajes).</summary>
    public static (LajeLida? A, LajeLida? B) ParDaInstancia(VigaLidaI v, List<string> avisos)
    {
        if (v.StatusPisos == "AMBIGUO") avisos.Add($"viga {v.Id}: laje ambígua ({v.MensagemPisos})");
        var e = LajeLado(v.LajeEsquerda, "esquerda", v, avisos);
        var d = LajeLado(v.LajeDireita, "direita", v, avisos);
        if (e is null && d is null) { avisos.Add($"viga {v.Id}: sem laje LP apoiada ({v.StatusPisos})"); return (null, null); }
        if (e is null || d is null)
            avisos.Add($"viga {v.Id}: I com laje só de um lado ({(e ?? d)!.Rotulo}) — informar a laje do outro lado nas entradas");
        if (e is not null && d is not null && string.CompareOrdinal(e.Rotulo, d.Rotulo) > 0) (e, d) = (d, e);
        if (e is null) (e, d) = (d, null);
        return (e, d);
    }

    /// <param name="cargasW">Telhas W apoiadas (2026-12-09): peças da marca → SC-G1/SC-G2/SC-Q vindas das W (pior peça), ou null.
    /// Preenche a entrada-base (e os cenários) com aviso; editável na janela.</param>
    public static List<GrupoVigaI> Agrupar(IEnumerable<VigaLidaI> vigas, PadroesProjeto obra, PadroesVPI pi,
                                           Func<IReadOnlyList<long>, Telhas.CargaTelhasW?>? cargasW = null)
    {
        var grupos = new List<GrupoVigaI>();
        foreach (var g in vigas.GroupBy(v => MarcaVazia(v.Marca) ? "" : v.Marca.Trim())
                               .OrderBy(g => g.Key.Length == 0 ? 1 : 0).ThenBy(g => g.Key, StringComparer.Ordinal))
            grupos.Add(Montar(g.Key, g.ToList(), obra, pi, cargasW));
        return grupos;
    }

    private static GrupoVigaI Montar(string marca, List<VigaLidaI> inst, PadroesProjeto obra, PadroesVPI pi,
                                     Func<IReadOnlyList<long>, Telhas.CargaTelhasW?>? cargasW)
    {
        var avisos = new List<string>();
        if (marca.Length == 0)
            avisos.Add($"{inst.Count} viga(s) com Marca de tipo vazia ou \"0\" — preencha a marca no tipo");

        var porTipo = inst.GroupBy(v => (v.NomeTipo, v.Bs, v.Bw, v.Ba, v.H1, v.H2, v.H3, v.H4, v.H5, v.MotivoBloqueio))
                          .OrderByDescending(t => t.Count()).ThenBy(t => t.Key.NomeTipo, StringComparer.Ordinal).ToList();
        var secao = porTipo[0].First();
        if (porTipo.Count > 1)
            avisos.Add($"marca com {porTipo.Count} tipos diferentes ({string.Join(", ", porTipo.Select(t => $"{t.Key.NomeTipo} ×{t.Count()}"))}) — usando {secao.NomeTipo}");

        string? bloqueio = secao.MotivoBloqueio;
        if (bloqueio is not null) avisos.Add($"tipo {secao.NomeTipo}: {bloqueio} — não dimensionada (RI1)");

        var faltando = new List<string>();
        foreach (var (val, nome) in new[] { (secao.Bs, "bs"), (secao.Bw, "bw"), (secao.Ba, "ba"), (secao.H1, "h.1"),
                                            (secao.H2, "h.2"), (secao.H3, "h.3"), (secao.H4, "h.4"), (secao.H5, "h.5") })
            if (val is null) faltando.Add(nome);
        if (faltando.Count > 0) avisos.Add($"tipo {secao.NomeTipo}: geometria incompleta ({string.Join(", ", faltando)})");
        if (secao.Bs is double bsv && secao.Bw is double bwv && bsv > bwv + Tol)
            avisos.Add($"tipo {secao.NomeTipo}: mesa superior ({F(bsv)}) mais larga que a inferior ({F(bwv)}) — formas 2/5 não são usadas; testada como modelada");
        if (secao.SolidarizacaoLargura is double sl && secao.Ba is double baS && Math.Abs(sl - baS) > Tol)   // CA7
            avisos.Add($"tipo {secao.NomeTipo}: SOLIDARIZAÇÃO-Largura {F(sl)} ≠ ba (alma) {F(baS)} cm — ajustada para o ba ao gravar a marca (Aplicar) ou no Compatibilizar assento");

        var comps = inst.Where(v => v.ComprimentoCm is > 0).Select(v => v.ComprimentoCm!.Value).ToList();
        double? vao = Moda(comps, out var hist, out var faixas);
        if (comps.Count < inst.Count) avisos.Add($"{inst.Count - comps.Count} viga(s) sem PEÇA-Comprimento");
        if (vao is null) avisos.Add("sem PEÇA-Comprimento — informar o vão na janela");
        if (hist.Count > 1)
            avisos.Add($"comprimentos diferentes: {string.Join("; ", faixas.Select(t => $"{t.N}× até {F(t.Cm)}"))} cm (faixas de {F(ToleranciaVaoCm)} cm) → vão de cálculo {F(vao!.Value)} cm (moda)");

        EntradaVPI? baseE = null;
        if (faltando.Count == 0 && bloqueio is null)
        {
            baseE = pi.Base(obra) with
            {
                Vao = (vao ?? 0) / 100.0, Bs = secao.Bs!.Value, Bw = secao.Bw!.Value, Ba = secao.Ba!.Value,
                H1 = secao.H1!.Value, H2 = secao.H2!.Value, H3 = secao.H3!.Value, H4 = secao.H4!.Value, H5 = secao.H5!.Value,
            };
            if (cargasW?.Invoke(inst.Select(v => v.Id).ToList()) is { } cw)
            {
                baseE = baseE with { ScG1 = cw.G1, ScG2 = cw.G2, ScQ = cw.Q };
                avisos.Add(cw.Texto);
            }
            var sec = OtimizadorVPI.SecaoDaEntrada(baseE);
            if (sec.Tipo == "modelada")
                avisos.Add($"tipo {secao.NomeTipo}: geometria fora do catálogo I ({sec.Nome}) — conferir a forma");
        }

        var pares = inst.Select(v => ParDaInstancia(v, avisos)).ToList();
        var cenarios = new List<CenarioI>();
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

        return new GrupoVigaI
        {
            Marca = marca, Instancias = inst, Histograma = hist, VaoCm = vao, Secao = secao,
            EntradaBase = baseE, Cenarios = cenarios, Avisos = avisos, Bloqueio = bloqueio,
        };
    }

    internal static CenarioI Cenario(LajeLida a, LajeLida? b, int n, EntradaVPI baseE, VigaLidaI secao, PadroesProjeto obra)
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
        // P19 (análogo): SOLIDARIZAÇÃO-Altura ≈ maior laje + capa (hs da I = maior laje, C79)
        if (secao.SolidarizacaoAltura is double sol)
        {
            double esp = b is null ? EspessuraNominal(a.Modelo) : Math.Max(EspessuraNominal(a.Modelo), EspessuraNominal(b.Modelo));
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
        return new CenarioI(a, b, n, e, av, Incompleto: b is null);
    }
}
