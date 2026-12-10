using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPT;
using Cassol.Dimensionamento.Core.Vigas.VPT.Escrita;
using Cassol.Dimensionamento.Core.Vigas.VPT.Leitura;
using Cassol.Dimensionamento.Revit.Escrita;
using Cassol.Dimensionamento.Revit.UI;

namespace Cassol.Dimensionamento.Revit.VPT.UI;

/// <summary>Uma linha da janela de dimensionamento da T (uma Marca de tipo).</summary>
public sealed class VmLinhaT : Observavel
{
    private ResumoResultadoT _r;
    private ResultadoGrupoT? _resultado;
    private bool _aplicar;
    private GrupoVigaT _grupo;

    public VmMarcaT Marca { get; }

    public VmLinhaT(VmMarcaT marca)
    {
        Marca = marca;
        _grupo = marca.GrupoAplicado();
        _r = Inicial();
        marca.Alterada += (_, _) => Reaplicar();
    }

    public GrupoVigaT Grupo => _grupo;
    public ResultadoGrupoT? Resultado => _resultado;
    public ResumoResultadoT R => _r;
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
    public string SecaoAtual => Marca.Hp is double h && Marca.Hinf is double hi && Marca.Bw is double bw
        ? OtimizadorVPT.Rotulo(h, hi, bw) : Marca.Tipo;
    public string VaoCm { get => Marca.VaoCm; set => Marca.VaoCm = value; }
    public string HPar { get => Marca.HPar; set => Marca.HPar = value; }
    public string Lajes => string.Join(", ", Marca.Pares.Select(p => $"{p.Esq.Modelo}|{p.Dir.Modelo} ×{p.NPecas}"));
    public IEnumerable<string> ModelosLaje => Marca.Pares.SelectMany(p => new[] { p.Esq.Modelo, p.Dir.Modelo }).Where(m => m.Length > 0);
    public string Cargas => string.Join(" | ", Marca.Pares.Select(p => $"{p.Esq.Rev}+{p.Esq.Acd} / {p.Dir.Rev}+{p.Dir.Acd}")) + " kgf/m²" +
                            (Marca.Pontuais.Count(p => p.Ativa) is int np and > 0 ? $" · {np} pontual(is)" : "");

    public string ProtensaoCurta => _r.Protensao.Split(' ')[0];
    public bool Aplicar { get => _aplicar; set { if (Definir(ref _aplicar, value && PodeAplicar)) Mudou?.Invoke(this, EventArgs.Empty); } }
    /// <summary>AM1 (docs/22): solução manual que não passa também pode ser gravada (com aviso).</summary>
    public bool PodeAplicar => (_r.Status == StatusLinha.Passa || ManualNaoPassa) && !Gravada;
    public bool ManualNaoPassa => EhManual && _resultado is not null && _r.Status == StatusLinha.NaoPassa;
    public string AvisoCurto => (Gravada ? "✓ gravado no modelo · " : "") + (EhManual ? "MANUAL · " : "") + AvisoBase;
    private string AvisoBase => _r.Status is StatusLinha.NaoPassa && _r.Motivos.Count > 0 ? _r.Motivos[0]
        : _r.Status is StatusLinha.Erro or StatusLinha.NaoPassa ? _r.Mensagem
        : _r.Mensagem.Length > 0 ? _r.Mensagem + (_r.Avisos.Count > 0 ? $" · {_r.Avisos.Count} aviso(s)" : "")
        : _r.Avisos.Count > 0 ? $"{_r.Avisos.Count} aviso(s): {_r.Avisos[0]}" : "";

