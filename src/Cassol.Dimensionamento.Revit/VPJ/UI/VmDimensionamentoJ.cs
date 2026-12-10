using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPJ;
using Cassol.Dimensionamento.Core.Vigas.VPJ.Escrita;
using Cassol.Dimensionamento.Core.Vigas.VPJ.Leitura;
using Cassol.Dimensionamento.Revit.UI;

namespace Cassol.Dimensionamento.Revit.VPJ.UI;

/// <summary>Uma linha da aba de dimensionamento da calha J (uma Marca de tipo).</summary>
public sealed class VmLinhaJ : Observavel
{
    private ResumoResultadoJ _r;
    private ResultadoGrupoJ? _resultado;
    private bool _aplicar;
    private GrupoVigaJ _grupo;

    public VmMarcaJ Marca { get; }

    public VmLinhaJ(VmMarcaJ marca)
    {
        Marca = marca;
        _grupo = marca.GrupoAplicado();
        _r = Inicial();
        marca.Alterada += (_, _) => Reaplicar();
    }

    public GrupoVigaJ Grupo => _grupo;
    public ResultadoGrupoJ? Resultado => _resultado;
    public ResumoResultadoJ R => _r;
    public bool Dimensionavel => !Marca.TemErros && _grupo.Pronto && !Gravada;
    public bool Gravada { get; private set; }

    public void MarcarGravada()
    {
        Gravada = true; _aplicar = false;
        Avisar(string.Empty);
        Mudou?.Invoke(this, EventArgs.Empty);
    }

    public string Rotulo => Marca.Rotulo;
    public int NPecas => Marca.NPecas;
    public string SecaoAtual => Grupo.Secao is { Bw: double bw, HMenor: double hm, HMaior: double hx } ? new SecaoJ(bw, hm, hx).TipoRevit : Marca.Tipo;
    public string VaoCm { get => Marca.VaoCm; set => Marca.VaoCm = value; }
    public string Canal => $"{Marca.CanalTopo}/{Marca.CanalFundo} × {Marca.CanalProf}";
    /// <summary>J1: lajes (esq./dir.) e cargas distribuídas digitadas — a coluna da grade continua chamada "Cargas".</summary>
    public string Cobertura => $"lajes {Marca.LajeE}/{Marca.LajeD} · SC {Marca.ScG1}/{Marca.ScG2}/{Marca.ScQ} tf/m";
    public IEnumerable<string> Lajes => new[] { Marca.LajeE, Marca.LajeD };
    public string Parede => Marca.ParedeLigada ? $"{Marca.HPar} m" : "—";
    public string Pontuais => Marca.Pontuais.Count(p => p.Ativa) is int np and > 0 ? $"{np}" : "—";

    public string ProtensaoCurta => _r.Protensao.Split(' ')[0];
    public bool Aplicar { get => _aplicar; set { if (Definir(ref _aplicar, value && PodeAplicar)) Mudou?.Invoke(this, EventArgs.Empty); } }
    /// <summary>AM1 (docs/22): solução manual que não passa também pode ser gravada (com aviso).</summary>
    public bool PodeAplicar => (_r.Status == StatusLinha.Passa || ManualNaoPassa) && !Gravada;
    public bool ManualNaoPassa => EhManual && _resultado is not null && _r.Status == StatusLinha.NaoPassa;
    public string AvisoCurto => (Gravada ? "✓ gravado no modelo · " : "") + (EhManual ? "MANUAL · " : "") + AvisoBase;
    private string AvisoBase => _r.Status is StatusLinha.Erro or StatusLinha.NaoPassa ? _r.Mensagem
        : _r.Mensagem.Length > 0 ? _r.Mensagem + (_r.Avisos.Count > 0 ? $" · {_r.Avisos.Count} aviso(s)" : "")
        : _r.Avisos.Count > 0 ? $"{_r.Avisos.Count} aviso(s): {_r.Avisos[0]}" : "";

