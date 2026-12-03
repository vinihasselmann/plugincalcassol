using System.Globalization;
using Cassol.Dimensionamento.Core.Catalogo;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPL;
using Cassol.Dimensionamento.Core.Vigas.VPT;
using Cassol.Dimensionamento.Core.Vigas.VPT.Leitura;

namespace Cassol.Dimensionamento.Core.Vigas.SemProtensao;

/// <summary>
/// Regra "Testar viga sem protensão" (último recurso — L e T; a I fica de fora por convenção) — porte de
/// engine/sem_protensao.py (decisão do usuário 2026-12-03, caso V08 da rampa).
/// Rodada 1 = otimizador de sempre, sem nenhuma mudança. Só se ela der NÃO PASSA e a opção estiver ligada roda a rodada 2:
/// mesmas seções e ordem, só layouts SEM cordoalha, mesma pontuação, deixando de exigir SÓ a σinf de montagem
/// (check "montagem_inf") e a faixa da tensão inferior (L: C143 em H140 ± 10; T: C228 em H223 ± 10).
/// Os otimizadores L/T não são alterados (só as funções públicas deles são chamadas).
/// </summary>
public static class SemProtensaoComum
{
    public const string Rotulo = "aprovada só com barras (viga leve)";

    internal static string G(double x) => x.ToString("G6", CultureInfo.InvariantCulture);

    internal static string Aviso(string sec, bool montagemInf, bool faixaFora, string celula, string alvo)
    {
        var itens = new List<string>();
        if (!montagemInf) itens.Add("σinf na montagem (montagem_inf)");
        if (faixaFora) itens.Add($"faixa {celula} ± 10 em torno de {alvo}");
        var relax = itens.Count > 0 ? string.Join(", ", itens) : "nenhuma regra (passou com folga)";
        return $"Testar viga sem protensão: nenhuma solução passou nas regras normais; {sec} aprovada só com barras " +
               $"(último recurso) — não exigidos: {relax}. Conferir.";
    }

    /// <summary>O resultado saiu da rodada 2 (aprovado só com barras pela regra de último recurso)?</summary>
    public static bool EhSemProtensao(string mensagem) => mensagem.StartsWith(Rotulo, StringComparison.Ordinal);
}

/// <summary>Rodada 2 da viga L.</summary>
public static class SemProtensaoL
{
    public static ConfigOtimizador Relaxada(ConfigOtimizador cfg) => cfg with
    {
        Checks = cfg.Checks.Where(k => k != "montagem_inf").ToArray(), TolC143 = double.PositiveInfinity,
    };

    private static ResultadoVPL? CalcularOuNulo(EntradaVPL e)
    {
        try { return MotorVPL.Calcular(e); }
        catch (Exception ex) when (ex is DivideByZeroException or ArgumentException) { return null; }
    }

    private static string MensagemTroca(SecaoL original, SecaoL escolhida)
    {
        if (escolhida.Nome == original.Nome) return "";
        return $"{(escolhida.H * escolhida.Bw < original.H * original.Bw ? "reduzir" : "aumentar")} seção para {escolhida.Nome}";
    }

