using Cassol.Dimensionamento.Core.Vigas.Manual;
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
using Cassol.Dimensionamento.Revit.VPI.UI;
using Cassol.Dimensionamento.Revit.VPJ.UI;
using Cassol.Dimensionamento.Revit.VPR.UI;
using Cassol.Dimensionamento.Revit.VPT.UI;

namespace Cassol.Dimensionamento.Revit.UI.Manual;

/// <summary>Peças comuns às fontes (AM-V2).</summary>
internal static class Fonte
{
    public static ArmaduraManual Padrao(IReadOnlyList<double> phis) =>
        ArmaduraManual.De(new[] { 0, 0, 0 }, new[] { 2, 0, 0 }, new[] { phis.FirstOrDefault(), phis.FirstOrDefault(), phis.FirstOrDefault() });

    public static string Superior(int nCord, double phiCord, int nBarra, double phiBarra) =>
        $"Armadura superior (fixa — R6): {nCord} Ø{Num.Txt(phiCord)} com protensão + {nBarra} Ø{Num.Txt(phiBarra)}";

    public static string Limite((int C1, int C2, int C3) m) => $"limite por camada (cordoalhas + barras): {m.C1} / {m.C2} / {m.C3}";

    public static AvaliacaoUi Invalida(string m) => new(false, false, new[] { m }, Array.Empty<string>(), null, null, null, "", null);

    /// <summary>Avisos do grupo que interessam no editor (os cenários que a solução não atende, o pior caso).</summary>
    public static string Texto(IEnumerable<string> avisos) =>
        string.Join(Environment.NewLine, avisos.Where(a => a != GrupoManual.AvisoManual));

    public static AvaliacaoUi Ui<T>(AvaliacaoManual<T> av, double? mruMsd, IEnumerable<string> avisosGrupo, Action? aceitar) where T : class =>
        new(av.Valida, av.Passa, av.ErrosDetalhamento, av.Motivos, av.TaxaPassiva, av.TaxaProtendida, mruMsd,
            Texto(avisosGrupo), av.Valida ? aceitar : null);

    public static double? Mru(double mru, double msd) => msd > 0 ? mru / msd : null;
}

// ---------------------------------------------------------------------------------------------------- L
public sealed class FonteManualL : IFonteManual
{
    private readonly VmLinha _l;
    private readonly ConfigOtimizador _cfg;
    private readonly Dictionary<string, SecaoL> _sec;

    public FonteManualL(VmLinha l, ConfigOtimizador cfg)
    {
        (_l, _cfg) = (l, cfg);
        _sec = GrupoManual.SecoesL(l.Grupo, cfg).GroupBy(s => s.Nome).ToDictionary(g => g.Key, g => g.First());
        Secoes = _sec.Keys.ToList();
        var r = l.Resultado?.Escolhido?.Resultado;
        string? atual = l.Manual.Solucao?.Secao ?? r?.Secao?.Nome;
        SecaoInicial = atual is not null && _sec.ContainsKey(atual) ? atual : Secoes.FirstOrDefault() ?? "";
        ArmaduraInicial = l.Manual.Solucao?.Armadura ?? (r?.Layout is { } L ? ArmaduraManual.De(L.Cord, L.Barras, L.PhiBarras) : Fonte.Padrao(cfg.PhiBarraInf));
    }

    public string Titulo => $"{_l.Rotulo} — viga L (VP-L)";
    public bool SecaoLivre => false;
    public IReadOnlyList<string> Secoes { get; }
    public string SecaoInicial { get; }
    public double BwInicial => 0;
    public double HInicial => 0;
    public string RotuloH => "";
    public ArmaduraManual ArmaduraInicial { get; }
    public IReadOnlyList<double> Phis => _cfg.PhiBarraInf;
    public string Superior => Fonte.Superior(_cfg.NCordSup, _cfg.PhiCordSup, _cfg.NBarraSup, _cfg.PhiBarraSup);

