using Cassol.Dimensionamento.Core.Pilares.Leitura;

namespace Cassol.Dimensionamento.Core.Pilares.Cargas;

// PI4b (docs/21, RP5) — cargas verticais do pilar pela fonte "plugin": reações das vigas apoiadas (as cargas que o próprio
// plugin usa em cada viga, entradas padrão) + peso próprio, com as MESMAS regras de combinação da REV.09 (aba do pilar):
// Fz máx = total × 1,1 (H7); Fz mín = permanente + sucção (H8), sucção = −0,08 tf/m² × área de cobertura (H5).
// Unidades: tf, m. Valores característicos (o P-Calc aplica γf).

/// <summary>Uma carga no topo/consolo do pilar (característica, tf). <c>ExcentricidadeM</c> = posição ao longo do corte em
/// relação ao eixo do pilar (+ = sentido do corte); só vigas no plano do pórtico (RP6) têm excentricidade.</summary>
public sealed record CargaNoPilar(string Origem, double G1, double G2, double Q, double ExcentricidadeM = 0.0)
{
    public double Total => G1 + G2 + Q;
}

public sealed class FzPilar
{
    public double PesoProprio;                      // E2
    public List<CargaNoPilar> Cargas = new();
    public double AreaCoberturaM2;                  // para a sucção (H5)
    public double Permanente => PesoProprio + Cargas.Sum(c => c.G1 + c.G2);        // H2
    public double Acidental => Cargas.Sum(c => c.Q);                                // H3
    public double Total => Permanente + Acidental;                                  // H4
    public double Succao => -AreaCoberturaM2 * CargasPilar.SuccaoCobertura;         // H5
    public double FzMax => Total * CargasPilar.FatorFzMax;                          // H7
    public double FzMin => Permanente + Succao;                                     // H8
    /// <summary>Momento no topo pela excentricidade das vigas do plano (RP6), tf·m, anti-horário + (convenção do pórtico):
    /// carga para baixo a +e → −R·e. Usa a carga total característica.</summary>
    public double MomentoTopo => -Cargas.Sum(c => c.Total * c.ExcentricidadeM);
}

public static class CargasPilar
{
    public const double PesoConcreto = 2.5;          // tf/m³ (REV.09)
    public const double FatorFzMax = 1.1;            // H7
    public const double SuccaoCobertura = 0.08;      // tf/m² (H5)

    /// <summary>E2 da REV.09: (A·h − furo·(h − 0,7))·2,5 — furo do condutor pluvial (π·Ø²/4) quando houver.</summary>
    public static double PesoProprio(SecaoPilar s, double alturaM, double? diametroCondutorCm = null)
    {
        double furo = diametroCondutorCm is double d && d > 0 ? Math.PI * Math.Pow(d / 100.0, 2) / 4.0 : 0.0;
        return ((s.Area * alturaM) - (furo * (alturaM - 0.7))) * PesoConcreto;
    }

    /// <summary>Área de influência da cobertura (m²): metade da distância aos pilares vizinhos na mesma linha do modelo × metade
    /// da distância aos pórticos vizinhos (de cada lado; na borda, só o lado que existe).</summary>
    public static double AreaInfluencia(LeituraPortico l, int k)
    {
        var p = l.Pilares[k];
        // ao longo do corte: vizinhos na mesma linha do MODELO (o pórtico pode ser parte da linha — pilar interno)
        double ao = (p.AoLongoAntesCm ?? 0) / 2.0 + (p.AoLongoDepoisCm ?? 0) / 2.0;
        double tr = (p.VizinhoAntesCm ?? 0) / 2.0 + (p.VizinhoDepoisCm ?? 0) / 2.0;
        return ao / 100.0 * (tr / 100.0);
    }

    /// <summary>Excentricidade (m) da ponta de uma viga no plano do corte (RP6); 0 se a viga não é paralela ao corte (±10°).</summary>
    public static double Excentricidade(PlanoCorte plano, PilarModelo pilar, VigaModelo v, bool noInicio, double tolGraus = 10.0)
    {
        double dx = v.Xf - v.Xi, dy = v.Yf - v.Yi, l = Math.Sqrt(dx * dx + dy * dy);
        if (l < 1e-9) return 0.0;
        double cos = Math.Abs((dx * plano.DirX + dy * plano.DirY) / l);
        if (cos < Math.Cos(tolGraus * Math.PI / 180.0)) return 0.0;
        double x = noInicio ? v.Xi : v.Xf, y = noInicio ? v.Yi : v.Yf;
        return (plano.Ao_longo(x, y) - plano.Ao_longo(pilar.X, pilar.Y)) / 100.0;
    }

