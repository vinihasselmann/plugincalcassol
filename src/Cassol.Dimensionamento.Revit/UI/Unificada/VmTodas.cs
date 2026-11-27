using System.ComponentModel;
using Cassol.Dimensionamento.Core.Vigas.Escrita;
using Cassol.Dimensionamento.Core.Vigas.VPT.Escrita;
using Cassol.Dimensionamento.Revit.Escrita;
using Cassol.Dimensionamento.Revit.VPT.UI;

namespace Cassol.Dimensionamento.Revit.UI.Unificada;

/// <summary>Resultado da gravação conjunta (L + T numa TransactionGroup só).</summary>
public sealed record ResultadoGravacaoTodas(bool Ok, ResultadoGravacao? L, ResultadoGravacao? T, string Erro = "");

/// <summary>
/// Janela unificada "Dimensionar vigas" (decisão 2026-11-27): padrões da obra comuns, abas L e T, um clique dimensiona
/// todas as marcas, Aplicar grava L e T juntas. Cada aba usa os view-models próprios da tipologia (motores separados).
/// </summary>
public sealed class VmTodas : Observavel
{
    private string _caa, _fck, _fckj, _fckCp, _texto = "";
    private bool _ocupado;
    private int _aba;

    public VmEntradas? L { get; }
    public VmEntradasT? T { get; }
    public VmDimensionamento? DL { get; private set; }
    public VmDimensionamentoT? DT { get; private set; }
    public string Origem { get; }