    public string Limites(string secao, double bw) =>
        _sec.TryGetValue(secao, out var s) && OtimizadorVPL.MaxCamada.TryGetValue((int)Math.Round(s.Bw), out var m)
            ? $"bw {Num.Txt(s.Bw)} · h {Num.Txt(s.H)} cm{(s.Tipo == "estendida" ? " (L estendida)" : s.Tipo == "modelada" ? " (modelada)" : "")} · {Fonte.Limite(m)}" : "";

    public AvaliacaoUi Avaliar(string secao, double bw, double h, ArmaduraManual a)
    {
        if (!_sec.TryGetValue(secao, out var s)) return Fonte.Invalida("escolha a seção");
        var sai = GrupoManual.L(_l.Grupo, s, a, _cfg);
        var c = sai.Avaliacao.Resultado?.Calc;
        return Fonte.Ui(sai.Avaliacao, c is null ? null : Fonte.Mru(c.MRU, c.Msd), sai.Grupo?.Avisos ?? Array.Empty<string>(),
                        sai.Grupo is { } rg ? () => _l.DefinirManual(rg, new SolucaoManual(s.Nome, s.Bw, s.H, a), _cfg) : null);
    }

    /// <summary>Dimensionar com a marca em manual: reavalia a solução guardada (sem otimizar).</summary>
    public static (ResultadoGrupo? Rg, string Erro) Reavaliar(VmLinha l, ConfigOtimizador cfg)
    {
        var s = l.Manual.Solucao!;
        var lista = GrupoManual.SecoesL(l.Grupo, cfg);
        var sec = lista.FirstOrDefault(x => x.Nome == s.Secao && x.Bw == s.Bw && x.H == s.H) ?? lista.FirstOrDefault(x => x.Nome == s.Secao);
        if (sec is null) return (null, $"seção manual {s.Secao} não está mais disponível — ajustar de novo ou voltar ao automático");
        var sai = GrupoManual.L(l.Grupo, sec, s.Armadura, cfg);
        return sai.Grupo is { } rg ? (rg, "") : (null, "solução manual inválida: " + string.Join("; ", sai.Avaliacao.ErrosDetalhamento));
    }
}

// ---------------------------------------------------------------------------------------------------- T
public sealed class FonteManualT : IFonteManual
{
    private readonly VmLinhaT _l;
    private readonly ConfigOtimizadorT _cfg;
    private readonly Dictionary<string, SecaoT> _sec;

    public FonteManualT(VmLinhaT l, ConfigOtimizadorT cfg)
    {
        (_l, _cfg) = (l, cfg);
        _sec = GrupoManual.SecoesT(l.Grupo).GroupBy(s => s.Nome).ToDictionary(g => g.Key, g => g.First());
        Secoes = _sec.Keys.ToList();
        var r = l.Resultado?.Escolhido?.Resultado;
        string? atual = l.Manual.Solucao?.Secao ?? r?.Secao?.Nome;
        SecaoInicial = atual is not null && _sec.ContainsKey(atual) ? atual : Secoes.FirstOrDefault() ?? "";
        ArmaduraInicial = l.Manual.Solucao?.Armadura ?? (r?.Layout is { } L ? ArmaduraManual.De(L.Cord, L.Barras, L.PhiBarras) : Fonte.Padrao(cfg.PhiBarraInf));
    }

    public string Titulo => $"{_l.Rotulo} — viga T (VP-T)";
    public bool SecaoLivre => false;
    public IReadOnlyList<string> Secoes { get; }
    public string SecaoInicial { get; }
    public double BwInicial => 0;
    public double HInicial => 0;
    public string RotuloH => "";
    public ArmaduraManual ArmaduraInicial { get; }
    public IReadOnlyList<double> Phis => _cfg.PhiBarraInf;
    public string Superior => Fonte.Superior(_cfg.NCordSup, _cfg.PhiCordSup, _cfg.NBarraSup, _cfg.PhiBarraSup);

    public string Limites(string secao, double bw) =>
        _sec.TryGetValue(secao, out var s) && OtimizadorVPT.MaxCamada.TryGetValue((int)Math.Round(s.Bw), out var m)
            ? $"bw {Num.Txt(s.Bw)} · h {Num.Txt(s.H)} cm{(s.Tipo == "modelada" ? " (modelada)" : "")} · {Fonte.Limite(m)}" : "";