    /// <summary>Rodada 2 (só barras, regras relaxadas); null = também não passa.</summary>
    public static ResultadoOtimizacao? Rodada2(EntradaVPL b, ResultadoOtimizacao r1, ConfigOtimizador? cfg = null, CatalogoSecoes? catalogo = null)
    {
        cfg ??= new ConfigOtimizador();
        if (r1.SecaoOriginal.Length == 0) return null;       // rodada 1 parou antes das seções (capa/bw inválidos)
        var cfg2 = Relaxada(cfg);
        var (seq, _) = OtimizadorVPL.SequenciaSecoes(b, catalogo, cfg);
        var original = seq.First(s => s.H == b.H && s.Bw == b.Bw);
        var todos = OtimizadorVPL.LayoutsCache(b.Bw, cfg).Where(L => L.NCord == 0).ToList();
        var calcs = new ResultadoVPL?[todos.Count];
        var testadas = new List<string>();
        foreach (var sec in seq)
        {
            testadas.Add(sec.Nome);
            if (cfg.Paralelo) Parallel.For(0, todos.Count, i => calcs[i] = CalcularOuNulo(OtimizadorVPL.Montar(b, sec, todos[i], cfg)));
            else for (int i = 0; i < todos.Count; i++) calcs[i] = CalcularOuNulo(OtimizadorVPL.Montar(b, sec, todos[i], cfg));
            (double[] P, ResultadoVPL R, LayoutVPL L)? melhor = null;
            for (int i = 0; i < todos.Count; i++)
            {
                if (calcs[i] is not { } r || !OtimizadorVPL.Aprovado(r, todos[i], cfg2)) continue;
                var p = OtimizadorVPL.Pontuacao(r, todos[i], cfg2);
                if (melhor is null || OtimizadorVPL.CompararTuplas(p, melhor.Value.P) < 0) melhor = (p, r, todos[i]);
            }
            if (melhor is not { } m) continue;
            var res = new ResultadoOtimizacao
            {
                Passou = true, Modo = "CA", Secao = sec, Entrada = OtimizadorVPL.Montar(b, sec, m.L, cfg), Calc = m.R, Layout = m.L,
                SecaoOriginal = r1.SecaoOriginal,
            };
            var troca = MensagemTroca(original, sec);
            res.Mensagem = SemProtensaoComum.Rotulo + (troca.Length > 0 ? "; " + troca : "");
            res.SecoesTestadas.AddRange(testadas);
            res.Avisos.AddRange(r1.Avisos.Where(a => a != r1.Mensagem));
            res.Avisos.Add(SemProtensaoComum.Aviso(sec.Nome, m.R.Check("montagem_inf"), OtimizadorVPL.DistanciaFaixa(m.R, cfg) > 0, "C143", "H140"));
            if (sec.Tipo == "estendida")
                res.Avisos.Add($"{sec.Nome} é uma L estendida acima do catálogo (altura de " +
                               $"{SemProtensaoComum.G(cfg.LPassoExtra)} em {SemProtensaoComum.G(cfg.LPassoExtra)} cm) — conferir a forma");
            return res;
        }
        return null;
    }

    /// <summary>Rodada 1 (otimizador L intocado) e, só se não passar e a opção estiver ligada, a rodada 2.</summary>
    public static ResultadoOtimizacao Dimensionar(EntradaVPL b, ConfigOtimizador? cfg = null, CatalogoSecoes? catalogo = null, bool testarSemProtensao = true)
    {
        var r1 = OtimizadorVPL.Dimensionar(b, cfg, catalogo);
        if (r1.Passou || !testarSemProtensao) return r1;
        return Rodada2(b, r1, cfg, catalogo) ?? r1;
    }

