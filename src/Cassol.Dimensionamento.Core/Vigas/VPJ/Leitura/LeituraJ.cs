using Cassol.Dimensionamento.Core.Vigas.Leitura;
using static Cassol.Dimensionamento.Core.Vigas.Leitura.AgrupadorVigas;

namespace Cassol.Dimensionamento.Core.Vigas.VPJ.Leitura;

// Pilha da calha J (fase CL5, 2026-12-08 — docs/18-plano-VPJ.md). Usa SEM ALTERAR os helpers da L (PadroesProjeto, LimitesTaxa,
// AgrupadorVigas.Moda/MarcaVazia/F). Nada aqui muda resultado da L/T/I/R.

/// <summary>Uma terça W apoiada na calha (lida do modelo — RCL3).</summary>
public sealed record TercaLida
{
    public long Id { get; init; }
    /// <summary>Tipo da telha W pela tabela (W37, W53, W53E) — prefixo do nome do tipo.</summary>
    public string Telha { get; init; } = "";
    /// <summary>PEÇA-Comprimento da W (= vão da terça, cm).</summary>
    public double? VaoCm { get; init; }
    /// <summary>SEÇÃO-Largura da W (cm).</summary>
    public double? LarguraCm { get; init; }
    /// <summary>Lado da calha em que a W está (+1 / −1, pelo sentido do eixo da calha).</summary>
    public int Lado { get; init; }
    /// <summary>Posição do apoio ao longo da calha (cm, a partir do início do eixo).</summary>
    public double PosicaoCm { get; init; }
}

/// <summary>Uma instância de viga J lida do modelo (cm).</summary>
public sealed record VigaLidaJ
{
    public long Id { get; init; }
    public string Marca { get; init; } = "";
    public string NomeTipo { get; init; } = "";
    public double? Bw { get; init; }                 // SEÇÃO-Largura
    public double? HMenor { get; init; }             // SEÇÃO-Altura do Lado Menor (h da seção resistente — RCL1)
    public double? HMaior { get; init; }             // SEÇÃO-Altura do Lado Maior
    public double? CanalTopo { get; init; }          // CALHA-Largura do Topo
    public double? CanalFundo { get; init; }         // CALHA-Largura do Fundo
    public double? AlturaFundo { get; init; }        // CALHA-Altura do Fundo (maciço abaixo do canal)
    public double? ComprimentoCm { get; init; }      // PEÇA-Comprimento
    /// <summary>U1 (2026-12-09): "U" = família CASSOL-PREO-Viga-U (canal em degrau; mesma pilha da J). "J" = calha J.</summary>
    public string Familia { get; init; } = "J";
    /// <summary>U: CALHA-Largura do Meio (largura no fim da borda) e CALHA-Profundidade da Borda (profundidade do 1º trecho).</summary>
    public double? LarguraMeio { get; init; }
    public double? ProfBorda { get; init; }
    public bool EhU => Familia == "U";
    public IReadOnlyList<TercaLida> Tercas { get; init; } = Array.Empty<TercaLida>();
    /// <summary>J2: pisos apoiados de cada lado (DetectorPisos, sentido da curva no Revit); null = sem piso.</summary>
    public LajeLida? LajeEsquerda { get; init; }
    public LajeLida? LajeDireita { get; init; }
    public string StatusPisos { get; init; } = "SEM_LAJE";
    public string MensagemPisos { get; init; } = "";
    /// <summary>Profundidade do canal = lado menor − altura do fundo.</summary>
    public double? CanalProf => HMenor is double h && AlturaFundo is double f ? h - f : null;
}

/// <summary>Cobertura (terças W) apoiada numa marca — pior caso das peças.</summary>
public sealed record CoberturaLida
{
    public string Telha { get; init; } = "";
    public double VaoTercaCm { get; init; }
    public int Lados { get; init; }
    public double? LarguraWm { get; init; }
    public double? EspacamentoM { get; init; }
    public int NTercas { get; init; }
}

