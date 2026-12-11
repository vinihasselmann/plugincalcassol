namespace Cassol.Dimensionamento.Core.Pilares.Leitura;

// PI6a (docs/21) — leitura do pórtico a partir do modelo, sem Revit: o leitor do Revit entrega os pilares CASSOL-PREO-Pilar*
// (posição, seção, orientação, comprimentos) e as vigas, e aqui se decide quais pilares o corte pega, a seção no plano
// (RP13), a altura livre, a faixa de vento (RP3) e o bw das vigas apoiadas (RP14). Coordenadas em cm, no plano XY do modelo.

/// <summary>Pilar do modelo (instância de CASSOL-PREO-Pilar*).</summary>
public sealed record PilarModelo(
    long Id,
    string Familia,
    string Tipo,
    string Marca,
    double X, double Y,                 // cm — ponto de locação
    double ZBase,                       // cm — cota do ponto de locação (topo do engastamento)
    double LarguraCm,                   // SEÇÃO-Largura — ao longo da "mão" (HandOrientation)
    double AlturaCm,                    // SEÇÃO-Altura — ao longo da "face" (FacingOrientation)
    double MaoX, double MaoY,           // HandOrientation (unitário, no plano)
    double? ComprimentoPecaCm,          // PEÇA-Comprimento (peça inteira, com engastamento)
    double? EngastamentoCm,             // PEÇA-Altura Engastamento
    double? ComprimentoCm,              // "Comprimento" do Revit (nível base → nível superior)
    double? DiametroCondutorCm = null); // CONDUTOR PLUVIAL-Diâmetro (R+PL) — furo no peso próprio (REV.09 E2)

/// <summary>Viga do modelo (só o necessário para achar as que apoiam nos pilares).</summary>
public sealed record VigaModelo(
    long Id, string Familia, string Tipo, string Marca,
    double BwCm,                         // largura de apoio (L/R/J/U: SEÇÃO-Largura; T: ALMA-Largura; I: MESA INFERIOR-Largura)
    double Xi, double Yi, double Zi, double Xf, double Yf, double Zf,   // cm — linha de locação
    double? SecaoM2 = null,              // área da seção (m²) — volume / comprimento (PI4c, REV.09 VIGAS.SEÇÃO)
    double? ComprimentoM = null);        // PEÇA-Comprimento (m) — REV.09 B19

/// <summary>Plano do corte: origem, direção do corte (direita da vista) e normal (direção da vista), em cm / unitários.</summary>
public sealed record PlanoCorte(double OrigemX, double OrigemY, double DirX, double DirY,
    double? XMin = null, double? XMax = null)          // faixa visível ao longo da direção (região de corte), cm
{
    public double NormX => -DirY;
    public double NormY => DirX;
    public double Ao_longo(double x, double y) => (x - OrigemX) * DirX + (y - OrigemY) * DirY;
    public double Fora(double x, double y) => (x - OrigemX) * NormX + (y - OrigemY) * NormY;

    /// <summary>Plano pela linha de dois pontos (seleção de pilares sem vista de corte).</summary>
    public static PlanoCorte PorDoisPontos(double x1, double y1, double x2, double y2)
    {
        double dx = x2 - x1, dy = y2 - y1, l = Math.Sqrt(dx * dx + dy * dy);
        if (l < 1e-9) throw new ArgumentException("Os pilares escolhidos estão no mesmo ponto.");
        return new PlanoCorte(x1, y1, dx / l, dy / l);
    }
}

public sealed class OpcoesLeituraPortico
{
    /// <summary>cm — pilar "na mesma linha" de outro pórtico (para a faixa de vento): desvio lateral máximo.</summary>
    public double ToleranciaAlinhamentoCm = 100.0;
    /// <summary>graus — orientação da seção aceita como paralela/perpendicular ao corte.</summary>
    public double ToleranciaAnguloGraus = 1.0;
    /// <summary>cm — distância máx. (em planta) da ponta da viga à face do pilar para contar como apoiada (consolo).</summary>
    public double FolgaApoioCm = 60.0;
    /// <summary>cm — engastamento usado se a família não tiver PEÇA-Altura Engastamento (docs/21: 1,20 m).</summary>
    public double EngastamentoPadraoCm = 120.0;
    /// <summary>PQ24 (usuário, 2026-12-10): o pórtico é a LINHA INTEIRA de pilares cortados pelo plano — a seleção só define a
    /// linha e a região de corte da vista não limita (o vento das fachadas se divide por todos os pilares pelas bielas).
    /// false = comportamento antigo (só os selecionados / só a região de corte).</summary>
    public bool LinhaInteira = true;
    /// <summary>Família de telha W não conta como viga apoiada (RP14).</summary>
    public string FamiliaTelhaW = "CASSOL-PREO-Viga-W";
}