    public string Detalhe
    {
        get
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"{Rotulo} — {_r.StatusTexto}{(_r.Mensagem.Length > 0 ? ": " + _r.Mensagem : "")}");
            if (_resultado?.Resultado is { } r)
            {
                sb.AppendLine($"  seção modelada {(r.SecaoOriginal.Length > 0 ? r.SecaoOriginal : "—")} → final {r.Secao?.TipoRevit ?? "—"}");
                if (r.Entrada is { } e) sb.AppendLine("    entradas: " + TextoEntrada(e));
                if (r.SecoesTestadas.Count > 0) sb.AppendLine($"    seções testadas ({r.SecoesTestadas.Count}): {string.Join(", ", r.SecoesTestadas)}");
            }
            if (_r.CelulasPlanilha.Count > 0)
            {
                sb.AppendLine($"  Solução na planilha da calha, aba VP-J ({_r.SecaoFinal}) — " +
                              $"Msd {Num.Txt(_r.Msd, "0.00")} · MRU {Num.Txt(_r.Mru, "0.00")} tf·m (MRU/Msd {Num.Txt(_r.MruMsd, "0.00")}) · " +
                              $"C143 {Num.Txt(_r.C143, "0.0")} × H140 {Num.Txt(_r.H140, "0.0")} · TX CA {Num.Txt(_r.TaxaCA, "0.0")} · TX CP {Num.Txt(_r.TaxaCP, "0.0")}:");
                foreach (var c in _r.CelulasPlanilha) sb.AppendLine($"    {c}");
            }
            foreach (var a in _r.TodosAvisos) sb.AppendLine($"  ! {a}");
            return sb.ToString();
        }
    }

    public static string TextoEntrada(EntradaVPJ e)
    {
        string T(double v) => Num.Txt(v);
        return $"vão {T(e.Vao)} m · bw {T(e.Bw)} h {T(e.H)}/{T(e.HMaior)} cm · canal {T(e.CanalTopo)}/{T(e.CanalFundo)}×{T(e.CanalProf)} cm" +
               $" · laje esq. {e.LajeE} vão {T(e.VaoLajeE)} m rev {T(e.RevE)} acd {T(e.AcdE)} · laje dir. {e.LajeD} vão {T(e.VaoLajeD)} m" +
               $" rev {T(e.RevD)} acd {T(e.AcdD)} · capa {T(e.CapaLaje)} cm · SC-G1/G2/Q {T(e.ScG1)}/{T(e.ScG2)}/{T(e.ScQ)} tf/m" +
               $" · parede {T(e.HPar)} m · {e.Uso} · CAA {e.Caa} fck {T(e.Fck)} fckj {T(e.Fckj)}" +
               string.Concat(e.Pontuais.Where(p => p.G1 != 0 || p.G2 != 0 || p.Q != 0)
                              .Select((p, i) => $" · P{i + 1} x {T(p.X)} m G1/G2/Q {T(p.G1)}/{T(p.G2)}/{T(p.Q)} tf"));
    }

    private ResumoResultadoJ Inicial() =>
        Marca.TemErros ? ResumoResultadoJ.DeErro(_grupo, Marca.Erros[0]) : ResumoResultadoJ.Inicial(_grupo);

    public void Reaplicar()
    {
        _grupo = Marca.GrupoAplicado();
        _resultado = null;
        Manual.Invalidar();
        Definir(Inicial());
    }

    public void Definir(ResultadoGrupoJ rg)
    {
        _resultado = rg;
        Definir(ResumoResultadoJ.De(_grupo, rg));
    }

    // --- ajuste manual (docs/22, AM-V2) ---
    public Cassol.Dimensionamento.Revit.UI.Manual.EstadoManual<ResultadoGrupoJ> Manual { get; } = new();
    public bool EhManual => Manual.Ativo;

    /// <summary>AM4: solução manual lida do projeto — fica pendente até o Dimensionar (que a reavalia).</summary>
    public void RestaurarManual(Core.Vigas.Manual.SolucaoManual s)
    {
        Manual.Entrar(s, null, null);
        Avisar(string.Empty);
        Mudou?.Invoke(this, EventArgs.Empty);
    }

    public void DefinirManual(ResultadoGrupoJ rg, Core.Vigas.Manual.SolucaoManual s)
    {
        Manual.Entrar(s, _resultado, null);
        Definir(rg);
    }

    public void VoltarAutomatico()
    {
        var (auto, _) = Manual.Sair();
        if (auto is not null) Definir(auto); else Reaplicar();
    }

    public void Definir(ResumoResultadoJ r)
    {
        _r = r;
        _aplicar = PodeAplicar;
        Avisar(string.Empty);
        Mudou?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? Mudou;
}

