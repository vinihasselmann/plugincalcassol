using System.Collections.ObjectModel;
using System.ComponentModel;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPR;
using Cassol.Dimensionamento.Core.Vigas.VPR.Leitura;
using Cassol.Dimensionamento.Revit.UI;

namespace Cassol.Dimensionamento.Revit.VPR.UI;

/// <summary>
/// Entradas de uma Marca de tipo da R na janela (R4b). Vigas R são de fechamento: caixas "Laje" e "Parede" DESLIGADAS por
/// padrão; ao ligar a parede o projetista digita a altura (ex.: 2,60 m); ao ligar a laje os campos vêm da laje detectada.
/// </summary>
public sealed class VmMarcaR : Observavel
{
    private readonly VmEntradasR _dono;
    private bool _sobrescrever, _parede, _laje;
    private string _caa = "II", _fck = "", _fckj = "", _fckCp = "", _vao = "", _uso = "residencial", _hPar = "",
                   _modelo = "LP20", _vaoLaje = "", _rev = "", _acd = "", _capa = "";

    public GrupoVigaR Grupo { get; }
    /// <summary>Até 2 cargas pontuais (C44/C45 da planilha da L). Reaproveita a linha editável da L (VmPontual) só na tela.</summary>
    public ObservableCollection<VmPontual> Pontuais { get; } = new();

    public VmMarcaR(VmEntradasR dono, GrupoVigaR grupo)
    {
        _dono = dono;
        Grupo = grupo;
        Carregar(EditorEntradasR.Inicial(grupo, dono.Obra(), dono.Obra0));
    }

    public bool Editavel => Grupo.EntradaBase is not null;
    public string Rotulo => Grupo.Rotulo;
    public int NPecas => Grupo.Instancias.Count;
    public string Tipo => Grupo.Secao?.NomeTipo ?? "";
    public double? Bw => Grupo.Secao?.Bw;
    public double? H => Grupo.Secao?.H;
    public string SecaoTexto => Grupo.Secao is null ? "—" : $"{Tipo}   bw {T(Bw)} × h {T(H)} cm (retangular)";
    public string Comprimentos => Grupo.Histograma.Count == 0 ? "sem PEÇA-Comprimento"
        : string.Join("; ", Grupo.Histograma.Select(t => $"{t.N}× {Num.Txt(t.Cm)}")) + " cm";
    public string VaoModelo => Grupo.VaoCm is double v ? $"{Num.Txt(v)} cm (moda por faixas de 10 cm)" : "—";
    public string LajeDetectada => Grupo.LajeDetectada is { } l ? $"{l.Rotulo} ({l.Modelo}) detectada no modelo" : "nenhuma laje LP detectada";
    public IReadOnlyList<string> AvisosLeitura => Grupo.Avisos;
    private static string T(double? v) => v is double d ? Num.Txt(d) : "?";

    public bool SobrescreverObra
    {
        get => _sobrescrever;
        set
        {
            if (!Definir(ref _sobrescrever, value)) return;
            if (value) { Caa = _dono.Caa; Fck = _dono.Fck; Fckj = _dono.Fckj; FckCp = _dono.FckCp; }
            Alterou();
        }
    }
    public string Caa { get => _caa; set { if (Definir(ref _caa, value)) Alterou(); } }
    public string Fck { get => _fck; set { if (Definir(ref _fck, value)) Alterou(); } }
    public string Fckj { get => _fckj; set { if (Definir(ref _fckj, value)) Alterou(); } }
    public string FckCp { get => _fckCp; set { if (Definir(ref _fckCp, value)) Alterou(); } }
    public string VaoCm { get => _vao; set { if (Definir(ref _vao, value)) Alterou(); } }
    public string Uso { get => _uso; set { if (Definir(ref _uso, value)) Alterou(); } }
    /// <summary>Caixa "Parede" (desligada por padrão).</summary>
    public bool ParedeLigada { get => _parede; set { if (Definir(ref _parede, value)) Alterou(); } }
    public string HPar { get => _hPar; set { if (Definir(ref _hPar, value)) Alterou(); } }
    /// <summary>Caixa "Laje" (desligada por padrão).</summary>
    public bool LajeLigada { get => _laje; set { if (Definir(ref _laje, value)) Alterou(); } }
    public string Laje { get => _modelo; set { if (Definir(ref _modelo, value)) Alterou(); } }
    public string VaoLajeCm { get => _vaoLaje; set { if (Definir(ref _vaoLaje, value)) Alterou(); } }
    public string Rev { get => _rev; set { if (Definir(ref _rev, value)) Alterou(); } }
    public string Acd { get => _acd; set { if (Definir(ref _acd, value)) Alterou(); } }
    public string Capa { get => _capa; set { if (Definir(ref _capa, value)) Alterou(); } }

