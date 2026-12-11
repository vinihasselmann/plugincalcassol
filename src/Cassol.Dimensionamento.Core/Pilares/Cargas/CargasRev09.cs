using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.Pilares.Leitura;

namespace Cassol.Dimensionamento.Core.Pilares.Cargas;

// PI4c (docs/21, PQ26 → RP5 decidida pelo usuário 2026-12-11: opção A) — o plugin MONTA A REV.09 de cada pilar a partir do
// modelo e calcula o Fz pelo motor da REV.09 (LevantamentoPilar, idêntico ao Excel):
//  - cobertura: chave "considerar" por pilar (padrão = chega à cobertura e não tem viga apoiada no topo), tipo, área de
//    influência (metade da distância aos pilares vizinhos que chegam à cobertura) e utilidades em itens editáveis (fiação,
//    sprinkler, forro… — usuário 2026-12-11) → DADOS DA OBRA P2 = soma dos itens;
//  - lajes: por nível, área de influência (retângulo até a metade da distância aos pilares vizinhos que chegam ao nível)
//    recortada pelo contorno dos pisos LP; LP, capa e sobrecarga do tipo do piso → tabela LAJES da obra;
//  - vigas apoiadas: uma linha por viga — seção (m²), comprimento (m), repetição 1, reação = Vsd da viga (PQ27: "REAÇÕES VG"
//    = Vsd da tabela da viga dimensionada) = reação de cálculo 1,3·G1 + 1,4·(G2 + Q), maior das pontas e dos cenários;
//  - sucção: H5 da REV.09 vem da área de cobertura; com a cobertura desmarcada, o pilar que chega à cobertura continua com a
//    sucção da área (−0,08 tf/m² × área) no Fz mín (a cobertura chega por viga, mas o vento puxa do mesmo jeito).
// Tudo editável na janela "Cargas do pilar…" e gravado no projeto.

/// <summary>Piso LP do modelo (contorno em planta, cm).</summary>
public sealed record LajeModelo(long Id, string Tipo, string Marca, string Lp, double? CapaCm, double? Sc, double ZCm,
                                IReadOnlyList<(double X, double Y)> Contorno);

/// <summary>Dados de uma viga apoiada para a REV.09 (B19:D19).</summary>
public sealed record VigaRev09(string Descricao, double SecaoM2, double CompM, double VsdTf);

public sealed class ItemCarga
{
    public string Nome { get; set; } = "";
    public double KgfM2 { get; set; }
}

public sealed class CoberturaEntrada
{
    public bool Considerar { get; set; }
    public string TipoCob { get; set; } = "TEL MET + TER MET";
    public double AreaM2 { get; set; }
    public List<ItemCarga> Utilidades { get; set; } = new();
    public double Acidental { get; set; } = 25.0;
    public double VaoTercas { get; set; } = 24.45;
    public string TipoTelha { get; set; } = "TELHA FIB 8MM";
    public double UtilidadesTotal => Utilidades.Sum(i => i.KgfM2);
}

public sealed class LajeEntrada
{
    public string Descricao { get; set; } = "";
    public string Lp { get; set; } = "";          // chave da tabela DADOS_LAJE (ex.: "LP 20 ")
    public double CapaCm { get; set; }
    public double Sc { get; set; }                // kgf/m²
    public double AreaM2 { get; set; }
}

public sealed class VigaEntrada
{
    public string Descricao { get; set; } = "";
    public double SecaoM2 { get; set; }
    public double CompM { get; set; }
    public double Repeticao { get; set; } = 1.0;
    public double ReacaoTf { get; set; }          // Vsd
}

