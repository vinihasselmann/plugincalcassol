using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using Cassol.Dimensionamento.Core.Vigas.Escrita;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Revit.Escrita;
using Cassol.Dimensionamento.Core.Vigas.VPL;

namespace Cassol.Dimensionamento.Revit.UI;

/// <summary>Uma linha da janela de dimensionamento (uma Marca de tipo).</summary>
public sealed class VmLinha : Observavel
{
    private ResumoResultado _r;
    private ResultadoGrupo? _resultado;
    private bool _aplicar;
    private GrupoViga _grupo;

    public VmMarca Marca { get; }

    public VmLinha(VmMarca marca)
    {
        Marca = marca;
        _grupo = marca.GrupoAplicado();
        _r = Inicial();
        marca.Alterada += (_, _) => Reaplicar();
    }

    public GrupoViga Grupo => _grupo;
    public ResultadoGrupo? Resultado => _resultado;
    public ResumoResultado R => _r;
    public bool Dimensionavel => !Marca.TemErros && _grupo.Pronto && !Gravada;
    /// <summary>Já gravada no modelo nesta sessão (o modelo mudou: reabrir o comando para redimensionar).</summary>
    public bool Gravada { get; private set; }

    public void MarcarGravada()
    {
        Gravada = true;
        _aplicar = false;
        Avisar(string.Empty);
        Mudou?.Invoke(this, EventArgs.Empty);
    }

    // --- colunas de entrada ---
    public string Rotulo => Marca.Rotulo;
    public int NPecas => Marca.NPecas;
    public string SecaoAtual => Marca.H is double h && Marca.Hinf is double hi && Marca.Bw is double bw
        ? $"{OtimizadorVPL.Rotulo(h, hi, bw)}" : Marca.Tipo;
    /// <summary>Editável na tabela (mesmo valor da janela de entradas).</summary>
    public string VaoCm { get => Marca.VaoCm; set => Marca.VaoCm = value; }
    public string HPar { get => Marca.HPar; set => Marca.HPar = value; }
    public string Lajes => string.Join(", ", Marca.Lajes.Select(l => $"{l.Rotulo} {l.Modelo} ×{l.NPecas}{(l.Incompativel ? " (incomp.)" : "")}"));
    public IEnumerable<string> ModelosLaje => Marca.Lajes.Where(l => !l.Incompativel).Select(l => l.Modelo);
    public string Cargas
    {
        get
        {
            var ls = Marca.Lajes.Where(l => !l.Incompativel).Select(l => $"{l.Rev}+{l.Acd}");
            int np = Marca.Pontuais.Count(p => p.Ativa);
            return $"{string.Join(" | ", ls)} kgf/m²" + (np > 0 ? $" · {np} pontual(is)" : "");
        }
    }