/// <summary>Grupo de vigas J com a mesma Marca de tipo.</summary>
public sealed class GrupoVigaJ
{
    public required string Marca { get; init; }
    public string Rotulo => Marca.Length == 0 ? "(sem marca)" : Marca;
    public required IReadOnlyList<VigaLidaJ> Instancias { get; init; }
    public required IReadOnlyList<(double Cm, int N)> Histograma { get; init; }
    public double? VaoCm { get; init; }
    public VigaLidaJ? Secao { get; init; }
    /// <summary>Entrada de cálculo (seção + canal + cobertura + vão + obra); null se a seção está incompleta no modelo.</summary>
    public EntradaVPJ? EntradaBase { get; init; }
    public CoberturaLida? Cobertura { get; init; }
    /// <summary>J2: lajes da peça de pior caso (esquerda, direita) — null = sem laje daquele lado.</summary>
    public (LajeLida? E, LajeLida? D) Lajes { get; init; }
    public required IReadOnlyList<string> Avisos { get; init; }
    public bool Pronto => EntradaBase is { Vao: > 0 };
    /// <summary>U1: marca de viga U (canal em degrau → trapézio equivalente; editável como o da J).</summary>
    public bool EhU => Secao?.EhU == true;
    /// <summary>U: degrau das entradas (largura do meio, fundo real, profundidade da borda); null = o do modelo (<see cref="Secao"/>).</summary>
    public CanalDegrauU? CanalU { get; init; }
    /// <summary>U: degrau em uso (editado ou do modelo).</summary>
    public CanalDegrauU? DegrauU => !EhU ? null : CanalU ?? (Secao is { LarguraMeio: double m, CanalFundo: double f, ProfBorda: double b } ? new CanalDegrauU(m, f, b) : null);
}

/// <summary>Degrau do canal da viga U (cm): largura no fim da borda, largura do fundo real e profundidade da borda.</summary>
public sealed record CanalDegrauU(double Meio, double Fundo, double ProfBorda);

/// <summary>Padrões da J: obra (CAA, fck, fckj, fck capa, uso) + planilha VP-J (capa 0) + sem laje nos dois lados (as lajes
/// detectadas no modelo entram no agrupamento — J2).</summary>
public static class PadroesVPJ
{
    public static EntradaVPJ Base(PadroesProjeto obra) => new()
    {
        Caa = obra.Base.Caa, Fck = obra.Base.Fck, Fckj = obra.Base.Fckj, FckCp = obra.Base.FckCp, Uso = obra.Base.Uso,
        Capa = 0, BCapa = 0, HPar = 0,
        LajeE = "0", VaoLajeE = 0, RevE = 0, AcdE = 0, LajeD = "0", VaoLajeD = 0, RevD = 0, AcdD = 0,
    };

    /// <summary>J1 (2026-12-09): reação das terças W detectadas (planilha REAÇÃO — MotorTelhaW, cargas padrão da planilha) →
    /// SC-G1 (peso W + telha), SC-G2 (sobrecargas permanentes), SC-Q (acidental), × nº de lados; null se a telha não é da tabela.</summary>
    public static (double G1, double G2, double Q)? ScDaCobertura(CoberturaLida cob)
    {
        if (cob.VaoTercaCm <= 0 || Telhas.MotorTelhaW.Tabela(cob.Telha) is null) return null;
        var r = Telhas.MotorTelhaW.Calcular(new Telhas.EntradaW { Vao = cob.VaoTercaCm / 100.0, Tipo = cob.Telha });
        return cob.Lados >= 2 ? (r.C23, r.C24, r.C25) : (r.C16, r.C17, r.C18);
    }

    /// <summary>U1 (2026-12-09, DU1): canal em degrau da U (topo → meio nos primeiros <paramref name="profBorda"/> cm, meio → fundo
    /// no resto até <paramref name="prof"/>) → trapézio equivalente com o MESMO topo, a MESMA profundidade e a MESMA área: o motor
    /// da J só usa a largura média (bf = bw − média), a profundidade (lp) e a área (água) — paredes e água ficam exatas.
    /// Ex.: 24/20/10, 18 e 15 → área 375 cm², fundo equivalente 17,667.</summary>
    public static (double FundoEq, double Area) CanalEquivalenteU(double topo, double meio, double fundo, double prof, double profBorda)
    {
        double area = (topo + meio) / 2 * profBorda + (meio + fundo) / 2 * (prof - profBorda);
        return (2 * area / prof - topo, area);
    }