public sealed class PilarNoPortico
{
    public PilarModelo Pilar = null!;
    public string Nome = "";              // marca de tipo (ou P{n}) + posição
    public double PosicaoCm;              // ao longo do corte, a partir do 1º pilar
    public double BCm;                    // fora do plano (hx do P-Calc)
    public double HCm;                    // no plano do pórtico (RP13; hy do P-Calc)
    public bool LarguraNoPlano;           // SEÇÃO-Largura é a dimensão no plano (h)? (PI6c: volta da seção b×h para Largura/Altura)
    public double? AlturaLivreCm;         // tramo
    public string OrigemAltura = "";      // de onde veio a altura livre
    public double? FaixaVentoCm;          // maior distância aos pórticos vizinhos (RP3)
    public double? VizinhoAntesCm, VizinhoDepoisCm;
    /// <summary>Pilar vizinho na MESMA linha do corte (modelo inteiro, não só o pórtico), antes/depois ao longo do corte.</summary>
    public double? AoLongoAntesCm, AoLongoDepoisCm;
    public List<VigaModelo> Vigas = new();
    public double BwVigasCm => Vigas.Count == 0 ? 0.0 : Vigas.Max(v => v.BwCm);
    public List<string> Avisos = new();

    public SecaoPilar Secao => OtimizadorPilar.Secao((int)Math.Round(BCm), (int)Math.Round(HCm));
    public RegraSecoes Regra(RegraSecoes? base_ = null) => (base_ ?? new RegraSecoes()).ComBw(BwVigasCm);
}

public sealed class LeituraPortico
{
    public PlanoCorte Plano = null!;
    public List<PilarNoPortico> Pilares = new();
    public List<string> Avisos = new();

    /// <summary>RP3 (2026-12-10): o 1º/último pilar do pórtico é de fachada (recebe vento) se não há pilar além dele na mesma
    /// linha do modelo.</summary>
    public bool VentoInicio => Pilares.Count > 0 && Pilares[0].AoLongoAntesCm is null;
    public bool VentoFim => Pilares.Count > 0 && Pilares[^1].AoLongoDepoisCm is null;

    /// <summary>LMAX do pórtico = maior faixa entre os pilares do corte (m); null se não houver pórtico vizinho.</summary>
    public double? FaixaVentoM
    {
        get
        {
            var f = Pilares.Where(p => p.FaixaVentoCm.HasValue).Select(p => p.FaixaVentoCm!.Value / 100.0).ToList();
            return f.Count == 0 ? null : f.Max();
        }
    }

    /// <summary>Pórtico do plugin (PI4a): pilares com a seção real e a altura livre; cargas no topo ainda zeradas (PI4b).</summary>
    public EntradaPortico ParaPortico(double? faixaVentoM = null)
    {
        double zMin = Pilares.Count == 0 ? 0 : Pilares.Min(p => p.Pilar.ZBase);
        var e = new EntradaPortico
        {
            // RP3 (2026-12-10): cada pilar de fachada com a sua faixa; os internos não recebem vento
            Pilares = Pilares.Select(p => new PilarPortico(p.Nome, p.PosicaoCm / 100.0, (p.AlturaLivreCm ?? 0) / 100.0,
                p.BCm / 100.0, p.HCm / 100.0, (p.Pilar.ZBase - zMin) / 100.0,
                FaixaVento: p.FaixaVentoCm is double f ? f / 100.0 : null)).ToList(),
            VentoInicio = VentoInicio, VentoFim = VentoFim,
        };
        if ((faixaVentoM ?? FaixaVentoM) is double f) e.FaixaVento = f;
        return e;
    }
}

