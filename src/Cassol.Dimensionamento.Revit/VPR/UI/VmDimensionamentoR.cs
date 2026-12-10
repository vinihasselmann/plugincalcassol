using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPR;
using Cassol.Dimensionamento.Core.Vigas.VPR.Escrita;
using Cassol.Dimensionamento.Core.Vigas.VPR.Leitura;
using Cassol.Dimensionamento.Revit.UI;

namespace Cassol.Dimensionamento.Revit.VPR.UI;

/// <summary>Uma linha da aba de dimensionamento da R (uma Marca de tipo).</summary>
public sealed class VmLinhaR : Observavel
{
    private ResumoResultadoR _r;
    private ResultadoGrupoR? _resultado;
    private bool _aplicar;
    private GrupoVigaR _grupo;

    public VmMarcaR Marca { get; }

    public VmLinhaR(VmMarcaR marca)
    {
        Marca = marca;
        _grupo = marca.GrupoAplicado();
        _r = Inicial();
        marca.Alterada += (_, _) => Reaplicar();
    }

    public GrupoVigaR Grupo => _grupo;
    public ResultadoGrupoR? Resultado => _resultado;
    public ResumoResultadoR R => _r;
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
    public string SecaoAtual => Marca.Bw is double bw && Marca.H is double h ? new SecaoR(bw, h).Nome : Marca.Tipo;
    public string VaoCm { get => Marca.VaoCm; set => Marca.VaoCm = value; }
    public string Parede => Marca.ParedeLigada ? $"{Marca.HPar} m" : "—";
    public string Laje => Marca.LajeLigada ? $"{Marca.Laje} (vão {Marca.VaoLajeCm}, {Marca.Rev}+{Marca.Acd})" : "—";
    public IEnumerable<string> ModelosLaje => Marca.LajeLigada ? new[] { Marca.Laje } : new[] { "sem laje" };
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
                sb.AppendLine($"  seção estrutural {r.SecaoEstrutural?.Nome ?? "—"} → final {r.Secao?.Nome ?? "—"}" +
                              (r.HAlvo is double h ? $" (maior L: h {Num.Txt(h)} cm)" : " (sem viga L no projeto)"));
                if (r.Entrada is { } e) sb.AppendLine("    entradas: " + TextoEntrada(e));
                if (r.SecoesTestadas.Count > 0) sb.AppendLine($"    seções testadas ({r.SecoesTestadas.Count}): {string.Join(", ", r.SecoesTestadas)}");
            }
            if (_r.CelulasPlanilha.Count > 0)
            {
                sb.AppendLine($"  Solução na planilha da L, aba VP-L ({_r.SecaoFinal}, bf = bw) — " +
                              $"Msd {Num.Txt(_r.Msd, "0.00")} · MRU {Num.Txt(_r.Mru, "0.00")} tf·m (MRU/Msd {Num.Txt(_r.MruMsd, "0.00")}) · " +
                              $"C143 {Num.Txt(_r.C143, "0.0")} × H140 {Num.Txt(_r.H140, "0.0")} · TX CA {Num.Txt(_r.TaxaCA, "0.0")} · TX CP {Num.Txt(_r.TaxaCP, "0.0")}:");
                foreach (var c in _r.CelulasPlanilha) sb.AppendLine($"    {c}");
            }
            foreach (var a in _r.TodosAvisos) sb.AppendLine($"  ! {a}");
            return sb.ToString();
        }
    }

    public static string TextoEntrada(EntradaVPR e)
    {
        string T(double v) => Num.Txt(v);
        return $"vão {T(e.Vao)} m · bw {T(e.Bw)} h {T(e.H)} cm · laje {e.Laje}" +
               (e.Laje != "0" ? $" vão {T(e.VaoLaje)} m rev {T(e.Rev)} acd {T(e.Acd)} capa {T(e.Capa)}" : "") +
               $" · parede {T(e.HPar)} m · {e.Uso} · CAA {e.Caa} fck {T(e.Fck)} fckj {T(e.Fckj)}" +
               string.Concat(e.Pontuais.Where(p => p.G1 != 0 || p.G2 != 0 || p.Q != 0)
                              .Select((p, i) => $" · P{i + 1} x {T(p.X)} m G1/G2/Q {T(p.G1)}/{T(p.G2)}/{T(p.Q)} tf"));
    }

    private ResumoResultadoR Inicial() =>
        Marca.TemErros ? ResumoResultadoR.DeErro(_grupo, Marca.Erros[0]) : ResumoResultadoR.Inicial(_grupo);

    public void Reaplicar()
    {
        _grupo = Marca.GrupoAplicado();
        _resultado = null;
        Manual.Invalidar();
        Definir(Inicial());
    }

    public void Definir(ResultadoGrupoR rg)
    {
        _resultado = rg;
        Definir(ResumoResultadoR.De(_grupo, rg));
    }

    // --- ajuste manual (docs/22, AM-V2) ---
    public Cassol.Dimensionamento.Revit.UI.Manual.EstadoManual<ResultadoGrupoR> Manual { get; } = new();
    public bool EhManual => Manual.Ativo;

    /// <summary>AM4: solução manual lida do projeto — fica pendente até o Dimensionar (que a reavalia).</summary>
    public void RestaurarManual(Core.Vigas.Manual.SolucaoManual s)
    {
        Manual.Entrar(s, null, null);
        Avisar(string.Empty);
        Mudou?.Invoke(this, EventArgs.Empty);
    }

    public void DefinirManual(ResultadoGrupoR rg, Core.Vigas.Manual.SolucaoManual s)
    {
        Manual.Entrar(s, _resultado, null);
        Definir(rg);
    }

    public void VoltarAutomatico()
    {
        var (auto, _) = Manual.Sair();
        if (auto is not null) Definir(auto); else Reaplicar();
    }

    public void Definir(ResumoResultadoR r)
    {
        _r = r;
        _aplicar = PodeAplicar;
        Avisar(string.Empty);
        Mudou?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? Mudou;
}