    public void Carregar(EntradasMarcaR m)
    {
        foreach (var p in Pontuais) p.PropertyChanged -= Filho;
        Pontuais.Clear();
        _sobrescrever = m.SobrescreverObra;
        _caa = m.Caa; _fck = Num.Txt(m.Fck); _fckj = Num.Txt(m.Fckj); _fckCp = Num.Txt(m.FckCp);
        _vao = m.VaoCm > 0 ? Num.Txt(m.VaoCm) : ""; _uso = m.Uso;
        _parede = m.ParedeLigada; _hPar = m.HPar > 0 ? Num.Txt(m.HPar) : "";
        _laje = m.LajeLigada; _modelo = m.Laje; _vaoLaje = Num.Txt(m.VaoLajeCm); _rev = Num.Txt(m.Rev); _acd = Num.Txt(m.Acd); _capa = Num.Txt(m.Capa);
        for (int i = 0; i < m.Pontuais.Length; i++)
        {
            var c = m.Pontuais[i];
            var v = VmPontual.De($"P{i + 1}", new Core.Vigas.VPL.CargaPontual { X = c.X, G1 = c.G1, G2 = c.G2, Q = c.Q });
            v.PropertyChanged += Filho;
            Pontuais.Add(v);
        }
        Avisar(string.Empty);
    }

    private void Filho(object? s, PropertyChangedEventArgs e) => Alterou();

    public Action Instantaneo()
    {
        var c = (_sobrescrever, _caa, _fck, _fckj, _fckCp, _vao, _uso);
        var cargas = (_parede, _hPar, _laje, _modelo, _vaoLaje, _rev, _acd, _capa);
        var pts = Pontuais.Select(p => (p.X, p.G1, p.G2, p.Q)).ToList();
        return () =>
        {
            for (int i = 0; i < pts.Count; i++) (Pontuais[i].X, Pontuais[i].G1, Pontuais[i].G2, Pontuais[i].Q) = pts[i];
            (_sobrescrever, _caa, _fck, _fckj, _fckCp, _vao, _uso) = c;
            (_parede, _hPar, _laje, _modelo, _vaoLaje, _rev, _acd, _capa) = cargas;
            Avisar(string.Empty);
            Alterou();
        };
    }

