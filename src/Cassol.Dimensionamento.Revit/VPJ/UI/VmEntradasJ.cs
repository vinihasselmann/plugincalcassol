using System.Collections.ObjectModel;
using System.ComponentModel;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPJ;
using Cassol.Dimensionamento.Core.Vigas.VPJ.Leitura;
using Cassol.Dimensionamento.Revit.UI;

namespace Cassol.Dimensionamento.Revit.VPJ.UI;

/// <summary>
/// Entradas de uma Marca de tipo da calha J na janela (CL5). Canal vem do modelo e é editável (RCL5); parede desligada por padrão
/// (QC6). J1 (2026-12-09): lajes dos dois lados (só carga; "0" = sem laje), capa das lajes e SC-G1/SC-G2/SC-Q (pré-preenchidas
/// pela reação das terças W detectadas, editáveis).
/// </summary>
public sealed class VmMarcaJ : Observavel
{
    private readonly VmEntradasJ _dono;
    private bool _sobrescrever, _parede;
    private string _caa = "II", _fck = "", _fckj = "", _fckCp = "", _vao = "", _uso = "comercial", _hPar = "",
                   _topo = "", _fundo = "", _prof = "", _meio = "", _borda = "",
                   _lajeE = "0", _vaoE = "", _revE = "", _acdE = "", _lajeD = "0", _vaoD = "", _revD = "", _acdD = "",
                   _capaLaje = "", _scG1 = "", _scG2 = "", _scQ = "";

    public GrupoVigaJ Grupo { get; }
    public ObservableCollection<VmPontual> Pontuais { get; } = new();

    public VmMarcaJ(VmEntradasJ dono, GrupoVigaJ grupo)
    {
        _dono = dono;
        Grupo = grupo;
        Carregar(EditorEntradasJ.Inicial(grupo, dono.Obra(), dono.Obra0));
    }