    /// <summary>
    /// Marca inteira (pior caso entre lajes). Opção desligada, ou nenhum cenário reprovado → exatamente
    /// <see cref="DimensionadorGrupo.Dimensionar"/> (mesmo objeto). Senão, cada cenário reprovado tenta a rodada 2
    /// e o pior caso é escolhido de novo com a mesma regra (P18).
    /// </summary>
    public static ResultadoGrupo DimensionarGrupo(GrupoViga grupo, ConfigOtimizador? cfg = null, bool testarSemProtensao = true, CatalogoSecoes? catalogo = null)
    {
        cfg ??= new ConfigOtimizador();
        var rg = DimensionadorGrupo.Dimensionar(grupo, cfg, catalogo);
        if (!testarSemProtensao || rg.Escolhido is null || rg.Escolhido.Resultado.Passou) return rg;
        var avals = rg.Avaliacoes.Select(a => a.Resultado.Passou ? a
                        : Rodada2(a.Cenario.Entrada, a.Resultado, cfg, catalogo) is { } r2 ? new AvaliacaoCenario(a.Cenario, r2) : a).ToList();
        if (avals.SequenceEqual(rg.Avaliacoes)) return rg;
        var escolhido = avals.Select((a, i) => (a, i))
                             .OrderBy(t => t.a.Resultado, Comparer<ResultadoOtimizacao>.Create(DimensionadorGrupo.CompararExigencia))
                             .ThenBy(t => t.i).First().a;
        var avisos = new List<string>();
        if (avals.Count > 1)
        {
            avisos.Add($"pior caso: {escolhido.Cenario.Laje.Rotulo} ({escolhido.Cenario.Laje.Modelo})");
            var r = escolhido.Resultado;
            var cfgAt = SemProtensaoComum.EhSemProtensao(r.Mensagem) ? Relaxada(cfg) : cfg;
            if (r.Secao is not null && r.Layout is not null)
                foreach (var outro in avals.Where(a => !ReferenceEquals(a, escolhido)))
                    if (!DimensionadorGrupo.Atende(outro.Cenario.Entrada, r.Secao, r.Layout, cfgAt))
                        avisos.Add($"a solução de {escolhido.Cenario.Laje.Rotulo} ({r.Secao.Nome}) NÃO atende {outro.Cenario.Laje.Rotulo} — conferir");
        }
        return new ResultadoGrupo(avals, escolhido, avisos);
    }
}

/// <summary>Rodada 2 da viga T.</summary>
public static class SemProtensaoT
{
    public static ConfigOtimizadorT Relaxada(ConfigOtimizadorT cfg) => cfg with
    {
        Checks = cfg.Checks.Where(k => k != "montagem_inf").ToArray(), TolFaixa = double.PositiveInfinity,
    };

    private static ResultadoVPT? CalcularOuNulo(EntradaVPT e)
    {
        try { return MotorVPT.Calcular(e); }
        catch (Exception ex) when (ex is DivideByZeroException or ArgumentException) { return null; }
    }

    private static string MensagemTroca(SecaoT original, SecaoT escolhida)
    {
        if (escolhida.Nome == original.Nome) return "";
        bool menor = escolhida.H < original.H || (escolhida.H == original.H && escolhida.Area < original.Area);
        return $"{(menor ? "reduzir" : "aumentar")} seção para {escolhida.Nome}";
    }

    public static ResultadoOtimizacaoT? Rodada2(EntradaVPT b, ResultadoOtimizacaoT r1, ConfigOtimizadorT? cfg = null, CatalogoSecoes? catalogo = null)
    {
        cfg ??= new ConfigOtimizadorT();
        if (r1.SecaoOriginal.Length == 0) return null;
        var cfg2 = Relaxada(cfg);
        var (seq, _) = OtimizadorVPT.SequenciaSecoes(b, catalogo);
        var original = seq.First(s => s.Hinf == b.H1 && s.H3 == b.H3);
        var todos = OtimizadorVPT.Layouts(b.Bw, cfg).Where(L => L.NCord == 0).ToList();
        var calcs = new ResultadoVPT?[todos.Count];
        var testadas = new List<string>();
        foreach (var sec in seq)
        {
            testadas.Add(sec.Nome);
            if (cfg.Paralelo) Parallel.For(0, todos.Count, i => calcs[i] = CalcularOuNulo(OtimizadorVPT.Montar(b, sec, todos[i], cfg)));
            else for (int i = 0; i < todos.Count; i++) calcs[i] = CalcularOuNulo(OtimizadorVPT.Montar(b, sec, todos[i], cfg));
            (double[] P, ResultadoVPT R, LayoutVPT L)? melhor = null;
            for (int i = 0; i < todos.Count; i++)
            {
                if (calcs[i] is not { } r || !OtimizadorVPT.Aprovado(r, todos[i], cfg2)) continue;
                var p = OtimizadorVPT.Pontuacao(r, todos[i], cfg2);
                if (melhor is null || OtimizadorVPT.CompararTuplas(p, melhor.Value.P) < 0) melhor = (p, r, todos[i]);
            }
            if (melhor is not { } m) continue;
            var res = new ResultadoOtimizacaoT
            {
                Passou = true, Modo = "CA", Secao = sec, Entrada = OtimizadorVPT.Montar(b, sec, m.L, cfg), Calc = m.R, Layout = m.L,
                SecaoOriginal = r1.SecaoOriginal,
            };
            var troca = MensagemTroca(original, sec);
            res.Mensagem = SemProtensaoComum.Rotulo + (troca.Length > 0 ? "; " + troca : "");
            res.SecoesTestadas.AddRange(testadas);
            res.Avisos.AddRange(r1.Avisos.Where(a => a != r1.Mensagem && !a.StartsWith("Melhor tentativa reprova", StringComparison.Ordinal)));
            res.Avisos.Add(SemProtensaoComum.Aviso(sec.Nome, m.R.Checks["montagem_inf"], OtimizadorVPT.DistanciaFaixa(m.R, cfg) > 0, "C228", "H223"));
            return res;
        }
        return null;
    }