    public AvaliacaoUi Avaliar(string secao, double bw, double h, ArmaduraManual a)
    {
        if (!_sec.TryGetValue(secao, out var s)) return Fonte.Invalida("escolha a seção");
        var sai = GrupoManual.T(_l.Grupo, s, a, _cfg);
        var c = sai.Avaliacao.Resultado?.Calc;
        return Fonte.Ui(sai.Avaliacao, c is null ? null : Fonte.Mru(c.MRU, c.Msd), sai.Grupo?.Avisos ?? Array.Empty<string>(),
                        sai.Grupo is { } rg ? () => _l.DefinirManual(rg, new SolucaoManual(s.Nome, s.Bw, s.H, a), _cfg) : null);
    }

    public static (ResultadoGrupoT? Rg, string Erro) Reavaliar(VmLinhaT l, ConfigOtimizadorT cfg)
    {
        var s = l.Manual.Solucao!;
        var lista = GrupoManual.SecoesT(l.Grupo);
        var sec = lista.FirstOrDefault(x => x.Nome == s.Secao && x.Bw == s.Bw && x.H == s.H) ?? lista.FirstOrDefault(x => x.Nome == s.Secao);
        if (sec is null) return (null, $"seção manual {s.Secao} não está mais disponível — ajustar de novo ou voltar ao automático");
        var sai = GrupoManual.T(l.Grupo, sec, s.Armadura, cfg);
        return sai.Grupo is { } rg ? (rg, "") : (null, "solução manual inválida: " + string.Join("; ", sai.Avaliacao.ErrosDetalhamento));
    }
}

// ---------------------------------------------------------------------------------------------------- I
public sealed class FonteManualI : IFonteManual
{
    private readonly VmLinhaI _l;
    private readonly ConfigOtimizadorI _cfg;
    private readonly Dictionary<string, SecaoI> _sec;

    public FonteManualI(VmLinhaI l, ConfigOtimizadorI cfg)
    {
        (_l, _cfg) = (l, cfg);
        _sec = GrupoManual.SecoesI(l.Grupo).GroupBy(s => s.Nome).ToDictionary(g => g.Key, g => g.First());
        Secoes = _sec.Keys.ToList();
        var r = l.Resultado?.Escolhido?.Resultado;
        string? atual = l.Manual.Solucao?.Secao ?? r?.Secao?.Nome;
        SecaoInicial = atual is not null && _sec.ContainsKey(atual) ? atual : Secoes.FirstOrDefault() ?? "";
        ArmaduraInicial = l.Manual.Solucao?.Armadura ?? (r?.Layout is { } L ? ArmaduraManual.De(L.Cord, L.Barras, L.PhiBarras) : Fonte.Padrao(cfg.PhiBarraInf));
    }

    public string Titulo => $"{_l.Rotulo} — viga I (VP-I)";
    public bool SecaoLivre => false;
    public IReadOnlyList<string> Secoes { get; }
    public string SecaoInicial { get; }
    public double BwInicial => 0;
    public double HInicial => 0;
    public string RotuloH => "";
    public ArmaduraManual ArmaduraInicial { get; }
    public IReadOnlyList<double> Phis => _cfg.PhiBarraInf;
    public string Superior => Fonte.Superior(_cfg.NCordSup, _cfg.PhiCordSup, _cfg.NBarraSup, _cfg.PhiBarraSup);

    public string Limites(string secao, double bw) =>
        _sec.TryGetValue(secao, out var s) && OtimizadorVPI.MaxCamada.TryGetValue((int)Math.Round(s.Bw), out var m)
            ? $"forma {s.Forma} · b {Num.Txt(s.Bw)} · h {Num.Txt(s.H)} cm · {Fonte.Limite(m)}" : "";