    public bool Editavel => Grupo.EntradaBase is not null;
    /// <summary>Canal editável na J e na U (2026-12-09: o canal da J/U varia; na U, degrau → trapézio equivalente no cálculo).</summary>
    public bool CanalEditavel => Editavel;
    public bool EhU => Grupo.EhU;
    public System.Windows.Visibility VisU => Grupo.EhU ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
    public string TituloCanal => Grupo.EhU
        ? "Canal da viga U em degrau (cm) — editar cria tipo novo; no cálculo vira trapézio equivalente de mesma área e profundidade"
        : "Canal da calha (cm) — editar cria tipo novo (a altura do fundo acompanha a profundidade)";
    public string CanalEquivalenteTexto
    {
        get
        {
            if (!Grupo.EhU) return "";
            double t = Num.LerOuZero(CanalTopo), m = Num.LerOuZero(CanalMeio), f = Num.LerOuZero(CanalFundo), p = Num.LerOuZero(CanalProf), b = Num.LerOuZero(CanalProfBorda);
            if (t <= 0 || m <= 0 || f <= 0 || p <= 0 || b <= 0 || b >= p) return "trapézio equivalente: —";
            var (fe, area) = PadroesVPJ.CanalEquivalenteU(t, m, f, p, b);
            return $"trapézio equivalente: topo {Num.Txt(t)} / fundo {Num.Txt(Math.Round(fe, 2))} cm (área {Num.Txt(Math.Round(area, 1))} cm²)";
        }
    }
    public string Rotulo => Grupo.Rotulo;
    public int NPecas => Grupo.Instancias.Count;
    public string Tipo => Grupo.Secao?.NomeTipo ?? "";
    public double? Bw => Grupo.Secao?.Bw;
    public double? HMenor => Grupo.Secao?.HMenor;
    public double? HMaior => Grupo.Secao?.HMaior;
    public string SecaoTexto => Grupo.Secao is not { } s ? "—"
        : $"{Tipo}   bw {T(s.Bw)} × lado menor {T(s.HMenor)} / lado maior {T(s.HMaior)} cm · canal topo {T(s.CanalTopo)}, fundo {T(s.CanalFundo)}, " +
          $"profundidade {T(s.CanalProf)} cm (altura do fundo {T(s.AlturaFundo)})";
    public string Comprimentos => Grupo.Histograma.Count == 0 ? "sem PEÇA-Comprimento"
        : string.Join("; ", Grupo.Histograma.Select(t => $"{t.N}× {Num.Txt(t.Cm)}")) + " cm";
    public string VaoModelo => Grupo.VaoCm is double v ? $"{Num.Txt(v)} cm (moda por faixas de 10 cm)" : "—";
    public string CoberturaModelo => Grupo.Cobertura is { } c
        ? $"{c.NTercas} terça(s) W {c.Telha} apoiada(s) · {c.Lados} lado(s) · vão da terça {Num.Txt(c.VaoTercaCm)} cm" +
          (c.LarguraWm is double lw ? $" · largura {Num.Txt(lw)} m" : "") + (c.EspacamentoM is double es ? $" · espaçamento {Num.Txt(es)} m" : "")
        : "nenhuma terça W apoiada detectada no modelo — se houver cobertura, informe SC-G1/SC-G2/SC-Q abaixo";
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
    public string CanalTopo { get => _topo; set { if (Definir(ref _topo, value)) Alterou(); } }
    public string CanalFundo { get => _fundo; set { if (Definir(ref _fundo, value)) Alterou(); } }
    public string CanalProf { get => _prof; set { if (Definir(ref _prof, value)) Alterou(); } }
    /// <summary>Viga U: largura do meio e profundidade da borda do degrau.</summary>
    public string CanalMeio { get => _meio; set { if (Definir(ref _meio, value)) Alterou(); } }
    public string CanalProfBorda { get => _borda; set { if (Definir(ref _borda, value)) Alterou(); } }
    /// <summary>"0" = sem laje: ao escolher, zera vão/revestimento/acidental do lado (editáveis depois) — como na T/I.</summary>
    public string LajeE { get => _lajeE; set { if (Definir(ref _lajeE, value)) { if (value == EditorEntradasJ.SemLaje) { VaoLajeECm = "0"; RevE = "0"; AcdE = "0"; } Alterou(); } } }
    public string VaoLajeECm { get => _vaoE; set { if (Definir(ref _vaoE, value)) Alterou(); } }
    public string RevE { get => _revE; set { if (Definir(ref _revE, value)) Alterou(); } }
    public string AcdE { get => _acdE; set { if (Definir(ref _acdE, value)) Alterou(); } }
    public string LajeD { get => _lajeD; set { if (Definir(ref _lajeD, value)) { if (value == EditorEntradasJ.SemLaje) { VaoLajeDCm = "0"; RevD = "0"; AcdD = "0"; } Alterou(); } } }
    public string VaoLajeDCm { get => _vaoD; set { if (Definir(ref _vaoD, value)) Alterou(); } }
    public string RevD { get => _revD; set { if (Definir(ref _revD, value)) Alterou(); } }
    public string AcdD { get => _acdD; set { if (Definir(ref _acdD, value)) Alterou(); } }
    public string CapaLaje { get => _capaLaje; set { if (Definir(ref _capaLaje, value)) Alterou(); } }
    public string ScG1 { get => _scG1; set { if (Definir(ref _scG1, value)) Alterou(); } }
    public string ScG2 { get => _scG2; set { if (Definir(ref _scG2, value)) Alterou(); } }
    public string ScQ { get => _scQ; set { if (Definir(ref _scQ, value)) Alterou(); } }
    public bool ParedeLigada { get => _parede; set { if (Definir(ref _parede, value)) Alterou(); } }
    public string HPar { get => _hPar; set { if (Definir(ref _hPar, value)) Alterou(); } }

    public void Carregar(EntradasMarcaJ m)
    {
        foreach (var p in Pontuais) p.PropertyChanged -= Filho;
        Pontuais.Clear();
        _sobrescrever = m.SobrescreverObra;
        _caa = m.Caa; _fck = Num.Txt(m.Fck); _fckj = Num.Txt(m.Fckj); _fckCp = Num.Txt(m.FckCp);
        _vao = m.VaoCm > 0 ? Num.Txt(m.VaoCm) : ""; _uso = m.Uso;
        _topo = Num.Txt(m.CanalTopo); _fundo = Num.Txt(m.CanalFundo); _prof = Num.Txt(m.CanalProf);
        _meio = Num.Txt(m.CanalMeio); _borda = Num.Txt(m.CanalProfBorda);
        _lajeE = m.LajeE; _vaoE = Num.Txt(m.VaoLajeECm); _revE = Num.Txt(m.RevE); _acdE = Num.Txt(m.AcdE);
        _lajeD = m.LajeD; _vaoD = Num.Txt(m.VaoLajeDCm); _revD = Num.Txt(m.RevD); _acdD = Num.Txt(m.AcdD);
        _capaLaje = Num.Txt(m.CapaLaje); _scG1 = Num.Txt(m.ScG1); _scG2 = Num.Txt(m.ScG2); _scQ = Num.Txt(m.ScQ);
        _parede = m.ParedeLigada; _hPar = m.HPar > 0 ? Num.Txt(m.HPar) : "";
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
        var canal = (_topo, _fundo, _prof, _meio, _borda);
        var lajes = (_lajeE, _vaoE, _revE, _acdE, _lajeD, _vaoD, _revD, _acdD);
        var cargas = (_capaLaje, _scG1, _scG2, _scQ, _parede, _hPar);
        var pts = Pontuais.Select(p => (p.X, p.G1, p.G2, p.Q)).ToList();
        return () =>
        {
            for (int i = 0; i < pts.Count; i++) (Pontuais[i].X, Pontuais[i].G1, Pontuais[i].G2, Pontuais[i].Q) = pts[i];
            (_sobrescrever, _caa, _fck, _fckj, _fckCp, _vao, _uso) = c;
            (_topo, _fundo, _prof, _meio, _borda) = canal;
            (_lajeE, _vaoE, _revE, _acdE, _lajeD, _vaoD, _revD, _acdD) = lajes;
            (_capaLaje, _scG1, _scG2, _scQ, _parede, _hPar) = cargas;
            Avisar(string.Empty);
            Alterou();
        };
    }