    /// <summary>Tetos da tipologia "J" (padroes_projeto.json + arquivo do usuário; sem linha "J" = padrão da L — RCL7).</summary>
    public static LimitesTaxa Limites(PadroesProjeto obra) => obra.Limites("J");

    /// <summary>Telha W pelo nome do tipo da família W (ex.: "W53E-125x53cm_TERÇA 02" → "W53E"); "" se não reconhece.</summary>
    public static string TelhaDoTipo(string nomeTipo)
    {
        var m = System.Text.RegularExpressions.Regex.Match(nomeTipo ?? "", @"^\s*(W\d+E?)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return m.Success ? m.Groups[1].Value.ToUpperInvariant() : "";
    }
}

/// <summary>
/// Agrupamento das calhas J por Marca de tipo (regras da L/T/I/R): vão = moda de PEÇA-Comprimento (faixas de 10 cm);
/// seção/canal = tipo mais frequente; cobertura = pior caso das peças (mais lados, maior vão da W, menor espaçamento).
/// </summary>
public static class AgrupadorVigasJ
{
    public static List<GrupoVigaJ> Agrupar(IEnumerable<VigaLidaJ> vigas, PadroesProjeto obra)
    {
        var grupos = new List<GrupoVigaJ>();
        foreach (var g in vigas.GroupBy(v => MarcaVazia(v.Marca) ? "" : v.Marca.Trim())
                               .OrderBy(g => g.Key.Length == 0 ? 1 : 0).ThenBy(g => g.Key, StringComparer.Ordinal))
            grupos.Add(Montar(g.Key, g.ToList(), obra));
        return grupos;
    }

    /// <summary>Espaçamento das W de um lado (m): mediana das distâncias entre apoios consecutivos; null com menos de 2.</summary>
    public static double? Espacamento(IEnumerable<double> posicoesCm)
    {
        var p = posicoesCm.OrderBy(x => x).ToList();
        var d = p.Zip(p.Skip(1), (a, b) => b - a).Where(x => x > 1).OrderBy(x => x).ToList();
        if (d.Count == 0) return null;
        double med = d.Count % 2 == 1 ? d[d.Count / 2] : (d[d.Count / 2 - 1] + d[d.Count / 2]) / 2;
        return Math.Round(med / 100, 3);
    }

    public static CoberturaLida? Cobertura(IReadOnlyList<VigaLidaJ> inst, List<string> avisos)
    {
        var todas = inst.SelectMany(v => v.Tercas).ToList();
        if (todas.Count == 0) return null;
        int lados = inst.Max(v => v.Tercas.Select(t => t.Lado).Distinct().Count());
        var vaos = todas.Where(t => t.VaoCm is > 0).Select(t => t.VaoCm!.Value).ToList();
        double vao = vaos.Count > 0 ? vaos.Max() : 0;
        if (vaos.Count > 0 && vaos.Max() - vaos.Min() > 10)
            avisos.Add($"terças W de vãos diferentes ({F(vaos.Min())} a {F(vaos.Max())} cm) — usado o maior");
        var telhas = todas.GroupBy(t => t.Telha).OrderByDescending(x => x.Count()).ThenBy(x => x.Key, StringComparer.Ordinal).ToList();
        if (telhas.Count > 1) avisos.Add($"terças W de tipos diferentes ({string.Join(", ", telhas.Select(t => $"{(t.Key.Length == 0 ? "?" : t.Key)} ×{t.Count()}"))}) — usado {telhas[0].Key}");
        var larg = todas.Where(t => t.LarguraCm is > 0).Select(t => t.LarguraCm!.Value).GroupBy(x => x).OrderByDescending(x => x.Count()).Select(x => (double?)x.Key).FirstOrDefault();
        var esps = inst.SelectMany(v => v.Tercas.GroupBy(t => t.Lado).Select(g => Espacamento(g.Select(t => t.PosicaoCm))))
                       .Where(e => e is > 0).Select(e => e!.Value).ToList();
        return new CoberturaLida
        {
            Telha = telhas[0].Key, VaoTercaCm = vao, Lados = lados, LarguraWm = larg / 100, NTercas = todas.Count,
            EspacamentoM = esps.Count > 0 ? esps.Min() : null,
        };
    }

