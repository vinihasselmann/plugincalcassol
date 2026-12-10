using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPI;
using Cassol.Dimensionamento.Core.Vigas.VPI.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPJ;
using Cassol.Dimensionamento.Core.Vigas.VPJ.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPL;
using Cassol.Dimensionamento.Core.Vigas.VPR;
using Cassol.Dimensionamento.Core.Vigas.VPR.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPT;
using Cassol.Dimensionamento.Core.Vigas.VPT.Leitura;

namespace Cassol.Dimensionamento.Core.Vigas.Manual;

/// <summary>
/// Solução manual de uma marca (docs/22): seção + armadura. L/T/I: <see cref="Secao"/> = nome da seção do catálogo (AM3);
/// R/J/U: <see cref="Bw"/> × <see cref="H"/> livres (J: h = lado menor). É o que fica gravado no projeto (AM4, AM-V3).
/// </summary>
public sealed record SolucaoManual(string Secao, double Bw, double H, ArmaduraManual Armadura);

/// <summary>
/// AM-V1: a solução manual aplicada à marca inteira — todos os cenários de laje (como o automático, P18): o resultado
/// exibido/gravado é o do cenário mais exigente, e os cenários que a solução não atende viram aviso. Devolve o mesmo
/// resultado de grupo do automático (a janela, a gravação e o memorial não mudam).
/// </summary>
public static class GrupoManual
{
    public const string AvisoManual = "MANUAL — seção e armadura escolhidas pelo projetista (não é o mínimo calculado)";

    /// <summary>Resultado do grupo + a avaliação do cenário exibido (erros de detalhamento, motivos, taxas).</summary>
    public sealed record Saida<TGrupo, TRes>(TGrupo? Grupo, AvaliacaoManual<TRes> Avaliacao) where TGrupo : class where TRes : class;

    private static AvaliacaoManual<T> Erro<T>(string m) where T : class => new() { ErrosDetalhamento = new[] { m } };

    /// <summary>Avalia em cada cenário e escolhe o mais exigente (mesma ordem do automático; empate = 1º cenário).</summary>
    private static (List<(TC C, AvaliacaoManual<TR> Av)> Todos, int Pior, AvaliacaoManual<TR>? Invalida) Cenarios<TC, TR>(
        IReadOnlyList<TC> cenarios, Func<TC, AvaliacaoManual<TR>> avaliar, Comparison<TR> exigencia) where TR : class
    {
        var todos = cenarios.Select(c => (C: c, Av: avaliar(c))).ToList();
        var inv = todos.Select(t => t.Av).FirstOrDefault(av => !av.Valida);
        if (inv is not null) return (todos, -1, inv);
        int pior = todos.Select((t, i) => (t, i)).OrderBy(x => x.t.Av.Resultado!, Comparer<TR>.Create(exigencia)).ThenBy(x => x.i).First().i;
        return (todos, pior, null);
    }

    private static List<string> Avisos<TC, TR>(List<(TC C, AvaliacaoManual<TR> Av)> todos, int pior, Func<TC, string> rotulo) where TR : class
    {
        var l = new List<string> { AvisoManual };
        if (todos.Count > 1)
        {
            l.Add($"pior caso: {rotulo(todos[pior].C)}");
            foreach (var (c, av) in todos.Where((_, i) => i != pior))
                if (!av.Passa) l.Add($"a solução manual NÃO atende {rotulo(c)} — conferir");
        }
        return l;
    }

    // ------------------------------------------------------------------ L
    public static List<SecaoL> SecoesL(GrupoViga g, ConfigOtimizador cfg) =>
        g.Cenarios.FirstOrDefault(c => !c.Incompativel) is { } c0 ? ManualVPL.Secoes(c0.Entrada, cfg) : new();

    public static Saida<ResultadoGrupo, ResultadoOtimizacao> L(GrupoViga g, SecaoL sec, ArmaduraManual a, ConfigOtimizador cfg)
    {
        var cen = g.Cenarios.Where(c => !c.Incompativel).ToList();
        if (cen.Count == 0) return new(null, Erro<ResultadoOtimizacao>("sem cenário de laje compatível para dimensionar"));
        var (todos, pior, inv) = Cenarios(cen, c => ManualVPL.Avaliar(c.Entrada, sec, a, cfg), DimensionadorGrupo.CompararExigencia);
        if (inv is not null) return new(null, inv);
        var rg = new ResultadoGrupo(todos.Select(t => new AvaliacaoCenario(t.C, t.Av.Resultado!)).ToList(), null,
                                    Avisos(todos, pior, c => $"{c.Laje.Rotulo} ({c.Laje.Modelo})"));
        return new(rg with { Escolhido = rg.Avaliacoes[pior] }, todos[pior].Av);
    }

