using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPI;
using Cassol.Dimensionamento.Core.Vigas.VPI.Escrita;
using Cassol.Dimensionamento.Core.Vigas.VPI.Leitura;
using Cassol.Dimensionamento.Revit.UI;

namespace Cassol.Dimensionamento.Revit.VPI.UI;

/// <summary>Uma linha da aba de dimensionamento da I (uma Marca de tipo).</summary>
public sealed class VmLinhaI : Observavel
{
    private ResumoResultadoI _r;
    private ResultadoGrupoI? _resultado;
    private bool _aplicar;
    private GrupoVigaI _grupo;

    public VmMarcaI Marca { get; }

    public VmLinhaI(VmMarcaI marca)
    {
        Marca = marca;
        _grupo = marca.GrupoAplicado();
        _r = Inicial();
        marca.Alterada += (_, _) => Reaplicar();
    }

    public GrupoVigaI Grupo => _grupo;
    public ResultadoGrupoI? Resultado => _resultado;
    public ResumoResultadoI R => _r;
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
    public string SecaoAtual => Marca.Grupo.EntradaBase is { } e ? OtimizadorVPI.SecaoDaEntrada(e).Nome : Marca.Tipo;
    public string VaoCm { get => Marca.VaoCm; set => Marca.VaoCm = value; }
    public string HPar { get => Marca.HPar; set => Marca.HPar = value; }
    public string Lajes => string.Join(", ", Marca.Pares.Select(p => $"{p.Esq.Modelo}|{p.Dir.Modelo} ×{p.NPecas}"));
    public IEnumerable<string> ModelosLaje => Marca.Pares.SelectMany(p => new[] { p.Esq.Modelo, p.Dir.Modelo }).Where(m => m.Length > 0);
    public string Cargas => string.Join(" | ", Marca.Pares.Select(p => $"{p.Esq.Rev}+{p.Esq.Acd} / {p.Dir.Rev}+{p.Dir.Acd}")) + " kgf/m²" +
                            (Marca.Pontuais.Count(p => p.Ativa) is int np and > 0 ? $" · {np} pontual(is)" : "");
    /// <summary>SC-G1/SC-G2/SC-Q (C56:C58) — cargas distribuídas sobre a viga (ex.: telhado); "—" se todas 0.</summary>
    public string CargasDistribuidas
    {
        get
        {
            double g1 = Num.LerOuZero(Marca.ScG1), g2 = Num.LerOuZero(Marca.ScG2), q = Num.LerOuZero(Marca.ScQ);
            return g1 == 0 && g2 == 0 && q == 0 ? "—" : $"{Num.Txt(g1)} / {Num.Txt(g2)} / {Num.Txt(q)}";
        }
    }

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
                                  (r.Layout is { } L ? $", cord {string.Join("/", L.Cord)}, barras {ResumoResultadoI.TextoBarras(L)}" : "") +
                                  (ReferenceEquals(a, rg.Escolhido) ? "  ← pior caso" : ""));
                    sb.AppendLine("    entradas: " + TextoEntrada(a.Cenario.Entrada));
                    if (ReferenceEquals(a, rg.Escolhido) && r.SecoesTestadas.Count > 0)
                        sb.AppendLine($"    seções testadas: {string.Join(", ", r.SecoesTestadas)}");
                }
            if (_r.CelulasPlanilha.Count > 0)
            {
                sb.AppendLine($"  Solução na planilha VP-I ({_r.SecaoFinal} {_r.Forma}, pior caso {_r.LajesEscolhidas}) — " +
                              $"Msd {Num.Txt(_r.Msd, "0.00")} · MRU {Num.Txt(_r.Mru, "0.00")} tf·m (MRU/Msd {Num.Txt(_r.MruMsd, "0.00")}) · " +
                              $"C221 {Num.Txt(_r.C221, "0.0")} (faixa −5…+5) · TX CA {Num.Txt(_r.TaxaCA, "0.0")} · TX CP {Num.Txt(_r.TaxaCP, "0.0")}:");
                foreach (var c in _r.CelulasPlanilha) sb.AppendLine($"    {c}");
            }
            foreach (var a in _r.TodosAvisos) sb.AppendLine($"  ! {a}");
            return sb.ToString();
        }
    }

    public static string TextoEntrada(EntradaVPI e)
    {
        string T(double v) => Num.Txt(v);
        return $"vão {T(e.Vao)} m · bs {T(e.Bs)} bw {T(e.Bw)} ba {T(e.Ba)} h {T(e.H1)}/{T(e.H2)}/{T(e.H3)}/{T(e.H4)}/{T(e.H5)} " +
               $"capa {T(e.Capa)} b.capa {T(e.BCapa)} cm · esq. {e.LajeE} vão {T(e.VaoLajeE)} m rev {T(e.RevE)} acd {T(e.AcdE)} · " +
               $"dir. {e.LajeD} vão {T(e.VaoLajeD)} m rev {T(e.RevD)} acd {T(e.AcdD)} · {e.Uso} · CAA {e.Caa} fck {T(e.Fck)} " +
               $"fckj {T(e.Fckj)} fck capa {T(e.FckCp)} · engaste {T(e.EngE)}/{T(e.EngD)} · parede {T(e.HPar)} m · " +
               $"SC-G1/G2/Q {T(e.ScG1)}/{T(e.ScG2)}/{T(e.ScQ)} tf/m" +
               string.Concat(e.Pontuais.Where(p => p.Ativa).Select((p, i) => $" · P{i + 1} x {T(p.X)} m G1/G2/Q {T(p.G1)}/{T(p.G2)}/{T(p.Q)} tf"));
    }

    private ResumoResultadoI Inicial() =>
        Marca.TemErros ? ResumoResultadoI.DeErro(_grupo, Marca.Erros[0]) : ResumoResultadoI.Inicial(_grupo);

    public void Reaplicar()
    {
        _grupo = Marca.GrupoAplicado();
        _resultado = null;
        Manual.Invalidar();
        Definir(Inicial());
    }

    private ConfigOtimizadorI? _cfg;

    public void Definir(ResultadoGrupoI rg, ConfigOtimizadorI cfg)
    {
        _resultado = rg;
        _cfg = cfg;
        Definir(ResumoResultadoI.De(_grupo, rg, cfg));
    }

    // --- ajuste manual (docs/22, AM-V2) ---
    public Cassol.Dimensionamento.Revit.UI.Manual.EstadoManual<ResultadoGrupoI> Manual { get; } = new();
    public bool EhManual => Manual.Ativo;

    /// <summary>AM4: solução manual lida do projeto — fica pendente até o Dimensionar (que a reavalia).</summary>
    public void RestaurarManual(Core.Vigas.Manual.SolucaoManual s)
    {
        Manual.Entrar(s, null, null);
        Avisar(string.Empty);
        Mudou?.Invoke(this, EventArgs.Empty);
    }

    public void DefinirManual(ResultadoGrupoI rg, Core.Vigas.Manual.SolucaoManual s, ConfigOtimizadorI cfg)
    {
        Manual.Entrar(s, _resultado, _cfg);
        Definir(rg, cfg);
    }

    public void VoltarAutomatico()
    {
        var (auto, cfg) = Manual.Sair();
        if (auto is not null && cfg is ConfigOtimizadorI c) Definir(auto, c); else Reaplicar();
    }

    public void Definir(ResumoResultadoI r)
    {
        _r = r;
        _aplicar = PodeAplicar;
        Avisar(string.Empty);
        Mudou?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? Mudou;
}