    public AvaliacaoUi Avaliar(string secao, double bw, double h, ArmaduraManual a)
    {
        if (!_sec.TryGetValue(secao, out var s)) return Fonte.Invalida("escolha a seção");
        var sai = GrupoManual.I(_l.Grupo, s, a, _cfg);
        var c = sai.Avaliacao.Resultado?.Calc;
        return Fonte.Ui(sai.Avaliacao, c is null ? null : Fonte.Mru(c.MRU, c.Msd), sai.Grupo?.Avisos ?? Array.Empty<string>(),
                        sai.Grupo is { } rg ? () => _l.DefinirManual(rg, new SolucaoManual(s.Nome, s.Bw, s.H, a), _cfg) : null);
    }

    public static (ResultadoGrupoI? Rg, string Erro) Reavaliar(VmLinhaI l, ConfigOtimizadorI cfg)
    {
        var s = l.Manual.Solucao!;
        var lista = GrupoManual.SecoesI(l.Grupo);
        var sec = lista.FirstOrDefault(x => x.Nome == s.Secao && x.Bw == s.Bw && x.H == s.H) ?? lista.FirstOrDefault(x => x.Nome == s.Secao);
        if (sec is null) return (null, $"seção manual {s.Secao} não está mais disponível — ajustar de novo ou voltar ao automático");
        var sai = GrupoManual.I(l.Grupo, sec, s.Armadura, cfg);
        return sai.Grupo is { } rg ? (rg, "") : (null, "solução manual inválida: " + string.Join("; ", sai.Avaliacao.ErrosDetalhamento));
    }
}

// ---------------------------------------------------------------------------------------------------- R (seção livre)
public sealed class FonteManualR : IFonteManual
{
    private readonly VmLinhaR _l;
    private readonly ConfigOtimizadorR _cfg;

    public FonteManualR(VmLinhaR l, ConfigOtimizadorR cfg)
    {
        (_l, _cfg) = (l, cfg);
        var r = l.Resultado?.Resultado;
        var sol = l.Manual.Solucao;
        (BwInicial, HInicial) = sol is not null ? (sol.Bw, sol.H) : r?.Secao is { } s ? (s.Bw, s.H)
                              : (l.Grupo.EntradaBase?.Bw ?? 25, l.Grupo.EntradaBase?.H ?? 60);
        ArmaduraInicial = sol?.Armadura ?? (r?.Layout is { } L ? ArmaduraManual.De(L.Cord, L.Barras, L.PhiBarras) : Fonte.Padrao(cfg.PhiBarraInf));
    }

    public string Titulo => $"{_l.Rotulo} — viga R (VP-R)";
    public bool SecaoLivre => true;
    public IReadOnlyList<string> Secoes => Array.Empty<string>();
    public string SecaoInicial => "";
    public double BwInicial { get; }
    public double HInicial { get; }
    public string RotuloH => "h (cm)";
    public ArmaduraManual ArmaduraInicial { get; }
    public IReadOnlyList<double> Phis => _cfg.PhiBarraInf;
    public string Superior => Fonte.Superior(_cfg.NCordSup, _cfg.PhiCordSup, _cfg.NBarraSup, _cfg.PhiBarraSup);

    public string Limites(string secao, double bw) =>
        OtimizadorVPR.MaxCamada.TryGetValue((int)Math.Round(double.IsFinite(bw) ? bw : 0), out var m)
            ? $"{Fonte.Limite(m)} · protensão {(bw >= _cfg.BwMinProtensao ? "permitida" : $"só com bw ≥ {Num.Txt(_cfg.BwMinProtensao)}")}"
            : $"bw com limite de camada: {string.Join(", ", OtimizadorVPR.MaxCamada.Keys)}";

    public AvaliacaoUi Avaliar(string secao, double bw, double h, ArmaduraManual a)
    {
        var sec = new SecaoR(bw, h);
        var sai = GrupoManual.R(_l.Grupo, sec, a, _cfg);
        var c = sai.Avaliacao.Resultado?.Calc;
        return Fonte.Ui(sai.Avaliacao, c is null ? null : Fonte.Mru(c.MRU, c.Msd), sai.Avaliacao.Resultado?.Avisos ?? new List<string>(),
                        sai.Grupo is { } rg ? () => _l.DefinirManual(rg, new SolucaoManual(sec.Nome, bw, h, a)) : null);
    }