    public void Alterou()
    {
        Avisar(nameof(Erros)); Avisar(nameof(TemErros)); Avisar(nameof(CanalEquivalenteTexto));
        Alterada?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? Alterada;

    public EntradasMarcaJ Entradas() => new()
    {
        Marca = Rotulo, SobrescreverObra = SobrescreverObra, Caa = Caa, Fck = Num.Ler(Fck), Fckj = Num.Ler(Fckj), FckCp = Num.Ler(FckCp),
        VaoCm = Num.TryLer(VaoCm, out var v) ? v : 0, Uso = Uso,
        CanalTopo = Num.LerOuZero(CanalTopo), CanalFundo = Num.LerOuZero(CanalFundo), CanalProf = Num.LerOuZero(CanalProf),
        CanalMeio = Num.LerOuZero(CanalMeio), CanalProfBorda = Num.LerOuZero(CanalProfBorda),
        LajeE = LajeE, VaoLajeECm = Num.LerOuZero(VaoLajeECm), RevE = Num.LerOuZero(RevE), AcdE = Num.LerOuZero(AcdE),
        LajeD = LajeD, VaoLajeDCm = Num.LerOuZero(VaoLajeDCm), RevD = Num.LerOuZero(RevD), AcdD = Num.LerOuZero(AcdD),
        CapaLaje = Num.LerOuZero(CapaLaje), ScG1 = Num.LerOuZero(ScG1), ScG2 = Num.LerOuZero(ScG2), ScQ = Num.LerOuZero(ScQ),
        ParedeLigada = ParedeLigada, HPar = Num.LerOuZero(HPar),
        Pontuais = Pontuais.Select(p => p.Carga()).Select(c => new CargaPontualJ { X = c.X, G1 = c.G1, G2 = c.G2, Q = c.Q }).ToArray(),
    };

    public IReadOnlyList<string> Erros
    {
        get
        {
            if (!Editavel) return new[] { ResumoResultadoJ.MotivoNaoPronto(Grupo) ?? "seção incompleta" };
            var e = new List<string>();
            void N1(string nome, string txt, bool opcional = false)
            {
                if (opcional && string.IsNullOrWhiteSpace(txt)) return;
                if (!Num.TryLer(txt, out _)) e.Add($"{nome}: número inválido \"{txt}\"");
            }
            if (SobrescreverObra) { N1("fck", Fck); N1("fckj", Fckj); N1("fck capa", FckCp); }
            if (!string.IsNullOrWhiteSpace(VaoCm)) N1("vão", VaoCm);
            N1("largura do topo do canal", CanalTopo); N1("largura do fundo do canal", CanalFundo); N1("profundidade do canal", CanalProf);
            if (Grupo.EhU) { N1("largura do meio do canal", CanalMeio); N1("profundidade da borda", CanalProfBorda); }
            N1("vão da laje esq.", VaoLajeECm, true); N1("revest. esq.", RevE, true); N1("acidental esq.", AcdE, true);
            N1("vão da laje dir.", VaoLajeDCm, true); N1("revest. dir.", RevD, true); N1("acidental dir.", AcdD, true);
            N1("capa das lajes", CapaLaje, true); N1("SC-G1", ScG1, true); N1("SC-G2", ScG2, true); N1("SC-Q", ScQ, true);
            if (ParedeLigada) N1("altura da parede", HPar, true);
            foreach (var p in Pontuais)
            { N1($"{p.Nome} x", p.X, true); N1($"{p.Nome} G1", p.G1, true); N1($"{p.Nome} G2", p.G2, true); N1($"{p.Nome} Q", p.Q, true); }
            if (e.Count > 0) return e;
            return EditorEntradasJ.Validar(_dono.Obra(), Entradas(), Grupo);
        }
    }

    public bool TemErros => Erros.Count > 0;

    public GrupoVigaJ GrupoAplicado() => Editavel && !TemErros ? EditorEntradasJ.Aplicar(Grupo, _dono.Obra(), Entradas()) : Grupo;
}

/// <summary>Configuração do otimizador da J (tetos da tipologia "J" + MRU/Ø + geometria mínima QC14).</summary>
public sealed class VmConfigJ : Observavel
{
    private static readonly ConfigOtimizadorJ Padrao = new();
    private readonly PadroesProjeto _padroes;
    private string _mru = Num.Txt(Padrao.MruMsdMin), _parede = Num.Txt(Padrao.ParedeMin), _hinf = Num.Txt(Padrao.HinfMin), _mensagem = "";