/// <summary>Entradas da REV.09 de um pilar (o que a aba do pilar tem, montado do modelo; editável).</summary>
public sealed class CargasRev09
{
    public CoberturaEntrada Cobertura { get; set; } = new();
    public List<LajeEntrada> Lajes { get; set; } = new();
    public List<VigaEntrada> Vigas { get; set; } = new();
    /// <summary>Área para a sucção quando a cobertura está desmarcada (pilar que chega à cobertura); 0 = sem sucção.</summary>
    public double AreaSuccaoM2 { get; set; }
    /// <summary>Editado pelo projetista (gravado no projeto).</summary>
    public bool Editado { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public List<string> Avisos { get; } = new();

    private static readonly JsonSerializerOptions Opc = new() { WriteIndented = false };
    public JsonObject ParaJson() => JsonSerializer.SerializeToNode(this, Opc)!.AsObject();
    public static CargasRev09? DeJson(JsonObject? o) => o is null ? null : o.Deserialize<CargasRev09>(Opc);
    public CargasRev09 Copia() => DeJson(ParaJson())!;
}

/// <summary>Resultado do Fz pela REV.09 (com a sucção extra da cobertura desmarcada).</summary>
public sealed record FzRev09(double FzMax, double FzMin, double Permanente, double Acidental, double PesoProprio,
                             ResultadoLevantamento Planilha, double SuccaoExtra);

public static class CargasRev09Modelo
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
    public const double ToleranciaLinhaCm = 100.0;
    public const double ToleranciaNivelCm = 150.0;
    /// <summary>Pisos até esta altura acima da base do pilar são do térreo (no chão) — não entram.</summary>
    public const double AlturaTerreoCm = 50.0;
    public const int MaxLajes = 6, MaxVigas = 10;

    /// <summary>Chave da tabela DADOS_LAJE para a LP do modelo ("LP20" → "LP 20 ", "LP26,5" → "LP 26,5"); null se não há.</summary>
    public static string? ChaveLp(string lpModelo, BasesPilares? bases = null)
    {
        string n = Norm(lpModelo);
        foreach (var l in (bases ?? BasesPilares.Padrao).DadosLaje)
            if (l[0] is string k && Norm(k) == n) return k;
        return null;
    }

    private static string Norm(string s) => s.Replace(" ", "").Replace(".", ",").ToUpperInvariant();

    /// <summary>Topo (cm) de um pilar do modelo = locação + altura livre.</summary>
    public static double? Topo(PilarModelo p) => LeitorPortico.AlturaLivre(p).Cm is double h ? p.ZBase + h : null;

    /// <summary>Retângulo de influência no nível <paramref name="z"/>, em coordenadas do corte (s ao longo, n normal), cm:
    /// metade da distância aos vizinhos que chegam ao nível (mesma linha → s; alinhados nos pórticos vizinhos → n).</summary>
    public static (double S0, double S1, double N0, double N1) Retangulo(PilarModelo p, IReadOnlyList<PilarModelo> todos,
                                                                       PlanoCorte plano, double z)
    {
        double sp = plano.Ao_longo(p.X, p.Y), np = plano.Fora(p.X, p.Y);
        double? sa = null, sd = null, na = null, nd = null;
        foreach (var q in todos)
        {
            if (q.Id == p.Id) continue;
            if (q.ZBase > z + ToleranciaNivelCm || Topo(q) is not double tq || tq < z - ToleranciaNivelCm) continue;
            double ds = plano.Ao_longo(q.X, q.Y) - sp, dn = plano.Fora(q.X, q.Y) - np;
            if (Math.Abs(dn) <= ToleranciaLinhaCm)
            {
                if (ds > 1 && (sd is null || ds < sd)) sd = ds;
                if (ds < -1 && (sa is null || -ds < sa)) sa = -ds;
            }
            if (Math.Abs(ds) <= ToleranciaLinhaCm)
            {
                if (dn > 1 && (nd is null || dn < nd)) nd = dn;
                if (dn < -1 && (na is null || -dn < na)) na = -dn;
            }
        }
        return (sp - (sa ?? 0) / 2, sp + (sd ?? 0) / 2, np - (na ?? 0) / 2, np + (nd ?? 0) / 2);
    }

    /// <summary>Área (m²) do contorno (planta, cm) dentro do retângulo (coordenadas do corte) — recorte de Sutherland–Hodgman.</summary>
    public static double AreaRecortada(IReadOnlyList<(double X, double Y)> contorno, PlanoCorte plano,
                                       (double S0, double S1, double N0, double N1) r)
    {
        var pts = contorno.Select(c => (S: plano.Ao_longo(c.X, c.Y), N: plano.Fora(c.X, c.Y))).ToList();
        pts = Clip(pts, q => q.S - r.S0, (a, b) => Corta(a, b, a.S - r.S0, b.S - r.S0));
        pts = Clip(pts, q => r.S1 - q.S, (a, b) => Corta(a, b, r.S1 - a.S, r.S1 - b.S));
        pts = Clip(pts, q => q.N - r.N0, (a, b) => Corta(a, b, a.N - r.N0, b.N - r.N0));
        pts = Clip(pts, q => r.N1 - q.N, (a, b) => Corta(a, b, r.N1 - a.N, r.N1 - b.N));
        double ar = 0;
        for (int i = 0; i < pts.Count; i++)
        {
            var a = pts[i]; var b = pts[(i + 1) % pts.Count];
            ar += a.S * b.N - b.S * a.N;
        }
        return Math.Abs(ar) / 2.0 / 1e4;
    }