    public string Detalhe
    {
        get
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"{Rotulo} — {_r.StatusTexto}{(_r.Mensagem.Length > 0 ? ": " + _r.Mensagem : "")}");
            foreach (var m in _r.Motivos) sb.AppendLine($"  ✗ {m}");
            if (_resultado is { } rg)
                foreach (var a in rg.Avaliacoes)
                {
                    var r = a.Resultado;
                    sb.AppendLine($"  cenário {a.Cenario.Rotulo} ({a.Cenario.Entrada.LajeE} | {a.Cenario.Entrada.LajeD}, ×{a.Cenario.NPecas}): " +
                                  $"{(r.Passou ? "passa" : "não passa")} em {r.Secao?.Nome ?? "—"}" +
                                  (r.Layout is { } L ? $", cord {string.Join("/", L.Cord)}, barras {ResumoResultadoT.TextoBarras(L)}" : "") +
                                  (ReferenceEquals(a, rg.Escolhido) ? "  ← pior caso" : ""));
                    sb.AppendLine("    entradas: " + TextoEntrada(a.Cenario.Entrada));
                    if (ReferenceEquals(a, rg.Escolhido) && r.SecoesTestadas.Count > 0)
                        sb.AppendLine($"    seções testadas: {string.Join(", ", r.SecoesTestadas)}");
                }
            if (_r.CelulasPlanilha.Count > 0)
            {
                sb.AppendLine($"  Solução na planilha VP-T ({_r.SecaoFinal}, pior caso {_r.LajesEscolhidas}) — " +
                              $"Msd {Num.Txt(_r.Msd, "0.00")} · MRU {Num.Txt(_r.Mru, "0.00")} tf·m (MRU/Msd {Num.Txt(_r.MruMsd, "0.00")}) · " +
                              $"C228 {Num.Txt(_r.C228, "0.0")} × H223 {Num.Txt(_r.H223, "0.0")} · TX CA {Num.Txt(_r.TaxaCA, "0.0")} · TX CP {Num.Txt(_r.TaxaCP, "0.0")}:");
                foreach (var c in _r.CelulasPlanilha) sb.AppendLine($"    {c}");
            }
            foreach (var a in _r.TodosAvisos) sb.AppendLine($"  ! {a}");
            return sb.ToString();
        }
    }

    public static string TextoEntrada(EntradaVPT e)
    {
        string T(double v) => Num.Txt(v);
        return $"vão {T(e.Vao)} m · bw {T(e.Bw)} h.1 {T(e.H1)} h.2 {T(e.H2)} h.3 {T(e.H3)} capa {T(e.Capa)} b.capa {T(e.BCapa)} cm · " +
               $"esq. {e.LajeE} vão {T(e.VaoLajeE)} m rev {T(e.RevE)} acd {T(e.AcdE)} · dir. {e.LajeD} vão {T(e.VaoLajeD)} m rev {T(e.RevD)} acd {T(e.AcdD)} · " +
               $"{e.Uso} · CAA {e.Caa} fck {T(e.Fck)} fckj {T(e.Fckj)} fck capa {T(e.FckCp)} · engaste {T(e.EngE)}/{T(e.EngD)} · parede {T(e.HPar)} m" +
               string.Concat(e.Pontuais.Where(p => p.Ativa).Select((p, i) => $" · P{i + 1} x {T(p.X)} m G1/G2/Q {T(p.G1)}/{T(p.G2)}/{T(p.Q)} tf"));
    }

    private ResumoResultadoT Inicial() =>
        Marca.TemErros ? ResumoResultadoT.DeErro(_grupo, Marca.Erros[0]) : ResumoResultadoT.Inicial(_grupo);

    public void Reaplicar()
    {
        _grupo = Marca.GrupoAplicado();
        _resultado = null;
        Manual.Invalidar();
        Definir(Inicial());
    }

    private ConfigOtimizadorT? _cfg;

    public void Definir(ResultadoGrupoT rg, ConfigOtimizadorT cfg)
    {
        _resultado = rg;
        _cfg = cfg;
        Definir(ResumoResultadoT.De(_grupo, rg, cfg));
    }

    // --- ajuste manual (docs/22, AM-V2) ---
    public Cassol.Dimensionamento.Revit.UI.Manual.EstadoManual<ResultadoGrupoT> Manual { get; } = new();
    public bool EhManual => Manual.Ativo;

    /// <summary>AM4: solução manual lida do projeto — fica pendente até o Dimensionar (que a reavalia).</summary>
    public void RestaurarManual(Core.Vigas.Manual.SolucaoManual s)
    {
        Manual.Entrar(s, null, null);
        Avisar(string.Empty);
        Mudou?.Invoke(this, EventArgs.Empty);
    }

    public void DefinirManual(ResultadoGrupoT rg, Core.Vigas.Manual.SolucaoManual s, ConfigOtimizadorT cfg)
    {
        Manual.Entrar(s, _resultado, _cfg);
        Definir(rg, cfg);
    }

    public void VoltarAutomatico()
    {
        var (auto, cfg) = Manual.Sair();
        if (auto is not null && cfg is ConfigOtimizadorT c) Definir(auto, c); else Reaplicar();
    }

    public void Definir(ResumoResultadoT r)
    {
        _r = r;
        _aplicar = PodeAplicar;
        Avisar(string.Empty);
        Mudou?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? Mudou;
}

/// <summary>View-model da janela de dimensionamento da T.</summary>
public sealed class VmDimensionamentoT : Observavel
{
    public const string Todos = "Todos", Todas = "Todas";
    private string _filtroStatus = Todos, _filtroLaje = Todas, _progressoTexto = "";
    private double _progresso;
    private bool _ocupado;
    private VmLinhaT? _selecionada;
    private CancellationTokenSource? _cts;

    public VmEntradasT Entradas { get; }
    public VmConfigT Config { get; }
    public ObservableCollection<VmLinhaT> Linhas { get; } = new();
    public ICollectionView Vista { get; }
    public string Origem { get; }