    public VmConfigJ(PadroesProjeto padroes, ObservableCollection<VmLimite>? limitesCompartilhados = null)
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
        // a J não está na lista fixa de tipologias (LimitesTaxas é travado pela regra da L): linha própria, padrão = L (RCL7)
        if (!Limites.Any(v => v.Codigo == "J"))
        {
            var j = new VmLimite { Codigo = "J", Nome = "Viga calha J (VP-J)", EmUso = true };
            j.Carregar(padroes.Limites("J"));
            Limites.Add(j);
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
    public string ParedeMin { get => _parede; set => Definir(ref _parede, value); }
    public string HinfMin { get => _hinf; set => Definir(ref _hinf, value); }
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

    public (ConfigOtimizadorJ? Cfg, string Erro) Montar()
    {
        if (!Num.TryLer(MruMsdMin, out var mru) || mru <= 0) return (null, "Configuração: MRU/Msd mín. inválido");
        if (!Num.TryLer(ParedeMin, out var par) || par <= 0) return (null, "Configuração: parede mínima da calha inválida");
        if (!Num.TryLer(HinfMin, out var hinf) || hinf <= 0) return (null, "Configuração: maciço mínimo da calha inválido");
        var phis = Phis.Where(p => p.Selecionado).Select(p => p.Phi).ToArray();
        if (phis.Length == 0) return (null, "Configuração: escolha ao menos um Ø de barra");
        var (lim, erroLim) = Limites.First(v => v.Codigo == "J").Ler();
        if (lim is null) return (null, $"Configuração: {erroLim}");
        return (DimensionadorGrupoJ.ComLimites(Padrao with { MruMsdMin = mru, ParedeMin = par, HinfMin = hinf, PhiBarraInf = phis }, lim), "");
    }
}

/// <summary>View-model da aba de entradas da J.</summary>
public sealed class VmEntradasJ : Observavel
{
    private string _caa, _fck, _fckj, _fckCp;
    private VmMarcaJ? _selecionada;

    public PadroesProjeto Obra0 { get; }
    public VmConfigJ Config { get; }
    public ObservableCollection<VmMarcaJ> Marcas { get; } = new();
    public IReadOnlyList<string> Caas => EditorEntradasJ.Caas;
    public IReadOnlyList<string> Usos => EditorEntradasJ.Usos;
    public IReadOnlyList<string> ModelosLaje => EditorEntradasJ.ModelosLaje;
    public string Origem { get; }

    public VmEntradasJ(IEnumerable<GrupoVigaJ> grupos, PadroesProjeto obra, string origem = "",
                       ObservableCollection<VmLimite>? limitesCompartilhados = null)
    {
        Obra0 = obra;
        Origem = origem;
        Config = new VmConfigJ(obra, limitesCompartilhados);
        var o = EntradasObra.De(obra.Base);
        _caa = o.Caa; _fck = Num.Txt(o.Fck); _fckj = Num.Txt(o.Fckj); _fckCp = Num.Txt(o.FckCp);
        foreach (var g in grupos) Marcas.Add(new VmMarcaJ(this, g));
        foreach (var m in Marcas) m.Alterada += (_, _) => Avisar(nameof(Resumo));
        _selecionada = Marcas.FirstOrDefault();
    }

    public string Caa { get => _caa; set { if (Definir(ref _caa, value)) ObraMudou(); } }
    public string Fck { get => _fck; set { if (Definir(ref _fck, value)) ObraMudou(); } }
    public string Fckj { get => _fckj; set { if (Definir(ref _fckj, value)) ObraMudou(); } }
    public string FckCp { get => _fckCp; set { if (Definir(ref _fckCp, value)) ObraMudou(); } }
    public VmMarcaJ? Selecionada { get => _selecionada; set => Definir(ref _selecionada, value); }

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
            return $"{Marcas.Count} marca(s) J: {ok} pronta(s)" + (err > 0 ? $", {err} com pendência (não serão dimensionadas)" : "");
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
