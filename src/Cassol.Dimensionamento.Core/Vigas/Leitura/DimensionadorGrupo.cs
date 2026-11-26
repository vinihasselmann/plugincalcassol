using Cassol.Dimensionamento.Core.Catalogo;
using Cassol.Dimensionamento.Core.Vigas.VPL;

namespace Cassol.Dimensionamento.Core.Vigas.Leitura;

/// <summary>Resultado do otimizador para um cenário de laje.</summary>
public sealed record AvaliacaoCenario(CenarioLaje Cenario, ResultadoOtimizacao Resultado);

/// <summary>Resultado da marca: todos os cenários, o pior caso escolhido e a conferência cruzada.</summary>
public sealed record ResultadoGrupo(IReadOnlyList<AvaliacaoCenario> Avaliacoes, AvaliacaoCenario? Escolhido,
                                    IReadOnlyList<string> Avisos);

/// <summary>
/// Dimensiona uma marca pelo pior caso entre os cenários de laje (P18, opção a — 2026-11-26):
/// roda o otimizador para cada laje distinta com o vão de cálculo do grupo e fica com o cenário que
/// mais exige; depois confere se a solução escolhida atende os outros cenários. Cenários incompatíveis
/// (laje mais alta que o assento) ficam fora.
/// </summary>
public static class DimensionadorGrupo
{
    /// <summary>
    /// Ordem "mais exigente primeiro": não passou &gt; passou; maior h; maior bw; maior taxa protendida;
    /// maior taxa passiva. &lt; 0 se <paramref name="a"/> é mais exigente que <paramref name="b"/>.
    /// </summary>
    public static int CompararExigencia(ResultadoOtimizacao a, ResultadoOtimizacao b)
    {
        int c = a.Passou.CompareTo(b.Passou);                       // false antes de true
        if (c != 0) return c;
        c = -(a.Secao?.H ?? 0).CompareTo(b.Secao?.H ?? 0);
        if (c != 0) return c;
        c = -(a.Secao?.Bw ?? 0).CompareTo(b.Secao?.Bw ?? 0);
        if (c != 0) return c;
        c = -(a.Calc?.TxProt ?? 0).CompareTo(b.Calc?.TxProt ?? 0);
        if (c != 0) return c;
        return -(a.Calc?.TxPassiva ?? 0).CompareTo(b.Calc?.TxPassiva ?? 0);
    }

    public static ResultadoGrupo Dimensionar(GrupoViga grupo, ConfigOtimizador? cfg = null, CatalogoSecoes? catalogo = null)
    {
        cfg ??= new ConfigOtimizador();
        var avals = grupo.Cenarios.Where(c => !c.Incompativel).Select(c => new AvaliacaoCenario(c, OtimizadorVPL.Dimensionar(c.Entrada, cfg, catalogo))).ToList();
        if (avals.Count == 0) return new ResultadoGrupo(avals, null, new[] { "sem cenário de laje compatível para dimensionar" });

        // ordenação estável: empate → cenário com mais peças (ordem dos cenários)
        var escolhido = avals.Select((a, i) => (a, i))
                             .OrderBy(t => t.a.Resultado, Comparer<ResultadoOtimizacao>.Create(CompararExigencia))
                             .ThenBy(t => t.i).First().a;
        var avisos = new List<string>();
        if (avals.Count > 1)
        {
            avisos.Add($"pior caso: {escolhido.Cenario.Laje.Rotulo} ({escolhido.Cenario.Laje.Modelo})");
            var r = escolhido.Resultado;
            if (r.Secao is not null && r.Layout is not null)
                foreach (var outro in avals.Where(a => !ReferenceEquals(a, escolhido)))
                    if (!Atende(outro.Cenario.Entrada, r.Secao, r.Layout, cfg))
                        avisos.Add($"a solução de {escolhido.Cenario.Laje.Rotulo} ({r.Secao.Nome}) NÃO atende {outro.Cenario.Laje.Rotulo} — conferir");
        }
        return new ResultadoGrupo(avals, escolhido, avisos);
    }

    /// <summary>A seção + armadura escolhidas passam com as cargas de outro cenário?</summary>
    public static bool Atende(EntradaVPL cenario, SecaoL secao, LayoutVPL layout, ConfigOtimizador cfg)
    {
        try
        {
            var r = MotorVPL.Calcular(OtimizadorVPL.Montar(cenario, secao, layout, cfg));
            return OtimizadorVPL.Aprovado(r, layout, cfg);
        }
        catch (Exception ex) when (ex is DivideByZeroException or ArgumentException or KeyNotFoundException)
        {
            return false;
        }
    }
}