    public void Alterou()
    {
        Avisar(nameof(Erros)); Avisar(nameof(TemErros)); Avisar(nameof(Desenho));
        Alterada?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? Alterada;
    public object? Desenho => null;

    public EntradasMarcaR Entradas() => new()
    {
        Marca = Rotulo, SobrescreverObra = SobrescreverObra, Caa = Caa, Fck = Num.Ler(Fck), Fckj = Num.Ler(Fckj), FckCp = Num.Ler(FckCp),
        VaoCm = Num.TryLer(VaoCm, out var v) ? v : 0, Uso = Uso,
        ParedeLigada = ParedeLigada, HPar = Num.LerOuZero(HPar),
        LajeLigada = LajeLigada, Laje = Laje, VaoLajeCm = Num.LerOuZero(VaoLajeCm), Rev = Num.LerOuZero(Rev), Acd = Num.LerOuZero(Acd),
        Capa = Num.LerOuZero(Capa),
        Pontuais = Pontuais.Select(p => p.Carga()).Select(c => new CargaPontualR { X = c.X, G1 = c.G1, G2 = c.G2, Q = c.Q }).ToArray(),
    };

    public IReadOnlyList<string> Erros
    {
        get
        {
            if (!Editavel) return new[] { ResumoResultadoR.MotivoNaoPronto(Grupo) ?? "seção incompleta" };
            var e = new List<string>();
            void N1(string nome, string txt, bool opcional = false)
            {
                if (opcional && string.IsNullOrWhiteSpace(txt)) return;
                if (!Num.TryLer(txt, out _)) e.Add($"{nome}: número inválido \"{txt}\"");
            }
            if (SobrescreverObra) { N1("fck", Fck); N1("fckj", Fckj); N1("fck capa", FckCp); }
            if (!string.IsNullOrWhiteSpace(VaoCm)) N1("vão", VaoCm);
            if (ParedeLigada) N1("altura da parede", HPar, true);
            if (LajeLigada) { N1("vão da laje", VaoLajeCm); N1("rev", Rev); N1("acd", Acd); N1("capa", Capa); }
            foreach (var p in Pontuais)
            { N1($"{p.Nome} x", p.X, true); N1($"{p.Nome} G1", p.G1, true); N1($"{p.Nome} G2", p.G2, true); N1($"{p.Nome} Q", p.Q, true); }
            if (e.Count > 0) return e;
            return EditorEntradasR.Validar(_dono.Obra(), Entradas());
        }
    }

    public bool TemErros => Erros.Count > 0;

    public GrupoVigaR GrupoAplicado() => Editavel && !TemErros ? EditorEntradasR.Aplicar(Grupo, _dono.Obra(), Entradas()) : Grupo;

    public double VaoDesenhoM => Num.TryLer(VaoCm, out var v) && v > 0 ? v / 100 : (Grupo.VaoCm ?? 0) / 100;
}

/// <summary>Configuração do otimizador da R (tetos da tipologia "R" + MRU/Ø + seção mínima).</summary>
public sealed class VmConfigR : Observavel
{
    private static readonly ConfigOtimizadorR Padrao = new();
    private readonly PadroesProjeto _padroes;
    private string _mru = Num.Txt(Padrao.MruMsdMin), _bwMin = Num.Txt(Padrao.BwMin), _hMin = Num.Txt(Padrao.HMin), _mensagem = "";

    public VmConfigR(PadroesProjeto padroes, ObservableCollection<VmLimite>? limitesCompartilhados = null)
    {
        _padroes = padroes;
        if (limitesCompartilhados is not null)
            Limites = limitesCompartilhados;
        else
            foreach (var (cod, nome) in LimitesTaxas.Tipologias)
            {
                var v = new VmLimite { Codigo = cod, Nome = nome, EmUso = true };
                v.Carregar(padroes.Limites(cod));
                Limites.Add(v);
            }
        foreach (var v in Limites) v.PropertyChanged += (_, _) => Alterada?.Invoke(this, EventArgs.Empty);
        PropertyChanged += (_, e) => { if (e.PropertyName != nameof(Mensagem)) Alterada?.Invoke(this, EventArgs.Empty); };
        SalvarCmd = new Comando(Salvar);
        RestaurarCmd = new Comando(Restaurar);
    }

    public event EventHandler? Alterada;
    public ObservableCollection<VmLimite> Limites { get; } = new();
    public Comando SalvarCmd { get; }
    public Comando RestaurarCmd { get; }
    public string Mensagem { get => _mensagem; private set => Definir(ref _mensagem, value); }
    public string MruMsdMin { get => _mru; set => Definir(ref _mru, value); }
    public string BwMin { get => _bwMin; set => Definir(ref _bwMin, value); }
    public string HMin { get => _hMin; set => Definir(ref _hMin, value); }
    public ObservableCollection<VmConfig.OpcaoPhi> Phis { get; } = new(Padrao.PhiBarraInf.Select(p => new VmConfig.OpcaoPhi { Phi = p }));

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
            Revit.Leitura.LeitorVigas.SalvarLimitesUsuario(d);
            Mensagem = $"salvo em {Revit.Leitura.LeitorVigas.ArquivoLimitesUsuario}";
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            Mensagem = $"não foi possível salvar: {ex.Message}";
        }
    }

    private void Restaurar()
    {
        foreach (var v in Limites)
            v.Carregar(_padroes.LimitesTaxasObra.TryGetValue(v.Codigo, out var l) ? l : LimitesTaxa.Padrao);
        Mensagem = "padrão da obra restaurado (clique Salvar para mantê-lo nas próximas vezes)";
    }

    public (ConfigOtimizadorR? Cfg, string Erro) Montar()
    {
        if (!Num.TryLer(MruMsdMin, out var mru) || mru <= 0) return (null, "Configuração: MRU/Msd mín. inválido");
        if (!Num.TryLer(BwMin, out var bw) || bw < 20 || bw > 50 || bw % 5 != 0) return (null, "Configuração: bw mín. da R entre 20 e 50, de 5 em 5");
        if (!Num.TryLer(HMin, out var h) || h < 30 || h > 120 || h % 5 != 0) return (null, "Configuração: h mín. da R entre 30 e 120, de 5 em 5");
        var phis = Phis.Where(p => p.Selecionado).Select(p => p.Phi).ToArray();
        if (phis.Length == 0) return (null, "Configuração: escolha ao menos um Ø de barra");
        var (lim, erroLim) = Limites.First(v => v.Codigo == "R").Ler();
        if (lim is null) return (null, $"Configuração: {erroLim}");
        return (DimensionadorGrupoR.ComLimites(Padrao with { MruMsdMin = mru, BwMin = bw, HMin = h, PhiBarraInf = phis }, lim), "");
    }
}