    // --- resultado ---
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
            {
                foreach (var a in rg.Avaliacoes)
                {
                    var r = a.Resultado;
                    sb.AppendLine($"  cenário {a.Cenario.Laje.Rotulo} ({a.Cenario.Entrada.Laje}, ×{a.Cenario.NPecas}): " +
                                  $"{(r.Passou ? "passa" : "não passa")} em {r.Secao?.Nome ?? "—"}" +
                                  (r.Layout is { } L ? $", cord {string.Join("/", L.Cord)}, barras {ResumoResultado.TextoBarras(L)}" : "") +
                                  (ReferenceEquals(a, rg.Escolhido) ? "  ← pior caso" : ""));
                    sb.AppendLine("    entradas: " + TextoEntrada(a.Cenario.Entrada));
                    if (ReferenceEquals(a, rg.Escolhido) && r.SecoesTestadas.Count > 0)
                        sb.AppendLine($"    seções testadas: {string.Join(", ", r.SecoesTestadas)}");
                }
            }
            if (_r.CelulasPlanilha.Count > 0)
            {
                sb.AppendLine($"  Solução na planilha VP-L ({_r.SecaoFinal}, pior caso {_r.LajeEscolhida}) — " +
                              $"Msd {Num.Txt(_r.Msd, "0.00")} · MRU {Num.Txt(_r.Mru, "0.00")} tf·m (MRU/Msd {Num.Txt(_r.MruMsd, "0.00")}) · " +
                              $"C143 {Num.Txt(_r.C143, "0.0")} × H140 {Num.Txt(_r.H140, "0.0")} · TX CA {Num.Txt(_r.TaxaCA, "0.0")} · TX CP {Num.Txt(_r.TaxaCP, "0.0")}:");
                foreach (var c in _r.CelulasPlanilha) sb.AppendLine($"    {c}");
            }
            foreach (var a in _r.TodosAvisos) sb.AppendLine($"  ! {a}");
            return sb.ToString();
        }
    }

    /// <summary>Entradas usadas no cálculo (para conferir com a planilha).</summary>
    public static string TextoEntrada(EntradaVPL e)
    {
        string T(double v) => Num.Txt(v);
        var pts = e.Pontuais.Where(p => p.G1 != 0 || p.G2 != 0 || p.Q != 0)
                   .Select(p => $"P(x {T(p.X)} m: G1 {T(p.G1)} G2 {T(p.G2)} Q {T(p.Q)} tf)");
        return $"vão {T(e.Vao)} m · h {T(e.H)} bw {T(e.Bw)} bf {T(e.Bf)} capa {T(e.Capa)} cm · {e.Laje} vão {T(e.VaoLaje)} m · " +
               $"rev {T(e.Rev)} acd {T(e.Acd)} kgf/m² · {e.Uso} · CAA {e.Caa} fck {T(e.Fck)} fckj {T(e.Fckj)} fck capa {T(e.FckCp)} · " +
               $"parede {T(e.HPar)} m" + string.Concat(pts.Select(p => " · " + p));
    }

    private ResumoResultado Inicial() =>
        Marca.TemErros ? ResumoResultado.DeErro(_grupo, Marca.Erros[0]) : ResumoResultado.Inicial(_grupo);

    /// <summary>Entradas mudaram: refaz o grupo e volta a "pendente".</summary>
    public void Reaplicar()
    {
        _grupo = Marca.GrupoAplicado();
        _resultado = null;
        Manual.Invalidar();
        Definir(Inicial());
    }

    private ConfigOtimizador? _cfg;

    public void Definir(ResultadoGrupo rg, ConfigOtimizador cfg)
    {
        _resultado = rg;
        _cfg = cfg;
        Definir(ResumoResultado.De(_grupo, rg, cfg));
    }

    // --- ajuste manual (docs/22, AM-V2) ---
    public Manual.EstadoManual<ResultadoGrupo> Manual { get; } = new();
    public bool EhManual => Manual.Ativo;

    /// <summary>AM4: solução manual lida do projeto — fica pendente até o Dimensionar (que a reavalia).</summary>
    public void RestaurarManual(Core.Vigas.Manual.SolucaoManual s)
    {
        Manual.Entrar(s, null, null);
        Avisar(string.Empty);
        Mudou?.Invoke(this, EventArgs.Empty);
    }

    public void DefinirManual(ResultadoGrupo rg, Core.Vigas.Manual.SolucaoManual s, ConfigOtimizador cfg)
    {
        Manual.Entrar(s, _resultado, _cfg);
        Definir(rg, cfg);
    }

    public void VoltarAutomatico()
    {
        var (auto, cfg) = Manual.Sair();
        if (auto is not null && cfg is ConfigOtimizador c) Definir(auto, c); else Reaplicar();
    }

    public void Definir(ResumoResultado r)
    {
        _r = r;
        _aplicar = PodeAplicar;
        Avisar(string.Empty);
        Mudou?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? Mudou;
}

/// <summary>Tetos de taxa de uma tipologia de viga, editáveis.</summary>
public sealed class VmLimite : Observavel
{
    private string _pas = "", _pasCa = "", _prot = "";
    public string Codigo { get; init; } = "";
    public string Nome { get; init; } = "";
    /// <summary>Tipologia que o plugin já dimensiona (hoje só a L).</summary>
    public bool EmUso { get; init; }
    public string Uso => EmUso ? "em uso" : "reservado (tipologia ainda não implementada)";
    public string PassivaMax { get => _pas; set => Definir(ref _pas, value); }
    public string PassivaMaxSemProtensao { get => _pasCa; set => Definir(ref _pasCa, value); }
    public string ProtendidaMax { get => _prot; set => Definir(ref _prot, value); }

    public void Carregar(LimitesTaxa l)
    {
        PassivaMax = Num.Txt(l.PassivaMax); PassivaMaxSemProtensao = Num.Txt(l.PassivaMaxSemProtensao); ProtendidaMax = Num.Txt(l.ProtendidaMax);
    }

    public (LimitesTaxa? L, string Erro) Ler()
    {
        var l = new LimitesTaxa { PassivaMax = Num.Ler(PassivaMax), PassivaMaxSemProtensao = Num.Ler(PassivaMaxSemProtensao), ProtendidaMax = Num.Ler(ProtendidaMax) };
        return l.Erro() is { } e ? (null, $"{Nome}: {e}") : (l, "");
    }
}

