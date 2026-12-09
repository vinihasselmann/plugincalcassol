using System.ComponentModel;
using Cassol.Dimensionamento.Core.Vigas.Escrita;
using Cassol.Dimensionamento.Core.Vigas.VPI.Escrita;
using Cassol.Dimensionamento.Core.Vigas.VPJ.Escrita;
using Cassol.Dimensionamento.Core.Vigas.VPR.Escrita;
using Cassol.Dimensionamento.Core.Vigas.VPR.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPT.Escrita;
using Cassol.Dimensionamento.Revit.Escrita;
using Cassol.Dimensionamento.Revit.VPI.UI;
using Cassol.Dimensionamento.Revit.VPJ.UI;
using Cassol.Dimensionamento.Revit.VPR.UI;
using Cassol.Dimensionamento.Revit.VPT.UI;

namespace Cassol.Dimensionamento.Revit.UI.Unificada;

/// <summary>Resultado da gravação conjunta (L + T + I numa TransactionGroup só).</summary>
public sealed record ResultadoGravacaoTodas(bool Ok, ResultadoGravacao? L, ResultadoGravacao? T, string Erro = "", ResultadoGravacao? I = null,
                                           ResultadoGravacao? R = null, ResultadoGravacao? J = null);

/// <summary>
/// Janela unificada "Dimensionar vigas" (decisão 2026-11-27; I na I7b, 2026-12-03): padrões da obra comuns, abas L, T e I,
/// um clique dimensiona todas as marcas, Aplicar grava L, T e I juntas. Cada aba usa os view-models próprios da tipologia (motores separados).
/// </summary>
public sealed class VmTodas : Observavel
{
    private string _caa, _fck, _fckj, _fckCp, _texto = "";
    private bool _ocupado;
    private int _aba;

    public VmEntradas? L { get; }
    public VmEntradasT? T { get; }
    public VmEntradasI? I { get; }
    public VmEntradasR? R { get; }
    public VmEntradasJ? J { get; }
    public VmDimensionamento? DL { get; private set; }
    public VmDimensionamentoT? DT { get; private set; }
    public VmDimensionamentoI? DI { get; private set; }
    public VmDimensionamentoR? DR { get; private set; }
    public VmDimensionamentoJ? DJ { get; private set; }
    public string Origem { get; }