    public static ResultadoOtimizacaoT Dimensionar(EntradaVPT b, ConfigOtimizadorT? cfg = null, CatalogoSecoes? catalogo = null, bool testarSemProtensao = true)
    {
        var r1 = OtimizadorVPT.Dimensionar(b, cfg, catalogo);
        if (r1.Passou || !testarSemProtensao) return r1;
        return Rodada2(b, r1, cfg, catalogo) ?? r1;
    }

    /// <summary>Marca inteira: opção desligada ou nenhum cenário reprovado → exatamente DimensionadorGrupoT.Dimensionar.</summary>
    public static ResultadoGrupoT DimensionarGrupo(GrupoVigaT grupo, ConfigOtimizadorT? cfg = null, bool testarSemProtensao = true, CatalogoSecoes? catalogo = null)
    {
        cfg ??= new ConfigOtimizadorT();
        var rg = DimensionadorGrupoT.Dimensionar(grupo, cfg, catalogo);
        if (!testarSemProtensao || rg.Escolhido is null || rg.Escolhido.Resultado.Passou) return rg;
        var avals = rg.Avaliacoes.Select(a => a.Resultado.Passou ? a
                        : Rodada2(a.Cenario.Entrada, a.Resultado, cfg, catalogo) is { } r2 ? new AvaliacaoCenarioT(a.Cenario, r2) : a).ToList();
        if (avals.SequenceEqual(rg.Avaliacoes)) return rg;
        var escolhido = avals.Select((a, i) => (a, i))
                             .OrderBy(t => t.a.Resultado, Comparer<ResultadoOtimizacaoT>.Create(DimensionadorGrupoT.CompararExigencia))
                             .ThenBy(t => t.i).First().a;
        var avisos = new List<string>();
        if (avals.Count > 1)
        {
            avisos.Add($"pior caso: {escolhido.Cenario.Rotulo}");
            var r = escolhido.Resultado;
            var cfgAt = SemProtensaoComum.EhSemProtensao(r.Mensagem) ? Relaxada(cfg) : cfg;
            if (r.Secao is not null && r.Layout is not null)
                foreach (var outro in avals.Where(a => !ReferenceEquals(a, escolhido)))
                    if (!DimensionadorGrupoT.Atende(outro.Cenario.Entrada, r.Secao, r.Layout, cfgAt))
                        avisos.Add($"a solução de {escolhido.Cenario.Rotulo} ({r.Secao.Nome}) NÃO atende {outro.Cenario.Rotulo} — conferir");
        }
        return new ResultadoGrupoT(avals, escolhido, avisos);
    }
}