public static class LeitorPortico
{
    /// <summary>Pilares cortados pelo plano (a seção atravessa o plano), ordenados ao longo do corte.</summary>
    public static LeituraPortico Ler(PlanoCorte plano, IReadOnlyList<PilarModelo> todos, IReadOnlyList<VigaModelo> vigas,
        OpcoesLeituraPortico? opcoes = null, IReadOnlyCollection<long>? somente = null)
    {
        var o = opcoes ?? new OpcoesLeituraPortico();
        var res = new LeituraPortico { Plano = plano };
        double cosTol = Math.Cos(o.ToleranciaAnguloGraus * Math.PI / 180.0);
        double sinTol = Math.Sin(o.ToleranciaAnguloGraus * Math.PI / 180.0);

        var cortados = new List<(PilarModelo P, double S, double B, double H, string? Aviso, bool LNoPlano)>();
        foreach (var p in todos)
        {
            bool selecionado = somente != null && somente.Contains(p.Id);
            if (somente != null && !o.LinhaInteira && !selecionado) continue;
            double cosMao = Math.Abs(p.MaoX * plano.DirX + p.MaoY * plano.DirY);   // mão ao longo do corte?
            double h, b;
            string? aviso = null;
            if (cosMao >= cosTol) { h = p.LarguraCm; b = p.AlturaCm; }             // Largura no plano
            else if (cosMao <= sinTol) { h = p.AlturaCm; b = p.LarguraCm; }        // Altura no plano
            else
            {
                double ang = Math.Acos(Math.Min(1, cosMao)) * 180 / Math.PI;
                (h, b) = cosMao >= Math.Sqrt(0.5) ? (p.LarguraCm, p.AlturaCm) : (p.AlturaCm, p.LarguraCm);
                aviso = $"seção girada {ang:0.#}° em relação ao corte — usada a dimensão mais próxima do plano (h = {h:0.#} cm)";
            }
            double s = plano.Ao_longo(p.X, p.Y), d = plano.Fora(p.X, p.Y);
            if (!selecionado && Math.Abs(d) > b / 2.0 + 1e-6) continue;                     // o corte não atravessa a seção
            if (somente == null && !o.LinhaInteira && plano.XMin is double xmin && s < xmin - h / 2.0) continue;
            if (somente == null && !o.LinhaInteira && plano.XMax is double xmax && s > xmax + h / 2.0) continue;
            cortados.Add((p, s, b, h, aviso, cosMao >= Math.Sqrt(0.5)));
        }
        cortados.Sort((a, c) => a.S.CompareTo(c.S));
        if (cortados.Count == 0) { res.Avisos.Add("Nenhum pilar Cassol cortado pelo plano."); return res; }
        if (cortados.Count == 1) res.Avisos.Add("Só 1 pilar no corte: pórtico em balanço (sem bielas).");
        double s0 = cortados[0].S;

        var nomes = new Dictionary<string, int>();
        foreach (var (p, s, b, h, aviso, lNoPlano) in cortados)
        {
            var pp = new PilarNoPortico { Pilar = p, PosicaoCm = s - s0, BCm = b, HCm = h, LarguraNoPlano = lNoPlano };
            string marca = string.IsNullOrWhiteSpace(p.Marca) ? "P?" : p.Marca.Trim();
            nomes[marca] = nomes.GetValueOrDefault(marca) + 1;
            pp.Nome = $"{marca}#{nomes[marca]}";
            if (aviso != null) pp.Avisos.Add(aviso);
            if (string.IsNullOrWhiteSpace(p.Marca)) pp.Avisos.Add("pilar sem Marca de tipo");

            // altura livre (tramo) = peça − engastamento (docs/21 §Família)
            var (alt, origemAlt, avisoAlt) = AlturaLivre(p, o);
            pp.AlturaLivreCm = alt; pp.OrigemAltura = origemAlt;
            if (avisoAlt is not null) pp.Avisos.Add(avisoAlt);
            if (pp.AlturaLivreCm is double al && al <= 0) { pp.Avisos.Add($"altura livre {al:0.#} cm ≤ 0"); pp.AlturaLivreCm = null; }

            // faixa de vento: pilares alinhados (mesma posição ao longo do corte) nos pórticos vizinhos
            double? antes = null, depois = null;
            foreach (var q in todos)
            {
                if (q.Id == p.Id) continue;
                double sq = plano.Ao_longo(q.X, q.Y);
                if (Math.Abs(sq - s) > o.ToleranciaAlinhamentoCm) continue;
                double dq = plano.Fora(q.X, q.Y) - plano.Fora(p.X, p.Y);
                if (dq > 1.0 && (depois == null || dq < depois)) depois = dq;
                if (dq < -1.0 && (antes == null || -dq < antes)) antes = -dq;
            }
            // vizinhos na mesma linha do corte (modelo inteiro): fachada (RP3) e área de influência
            double? la = null, ld = null;
            foreach (var q in todos)
            {
                if (q.Id == p.Id) continue;
                if (Math.Abs(plano.Fora(q.X, q.Y) - plano.Fora(p.X, p.Y)) > o.ToleranciaAlinhamentoCm) continue;
                double ds = plano.Ao_longo(q.X, q.Y) - s;
                if (ds > 1.0 && (ld == null || ds < ld)) ld = ds;
                if (ds < -1.0 && (la == null || -ds < la)) la = -ds;
            }
            pp.AoLongoAntesCm = la;
            pp.AoLongoDepoisCm = ld;
            pp.VizinhoAntesCm = antes;
            pp.VizinhoDepoisCm = depois;
            pp.FaixaVentoCm = antes is null && depois is null ? null : Math.Max(antes ?? 0, depois ?? 0);
            if (pp.FaixaVentoCm is null) pp.Avisos.Add("sem pilar alinhado em pórtico vizinho — faixa de vento a informar");

            // vigas apoiadas (ponta da viga perto da seção, em planta, abaixo do topo) → bw mínimo da face (RP14)
            double topo = p.ZBase + (pp.AlturaLivreCm ?? double.PositiveInfinity);
            foreach (var v in vigas)
            {
                if (string.Equals(v.Familia, o.FamiliaTelhaW, StringComparison.OrdinalIgnoreCase)) continue;
                foreach (var (vx, vy, vz) in new[] { (v.Xi, v.Yi, v.Zi), (v.Xf, v.Yf, v.Zf) })
                {
                    if (DistanciaAoRetangulo(p, vx, vy) > o.FolgaApoioCm) continue;
                    if (vz > topo + o.FolgaApoioCm || vz < p.ZBase) continue;
                    pp.Vigas.Add(v);
                    break;
                }
            }
            res.Pilares.Add(pp);
        }
        return res;
    }