    // ------------------------------------------------------------------ T
    public static List<SecaoT> SecoesT(GrupoVigaT g) =>
        g.Cenarios.FirstOrDefault(c => !c.Incompleto) is { } c0 ? ManualVPT.Secoes(c0.Entrada) : new();

    public static Saida<ResultadoGrupoT, ResultadoOtimizacaoT> T(GrupoVigaT g, SecaoT sec, ArmaduraManual a, ConfigOtimizadorT cfg)
    {
        var cen = g.Cenarios.Where(c => !c.Incompleto).ToList();
        if (cen.Count == 0) return new(null, Erro<ResultadoOtimizacaoT>("sem par de lajes completo para dimensionar"));
        var (todos, pior, inv) = Cenarios(cen, c => ManualVPT.Avaliar(c.Entrada, sec, a, cfg), DimensionadorGrupoT.CompararExigencia);
        if (inv is not null) return new(null, inv);
        var av = todos.Select(t => new AvaliacaoCenarioT(t.C, t.Av.Resultado!)).ToList();
        return new(new ResultadoGrupoT(av, av[pior], Avisos(todos, pior, c => c.Rotulo)), todos[pior].Av);
    }

    // ------------------------------------------------------------------ I
    public static List<SecaoI> SecoesI(GrupoVigaI g) =>
        g.Cenarios.FirstOrDefault(c => !c.Incompleto) is { } c0 ? ManualVPI.Secoes(c0.Entrada) : new();

    public static Saida<ResultadoGrupoI, ResultadoOtimizacaoI> I(GrupoVigaI g, SecaoI sec, ArmaduraManual a, ConfigOtimizadorI cfg)
    {
        if (g.Bloqueio is { } b) return new(null, Erro<ResultadoOtimizacaoI>(b));
        var cen = g.Cenarios.Where(c => !c.Incompleto).ToList();
        if (cen.Count == 0) return new(null, Erro<ResultadoOtimizacaoI>("sem par de lajes completo para dimensionar"));
        var (todos, pior, inv) = Cenarios(cen, c => ManualVPI.Avaliar(c.Entrada, sec, a, cfg), DimensionadorGrupoI.CompararExigencia);
        if (inv is not null) return new(null, inv);
        var av = todos.Select(t => new AvaliacaoCenarioI(t.C, t.Av.Resultado!)).ToList();
        return new(new ResultadoGrupoI(av, av[pior], Avisos(todos, pior, c => c.Rotulo)), todos[pior].Av);
    }

    // ------------------------------------------------------------------ R (um cenário só)
    public static Saida<ResultadoGrupoR, ResultadoOtimizacaoR> R(GrupoVigaR g, SecaoR sec, ArmaduraManual a, ConfigOtimizadorR cfg)
    {
        if (g.EntradaBase is not { Vao: > 0 } e)
            return new(null, Erro<ResultadoOtimizacaoR>(ResumoResultadoR.MotivoNaoPronto(g) ?? "marca não pronta"));
        var av = ManualVPR.Avaliar(e, sec, a, cfg);
        return new(av.Valida ? new ResultadoGrupoR(av.Resultado, new[] { AvisoManual }) : null, av);
    }

    // ------------------------------------------------------------------ J / U (um cenário só)
    public static Saida<ResultadoGrupoJ, ResultadoOtimizacaoJ> J(GrupoVigaJ g, double bw, double h, ArmaduraManual a, ConfigOtimizadorJ cfg)
    {
        if (!g.Pronto || g.EntradaBase is not { } e)
            return new(null, Erro<ResultadoOtimizacaoJ>(ResumoResultadoJ.MotivoNaoPronto(g) ?? "marca não pronta"));
        var av = ManualVPJ.Avaliar(e, ManualVPJ.Secao(e, bw, h), a, cfg);
        return new(av.Valida ? new ResultadoGrupoJ(av.Resultado, new[] { AvisoManual }) : null, av);
    }

    /// <summary>Armadura de um layout de otimizador (ponto de partida do editor = solução automática).</summary>
    public static ArmaduraManual DeLayout(int[] cord, int[] barras, double[] phis) => ArmaduraManual.De(cord, barras, phis);
}