    private static GrupoVigaJ Montar(string marca, List<VigaLidaJ> inst, PadroesProjeto obra)
    {
        var avisos = new List<string>();
        if (marca.Length == 0)
            avisos.Add($"{inst.Count} viga(s) com Marca de tipo vazia ou \"0\" — preencha a marca no tipo");

        var porTipo = inst.GroupBy(v => (v.NomeTipo, v.Bw, v.HMenor, v.HMaior, v.CanalTopo, v.CanalFundo, v.AlturaFundo))
                          .OrderByDescending(t => t.Count()).ThenBy(t => t.Key.NomeTipo, StringComparer.Ordinal).ToList();
        var secao = porTipo[0].First();
        if (porTipo.Count > 1)
            avisos.Add($"marca com {porTipo.Count} tipos diferentes ({string.Join(", ", porTipo.Select(t => $"{t.Key.NomeTipo} ×{t.Count()}"))}) — usando {secao.NomeTipo}");

        var faltando = new List<string>();
        if (secao.Bw is null) faltando.Add("SEÇÃO-Largura");
        if (secao.HMenor is null) faltando.Add("SEÇÃO-Altura do Lado Menor");
        if (secao.CanalTopo is null) faltando.Add("CALHA-Largura do Topo");
        if (secao.EhU && secao.LarguraMeio is null) faltando.Add("CALHA-Largura do Meio");
        if (secao.EhU && secao.ProfBorda is null) faltando.Add("CALHA-Profundidade da Borda");
        if (secao.CanalFundo is null) faltando.Add("CALHA-Largura do Fundo");
        if (secao.AlturaFundo is null) faltando.Add("CALHA-Altura do Fundo");
        if (faltando.Count > 0) avisos.Add($"tipo {secao.NomeTipo}: {string.Join(", ", faltando)} ausente(s)");
        if (secao.CanalProf is <= 0) { avisos.Add($"tipo {secao.NomeTipo}: profundidade do canal ≤ 0 (lado menor − altura do fundo)"); faltando.Add("canal"); }

        var comps = inst.Where(v => v.ComprimentoCm is > 0).Select(v => v.ComprimentoCm!.Value).ToList();
        double? vao = Moda(comps, out var hist, out var faixas);
        if (comps.Count < inst.Count) avisos.Add($"{inst.Count - comps.Count} viga(s) sem PEÇA-Comprimento");
        if (vao is null) avisos.Add("sem PEÇA-Comprimento — informar o vão na janela");
        if (hist.Count > 1)
            avisos.Add($"comprimentos diferentes: {string.Join("; ", faixas.Select(t => $"{t.N}× até {F(t.Cm)}"))} cm (faixas de {F(ToleranciaVaoCm)} cm) → vão de cálculo {F(vao!.Value)} cm (moda)");

        var cob = Cobertura(inst, avisos);
        var sc = cob is null ? null : PadroesVPJ.ScDaCobertura(cob);
        if (cob is not null)
        {
            avisos.Add($"cobertura: {cob.NTercas} terça(s) {cob.Telha} apoiada(s), {cob.Lados} lado(s), vão da terça {F(cob.VaoTercaCm)} cm" +
                       (cob.EspacamentoM is double es ? $", espaçamento {F(es)} m" : ""));
            if (sc is { } s)
                avisos.Add($"cobertura: SC-G1/SC-G2/SC-Q = {F(s.G1)} / {F(s.G2)} / {F(s.Q)} tf/m vindas das terças W (planilha REAÇÃO, cargas " +
                           "padrão) — editáveis nas entradas");
            else
                avisos.Add($"cobertura: telha \"{cob.Telha}\" fora da tabela (W37/W53/W53E) ou sem vão — informe SC-G1/SC-G2/SC-Q nas entradas");
        }
        var lajes = Lajes(inst, obra, avisos);

        EntradaVPJ? baseE = null;
        if (faltando.Count == 0)
        {
            double hMaior = secao.HMaior ?? secao.HMenor!.Value;
            double fundo = secao.CanalFundo!.Value;
            if (secao.EhU)
            {
                var (fe, area) = PadroesVPJ.CanalEquivalenteU(secao.CanalTopo!.Value, secao.LarguraMeio!.Value, fundo, secao.CanalProf!.Value, secao.ProfBorda!.Value);
                avisos.Add($"viga U: canal em degrau (topo {F(secao.CanalTopo!.Value)} → meio {F(secao.LarguraMeio!.Value)} em {F(secao.ProfBorda!.Value)} cm → " +
                           $"fundo {F(fundo)}, profundidade {F(secao.CanalProf!.Value)} cm; área {F(area)} cm²) calculado como trapézio equivalente " +
                           $"topo {F(secao.CanalTopo!.Value)} / fundo {F(Math.Round(fe, 3))} cm (mesma área e profundidade — planilha VP-J)");
                fundo = fe;
            }
            baseE = PadroesVPJ.Base(obra) with
            {
                Vao = (vao ?? 0) / 100.0, Bw = secao.Bw!.Value, H = secao.HMenor!.Value, HMaior = Math.Max(hMaior, secao.HMenor!.Value),
                CanalTopo = secao.CanalTopo!.Value, CanalFundo = fundo, CanalProf = secao.CanalProf!.Value,
            };
            if (sc is { } s) baseE = baseE with { ScG1 = s.G1, ScG2 = s.G2, ScQ = s.Q };
            baseE = ComLajes(baseE, lajes.E, lajes.D, obra, avisos);
        }

        return new GrupoVigaJ
        {
            Marca = marca, Instancias = inst, Histograma = hist, VaoCm = vao, Secao = secao,
            EntradaBase = baseE, Cobertura = cob, Lajes = lajes, Avisos = avisos,
        };
    }