    /// <summary>Altura livre (tramo, cm) do pilar: PEÇA-Comprimento − PEÇA-Altura Engastamento; senão o Comprimento do Revit; senão
    /// PEÇA-Comprimento − engastamento padrão (aviso).</summary>
    public static (double? Cm, string Origem, string? Aviso) AlturaLivre(PilarModelo p, OpcoesLeituraPortico? opcoes = null)
    {
        var o = opcoes ?? new OpcoesLeituraPortico();
        if (p.ComprimentoPecaCm is double cp && p.EngastamentoCm is double eng)
            return (cp - eng, "PEÇA-Comprimento − PEÇA-Altura Engastamento", null);
        if (p.ComprimentoCm is double c) return (c, "Comprimento (nível base → superior)", null);
        if (p.ComprimentoPecaCm is double cp2)
            return (cp2 - o.EngastamentoPadraoCm, $"PEÇA-Comprimento − {o.EngastamentoPadraoCm:0} (padrão)",
                    $"sem PEÇA-Altura Engastamento — usado {o.EngastamentoPadraoCm:0} cm");
        return (null, "", "altura livre não encontrada (sem PEÇA-Comprimento nem Comprimento)");
    }

    /// <summary>Distância em planta de um ponto à seção retangular do pilar (0 dentro).</summary>
    public static double DistanciaAoRetangulo(PilarModelo p, double x, double y)
    {
        double dx = x - p.X, dy = y - p.Y;
        double u = dx * p.MaoX + dy * p.MaoY;            // ao longo da Largura
        double w = -dx * p.MaoY + dy * p.MaoX;           // ao longo da Altura
        double eu = Math.Max(0, Math.Abs(u) - p.LarguraCm / 2.0);
        double ew = Math.Max(0, Math.Abs(w) - p.AlturaCm / 2.0);
        return Math.Sqrt(eu * eu + ew * ew);
    }
}