    public VmDimensionamentoT(VmEntradasT entradas, string origem = "")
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
            var l = new VmLinhaT(m);
            l.Mudou += (_, _) => Contar();
            Linhas.Add(l);
        }
        Vista = CollectionViewSource.GetDefaultView(Linhas);
        Vista.Filter = o => o is VmLinhaT l && PassaFiltro(l);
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
        if (Cassol.Dimensionamento.Revit.UI.Manual.EditorManual.Abrir(new Cassol.Dimensionamento.Revit.UI.Manual.FonteManualT(l, cfg)))
            ProgressoTexto = $"{l.Rotulo}: solução manual aplicada";
        Contar();
    }

    public Comando DimensionarCmd { get; }
    public Comando CancelarCmd { get; }
    public Func<IReadOnlyList<AlteracaoMarcaT>, ResultadoGravacao>? Gravador { get; set; }

    public List<(VmLinhaT Linha, AlteracaoMarcaT Alteracao)> PlanoAplicar() =>
        Linhas.Where(l => l.Aplicar && l.Resultado is not null)
              .Select(l => (l, l.EhManual ? Core.Vigas.Manual.GravacaoManual.PlanoT(l.Grupo, l.Resultado!) : PlanoGravacaoT.Montar(l.Grupo, l.Resultado!)))
              .Where(t => t.Item2 is not null).Select(t => (t.l, t.Item2!)).ToList();

    public bool PodeGravar => Gravador is not null && !Ocupado && NAplicar > 0;

    public ResultadoGravacao Gravar(List<(VmLinhaT Linha, AlteracaoMarcaT Alteracao)> plano)
    {
        var r = Gravador!(plano.Select(p => p.Alteracao).ToList());
        if (r.Ok)
        {
            foreach (var (l, _) in plano) l.MarcarGravada();
            ProgressoTexto = $"{r.Marcas} marca(s) gravada(s) no modelo" + (r.Log.Length > 0 ? $" · log: {r.Log}" : "");
        }
        Contar();
        return r;
    }

    public IEnumerable<string> OpcoesStatus => new[] { Todos, "PASSA", "NÃO PASSA", "ERRO", "—" };
    public IEnumerable<string> OpcoesLaje => new[] { Todas }.Concat(Linhas.SelectMany(l => l.ModelosLaje).Distinct().OrderBy(x => x));
    public string FiltroStatus { get => _filtroStatus; set { if (Definir(ref _filtroStatus, value)) Vista.Refresh(); } }
    public string FiltroLaje { get => _filtroLaje; set { if (Definir(ref _filtroLaje, value)) Vista.Refresh(); } }

    private bool PassaFiltro(VmLinhaT l) =>
        (FiltroStatus == Todos || l.R.StatusTexto == FiltroStatus) && (FiltroLaje == Todas || l.ModelosLaje.Contains(FiltroLaje));

    public int NPassa => Linhas.Count(l => l.R.Status == StatusLinha.Passa);
    public int NNaoPassa => Linhas.Count(l => l.R.Status == StatusLinha.NaoPassa);
    public int NErro => Linhas.Count(l => l.R.Status == StatusLinha.Erro);
    public int NPendente => Linhas.Count(l => l.R.Status == StatusLinha.Pendente);
    public int NAplicar => Linhas.Count(l => l.Aplicar);

    private void Contar()
    {
        Avisar(nameof(NPassa)); Avisar(nameof(NNaoPassa)); Avisar(nameof(NErro)); Avisar(nameof(NPendente));
        Avisar(nameof(NAplicar)); Avisar(nameof(OpcoesLaje)); Avisar(nameof(PodeGravar));
    }

    public VmLinhaT? Selecionada { get => _selecionada; set => Definir(ref _selecionada, value); }
    public bool Ocupado { get => _ocupado; private set { if (Definir(ref _ocupado, value)) Avisar(nameof(PodeGravar)); } }
    public double Progresso { get => _progresso; private set => Definir(ref _progresso, value); }
    public string ProgressoTexto { get => _progressoTexto; private set => Definir(ref _progressoTexto, value); }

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
                        var (rm, em) = await Task.Run(() => Cassol.Dimensionamento.Revit.UI.Manual.FonteManualT.Reavaliar(l, cfg), tok);
                        if (rm is not null) l.Definir(rm, cfg); else l.Definir(ResumoResultadoT.DeErro(g, em));
                        continue;
                    }
                    // opção desligada ou marca que passa na rodada 1 → exatamente DimensionadorGrupoT.Dimensionar (SemProtensao.cs)
                    var sp = l.Marca.TestarSemProtensao;
                    var rg = await Task.Run(() => Core.Vigas.SemProtensao.SemProtensaoT.DimensionarGrupo(g, cfg, sp), tok);
                    l.Definir(rg, cfg);
                }
                catch (OperationCanceledException) { ProgressoTexto = $"cancelado ({i}/{fila.Count})"; return; }
                catch (Exception ex) { l.Definir(ResumoResultadoT.DeErro(g, $"falha no cálculo: {ex.Message}")); }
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