    // ---------------- J2 (2026-12-09): lajes apoiadas lidas do modelo ----------------

    private const double Tol = 0.05;

    /// <summary>Laje LP de um lado da peça; piso que não é LP → null com aviso.</summary>
    private static LajeLida? LajeLado(LajeLida? l, string lado, VigaLidaJ v, List<string> avisos)
    {
        if (l is null) return null;
        if (!TabelasVPJ.Lajes.ContainsKey(l.Modelo) || l.Modelo == EditorEntradasJ.SemLaje)
        {
            avisos.Add($"viga {v.Id}: piso {l.Rotulo} ({lado}) com Modelo \"{l.Modelo}\" — não é LP; lado tratado como sem laje");
            return null;
        }
        return l;
    }

    /// <summary>Carga aproximada que a laje leva à calha (kgf/m): (PP + capa + sobrecarga) × vão/2 — só para escolher o pior caso.</summary>
    private static double CargaAprox(LajeLida? l, PadroesProjeto obra)
    {
        if (l is null) return 0;
        double vao = l.VaoLajeCm is > 0 ? l.VaoLajeCm.Value / 100.0 : obra.Base.VaoLaje;
        double capa = l.CapaCm ?? obra.CapaSeAusente;
        double sc = l.SobrecargaTotal ?? obra.Rev + obra.Base.Acd;
        return (TabelasVPJ.Lajes[l.Modelo].Pp + (capa + 1) * 25 + sc) * vao / 2;
    }

    /// <summary>J2: par de lajes de cada peça (detecção geométrica, como na T); pares diferentes na marca → a peça de maior carga
    /// das lajes (pior caso, P18); lajes só de um lado → aviso de torção (RCL9) fica com o otimizador.</summary>
    public static (LajeLida? E, LajeLida? D) Lajes(IReadOnlyList<VigaLidaJ> inst, PadroesProjeto obra, List<string> avisos)
    {
        var pares = new List<(LajeLida? E, LajeLida? D, int N)>();
        foreach (var v in inst)
        {
            if (v.StatusPisos == "AMBIGUO") avisos.Add($"viga {v.Id}: laje ambígua ({v.MensagemPisos})");
            var e = LajeLado(v.LajeEsquerda, "esquerda", v, avisos);
            var d = LajeLado(v.LajeDireita, "direita", v, avisos);
            pares.Add((e, d, 1));
        }
        string Chave((LajeLida? E, LajeLida? D, int N) p)
        {
            var r = new[] { p.E?.Rotulo ?? "", p.D?.Rotulo ?? "" }.OrderBy(x => x, StringComparer.Ordinal);
            return string.Join(" | ", r);
        }
        var grupos = pares.GroupBy(Chave).Select(g => (Par: g.First(), N: g.Count())).ToList();
        var comLaje = grupos.Where(g => g.Par.E is not null || g.Par.D is not null).ToList();
        if (comLaje.Count == 0)
        {
            avisos.Add("nenhuma laje LP detectada apoiada na calha — se houver, informe nas entradas (0 = sem laje)");
            return (null, null);
        }
        var pior = comLaje.OrderByDescending(g => CargaAprox(g.Par.E, obra) + CargaAprox(g.Par.D, obra))
                          .ThenByDescending(g => g.N).ThenBy(g => Rot(g.Par), StringComparer.Ordinal).First();
        if (comLaje.Count > 1)
            avisos.Add($"marca apoia {comLaje.Count} pares de lajes diferentes ({string.Join(", ", comLaje.Select(g => $"{Rot(g.Par)} ×{g.N}"))}) — dimensiona pela peça de maior carga das lajes");
        int semLaje = grupos.Where(g => g.Par.E is null && g.Par.D is null).Sum(g => g.N);
        if (semLaje > 0) avisos.Add($"{semLaje} peça(s) da marca sem laje LP apoiada");
        return (pior.Par.E, pior.Par.D);
    }