    public VmTodas(VmEntradas? l, VmEntradasT? t, string origem)
    {
        L = l; T = t; Origem = origem;
        var b = (object?)l ?? t;
        (_caa, _fck, _fckj, _fckCp) = l is not null ? (l.Caa, l.Fck, l.Fckj, l.FckCp) : (t!.Caa, t.Fck, t.Fckj, t.FckCp);
        if (l is not null) l.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(VmEntradas.Resumo)) Avisar(nameof(Resumo)); };
        if (t is not null) t.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(VmEntradasT.Resumo)) Avisar(nameof(Resumo)); };
        _aba = l is not null && l.Marcas.Count > 0 ? 0 : 1;
        DimensionarCmd = new Comando(async () => await Dimensionar(), () => !Ocupado);
        CancelarCmd = new Comando(() => { DL?.CancelarCmd.Execute(null); DT?.CancelarCmd.Execute(null); }, () => Ocupado);
    }

    public bool TemL => L is { Marcas.Count: > 0 };
    public bool TemT => T is { Marcas.Count: > 0 };
    public string TituloL => $"Vigas L (VP-L) — {L?.Marcas.Count ?? 0} marca(s)";
    public string TituloT => $"Vigas T (VP-T) — {T?.Marcas.Count ?? 0} marca(s)";
    /// <summary>Aba selecionada (0 = L, 1 = T).</summary>
    public int Aba { get => _aba; set => Definir(ref _aba, value); }

    // ---- padrões da obra comuns às duas tipologias
    public IReadOnlyList<string> Caas => Core.Vigas.Leitura.EditorEntradas.Caas;
    public string Caa { get => _caa; set { if (Definir(ref _caa, value)) { if (L is not null) L.Caa = value; if (T is not null) T.Caa = value; Obra(); } } }
    public string Fck { get => _fck; set { if (Definir(ref _fck, value)) { if (L is not null) L.Fck = value; if (T is not null) T.Fck = value; Obra(); } } }
    public string Fckj { get => _fckj; set { if (Definir(ref _fckj, value)) { if (L is not null) L.Fckj = value; if (T is not null) T.Fckj = value; Obra(); } } }
    public string FckCp { get => _fckCp; set { if (Definir(ref _fckCp, value)) { if (L is not null) L.FckCp = value; if (T is not null) T.FckCp = value; Obra(); } } }
    private void Obra() { Avisar(nameof(ErrosObra)); Avisar(nameof(Resumo)); }
    public string ErrosObra => L?.ErrosObra is { Length: > 0 } e ? e : T?.ErrosObra ?? "";
    /// <summary>Tetos de taxa: uma tabela só (a da aba L; a T usa as mesmas linhas).</summary>
    public object? ConfigTetos => (object?)L?.Config ?? T?.Config;
    public string Resumo => string.Join("   ·   ", new[] { TemL ? L!.Resumo : null, TemT ? T!.Resumo : null }.Where(s => s is not null));

    public Action Instantaneo()
    {
        var dl = L?.Instantaneo(); var dt = T?.Instantaneo();
        var o = (_caa, _fck, _fckj, _fckCp);
        return () => { dl?.Invoke(); dt?.Invoke(); (_caa, _fck, _fckj, _fckCp) = o; Avisar(string.Empty); };
    }

    // ---- dimensionamento
    public Comando DimensionarCmd { get; }
    public Comando CancelarCmd { get; }
    public Func<IReadOnlyList<AlteracaoMarca>, IReadOnlyList<AlteracaoMarcaT>, ResultadoGravacaoTodas>? Gravador { get; set; }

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
    }

    private void Filho(object? s, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(VmDimensionamento.ProgressoTexto) or nameof(VmDimensionamento.Progresso)) Avisar(nameof(Progresso));
        Contar();
    }

    public int NPassa => (DL?.NPassa ?? 0) + (DT?.NPassa ?? 0);
    public int NNaoPassa => (DL?.NNaoPassa ?? 0) + (DT?.NNaoPassa ?? 0);
    public int NErro => (DL?.NErro ?? 0) + (DT?.NErro ?? 0);
    public int NPendente => (DL?.NPendente ?? 0) + (DT?.NPendente ?? 0);
    public int NAplicar => (DL?.NAplicar ?? 0) + (DT?.NAplicar ?? 0);
    public bool Ocupado { get => _ocupado; private set { if (Definir(ref _ocupado, value)) Avisar(nameof(PodeGravar)); } }
    public bool PodeGravar => Gravador is not null && !Ocupado && NAplicar > 0;
    public string Texto { get => _texto; private set => Definir(ref _texto, value); }
    public double Progresso => DL is not null && DT is not null ? (DL.Progresso + DT.Progresso) / 2 : DL?.Progresso ?? DT?.Progresso ?? 0;
    public string ProgressoTexto => string.Join("   ·   ", new[] { DL is null ? null : "L: " + DL.ProgressoTexto, DT is null ? null : "T: " + DT.ProgressoTexto }
                                                .Where(s => s is not null)) + (Texto.Length > 0 ? "   ·   " + Texto : "");

    private void Contar()
    {
        foreach (var n in new[] { nameof(NPassa), nameof(NNaoPassa), nameof(NErro), nameof(NPendente), nameof(NAplicar), nameof(PodeGravar), nameof(ProgressoTexto) })
            Avisar(n);
    }

    /// <summary>Dimensiona todas as marcas: L e depois T (cada otimizador já paraleliza internamente).</summary>
    public async Task Dimensionar()
    {
        Ocupado = true;
        Texto = "";
        try
        {
            if (DL is not null) await DL.Dimensionar();
            if (DT is not null) await DT.Dimensionar();
        }
        finally
        {
            Ocupado = false;
            Contar();
            System.Windows.Input.CommandManager.InvalidateRequerySuggested();
        }
    }

    /// <summary>Plano de gravação das duas abas.</summary>
    public (List<(VmLinha Linha, AlteracaoMarca A)> L, List<(VmLinhaT Linha, AlteracaoMarcaT A)> T) PlanoAplicar() =>
        (DL?.PlanoAplicar() ?? new(), DT?.PlanoAplicar() ?? new());

    public ResultadoGravacaoTodas Gravar((List<(VmLinha Linha, AlteracaoMarca A)> L, List<(VmLinhaT Linha, AlteracaoMarcaT A)> T) plano)
    {
        var r = Gravador!(plano.L.Select(p => p.A).ToList(), plano.T.Select(p => p.A).ToList());
        if (r.Ok)
        {
            foreach (var (l, _) in plano.L) l.MarcarGravada();
            foreach (var (l, _) in plano.T) l.MarcarGravada();
            Texto = $"{plano.L.Count + plano.T.Count} marca(s) gravada(s) no modelo";
        }
        Contar();
        return r;
    }
}