    public VmTodas(VmEntradas? l, VmEntradasT? t, string origem, VmEntradasI? i = null, VmEntradasR? r = null, VmEntradasJ? j = null)
    {
        L = l; T = t; I = i; R = r; J = j; Origem = origem;
        (_caa, _fck, _fckj, _fckCp) = l is not null ? (l.Caa, l.Fck, l.Fckj, l.FckCp)
            : t is not null ? (t.Caa, t.Fck, t.Fckj, t.FckCp) : i is not null ? (i.Caa, i.Fck, i.Fckj, i.FckCp) : r is not null ? (r.Caa, r.Fck, r.Fckj, r.FckCp) : (j!.Caa, j.Fck, j.Fckj, j.FckCp);
        if (l is not null) l.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(VmEntradas.Resumo)) Avisar(nameof(Resumo)); };
        if (t is not null) t.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(VmEntradasT.Resumo)) Avisar(nameof(Resumo)); };
        if (i is not null) i.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(VmEntradasI.Resumo)) Avisar(nameof(Resumo)); };
        if (r is not null) r.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(VmEntradasR.Resumo)) Avisar(nameof(Resumo)); };
        if (j is not null) j.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(VmEntradasJ.Resumo)) Avisar(nameof(Resumo)); };
        _aba = l is not null && l.Marcas.Count > 0 ? 0 : t is not null && t.Marcas.Count > 0 ? 1 : i is not null && i.Marcas.Count > 0 ? 2 : r is not null && r.Marcas.Count > 0 ? 3 : 4;
        DimensionarCmd = new Comando(async () => await Dimensionar(), () => !Ocupado);
        VoltarMarcaCmd = new Comando(VoltarMarca, () => MarcaDaAba() is var (g, c) && c.Length > 0 && Salvas?.Campos(g, c).Count > 0);
        CancelarCmd = new Comando(() => { DL?.CancelarCmd.Execute(null); DT?.CancelarCmd.Execute(null); DI?.CancelarCmd.Execute(null); DR?.CancelarCmd.Execute(null); DJ?.CancelarCmd.Execute(null); }, () => Ocupado);
    }

    // ---- P1 (2026-12-09): entradas salvas no projeto
    private Persistencia.SessaoEntradas? _salvas;
    /// <summary>Sessão das entradas salvas no .rvt (o comando cria, reaplica e grava).</summary>
    public Persistencia.SessaoEntradas? Salvas
    {
        get => _salvas;
        set
        {
            _salvas = value;
            if (value is not null) value.PropertyChanged += (_, _) => Avisar(nameof(TemSalvos));
            Avisar(); Avisar(nameof(TemSalvos));
        }
    }
    /// <summary>Barra amarela visível: há valores salvos aplicados ou avisos da restauração.</summary>
    public bool TemSalvos => _salvas is { Texto.Length: > 0 };
    public Comando VoltarMarcaCmd { get; }

    private string _avisoLR = "";
    /// <summary>P2: W apoiadas em vigas L/R (a carga não entra — planilha da L sem carga distribuída). "" = nada a avisar.</summary>
    public string AvisoCoberturaLR { get => _avisoLR; set { if (Definir(ref _avisoLR, value)) Avisar(nameof(TemAvisoCoberturaLR)); } }
    public bool TemAvisoCoberturaLR => _avisoLR.Length > 0;

    /// <summary>(grupo, marca) da marca selecionada na aba atual.</summary>
    private (string Grupo, string Chave) MarcaDaAba() => Aba switch
    {
        0 => ("L", L?.Selecionada?.Grupo.Marca ?? ""),
        1 => ("T", T?.Selecionada?.Grupo.Marca ?? ""),
        2 => ("I", I?.Selecionada?.Grupo.Marca ?? ""),
        3 => ("R", R?.Selecionada?.Grupo.Marca ?? ""),
        _ => ("J", J?.Selecionada?.Grupo.Marca ?? ""),
    };

    private void VoltarMarca()
    {
        var (g, c) = MarcaDaAba();
        Salvas?.VoltarAoModelo(g, c);
    }

    public bool TemL => L is { Marcas.Count: > 0 };
    public bool TemT => T is { Marcas.Count: > 0 };
    public string TituloL => $"Vigas L (VP-L) — {L?.Marcas.Count ?? 0} marca(s)";
    public string TituloT => $"Vigas T (VP-T) — {T?.Marcas.Count ?? 0} marca(s)";
    public bool TemI => I is { Marcas.Count: > 0 };
    public string TituloI => $"Vigas I (VP-I) — {I?.Marcas.Count ?? 0} marca(s)";
    public bool TemR => R is { Marcas.Count: > 0 };
    public string TituloR => $"Vigas R (VP-R) — {R?.Marcas.Count ?? 0} marca(s)";
    public bool TemJ => J is { Marcas.Count: > 0 };
    public string TituloJ => J?.Marcas.Any(m => m.Grupo.EhU) == true ? $"Vigas calha J / U (VP-J) — {J.Marcas.Count} marca(s)" : $"Vigas calha J (VP-J) — {J?.Marcas.Count ?? 0} marca(s)";
    /// <summary>Aba selecionada (0 = L, 1 = T, 2 = I, 3 = R, 4 = J).</summary>
    public int Aba { get => _aba; set => Definir(ref _aba, value); }

    // ---- padrões da obra comuns às duas tipologias
    public IReadOnlyList<string> Caas => Core.Vigas.Leitura.EditorEntradas.Caas;
    public string Caa { get => _caa; set { if (Definir(ref _caa, value)) { if (L is not null) L.Caa = value; if (T is not null) T.Caa = value; if (I is not null) I.Caa = value; if (R is not null) R.Caa = value; if (J is not null) J.Caa = value; Obra(); } } }
    public string Fck { get => _fck; set { if (Definir(ref _fck, value)) { if (L is not null) L.Fck = value; if (T is not null) T.Fck = value; if (I is not null) I.Fck = value; if (R is not null) R.Fck = value; if (J is not null) J.Fck = value; Obra(); } } }
    public string Fckj { get => _fckj; set { if (Definir(ref _fckj, value)) { if (L is not null) L.Fckj = value; if (T is not null) T.Fckj = value; if (I is not null) I.Fckj = value; if (R is not null) R.Fckj = value; if (J is not null) J.Fckj = value; Obra(); } } }
    public string FckCp { get => _fckCp; set { if (Definir(ref _fckCp, value)) { if (L is not null) L.FckCp = value; if (T is not null) T.FckCp = value; if (I is not null) I.FckCp = value; if (R is not null) R.FckCp = value; if (J is not null) J.FckCp = value; Obra(); } } }
    private void Obra() { Avisar(nameof(ErrosObra)); Avisar(nameof(Resumo)); }
    public string ErrosObra => L?.ErrosObra is { Length: > 0 } e ? e : T?.ErrosObra is { Length: > 0 } e2 ? e2 : I?.ErrosObra is { Length: > 0 } e3 ? e3 : R?.ErrosObra is { Length: > 0 } e4 ? e4 : J?.ErrosObra ?? "";
    /// <summary>Tetos de taxa: uma tabela só (a da aba L; a T usa as mesmas linhas).</summary>
    public object? ConfigTetos => (object?)L?.Config ?? (object?)T?.Config ?? (object?)I?.Config ?? (object?)R?.Config ?? J?.Config;
    public string Resumo => string.Join("   ·   ", new[] { TemL ? L!.Resumo : null, TemT ? T!.Resumo : null, TemI ? I!.Resumo : null, TemR ? R!.Resumo : null, TemJ ? J!.Resumo : null }.Where(s => s is not null));

    public Action Instantaneo()
    {
        var dl = L?.Instantaneo(); var dt = T?.Instantaneo(); var di = I?.Instantaneo(); var dr = R?.Instantaneo(); var dj = J?.Instantaneo();
        var o = (_caa, _fck, _fckj, _fckCp);
        return () => { dl?.Invoke(); dt?.Invoke(); di?.Invoke(); dr?.Invoke(); dj?.Invoke(); (_caa, _fck, _fckj, _fckCp) = o; Avisar(string.Empty); };
    }

    // ---- dimensionamento
    public Comando DimensionarCmd { get; }
    public Comando CancelarCmd { get; }
    public Func<IReadOnlyList<AlteracaoMarca>, IReadOnlyList<AlteracaoMarcaT>, IReadOnlyList<AlteracaoMarcaI>, IReadOnlyList<AlteracaoMarcaR>, IReadOnlyList<AlteracaoMarcaJ>, ResultadoGravacaoTodas>? Gravador { get; set; }

    /// <summary>Vigas apoiadas em vigas (2026-12-07, só informativo): texto nas entradas e coluna no Resumo memoriais.</summary>
    public Core.Vigas.Apoios.ApoiosObra? Apoios { get; set; }

    /// <summary>RR5: altura modelada de TODAS as vigas L do modelo por marca (o comando lê; independe da seleção).</summary>
    public IReadOnlyDictionary<string, double> AlturasLModelo { get; set; } = new Dictionary<string, double>();

    /// <summary>RR5: altura da maior L do projeto depois de dimensionada — marca L na janela que passou → seção dimensionada;
    /// senão a modelada (inclui L fora da seleção). null = sem viga L.</summary>
    public double? AlturaMaiorL()
    {
        var m = AlturasLModelo.ToDictionary(kv => kv.Key, kv => ((double?)kv.Value, (double?)null));
        foreach (var l in DL?.Linhas ?? Enumerable.Empty<VmLinha>())
        {
            var r = l.Resultado?.Escolhido?.Resultado;
            double? dim = r is { Passou: true, Secao: { } s } ? s.H : null;
            m[l.Grupo.Marca] = (l.Marca.H ?? (m.TryGetValue(l.Grupo.Marca, out var x) ? x.Item1 : null), dim);
        }
        return DimensionadorGrupoR.AlturaMaiorL(m.Values);
    }

    public void CriarDimensionamento()
    {
        if (TemL)
        {
            DL = new VmDimensionamento(L!, Origem);
            foreach (var l in DL.Linhas) l.Mudou += (_, _) => Contar();
            DL.PropertyChanged += Filho;
        }
        if (TemT)
        {
            DT = new VmDimensionamentoT(T!, Origem);
            foreach (var l in DT.Linhas) l.Mudou += (_, _) => Contar();
            DT.PropertyChanged += Filho;
        }
        if (TemI)
        {
            DI = new VmDimensionamentoI(I!, Origem);
            foreach (var l in DI.Linhas) l.Mudou += (_, _) => Contar();
            DI.PropertyChanged += Filho;
        }
        if (TemR)
        {
            DR = new VmDimensionamentoR(R!, Origem) { AlturaMaiorL = AlturaMaiorL };
            foreach (var l in DR.Linhas) l.Mudou += (_, _) => Contar();
            DR.PropertyChanged += Filho;
        }
        if (TemJ)
        {
            DJ = new VmDimensionamentoJ(J!, Origem);
            foreach (var l in DJ.Linhas) l.Mudou += (_, _) => Contar();
            DJ.PropertyChanged += Filho;
        }
    }

    private void Filho(object? s, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(VmDimensionamento.ProgressoTexto) or nameof(VmDimensionamento.Progresso)) Avisar(nameof(Progresso));
        Contar();
    }

    public int NPassa => (DL?.NPassa ?? 0) + (DT?.NPassa ?? 0) + (DI?.NPassa ?? 0) + (DR?.NPassa ?? 0) + (DJ?.NPassa ?? 0);
    public int NNaoPassa => (DL?.NNaoPassa ?? 0) + (DT?.NNaoPassa ?? 0) + (DI?.NNaoPassa ?? 0) + (DR?.NNaoPassa ?? 0) + (DJ?.NNaoPassa ?? 0);
    public int NErro => (DL?.NErro ?? 0) + (DT?.NErro ?? 0) + (DI?.NErro ?? 0) + (DR?.NErro ?? 0) + (DJ?.NErro ?? 0);
    public int NPendente => (DL?.NPendente ?? 0) + (DT?.NPendente ?? 0) + (DI?.NPendente ?? 0) + (DR?.NPendente ?? 0) + (DJ?.NPendente ?? 0);
    public int NAplicar => (DL?.NAplicar ?? 0) + (DT?.NAplicar ?? 0) + (DI?.NAplicar ?? 0) + (DR?.NAplicar ?? 0) + (DJ?.NAplicar ?? 0);
    public bool Ocupado { get => _ocupado; private set { if (Definir(ref _ocupado, value)) Avisar(nameof(PodeGravar)); } }
    public bool PodeGravar => Gravador is not null && !Ocupado && NAplicar > 0;
    public string Texto { get => _texto; private set => Definir(ref _texto, value); }
    public double Progresso
    {
        get
        {
            var p = new[] { DL?.Progresso, DT?.Progresso, DI?.Progresso, DR?.Progresso, DJ?.Progresso }.Where(x => x is not null).Select(x => x!.Value).ToList();
            return p.Count == 0 ? 0 : p.Average();
        }
    }
    public string ProgressoTexto => string.Join("   ·   ", new[] { DL is null ? null : "L: " + DL.ProgressoTexto, DT is null ? null : "T: " + DT.ProgressoTexto,
                                                                  DI is null ? null : "I: " + DI.ProgressoTexto, DR is null ? null : "R: " + DR.ProgressoTexto,
                                                                  DJ is null ? null : "J: " + DJ.ProgressoTexto }
                                                .Where(s => s is not null)) + (Texto.Length > 0 ? "   ·   " + Texto : "");

    private void Contar()
    {
        foreach (var n in new[] { nameof(NPassa), nameof(NNaoPassa), nameof(NErro), nameof(NPendente), nameof(NAplicar), nameof(PodeGravar), nameof(ProgressoTexto) })
            Avisar(n);
    }

    /// <summary>Dimensiona todas as marcas: L, T, I e por último R (a R usa a altura da maior L já dimensionada — RR5).</summary>
    public async Task Dimensionar()
    {
        Ocupado = true;
        Texto = "";
        try
        {
            if (DL is not null) await DL.Dimensionar();
            if (DT is not null) await DT.Dimensionar();
            if (DI is not null) await DI.Dimensionar();
            if (DR is not null) await DR.Dimensionar();
            if (DJ is not null) await DJ.Dimensionar();
        }
        finally
        {
            Ocupado = false;
            Contar();
            System.Windows.Input.CommandManager.InvalidateRequerySuggested();
        }
    }

    /// <summary>Plano de gravação das abas.</summary>
    public (List<(VmLinha Linha, AlteracaoMarca A)> L, List<(VmLinhaT Linha, AlteracaoMarcaT A)> T, List<(VmLinhaI Linha, AlteracaoMarcaI A)> I,
            List<(VmLinhaR Linha, AlteracaoMarcaR A)> R, List<(VmLinhaJ Linha, AlteracaoMarcaJ A)> J) PlanoAplicar() =>
        (DL?.PlanoAplicar() ?? new(), DT?.PlanoAplicar() ?? new(), DI?.PlanoAplicar() ?? new(), DR?.PlanoAplicar() ?? new(), DJ?.PlanoAplicar() ?? new());

    public ResultadoGravacaoTodas Gravar((List<(VmLinha Linha, AlteracaoMarca A)> L, List<(VmLinhaT Linha, AlteracaoMarcaT A)> T, List<(VmLinhaI Linha, AlteracaoMarcaI A)> I,
                                          List<(VmLinhaR Linha, AlteracaoMarcaR A)> R, List<(VmLinhaJ Linha, AlteracaoMarcaJ A)> J) plano)
    {
        var r = Gravador!(plano.L.Select(p => p.A).ToList(), plano.T.Select(p => p.A).ToList(), plano.I.Select(p => p.A).ToList(),
                          plano.R.Select(p => p.A).ToList(), plano.J.Select(p => p.A).ToList());
        if (r.Ok)
        {
            foreach (var (l, _) in plano.L) l.MarcarGravada();
            foreach (var (l, _) in plano.T) l.MarcarGravada();
            foreach (var (l, _) in plano.I) l.MarcarGravada();
            foreach (var (l, _) in plano.R) l.MarcarGravada();
            foreach (var (l, _) in plano.J) l.MarcarGravada();
            Texto = $"{plano.L.Count + plano.T.Count + plano.I.Count + plano.R.Count + plano.J.Count} marca(s) gravada(s) no modelo";
        }
        Contar();
        return r;
    }
}
