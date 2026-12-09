using System.Globalization;

namespace Cassol.Dimensionamento.Core.LajeAlveolar;

/// <summary>Bloco N:V de uma LP (null = erro do Excel, #NUM!/#DIV/0!; os IFERROR da planilha dão 0).</summary>
public sealed record LinhaContinuidadeLP(double N, double? O, double? P, double? Q, double R, double T, double U, double? V);

/// <summary>Continuidade simples aceita para a marca (JK2).</summary>
public sealed record SolucaoContinuidadeLP(string Escolha, int NCabos, double Diametro, double P1, bool Automatico, double V, double M,
                                           double MMax, double VMax, double AsNeg, double TaxaCa, double FckCapa)
{
    /// <summary>Python: f"{escolha} + continuidade P1 = {p1:.0f} kgf·m/m (As⁻ {as:.2f} cm²/m, TAXA-CA {taxa:.2f} kg/m²)" com '.' → ','.</summary>
    public string Texto =>
        ($"{Escolha} + continuidade P1 = {OtimizadorLP.F0(P1)} kgf·m/m (As⁻ {AsNeg.ToString("F2", CultureInfo.InvariantCulture)} cm²/m, " +
         $"TAXA-CA {TaxaCa.ToString("F2", CultureInfo.InvariantCulture)} kg/m²)").Replace('.', ',');
}

/// <summary>
/// Continuidade simples da laje LP (etapa JK2) — porte de engine/lp_continuidade.py (golden tests/golden/lp_continuidade_casos.json =
/// Excel 16, 40 casos × 48 células, 0 diferenças). Réplica do bloco N:V da Plan1 da planilha simples (docs/17 §4), todas as LP.
/// Decisão do plugin: configuração testada (menor → maior) com P ≤ Mmáx, N ≤ Vmáx (capa real), vão ≤ vão máximo (não LP15) e
/// As⁻ calculável (SJ14). Automático = menor P1 (passos de 100 kgf·m/m) que passa; digitado = o digitado.
/// </summary>
public static class ContinuidadeLP
{
    public const double FckCapaPadrao = 40;      // L6
    public const double P1Passo = 100;
    public const double P1Max = 100_000;

    /// <summary>U{linha} = Σbw/1,25 — expressões exatas da planilha.</summary>
    public static readonly IReadOnlyDictionary<string, double> SigmaBw = new Dictionary<string, double>
    {
        ["LP15"] = (2 * 3 + 24.4) / 1.25,
        ["LP20"] = (2 * 5.4 + 5 * 3.4) / 1.25,
        ["LP26,5"] = (2 * 6.3 + 4 * 3.9) / 1.25,
        ["LP32"] = (2 * 6.15 + 3 * 5.4) / 1.25,
        ["LP40"] = (2 * 7.9 + 3 * 5) / 1.25,
        ["LP50"] = (2 * 10.2 + 3 * 6.8) / 1.25,
    };

    public static LinhaContinuidadeLP CalcularLinha(string lp, EntradaLP e, double p1, double fckCapa = FckCapaPadrao)
    {
        var t = MotorLP.Tabelas[MotorLP.NormalizarLp(lp)];
        double b = double.Parse(t.Nome[2..].Replace(',', '.'), CultureInfo.InvariantCulture);   // B
        double c = t.Pp;                                       // C
        double d = e.Sc;                                       // D = $L$3
        double ee = ((e.Capa + 1) / 100) * 2500;               // E
        double f = c + d + ee;                                 // F
        double g = e.Vao;                                      // G
        double n = g == 0 ? 0 : (c + ee) * g / 2 + (0.5 * d * Math.Pow(g, 2) + p1) / g;   // IFERROR(…, 0)
        double? o = null, p = null;
        if (f != 0)
        {
            o = n / f;
            p = n * o.Value - 0.5 * f * Math.Pow(o.Value, 2) - p1;
        }
        double tt = b + e.Capa - 3;                            // T
        double u = SigmaBw[t.Nome];                            // U
        double fcd = 10 * fckCapa / 1.4;
        double den = 0.425 * fcd * u * Math.Pow(tt, 2);
        double? v = null;
        if (den != 0)
        {
            double raiz = 1 - (1.4 * p1 * 100) / den;
            if (raiz >= 0) v = 1.25 * tt * (1 - Math.Pow(raiz, 0.5));   // raiz < 0 → #NUM! (SJ14)
        }
        double? q = v is double vv ? 0.68 * fcd * u * vv / (10 * 500 / 1.15) : null;
        double r = q is double qq && g != 0 ? qq * 0.8 * (g / 4) / g : 0;       // IFERROR(…, 0)
        return new LinhaContinuidadeLP(n, o, p, q, r, tt, u, v);
    }

    /// <summary>Todas as linhas (3–8): chaves "N3"…"V8", como a planilha.</summary>
    public static Dictionary<string, double?> Calcular(EntradaLP e, double p1, double fckCapa = FckCapaPadrao)
    {
        var o = new Dictionary<string, double?>();
        foreach (var t in MotorLP.Tabelas.Values)
        {
            var x = CalcularLinha(t.Nome, e, p1, fckCapa);
            o[$"N{t.Linha}"] = x.N; o[$"O{t.Linha}"] = x.O; o[$"P{t.Linha}"] = x.P; o[$"Q{t.Linha}"] = x.Q;
            o[$"R{t.Linha}"] = x.R; o[$"T{t.Linha}"] = x.T; o[$"U{t.Linha}"] = x.U; o[$"V{t.Linha}"] = x.V;
        }
        return o;
    }

    /// <summary>1ª configuração testada (menor → maior) que passa com este P1; null se nenhuma.</summary>
    public static SolucaoContinuidadeLP? Verificar(string lp, EntradaLP e, double p1, double fckCapa = FckCapaPadrao, bool automatico = false)
    {
        lp = MotorLP.NormalizarLp(lp);
        var t = MotorLP.Tabelas[lp];
        var x = CalcularLinha(lp, e, p1, fckCapa);
        if (x.P is not double p || x.Q is not double q) return null;
        if (lp != "LP15" && e.Vao > t.VaoMax) return null;
        foreach (var k in t.Testadas)
        {
            var c = t.Configs[k];
            var (mMax, vMax) = MotorLP.MMaxVMax(t, c, e);
            if (p <= mMax && x.N <= vMax)
            {
                var (n, phi) = MotorLP.Cabos(c.Texto)!.Value;
                return new SolucaoContinuidadeLP(c.Texto, n, phi, p1, automatico, x.N, p, mMax, vMax, q, x.R, fckCapa);
            }
        }
        return null;
    }

    /// <summary>p1 = null → automático (menor P1 que passa); senão só o digitado (> 0).</summary>
    public static SolucaoContinuidadeLP? Resolver(string lp, EntradaLP e, double? p1 = null, double? fckCapa = null)
    {
        double fck = fckCapa ?? FckCapaPadrao;
        if (p1 is double pd) return pd > 0 ? Verificar(lp, e, pd, fck) : null;
        for (int k = 1; k * P1Passo <= P1Max; k++)
        {
            double p = k * P1Passo;
            if (CalcularLinha(lp, e, p, fck).V is null) return null;      // passou da capacidade da capa (SJ14)
            if (Verificar(lp, e, p, fck, automatico: true) is { } s) return s;
        }
        return null;
    }
}