/// <summary>View-model da aba de dimensionamento da R.</summary>
public sealed class VmDimensionamentoR : Observavel
{
    public const string Todos = "Todos", Todas = "Todas";
    private string _filtroStatus = Todos, _filtroLaje = Todas, _progressoTexto = "";
    private double _progresso;
    private bool _ocupado;
    private VmLinhaR? _selecionada;
    private CancellationTokenSource? _cts;

    public VmEntradasR Entradas { get; }
    public VmConfigR Config { get; }
    public ObservableCollection<VmLinhaR> Linhas { get; } = new();
    public ICollectionView Vista { get; }
    public string Origem { get; }
    /// <summary>RR5: altura da maior viga L do projeto, depois de dimensionada (a janela unificada fornece; null = sem L).</summary>
    public Func<double?>? AlturaMaiorL { get; set; }

    public VmDimensionamentoR(VmEntradasR entradas, string origem = "")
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
            var l = new VmLinhaR(m);
            l.Mudou += (_, _) => Contar();
            Linhas.Add(l);
        }
        Vista = CollectionViewSource.GetDefaultView(Linhas);
        Vista.Filter = o => o is VmLinhaR l && PassaFiltro(l);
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
        if (Cassol.Dimensionamento.Revit.UI.Manual.EditorManual.Abrir(new Cassol.Dimensionamento.Revit.UI.Manual.FonteManualR(l, cfg)))
            ProgressoTexto = $"{l.Rotulo}: solução manual aplicada";
        Contar();
    }

    public Comando DimensionarCmd { get; }
    public Comando CancelarCmd { get; }

    public List<(VmLinhaR Linha, AlteracaoMarcaR Alteracao)> PlanoAplicar() =>
        Linhas.Where(l => l.Aplicar && l.Resultado is not null)
              .Select(l => (l, l.EhManual ? Core.Vigas.Manual.GravacaoManual.PlanoR(l.Grupo, l.Resultado!) : PlanoGravacaoR.Montar(l.Grupo, l.Resultado!)))
              .Where(t => t.Item2 is not null).Select(t => (t.l, t.Item2!)).ToList();

    public IEnumerable<string> OpcoesStatus => new[] { Todos, "PASSA", "NÃO PASSA", "ERRO", "—" };
    public IEnumerable<string> OpcoesLaje => new[] { Todas }.Concat(Linhas.SelectMany(l => l.ModelosLaje).Distinct().OrderBy(x => x));
    public string FiltroStatus { get => _filtroStatus; set { if (Definir(ref _filtroStatus, value)) Vista.Refresh(); } }
    public string FiltroLaje { get => _filtroLaje; set { if (Definir(ref _filtroLaje, value)) Vista.Refresh(); } }

    private bool PassaFiltro(VmLinhaR l) =>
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

    public VmLinhaR? Selecionada { get => _selecionada; set => Definir(ref _selecionada, value); }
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
        double? hAlvo = AlturaMaiorL?.Invoke();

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
                        var (rm, em) = await Task.Run(() => Cassol.Dimensionamento.Revit.UI.Manual.FonteManualR.Reavaliar(l, cfg), tok);
                        if (rm is not null) l.Definir(rm); else l.Definir(ResumoResultadoR.DeErro(g, em));
                        continue;
                    }
                    var rg = await Task.Run(() => DimensionadorGrupoR.Dimensionar(g, cfg, hAlvo), tok);
                    l.Definir(rg);
                }
                catch (OperationCanceledException) { ProgressoTexto = $"cancelado ({i}/{fila.Count})"; return; }
                catch (Exception ex) { l.Definir(ResumoResultadoR.DeErro(g, $"falha no cálculo: {ex.Message}")); }
            }
            Progresso = 100;
            ProgressoTexto = $"{fila.Count} marca(s) dimensionada(s) em {(DateTime.Now - t0).TotalSeconds:0.0} s" +
                             (hAlvo is double h ? $" · altura da maior L: {Num.Txt(h)} cm" : " · sem viga L (altura não igualada)");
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