    public static (ResultadoGrupoR? Rg, string Erro) Reavaliar(VmLinhaR l, ConfigOtimizadorR cfg)
    {
        var s = l.Manual.Solucao!;
        var sai = GrupoManual.R(l.Grupo, new SecaoR(s.Bw, s.H), s.Armadura, cfg);
        return sai.Grupo is { } rg ? (rg, "") : (null, "solução manual inválida: " + string.Join("; ", sai.Avaliacao.ErrosDetalhamento));
    }
}

// ---------------------------------------------------------------------------------------------------- J / U (seção livre)
public sealed class FonteManualJ : IFonteManual
{
    private readonly VmLinhaJ _l;
    private readonly ConfigOtimizadorJ _cfg;

    public FonteManualJ(VmLinhaJ l, ConfigOtimizadorJ cfg)
    {
        (_l, _cfg) = (l, cfg);
        var r = l.Resultado?.Resultado;
        var sol = l.Manual.Solucao;
        (BwInicial, HInicial) = sol is not null ? (sol.Bw, sol.H) : r?.Secao is { } s ? (s.Bw, s.H)
                              : (l.Grupo.EntradaBase?.Bw ?? 40, l.Grupo.EntradaBase?.H ?? 60);
        ArmaduraInicial = sol?.Armadura ?? (r?.Layout is { } L ? ArmaduraManual.De(L.Cord, L.Barras, L.PhiBarras) : Fonte.Padrao(cfg.PhiBarraInf));
    }

    public string Titulo => $"{_l.Rotulo} — viga {(_l.Grupo.EhU ? "U" : "calha J")} (VP-J)";
    public bool SecaoLivre => true;
    public IReadOnlyList<string> Secoes => Array.Empty<string>();
    public string SecaoInicial => "";
    public double BwInicial { get; }
    public double HInicial { get; }
    public string RotuloH => "h, lado menor (cm)";
    public ArmaduraManual ArmaduraInicial { get; }
    public IReadOnlyList<double> Phis => _cfg.PhiBarraInf;
    public string Superior => Fonte.Superior(_cfg.NCordSup, _cfg.PhiCordSup, _cfg.NBarraSup, _cfg.PhiBarraSup);

    public string Limites(string secao, double bw)
    {
        string lim = OtimizadorVPJ.MaxCamada.TryGetValue((int)Math.Round(double.IsFinite(bw) ? bw : 0), out var m)
            ? Fonte.Limite(m) : $"bw com limite de camada: {string.Join(", ", OtimizadorVPJ.MaxCamada.Keys)}";
        return _l.Grupo.EntradaBase is { } e && double.IsFinite(bw)
            ? $"{lim} · lado maior acompanha (+{Num.Txt(e.HMaior - e.H)} cm) · canal {Num.Txt(e.CanalTopo)} × {Num.Txt(e.CanalProf)} cm" : lim;
    }

    public AvaliacaoUi Avaliar(string secao, double bw, double h, ArmaduraManual a)
    {
        var sai = GrupoManual.J(_l.Grupo, bw, h, a, _cfg);
        var r = sai.Avaliacao.Resultado;
        var c = r?.Calc;
        return Fonte.Ui(sai.Avaliacao, c is null ? null : Fonte.Mru(c.MRU, c.Msd), r?.Avisos ?? new List<string>(),
                        sai.Grupo is { } rg && r?.Secao is { } s ? () => _l.DefinirManual(rg, new SolucaoManual(s.TipoRevit, bw, h, a)) : null);
    }

    public static (ResultadoGrupoJ? Rg, string Erro) Reavaliar(VmLinhaJ l, ConfigOtimizadorJ cfg)
    {
        var s = l.Manual.Solucao!;
        var sai = GrupoManual.J(l.Grupo, s.Bw, s.H, s.Armadura, cfg);
        return sai.Grupo is { } rg ? (rg, "") : (null, "solução manual inválida: " + string.Join("; ", sai.Avaliacao.ErrosDetalhamento));
    }
}