/// <summary>Parâmetros do otimizador editáveis (painel de configuração), com tetos de taxa por tipologia.</summary>
public sealed class VmConfig : Observavel
{
    private static readonly ConfigOtimizador Padrao = new();
    private readonly PadroesProjeto _padroes;
    private string _tol = Num.Txt(Padrao.TolC143), _mru = Num.Txt(Padrao.MruMsdMin), _hMax = Num.Txt(Padrao.LHMax);
    private string _mensagem = "";

    public VmConfig(PadroesProjeto padroes)
    {
        _padroes = padroes;
        foreach (var (cod, nome) in LimitesTaxas.Tipologias)
        {
            var v = new VmLimite { Codigo = cod, Nome = nome, EmUso = cod == "L" };
            v.Carregar(padroes.Limites(cod));
            v.PropertyChanged += (_, _) => Alterada?.Invoke(this, EventArgs.Empty);
            Limites.Add(v);
        }
        PropertyChanged += (_, e) => { if (e.PropertyName != nameof(Mensagem)) Alterada?.Invoke(this, EventArgs.Empty); };
        SalvarCmd = new Comando(Salvar);
        RestaurarCmd = new Comando(Restaurar);
    }

    /// <summary>Qualquer parâmetro mudou (os resultados na tabela ficam desatualizados).</summary>
    public event EventHandler? Alterada;

    public ObservableCollection<VmLimite> Limites { get; } = new();
    public Comando SalvarCmd { get; }
    public Comando RestaurarCmd { get; }
    public string Mensagem { get => _mensagem; private set => Definir(ref _mensagem, value); }

    /// <summary>Grava os tetos como padrão do usuário (próximas aberturas, qualquer obra).</summary>
    private void Salvar()
    {
        var d = new Dictionary<string, LimitesTaxa>();
        foreach (var v in Limites)
        {
            var (l, erro) = v.Ler();
            if (l is null) { Mensagem = erro; return; }
            d[v.Codigo] = l;
        }
        try
        {
            Leitura.LeitorVigas.SalvarLimitesUsuario(d);
            Mensagem = $"salvo em {Leitura.LeitorVigas.ArquivoLimitesUsuario}";
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            Mensagem = $"não foi possível salvar: {ex.Message}";
        }
    }

    /// <summary>Volta aos tetos de padroes_projeto.json (o arquivo do usuário só muda ao salvar).</summary>
    private void Restaurar()
    {
        foreach (var v in Limites)
            v.Carregar(_padroes.LimitesTaxasObra.TryGetValue(v.Codigo, out var l) ? l : LimitesTaxa.Padrao);
        Mensagem = "padrão da obra restaurado (clique Salvar para mantê-lo nas próximas vezes)";
    }

    private bool _semProt = true;
    /// <summary>Opção geral "Testar viga sem protensão" (2026-12-03): padrão das marcas; trocar aqui vale para todas.</summary>
    public bool TestarSemProtensao { get => _semProt; set => Definir(ref _semProt, value); }

    public string TolC143 { get => _tol; set => Definir(ref _tol, value); }
    public string MruMsdMin { get => _mru; set => Definir(ref _mru, value); }
    public string LHMax { get => _hMax; set => Definir(ref _hMax, value); }

    public sealed class OpcaoPhi : Observavel
    {
        private bool _sel = true;
        public double Phi { get; init; }
        public string Texto => $"Ø{Num.Txt(Phi)}";
        public bool Selecionado { get => _sel; set => Definir(ref _sel, value); }
    }
    public ObservableCollection<OpcaoPhi> Phis { get; } =
        new(Padrao.PhiBarraInf.Select(p => new OpcaoPhi { Phi = p }));

    /// <summary>Config pronta ou o erro de digitação.</summary>
    public (ConfigOtimizador? Cfg, string Erro) Montar()
    {
        var campos = new[] { ("tolerância C143", TolC143), ("MRU/Msd mín.", MruMsdMin), ("h máx. L estendida", LHMax) };
        var ruim = campos.FirstOrDefault(c => !Num.TryLer(c.Item2, out var v) || v <= 0);
        if (ruim.Item1 is not null) return (null, $"Configuração: {ruim.Item1} inválido");
        var phis = Phis.Where(p => p.Selecionado).Select(p => p.Phi).ToArray();
        if (phis.Length == 0) return (null, "Configuração: escolha ao menos um Ø de barra");
        // só a VP-L é dimensionada hoje → tetos da tipologia "L"
        var (lim, erroLim) = Limites.First(v => v.Codigo == "L").Ler();
        if (lim is null) return (null, $"Configuração: {erroLim}");
        return (lim.Aplicar(Padrao with
        {
            TolC143 = Num.Ler(TolC143), MruMsdMin = Num.Ler(MruMsdMin), LHMax = Num.Ler(LHMax), PhiBarraInf = phis,
        }), "");
    }
}