    private static (double S, double N) Corta((double S, double N) a, (double S, double N) b, double da, double db)
    {
        double t = da / (da - db);
        return (a.S + t * (b.S - a.S), a.N + t * (b.N - a.N));
    }

    private static List<(double S, double N)> Clip(List<(double S, double N)> pol, Func<(double S, double N), double> dentro,
                                                   Func<(double S, double N), (double S, double N), (double S, double N)> corta)
    {
        var saida = new List<(double S, double N)>();
        if (pol.Count == 0) return saida;
        for (int i = 0; i < pol.Count; i++)
        {
            var a = pol[i]; var b = pol[(i + 1) % pol.Count];
            bool ia = dentro(a) >= 0, ib = dentro(b) >= 0;
            if (ia) saida.Add(a);
            if (ia != ib) saida.Add(corta(a, b));
        }
        return saida;
    }

    /// <summary>Vsd da viga (tf) = maior reação de cálculo (1,3·G1 + 1,4·(G2 + Q)) entre as duas pontas e os cenários de laje
    /// — o "Vsd da tabela da viga" (C206 = max(RE; RD) nas planilhas).</summary>
    public static double Vsd(IReadOnlyList<Vigas.Apoios.CargasViga> cenarios) => cenarios.Count == 0 ? 0.0
        : cenarios.Max(c => Math.Max(Vigas.Apoios.ApoiosVigas.ReacaoNoApoio(c, true).Calculo,
                                     Vigas.Apoios.ApoiosVigas.ReacaoNoApoio(c, false).Calculo));

