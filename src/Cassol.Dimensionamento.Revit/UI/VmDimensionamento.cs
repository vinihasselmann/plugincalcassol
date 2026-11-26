using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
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
    public bool Dimensionavel => !Marca.TemErros && _grupo.Pronto;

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
    public bool Aplicar { get => _aplicar; set => Definir(ref _aplicar, value && PodeAplicar); }
    public bool PodeAplicar => _r.Status == StatusLinha.Passa;
    public string AvisoCurto => _r.Status is StatusLinha.Erro or StatusLinha.NaoPassa ? _r.Mensagem
        : _r.Mensagem.Length > 0 ? _r.Mensagem + (_r.Avisos.Count > 0 ? $" · {_r.Avisos.Count} aviso(s)" : "")
        : _r.Avisos.Count > 0 ? $"{_r.Avisos.Count} aviso(s): {_r.Avisos[0]}" : "";
    public string Detalhe
    {
        get
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"{Rotulo} — {_r.StatusTexto}{(_r.Mensagem.Length > 0 ? ": " + _r.Mensagem : "")}");
            if (_resultado is { } rg)
            {
                foreach (var a in rg.Avaliacoes)
                {
                    var r = a.Resultado;
                    sb.AppendLine($"  cenário {a.Cenario.Laje.Rotulo} ({a.Cenario.Entrada.Laje}, ×{a.Cenario.NPecas}): " +
                                  $"{(r.Passou ? "passa" : "não passa")} em {r.Secao?.Nome ?? "—"}" +
                                  (r.Layout is { } L ? $", cord {string.Join("/", L.Cord)}, barras {ResumoResultado.TextoBarras(L)}" : "") +
                                  (ReferenceEquals(a, rg.Escolhido) ? "  ← pior caso" : ""));
                    if (ReferenceEquals(a, rg.Escolhido) && r.SecoesTestadas.Count > 0)
                        sb.AppendLine($"    seções testadas: {string.Join(", ", r.SecoesTestadas)}");
                }
            }
            foreach (var a in _r.TodosAvisos) sb.AppendLine($"  ! {a}");
            return sb.ToString();
        }
    }

    private ResumoResultado Inicial() =>
        Marca.TemErros ? ResumoResultado.DeErro(_grupo, Marca.Erros[0]) : ResumoResultado.Inicial(_grupo);

    /// <summary>Entradas mudaram: refaz o grupo e volta a "pendente".</summary>
    public void Reaplicar()
    {
        _grupo = Marca.GrupoAplicado();
        _resultado = null;
        Definir(Inicial());
    }

    public void Definir(ResultadoGrupo rg)
    {
        _resultado = rg;
        Definir(ResumoResultado.De(_grupo, rg));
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

/// <summary>Parâmetros do otimizador editáveis (painel de configuração).</summary>
public sealed class VmConfig : Observavel
{
    private static readonly ConfigOtimizador Padrao = new();
    private string _tol = Num.Txt(Padrao.TolC143), _txPas = Num.Txt(Padrao.TaxaPassivaMax),
                   _txPasCa = Num.Txt(Padrao.TaxaPassivaMaxSemProtensao), _txProt = Num.Txt(Padrao.TaxaProtendidaMax),
                   _mru = Num.Txt(Padrao.MruMsdMin), _hMax = Num.Txt(Padrao.LHMax);

    public string TolC143 { get => _tol; set => Definir(ref _tol, value); }
    public string TaxaPassivaMax { get => _txPas; set => Definir(ref _txPas, value); }
    public string TaxaPassivaMaxSemProtensao { get => _txPasCa; set => Definir(ref _txPasCa, value); }
    public string TaxaProtendidaMax { get => _txProt; set => Definir(ref _txProt, value); }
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
        var campos = new[] { ("tolerância C143", TolC143), ("taxa CA máx.", TaxaPassivaMax), ("taxa CA máx. sem protensão", TaxaPassivaMaxSemProtensao),
                             ("taxa CP máx.", TaxaProtendidaMax), ("MRU/Msd mín.", MruMsdMin), ("h máx. L estendida", LHMax) };
        var ruim = campos.FirstOrDefault(c => !Num.TryLer(c.Item2, out var v) || v <= 0);
        if (ruim.Item1 is not null) return (null, $"Configuração: {ruim.Item1} inválido");
        var phis = Phis.Where(p => p.Selecionado).Select(p => p.Phi).ToArray();
        if (phis.Length == 0) return (null, "Configuração: escolha ao menos um Ø de barra");
        return (Padrao with
        {
            TolC143 = Num.Ler(TolC143), TaxaPassivaMax = Num.Ler(TaxaPassivaMax),
            TaxaPassivaMaxSemProtensao = Num.Ler(TaxaPassivaMaxSemProtensao), TaxaProtendidaMax = Num.Ler(TaxaProtendidaMax),
            MruMsdMin = Num.Ler(MruMsdMin), LHMax = Num.Ler(LHMax), PhiBarraInf = phis,
        }, "");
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
    public VmConfig Config { get; } = new();
    public ObservableCollection<VmLinha> Linhas { get; } = new();
    public ICollectionView Vista { get; }
    public string Origem { get; }

    public VmDimensionamento(VmEntradas entradas, string origem = "")
    {
        Entradas = entradas;
        Origem = origem;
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
    }

    public Comando DimensionarCmd { get; }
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
        Avisar(nameof(NAplicar)); Avisar(nameof(OpcoesLaje));
    }

    public VmLinha? Selecionada { get => _selecionada; set => Definir(ref _selecionada, value); }
    public bool Ocupado { get => _ocupado; private set => Definir(ref _ocupado, value); }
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
                    var rg = await Task.Run(() => DimensionadorGrupo.Dimensionar(g, cfg), tok);
                    l.Definir(rg);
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