/// <summary>View-model da aba de entradas da R.</summary>
public sealed class VmEntradasR : Observavel
{
    private string _caa, _fck, _fckj, _fckCp;
    private VmMarcaR? _selecionada;

    public PadroesProjeto Obra0 { get; }
    public VmConfigR Config { get; }
    public ObservableCollection<VmMarcaR> Marcas { get; } = new();
    public IReadOnlyList<string> Caas => EditorEntradasR.Caas;
    public IReadOnlyList<string> Usos => EditorEntradasR.Usos;
    public IReadOnlyList<string> ModelosLaje => EditorEntradasR.ModelosLaje;
    public string Origem { get; }

    public VmEntradasR(IEnumerable<GrupoVigaR> grupos, PadroesProjeto obra, string origem = "",
                       ObservableCollection<VmLimite>? limitesCompartilhados = null)
    {
        Obra0 = obra;
        Origem = origem;
        Config = new VmConfigR(obra, limitesCompartilhados);
        var o = EntradasObra.De(obra.Base);
        _caa = o.Caa; _fck = Num.Txt(o.Fck); _fckj = Num.Txt(o.Fckj); _fckCp = Num.Txt(o.FckCp);
        foreach (var g in grupos) Marcas.Add(new VmMarcaR(this, g));
        foreach (var m in Marcas) m.Alterada += (_, _) => Avisar(nameof(Resumo));
        _selecionada = Marcas.FirstOrDefault();
    }

    public string Caa { get => _caa; set { if (Definir(ref _caa, value)) ObraMudou(); } }
    public string Fck { get => _fck; set { if (Definir(ref _fck, value)) ObraMudou(); } }
    public string Fckj { get => _fckj; set { if (Definir(ref _fckj, value)) ObraMudou(); } }
    public string FckCp { get => _fckCp; set { if (Definir(ref _fckCp, value)) ObraMudou(); } }
    public VmMarcaR? Selecionada { get => _selecionada; set => Definir(ref _selecionada, value); }

    private void ObraMudou()
    {
        foreach (var m in Marcas) m.Alterou();
        Avisar(nameof(ErrosObra)); Avisar(nameof(Resumo));
    }

    public EntradasObra Obra() => new() { Caa = Caa, Fck = Num.Ler(Fck), Fckj = Num.Ler(Fckj), FckCp = Num.Ler(FckCp) };

    public string ErrosObra =>
        new[] { ("fck", Fck), ("fckj", Fckj), ("fck capa", FckCp) }.Where(t => !Num.TryLer(t.Item2, out _))
            .Select(t => $"{t.Item1} da obra inválido").FirstOrDefault() ?? "";

    public string Resumo
    {
        get
        {
            int ok = Marcas.Count(m => m.Editavel && !m.TemErros);
            int err = Marcas.Count - ok;
            return $"{Marcas.Count} marca(s) R: {ok} pronta(s)" + (err > 0 ? $", {err} com pendência (não serão dimensionadas)" : "");
        }
    }

    public Action Instantaneo()
    {
        var (caa, fck, fckj, fckCp) = (Caa, Fck, Fckj, FckCp);
        var marcas = Marcas.Select(m => m.Instantaneo()).ToList();
        return () =>
        {
            (_caa, _fck, _fckj, _fckCp) = (caa, fck, fckj, fckCp);
            foreach (var d in marcas) d();
            Avisar(string.Empty);
            ObraMudou();
        };
    }
}