    /// <summary>Entradas automáticas da REV.09 do pilar k do pórtico (pelo modelo).</summary>
    public static CargasRev09 Montar(LeituraPortico l, int k, IReadOnlyList<PilarModelo> todos, IReadOnlyList<LajeModelo> lajes,
                                     Func<long, VigaRev09?> viga, CoberturaPilares padrao)
    {
        var pp = l.Pilares[k];
        var p = pp.Pilar;
        var c = new CargasRev09();
        double topo = CargasPilar.Topo(pp) ?? p.ZBase;

        // cobertura
        bool chega = CargasPilar.ChegaNaCobertura(l, k);
        var rc = Retangulo(p, todos, l.Plano, topo);
        double areaCob = (rc.S1 - rc.S0) * (rc.N1 - rc.N0) / 1e4;
        c.Cobertura = new CoberturaEntrada
        {
            Considerar = chega && !CargasPilar.VigaNoTopo(pp), TipoCob = padrao.TipoCob, AreaM2 = Math.Round(areaCob, 2),
            Utilidades = new() { new ItemCarga { Nome = "utilidades", KgfM2 = padrao.Utilidades } },
            Acidental = padrao.Acidental, VaoTercas = padrao.VaoTercas, TipoTelha = padrao.TipoTelha,
        };
        c.AreaSuccaoM2 = chega ? c.Cobertura.AreaM2 : 0.0;
        if (chega && !c.Cobertura.Considerar) c.Avisos.Add("cobertura desmarcada: viga apoiada no topo (a cobertura chega por ela)");

        // lajes por nível
        var porNivel = new Dictionary<(double Z, string Lp, double Capa, double Sc), (double Area, List<string> Marcas)>();
        foreach (var lj in lajes)
        {
            if (lj.ZCm < p.ZBase + AlturaTerreoCm || lj.ZCm > topo + ToleranciaNivelCm) continue;
            var r = Retangulo(p, todos, l.Plano, lj.ZCm);
            double a = AreaRecortada(lj.Contorno, l.Plano, r);
            if (a < 0.01) continue;
            string? chave = ChaveLp(lj.Lp);
            if (chave is null) { c.Avisos.Add($"laje {lj.Marca} ({lj.Lp}) fora da tabela da REV.09 — não entra"); continue; }
            if (lj.Sc is null) c.Avisos.Add($"laje {lj.Marca}: sobrecarga não lida — 0");
            double capa = Math.Round(lj.CapaCm ?? 0);
            if (lj.CapaCm is double cc && Math.Abs(cc - capa) > 0.01)
                c.Avisos.Add($"laje {lj.Marca}: capa {cc.ToString("0.##", Br)} cm arredondada para {capa:0} (tabela da REV.09)");
            var key = (Math.Round(lj.ZCm / 10) * 10, chave, capa, lj.Sc ?? 0);
            var cur = porNivel.TryGetValue(key, out var v) ? v : (0.0, new List<string>());
            if (!cur.Item2.Contains(lj.Marca)) cur.Item2.Add(lj.Marca);
            porNivel[key] = (cur.Item1 + a, cur.Item2);
        }
        foreach (var (key, v) in porNivel.OrderBy(x => x.Key.Z))
            c.Lajes.Add(new LajeEntrada
            {
                Descricao = $"+{(key.Z / 100).ToString("0.00", Br)} m · {string.Join("/", v.Marcas.Where(m => m.Length > 0))}".TrimEnd(' ', '·'),
                Lp = key.Lp, CapaCm = key.Capa, Sc = key.Sc, AreaM2 = Math.Round(v.Area, 2),
            });

        // vigas apoiadas
        foreach (var vm in pp.Vigas)
        {
            if (viga(vm.Id) is not { } vr) { c.Avisos.Add($"viga {vm.Marca} (id {vm.Id}): seção/Vsd não lidos — fora do Fz"); continue; }
            c.Vigas.Add(new VigaEntrada { Descricao = vr.Descricao, SecaoM2 = Math.Round(vr.SecaoM2, 4), CompM = Math.Round(vr.CompM, 3),
                                          Repeticao = 1, ReacaoTf = Math.Round(vr.VsdTf, 2) });
        }
        return c;
    }

    /// <summary>Fz pela REV.09 com a seção <paramref name="s"/> (peso próprio pela área b·h, altura livre, condutor da família).</summary>
    public static FzRev09 Calcular(CargasRev09 c, PilarNoPortico pp, SecaoPilar s)
    {
        var (e, obra) = ParaRev09(c, pp, s);
        var r = LevantamentoPilar.Calcular(e, obra);
        double extra = c.Cobertura.Considerar ? 0.0 : -c.AreaSuccaoM2 * CargasPilar.SuccaoCobertura;
        return new FzRev09(r.FzMax, r.FzMin + extra, r["H2"], r["H3"], r["E2"], r, extra);
    }

    /// <summary>Linhas do relatório (cargas da REV.09 e o resultado).</summary>
    public static List<string> Texto(CargasRev09 c, FzRev09 f)
    {
        string F(double v, string fmt = "0.###") => v.ToString(fmt, Br);
        var r = f.Planilha;
        var cob = c.Cobertura;
        var l = new List<string>
        {
            $"REV.09{(c.Editado ? " (EDITADA)" : "")}: peso próprio E2 {F(r["E2"])}",
            cob.Considerar
                ? $"cobertura {cob.TipoCob} × {F(cob.AreaM2, "0.##")} m² · utilidades {F(cob.UtilidadesTotal, "0.#")} kgf/m² " +
                  $"({string.Join(" + ", cob.Utilidades.Select(i => $"{i.Nome} {F(i.KgfM2, "0.#")}"))}) · acidental {F(cob.Acidental, "0.#")} → E4 {F(r["E4"])} · E5 {F(r["E5"])}"
                : "cobertura NÃO considerada" + (c.AreaSuccaoM2 > 0 ? $" (sucção da área {F(c.AreaSuccaoM2, "0.##")} m² mantida: {F(f.SuccaoExtra)})" : ""),
        };
        for (int i = 0; i < c.Lajes.Count && i < MaxLajes; i++)
        {
            var lj = c.Lajes[i];
            l.Add($"laje {lj.Descricao}: {lj.Lp.Trim()} capa {F(lj.CapaCm, "0.#")} SC {F(lj.Sc, "0")} × {F(lj.AreaM2, "0.##")} m² → " +
                  $"D{11 + i} {F(r[$"D{11 + i}"])} · E{11 + i} {F(r[$"E{11 + i}"])}");
        }
        for (int i = 0; i < c.Vigas.Count && i < MaxVigas; i++)
        {
            var v = c.Vigas[i];
            l.Add($"viga {v.Descricao}: {F(v.SecaoM2, "0.####")} m² × {F(v.CompM, "0.##")} m × {F(v.Repeticao, "0.#")} + Vsd {F(v.ReacaoTf, "0.##")} → E{19 + i} {F(r[$"E{19 + i}"])}");
        }
        l.Add($"permanente H2 {F(f.Permanente)} · acidental H3 {F(f.Acidental)} · total H4 {F(r["H4"])} · sucção H5 {F(r["H5"] + f.SuccaoExtra)} → " +
              $"Fz máx {F(f.FzMax)} · Fz mín {F(f.FzMin)} tf");
        l.AddRange(c.Avisos.Select(a => "! " + a));
        return l;
    }

    /// <summary>Aba do pilar + DADOS DA OBRA da REV.09 (uma "obra" por pilar: utilidades/cobertura podem diferir).</summary>
    public static (EntradaPilar Pilar, ObraPilares Obra) ParaRev09(CargasRev09 c, PilarNoPortico pp, SecaoPilar s)
    {
        var cob = c.Cobertura;
        var obra = new ObraPilares
        {
            Utilidades = cob.UtilidadesTotal, Acidental = cob.Acidental, VaoTercas = cob.VaoTercas, TipoTelha = cob.TipoTelha,
            Vigas = new(),
        };
        var e = new EntradaPilar
        {
            Secao = s.Nome, AreaSecao = s.Area, Altura = (pp.AlturaLivreCm ?? 0) / 100.0,
            TipoCob = cob.Considerar ? cob.TipoCob : null, AreaCob = cob.Considerar ? cob.AreaM2 : 0.0,
            AlturaTramo = (pp.AlturaLivreCm ?? 0) / 100.0,
        };
        double? d = pp.Pilar.DiametroCondutorCm;
        if (d is >= 24.5) e.Condutor250 = 1.0;
        else if (d is >= 19.5) e.Condutor200 = 1.0;
        else if (d is > 0) e.Condutor150 = 1.0;

        // lajes: uma linha por entrada (nº próprio na tabela da obra); acima de 6 → junta as de mesma LP/capa/SC
        var lajes = c.Lajes.Where(x => x.AreaM2 > 0).ToList();
        if (lajes.Count > MaxLajes)
            lajes = lajes.GroupBy(x => (x.Lp, x.CapaCm, x.Sc)).Select(g => new LajeEntrada
            {
                Descricao = string.Join(" + ", g.Select(x => x.Descricao)), Lp = g.Key.Lp, CapaCm = g.Key.CapaCm, Sc = g.Key.Sc,
                AreaM2 = g.Sum(x => x.AreaM2),
            }).ToList();
        for (int i = 0; i < Math.Min(lajes.Count, MaxLajes); i++)
        {
            obra.Lajes.Add(new LajeObra { Numero = (double)(i + 1), Lp = lajes[i].Lp, Cp = lajes[i].CapaCm, Sobrecarga = lajes[i].Sc });
            e.Lajes.Add(((double)(i + 1), lajes[i].AreaM2));
        }

        // vigas: uma linha por viga; acima de 10 → as excedentes numa linha só (seção 1 m², comp = Σ seção·comp·rep, + ΣVsd)
        var vigas = c.Vigas.ToList();
        if (vigas.Count > MaxVigas)
        {
            var resto = vigas.Skip(MaxVigas - 1).ToList();
            vigas = vigas.Take(MaxVigas - 1).Append(new VigaEntrada
            {
                Descricao = "demais vigas", SecaoM2 = 1.0, CompM = resto.Sum(x => x.SecaoM2 * x.CompM * x.Repeticao),
                Repeticao = 1, ReacaoTf = resto.Sum(x => x.ReacaoTf),
            }).ToList();
        }
        for (int i = 0; i < vigas.Count; i++)
        {
            obra.Vigas.Add(((double)(i + 1), vigas[i].SecaoM2));
            e.Vigas.Add(((double)(i + 1), vigas[i].CompM, vigas[i].Repeticao, vigas[i].ReacaoTf));
        }
        return (e, obra);
    }
}