/// <summary>View-model da janela de dimensionamento.</summary>
public sealed class VmDimensionamento : Observavel
{
    public const string Todos = "Todos", Todas = "Todas";
    private string _filtroStatus = Todos, _filtroLaje = Todas, _progressoTexto = "";
    private double _progresso;
    private bool _ocupado;
    private VmLinha? _selecionada;
    private CancellationTokenSource? _cts;

    public VmEntradas Entradas { get; }
    public VmConfig Config { get; }
    public ObservableCollection<VmLinha> Linhas { get; } = new();
    public ICollectionView Vista { get; }
    public string Origem { get; }

    public VmDimensionamento(VmEntradas entradas, string origem = "")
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
            var l = new VmLinha(m);
            l.Mudou += (_, _) => Contar();
            Linhas.Add(l);
        }
        Vista = CollectionViewSource.GetDefaultView(Linhas);
        Vista.Filter = o => o is VmLinha l && PassaFiltro(l);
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
        if (Manual.EditorManual.Abrir(new Manual.FonteManualL(l, cfg)))
            ProgressoTexto = $"{l.Rotulo}: solução manual aplicada";
        Contar();
    }

    public Comando DimensionarCmd { get; }

    /// <summary>Grava no modelo (fornecido pelo comando do Revit; null fora do Revit).</summary>
    public Func<IReadOnlyList<AlteracaoMarca>, ResultadoGravacao>? Gravador { get; set; }

    /// <summary>Linhas marcadas "aplicar" com o plano de gravação de cada uma.</summary>
    public List<(VmLinha Linha, AlteracaoMarca Alteracao)> PlanoAplicar() =>
        Linhas.Where(l => l.Aplicar && l.Resultado is not null)
              .Select(l => (l, l.EhManual ? Core.Vigas.Manual.GravacaoManual.PlanoL(l.Grupo, l.Resultado!) : PlanoGravacao.Montar(l.Grupo, l.Resultado!)))
              .Where(t => t.Item2 is not null).Select(t => (t.l, t.Item2!)).ToList();

    public bool PodeGravar => Gravador is not null && !Ocupado && NAplicar > 0;

    public ResultadoGravacao Gravar(List<(VmLinha Linha, AlteracaoMarca Alteracao)> plano)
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
    public Comando CancelarCmd { get; }

    public IEnumerable<string> OpcoesStatus => new[] { Todos, "PASSA", "NÃO PASSA", "ERRO", "—" };
    public IEnumerable<string> OpcoesLaje => new[] { Todas }.Concat(Linhas.SelectMany(l => l.ModelosLaje).Distinct().OrderBy(x => x));
    public string FiltroStatus { get => _filtroStatus; set { if (Definir(ref _filtroStatus, value)) Vista.Refresh(); } }
    public string FiltroLaje { get => _filtroLaje; set { if (Definir(ref _filtroLaje, value)) Vista.Refresh(); } }

    private bool PassaFiltro(VmLinha l) =>
        (FiltroStatus == Todos || l.R.StatusTexto == FiltroStatus) &&
        (FiltroLaje == Todas || l.ModelosLaje.Contains(FiltroLaje));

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

    public VmLinha? Selecionada { get => _selecionada; set => Definir(ref _selecionada, value); }
    public bool Ocupado { get => _ocupado; private set { if (Definir(ref _ocupado, value)) Avisar(nameof(PodeGravar)); } }
    public double Progresso { get => _progresso; private set => Definir(ref _progresso, value); }
    public string ProgressoTexto { get => _progressoTexto; private set => Definir(ref _progressoTexto, value); }

    /// <summary>Roda o otimizador em background, marca a marca (o otimizador já paraleliza por seção).</summary>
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
                    // opção desligada ou marca que passa na rodada 1 → exatamente DimensionadorGrupo.Dimensionar (SemProtensao.cs)
                    if (l.EhManual)
                    {
                        // marca em ajuste manual: reavalia a solução digitada (não otimiza) — docs/22
                        var (rm, em) = await Task.Run(() => Manual.FonteManualL.Reavaliar(l, cfg), tok);
                        if (rm is not null) l.Definir(rm, cfg); else l.Definir(ResumoResultado.DeErro(g, em));
                        continue;
                    }
                    var sp = l.Marca.TestarSemProtensao;
                    var rg = await Task.Run(() => Core.Vigas.SemProtensao.SemProtensaoL.DimensionarGrupo(g, cfg, sp), tok);
                    l.Definir(rg, cfg);
                }
                catch (OperationCanceledException) { ProgressoTexto = $"cancelado ({i}/{fila.Count})"; return; }
                catch (Exception ex) { l.Definir(ResumoResultado.DeErro(g, $"falha no cálculo: {ex.Message}")); }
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