/// <summary>View-model da aba de dimensionamento da I.</summary>
public sealed class VmDimensionamentoI : Observavel
{
    public const string Todos = "Todos", Todas = "Todas";
    private string _filtroStatus = Todos, _filtroLaje = Todas, _progressoTexto = "";
    private double _progresso;
    private bool _ocupado;
    private VmLinhaI? _selecionada;
    private CancellationTokenSource? _cts;

    public VmEntradasI Entradas { get; }
    public VmConfigI Config { get; }
    public ObservableCollection<VmLinhaI> Linhas { get; } = new();
    public ICollectionView Vista { get; }
    public string Origem { get; }

    public VmDimensionamentoI(VmEntradasI entradas, string origem = "")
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
            var l = new VmLinhaI(m);
            l.Mudou += (_, _) => Contar();
            Linhas.Add(l);
        }
        Vista = CollectionViewSource.GetDefaultView(Linhas);
        Vista.Filter = o => o is VmLinhaI l && PassaFiltro(l);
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
        if (Cassol.Dimensionamento.Revit.UI.Manual.EditorManual.Abrir(new Cassol.Dimensionamento.Revit.UI.Manual.FonteManualI(l, cfg)))
            ProgressoTexto = $"{l.Rotulo}: solução manual aplicada";
        Contar();
    }

    public Comando DimensionarCmd { get; }
    public Comando CancelarCmd { get; }

    public List<(VmLinhaI Linha, AlteracaoMarcaI Alteracao)> PlanoAplicar() =>
        Linhas.Where(l => l.Aplicar && l.Resultado is not null)
              .Select(l => (l, l.EhManual ? Core.Vigas.Manual.GravacaoManual.PlanoI(l.Grupo, l.Resultado!) : PlanoGravacaoI.Montar(l.Grupo, l.Resultado!)))
              .Where(t => t.Item2 is not null).Select(t => (t.l, t.Item2!)).ToList();

    public IEnumerable<string> OpcoesStatus => new[] { Todos, "PASSA", "NÃO PASSA", "ERRO", "—" };
    public IEnumerable<string> OpcoesLaje => new[] { Todas }.Concat(Linhas.SelectMany(l => l.ModelosLaje).Distinct().OrderBy(x => x));
    public string FiltroStatus { get => _filtroStatus; set { if (Definir(ref _filtroStatus, value)) Vista.Refresh(); } }
    public string FiltroLaje { get => _filtroLaje; set { if (Definir(ref _filtroLaje, value)) Vista.Refresh(); } }

    private bool PassaFiltro(VmLinhaI l) =>
        (FiltroStatus == Todos || l.R.StatusTexto == FiltroStatus) && (FiltroLaje == Todas || l.ModelosLaje.Contains(FiltroLaje));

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

    public VmLinhaI? Selecionada { get => _selecionada; set => Definir(ref _selecionada, value); }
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
                        var (rm, em) = await Task.Run(() => Cassol.Dimensionamento.Revit.UI.Manual.FonteManualI.Reavaliar(l, cfg), tok);
                        if (rm is not null) l.Definir(rm, cfg); else l.Definir(ResumoResultadoI.DeErro(g, em));
                        continue;
                    }
                    var rg = await Task.Run(() => DimensionadorGrupoI.Dimensionar(g, cfg), tok);
                    l.Definir(rg, cfg);
                }
                catch (OperationCanceledException) { ProgressoTexto = $"cancelado ({i}/{fila.Count})"; return; }
                catch (Exception ex) { l.Definir(ResumoResultadoI.DeErro(g, $"falha no cálculo: {ex.Message}")); }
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