/// <summary>View-model da aba de dimensionamento da calha J.</summary>
public sealed class VmDimensionamentoJ : Observavel
{
    public const string Todos = "Todos", Todas = "Todas";
    private string _filtroStatus = Todos, _filtroLaje = Todas, _progressoTexto = "";
    private double _progresso;
    private bool _ocupado;
    private VmLinhaJ? _selecionada;
    private CancellationTokenSource? _cts;

    public VmEntradasJ Entradas { get; }
    public VmConfigJ Config { get; }
    public ObservableCollection<VmLinhaJ> Linhas { get; } = new();
    public ICollectionView Vista { get; }
    public string Origem { get; }

    public VmDimensionamentoJ(VmEntradasJ entradas, string origem = "")
    {
        Entradas = entradas;
        Origem = origem;
        Config = entradas.Config;
        Config.Alterada += (_, _) =>
        {
            if (!Ocupado && Linhas.Any(l => l.Resultado is not null))
                ProgressoTexto = "configuração alterada — clique Dimensionar para recalcular";
        };
        foreach (var m in entradas.Marcas)
        {
            var l = new VmLinhaJ(m);
            l.Mudou += (_, _) => Contar();
            Linhas.Add(l);
        }
        Vista = CollectionViewSource.GetDefaultView(Linhas);
        Vista.Filter = o => o is VmLinhaJ l && PassaFiltro(l);
        _selecionada = Linhas.FirstOrDefault();
        DimensionarCmd = new Comando(async () => await Dimensionar(), () => !Ocupado);
        CancelarCmd = new Comando(() => _cts?.Cancel(), () => Ocupado);
        AjustarCmd = new Comando(Ajustar, () => !Ocupado && Selecionada is { Gravada: false } s && s.Grupo.Pronto && !s.Marca.TemErros);
        VoltarAutoCmd = new Comando(() => { Selecionada?.VoltarAutomatico(); Contar(); }, () => !Ocupado && Selecionada is { EhManual: true, Gravada: false });
    }

    // --- ajuste manual (docs/22, AM-V2) ---
    public Comando AjustarCmd { get; }
    public Comando VoltarAutoCmd { get; }

    private void Ajustar()
    {
        if (Selecionada is not { } l) return;
        var (cfg, erro) = Config.Montar();
        if (cfg is null) { ProgressoTexto = erro; return; }
        if (Cassol.Dimensionamento.Revit.UI.Manual.EditorManual.Abrir(new Cassol.Dimensionamento.Revit.UI.Manual.FonteManualJ(l, cfg)))
            ProgressoTexto = $"{l.Rotulo}: solução manual aplicada";
        Contar();
    }

    public Comando DimensionarCmd { get; }
    public Comando CancelarCmd { get; }

    public List<(VmLinhaJ Linha, AlteracaoMarcaJ Alteracao)> PlanoAplicar() =>
        Linhas.Where(l => l.Aplicar && l.Resultado is not null)
              .Select(l => (l, l.EhManual ? Core.Vigas.Manual.GravacaoManual.PlanoJ(l.Grupo, l.Resultado!) : PlanoGravacaoJ.Montar(l.Grupo, l.Resultado!)))
              .Where(t => t.Item2 is not null).Select(t => (t.l, t.Item2!)).ToList();