    private static string Rot((LajeLida? E, LajeLida? D, int N) p) => $"{p.E?.Rotulo ?? "0"} | {p.D?.Rotulo ?? "0"}";

    /// <summary>Entradas das lajes (regras da T: sobrecarga = rev. da obra + resto acidental; vão do LAJE-Vão ou padrão; capa = a maior
    /// das lajes; estrutural ≠ modelo → aviso). Sem laje → "0".</summary>
    public static EntradaVPJ ComLajes(EntradaVPJ baseE, LajeLida? le, LajeLida? ld, PadroesProjeto obra, List<string> avisos)
    {
        (string Mod, double Vao, double Rev, double Acd) Lado(LajeLida? l)
        {
            if (l is null) return (EditorEntradasJ.SemLaje, 0, 0, 0);
            double rev = obra.Rev, acd = obra.Base.Acd;
            if (l.SobrecargaTotal is double tot)
            {
                acd = tot - rev;
                if (acd < 0) { avisos.Add($"{l.Rotulo}: LAJE-Sobrecarga {F(tot)} < revestimento {F(rev)} — acidental = 0"); acd = 0; }
            }
            else avisos.Add($"{l.Rotulo}: LAJE-Sobrecarga ausente — acidental padrão {F(acd)} kgf/m²");
            double vl = obra.Base.VaoLaje;
            if (l.VaoLajeCm is > 0) vl = l.VaoLajeCm.Value / 100.0;
            else avisos.Add($"{l.Rotulo}: LAJE-Vão ausente — padrão {F(vl * 100)} cm");
            if (l.EstruturaCm is double s && Math.Abs(s - EspessuraNominal(l.Modelo)) > Tol)
                avisos.Add($"{l.Rotulo}: camada estrutural {F(s)} cm ≠ {l.Modelo}");
            return (l.Modelo, vl, rev, acd);
        }
        var e = Lado(le);
        var d = Lado(ld);
        var r = baseE with
        {
            LajeE = e.Mod, VaoLajeE = e.Vao, RevE = e.Rev, AcdE = e.Acd,
            LajeD = d.Mod, VaoLajeD = d.Vao, RevD = d.Rev, AcdD = d.Acd,
        };
        var capas = new[] { le, ld }.Where(l => l is not null).Select(l => l!.CapaCm ?? obra.CapaSeAusente).ToList();
        if (capas.Count > 0)
        {
            if (new[] { le, ld }.Any(l => l is { CapaCm: null }))
                avisos.Add($"camada de capa não encontrada numa das lajes — usando {F(obra.CapaSeAusente)} cm");
            if (capas.Count == 2 && Math.Abs(capas[0] - capas[1]) > Tol)
                avisos.Add($"capas diferentes ({F(capas[0])} × {F(capas[1])} cm) — usando a maior");
            r = r with { CapaLaje = Math.Round(capas.Max(), 2) };
        }
        string Desc(LajeLida? l, string lado) => l is null ? $"{lado} 0" : $"{lado} {l.Rotulo} ({l.Modelo})";
        if (le is not null || ld is not null)
            avisos.Add($"lajes lidas do modelo: {Desc(le, "esquerda")}, {Desc(ld, "direita")} — editáveis nas entradas");
        return r;
    }
}