    /// <summary>Fz de cada pilar do pórtico: reação (pior cenário de laje da marca) de cada viga apoiada na ponta que chega ao
    /// pilar + excentricidade RP6 + área de influência; peso próprio pela seção da rodada (<see cref="ComSecao"/>).
    /// <paramref name="cargasDaViga"/>(id) → (rótulo, cenários) ou null se a viga não tem cargas (aviso).</summary>
    public static List<FzPilar> Montar(LeituraPortico l,
        Func<long, (string Rotulo, IReadOnlyList<Vigas.Apoios.CargasViga> Cenarios)?> cargasDaViga, List<string> avisos,
        CoberturaPilares? cobertura = null)
    {
        var saida = new List<FzPilar>();
        for (int k = 0; k < l.Pilares.Count; k++)
        {
            var p = l.Pilares[k];
            var f = new FzPilar { AreaCoberturaM2 = AreaInfluencia(l, k) };
            foreach (var v in p.Vigas)
            {
                bool ini = PontaNoInicio(p.Pilar, v);
                var c = cargasDaViga(v.Id);
                if (c is not { } cv || cv.Cenarios.Count == 0 ||
                    Vigas.Apoios.ApoiosVigas.PiorReacao(cv.Cenarios, ini) is not Vigas.Apoios.Reacao r)
                {
                    avisos.Add($"{p.Nome}: viga {(string.IsNullOrWhiteSpace(v.Marca) ? v.Id.ToString() : v.Marca)} sem cargas lidas — fora do Fz");
                    continue;
                }
                f.Cargas.Add(new CargaNoPilar(cv.Rotulo, r.G1, r.G2, r.Q, Excentricidade(l.Plano, p.Pilar, v, ini)));
            }
            // cobertura direto no pilar → pela área de influência, como a REV.09 (E4/E5) — usuário 2026-12-10. Vale para o pilar que
            // chega à cobertura (topo no nível dos mais altos do pórtico) sem viga apoiada no topo — também quando ele apoia vigas
            // mais abaixo (mezanino): 30.360, P02 50x60 com as vigas do mezanino a 8 m e a cobertura metálica a 13,30 m (2026-12-11).
            if (cobertura is not null && f.AreaCoberturaM2 > 0 && ChegaNaCobertura(l, k) && !VigaNoTopo(p))
            {
                var (g, q) = cobertura.Cargas(f.AreaCoberturaM2);
                string rot = p.Vigas.Count == 0 ? "sem viga" : "sem viga no topo";
                f.Cargas.Add(new CargaNoPilar($"cobertura {cobertura.TipoCob} × {f.AreaCoberturaM2:0.##} m² ({rot})", g, 0, q));
            }
            saida.Add(f);
        }
        return saida;
    }

    /// <summary>Folga (cm) para "viga no topo" e "chega na cobertura".</summary>
    public const double ToleranciaTopoCm = 150.0;

    /// <summary>Cota do topo do pilar (cm): locação + altura livre.</summary>
    public static double? Topo(PilarNoPortico p) => p.AlturaLivreCm is double h ? p.Pilar.ZBase + h : null;

    /// <summary>O pilar chega à cobertura: topo a menos de <see cref="ToleranciaTopoCm"/> do topo mais alto do pórtico.</summary>
    public static bool ChegaNaCobertura(LeituraPortico l, int k)
    {
        var topos = l.Pilares.Select(Topo).Where(t => t is not null).Select(t => t!.Value).ToList();
        if (Topo(l.Pilares[k]) is not double t || topos.Count == 0) return true;
        return t >= topos.Max() - ToleranciaTopoCm;
    }

    /// <summary>Alguma viga apoiada no topo do pilar (fundo da viga a menos de <see cref="ToleranciaTopoCm"/> do topo) — a
    /// cobertura chega por ela.</summary>
    public static bool VigaNoTopo(PilarNoPortico p) =>
        Topo(p) is double t && p.Vigas.Any(v => Math.Min(v.Zi, v.Zf) >= t - ToleranciaTopoCm);

    /// <summary>Cópia com o peso próprio da seção <paramref name="s"/> (altura livre do pilar; furo do condutor, se houver).</summary>
    public static FzPilar ComSecao(FzPilar f, PilarNoPortico p, SecaoPilar s) => new()
    {
        PesoProprio = PesoProprio(s, (p.AlturaLivreCm ?? 0) / 100.0, p.Pilar.DiametroCondutorCm),
        Cargas = f.Cargas, AreaCoberturaM2 = f.AreaCoberturaM2,
    };

    /// <summary>Ponta da viga que apoia no pilar: a mais próxima da seção.</summary>
    public static bool PontaNoInicio(PilarModelo p, VigaModelo v) =>
        LeitorPortico.DistanciaAoRetangulo(p, v.Xi, v.Yi) <= LeitorPortico.DistanciaAoRetangulo(p, v.Xf, v.Yf);
}

/// <summary>Cobertura apoiada direto no pilar (sem viga): REV.09 E4 = (peso do tipo + utilidades)/1000 × área (permanente) e
/// E5 = acidental/1000 × área — mesmas tabelas da BASES (terças W pelo vão entre terças). Padrão em config/padroes_pilares.json.</summary>
public sealed record CoberturaPilares(string TipoCob = "TEL MET + TER MET", double Utilidades = 80.0, double Acidental = 25.0,
    double VaoTercas = 24.45, string TipoTelha = "TELHA FIB 8MM")
{
    /// <summary>(G, Q) em tf para a área (m²), pelo motor da REV.09.</summary>
    public (double G, double Q) Cargas(double areaM2)
    {
        var obra = new ObraPilares { Utilidades = Utilidades, Acidental = Acidental, VaoTercas = VaoTercas, TipoTelha = TipoTelha };
        var r = LevantamentoPilar.Calcular(new EntradaPilar { TipoCob = TipoCob, AreaCob = areaM2 }, obra);
        return (r.Celulas["E4"], r.Celulas["E5"]);
    }
}