    public IEnumerable<string> OpcoesStatus => new[] { Todos, "PASSA", "NÃO PASSA", "ERRO", "—" };
    public IEnumerable<string> OpcoesLaje => new[] { Todas }.Concat(Linhas.SelectMany(l => l.Lajes).Distinct().OrderBy(x => x));
    public string FiltroStatus { get => _filtroStatus; set { if (Definir(ref _filtroStatus, value)) Vista.Refresh(); } }
    public string FiltroLaje { get => _filtroLaje; set { if (Definir(ref _filtroLaje, value)) Vista.Refresh(); } }

    private bool PassaFiltro(VmLinhaJ l) =>
        (FiltroStatus == Todos || l.R.StatusTexto == FiltroStatus) && (FiltroLaje == Todas || l.Lajes.Contains(FiltroLaje));

    public int NPassa => Linhas.Count(l => l.R.Status == StatusLinha.Passa);
    public int NNaoPassa => Linhas.Count(l => l.R.Status == StatusLinha.NaoPassa);
    public int NErro => Linhas.Count(l => l.R.Status == StatusLinha.Erro);
    public int NPendente => Linhas.Count(l => l.R.Status == StatusLinha.Pendente);
    public int NAplicar => Linhas.Count(l => l.Aplicar);

    private void Contar()
    {
        Avisar(nameof(NPassa)); Avisar(nameof(NNaoPassa)); Avisar(nameof(NErro)); Avisar(nameof(NPendente));
        Avisar(nameof(NAplicar)); Avisar(nameof(OpcoesLaje));
    }

    public VmLinhaJ? Selecionada { get => _selecionada; set => Definir(ref _selecionada, value); }
    public bool Ocupado { get => _ocupado; private set => Definir(ref _ocupado, value); }
    public double Progresso { get => _progresso; private set => Definir(ref _progresso, value); }
    public string ProgressoTexto { get => _progressoTexto; set => Definir(ref _progressoTexto, value); }

    public async Task Dimensionar()
    {
        var (cfg, erro) = Config.Montar();
        if (cfg is null) { ProgressoTexto = erro; return; }
        var fila = Linhas.Where(l => l.Dimensionavel).ToList();
        foreach (var l in Linhas.Where(l => !l.Dimensionavel)) l.Reaplicar();
        if (fila.Count == 0) { ProgressoTexto = "nenhuma marca pronta para dimensionar"; return; }

        Ocupado = true;
        _cts = new CancellationTokenSource();
        var tok = _cts.Token;
        var t0 = DateTime.Now;
        try
        {
            for (int i = 0; i < fila.Count; i++)
            {
                if (tok.IsCancellationRequested) { ProgressoTexto = $"cancelado ({i}/{fila.Count})"; return; }
                var l = fila[i];
                ProgressoTexto = $"dimensionando {l.Rotulo} ({i + 1}/{fila.Count})…";
                Progresso = 100.0 * i / fila.Count;
                var g = l.Grupo;
                try
                {
                    if (l.EhManual)
                    {
                        // marca em ajuste manual: reavalia a solução digitada (não otimiza) — docs/22
                        var (rm, em) = await Task.Run(() => Cassol.Dimensionamento.Revit.UI.Manual.FonteManualJ.Reavaliar(l, cfg), tok);
                        if (rm is not null) l.Definir(rm); else l.Definir(ResumoResultadoJ.DeErro(g, em));
                        continue;
                    }
                    var rg = await Task.Run(() => DimensionadorGrupoJ.Dimensionar(g, cfg), tok);
                    l.Definir(rg);
                }
                catch (OperationCanceledException) { ProgressoTexto = $"cancelado ({i}/{fila.Count})"; return; }
                catch (Exception ex) { l.Definir(ResumoResultadoJ.DeErro(g, $"falha no cálculo: {ex.Message}")); }
            }
            Progresso = 100;
            ProgressoTexto = $"{fila.Count} marca(s) dimensionada(s) em {(DateTime.Now - t0).TotalSeconds:0.0} s";
        }
        finally
        {
            Ocupado = false;
            _cts.Dispose();
            _cts = null;
            Vista.Refresh();
            Contar();
            System.Windows.Input.CommandManager.InvalidateRequerySuggested();
        }
    }
}
