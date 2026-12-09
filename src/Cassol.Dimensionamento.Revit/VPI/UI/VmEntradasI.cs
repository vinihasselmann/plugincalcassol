using System.Collections.ObjectModel;
using System.ComponentModel;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPI;
using Cassol.Dimensionamento.Core.Vigas.VPI.Leitura;
using Cassol.Dimensionamento.Revit.UI;

namespace Cassol.Dimensionamento.Revit.VPI.UI;

/// <summary>Um lado do par de lajes, editável (modelo só no lado informado à mão).</summary>
public sealed class VmLadoI : Observavel
{
    private string _modelo = "", _vao = "", _rev = "", _acd = "";
    public EntradasLadoI Original { get; init; } = new();
    public string Lado { get; init; } = "";
    public string Rotulo => Original.Rotulo;
    public bool Manual => Original.Manual;
    public string Situacao => Modelo == EditorEntradasI.SemLaje ? "sem laje" : Manual ? "informar (peça de borda)" : "do modelo";
    /// <summary>"0" = sem laje (SL5): ao escolher, zera vão/revestimento/acidental do lado (editáveis depois).</summary>
    public string Modelo
    {
        get => _modelo;
        set
        {
            if (!Definir(ref _modelo, value)) return;
            if (value == EditorEntradasI.SemLaje) { VaoLajeCm = "0"; Rev = "0"; Acd = "0"; }
            Avisar(nameof(Situacao));
        }
    }
    public string VaoLajeCm { get => _vao; set => Definir(ref _vao, value); }
    public string Rev { get => _rev; set => Definir(ref _rev, value); }
    public string Acd { get => _acd; set => Definir(ref _acd, value); }

    public static VmLadoI De(string lado, EntradasLadoI l) => new()
    {
        Lado = lado, Original = l, Modelo = l.Modelo, VaoLajeCm = Num.Txt(l.VaoLajeCm), Rev = Num.Txt(l.Rev), Acd = Num.Txt(l.Acd),
    };

    public EntradasLadoI Entradas() => Original with { Modelo = Modelo, VaoLajeCm = Num.Ler(VaoLajeCm), Rev = Num.Ler(Rev), Acd = Num.Ler(Acd) };
}

/// <summary>Um par de lajes (cenário) da marca.</summary>
public sealed class VmParI : Observavel
{
    private string _capa = "", _uso = "comercial";
    public EntradasParI Original { get; init; } = new();
    public string Rotulo => Original.Rotulo;
    public int NPecas => Original.NPecas;
    public VmLadoI Esq { get; init; } = new();
    public VmLadoI Dir { get; init; } = new();
    public IEnumerable<VmLadoI> Lados => new[] { Esq, Dir };
    public bool TemManual => Esq.Manual || Dir.Manual;
    public string Capa { get => _capa; set => Definir(ref _capa, value); }
    public string Uso { get => _uso; set => Definir(ref _uso, value); }
    public Comando CopiarCmd { get; }

    public Comando SemLajeCmd { get; }

    public VmParI()
    {
        CopiarCmd = new Comando(Copiar, () => TemManual);
        SemLajeCmd = new Comando(SemLaje, () => TemManual);
    }

    /// <summary>SL-b: os dois lados "0" → capa 0 (editável). Ligado depois de montar (De).</summary>
    private void LadoMudou(object? s, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(VmLadoI.Modelo) && Esq.Modelo == EditorEntradasI.SemLaje && Dir.Modelo == EditorEntradasI.SemLaje)
            Capa = "0";
    }

    /// <summary>Botão "Sem laje" (SL5): lados informados à mão viram "0" (vão/rev./acd 0; com os dois "0", capa 0).</summary>
    private void SemLaje()
    {
        foreach (var l in Lados) if (l.Manual) l.Modelo = EditorEntradasI.SemLaje;
    }

    public static VmParI De(EntradasParI p)
    {
        var v = new VmParI
        {
            Original = p, Esq = VmLadoI.De("esquerda", p.Esq), Dir = VmLadoI.De("direita", p.Dir), Capa = Num.Txt(p.Capa), Uso = p.Uso,
        };
        v.Esq.PropertyChanged += v.LadoMudou; v.Dir.PropertyChanged += v.LadoMudou;
        return v;
    }

    private void Copiar()
    {
        var (origem, destino) = Dir.Manual && !Esq.Manual ? (Esq, Dir) : Esq.Manual && !Dir.Manual ? (Dir, Esq) : (null, null);
        if (origem is null || destino is null) return;
        destino.Modelo = origem.Modelo; destino.VaoLajeCm = origem.VaoLajeCm; destino.Rev = origem.Rev; destino.Acd = origem.Acd;
    }

    public EntradasParI Entradas() => Original with { Capa = Num.Ler(Capa), Uso = Uso, Esq = Esq.Entradas(), Dir = Dir.Entradas() };
}

/// <summary>Entradas de uma Marca de tipo da I na janela (como a T + cargas extras SC-G1/SC-G2/SC-Q).</summary>
public sealed class VmMarcaI : Observavel
{
    private readonly VmEntradasI _dono;
    private bool _sobrescrever;
    private string _caa = "II", _fck = "", _fckj = "", _fckCp = "", _vao = "", _hPar = "", _engE = "", _engD = "",
                   _scG1 = "", _scG2 = "", _scQ = "", _bCapa = "";

    public GrupoVigaI Grupo { get; }
    public ObservableCollection<VmParI> Pares { get; } = new();
    /// <summary>Até 2 cargas pontuais (M2 — extensão). Reaproveita a linha editável da L (VmPontual) só na tela.</summary>
    public ObservableCollection<VmPontual> Pontuais { get; } = new();

    public VmMarcaI(VmEntradasI dono, GrupoVigaI grupo)
    {
        _dono = dono;
        Grupo = grupo;
        Carregar(EditorEntradasI.Inicial(grupo, dono.Obra(), dono.Obra0));
    }

    public bool Editavel => Grupo.EntradaBase is not null && Grupo.Bloqueio is null;
    public string Rotulo => Grupo.Rotulo;
    public int NPecas => Grupo.Instancias.Count;
    public string Tipo => Grupo.Secao?.NomeTipo ?? "";
    public VigaLidaI? Secao => Grupo.Secao;
    public double? Hp => Grupo.Secao?.Hp;
    /// <summary>Seção do catálogo I com a mesma geometria (ou "fora do catálogo").</summary>
    public string SecaoCatalogo => Grupo.EntradaBase is { } e ? OtimizadorVPI.SecaoDaEntrada(e) is var s && s.Tipo == "catalogo"
        ? $"{s.Nome} ({s.Forma.ToLowerInvariant()})" : "fora do catálogo I" : "—";
    public string SecaoTexto
    {
        get
        {
            var s = Grupo.Secao;
            if (s is null) return "—";
            return $"{Tipo} = {SecaoCatalogo}   h {T(Hp)} cm  ·  mesa inf. {T(s.Bw)} × {T(s.H1)}  ·  mísula {T(s.H2)}  ·  alma {T(s.Ba)} × {T(s.H3)}" +
                   $"  ·  mísula {T(s.H4)}  ·  mesa sup. {T(s.Bs)} × {T(s.H5)} cm" +
                   (s.SolidarizacaoAltura is double so ? $"  ·  solidarização {T(so)} cm" : "");
        }
    }
    public string Comprimentos => Grupo.Histograma.Count == 0 ? "sem PEÇA-Comprimento"
        : string.Join("; ", Grupo.Histograma.Select(t => $"{t.N}× {Num.Txt(t.Cm)}")) + " cm";
    public string VaoModelo => Grupo.VaoCm is double v ? $"{Num.Txt(v)} cm (moda por faixas de 10 cm)" : "—";
    public IReadOnlyList<string> AvisosLeitura => Grupo.Avisos.Concat(Grupo.Cenarios.SelectMany(c => c.Avisos)).Distinct().ToList();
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
    public string HPar { get => _hPar; set { if (Definir(ref _hPar, value)) Alterou(); } }
    public string EngE { get => _engE; set { if (Definir(ref _engE, value)) Alterou(); } }
    public string EngD { get => _engD; set { if (Definir(ref _engD, value)) Alterou(); } }
    public string ScG1 { get => _scG1; set { if (Definir(ref _scG1, value)) Alterou(); } }
    public string ScG2 { get => _scG2; set { if (Definir(ref _scG2, value)) Alterou(); } }
    public string ScQ { get => _scQ; set { if (Definir(ref _scQ, value)) Alterou(); } }
    /// <summary>b.capa (C52, cm) — digitável (M1, 2026-12-03); padrão 40.</summary>
    public string BCapa { get => _bCapa; set { if (Definir(ref _bCapa, value)) Alterou(); } }
    /// <summary>Referência: largura colaborante máxima da planilha (H52 = bf + 20·trecho de M+), com as entradas atuais.</summary>
    public string BCapaReferencia
    {
        get
        {
            try
            {
                var c = GrupoAplicado().Cenarios.FirstOrDefault(x => !x.Incompleto);
                if (c is null || TemErros) return "";
                return $"máx. da norma (H52) ≈ {Num.Txt(MotorVPI.Calcular(c.Entrada).BCapaMax)} cm";
            }
            catch (Exception) { return ""; }
        }
    }

    public void Carregar(EntradasMarcaI m)
    {
        foreach (var p in Pares) Desligar(p);
        Pares.Clear();
        foreach (var p in Pontuais) p.PropertyChanged -= Filho;
        Pontuais.Clear();
        _sobrescrever = m.SobrescreverObra;
        _caa = m.Caa; _fck = Num.Txt(m.Fck); _fckj = Num.Txt(m.Fckj); _fckCp = Num.Txt(m.FckCp);
        _vao = m.VaoCm > 0 ? Num.Txt(m.VaoCm) : ""; _hPar = Num.Txt(m.HPar); _engE = Num.Txt(m.EngE); _engD = Num.Txt(m.EngD);
        _scG1 = Num.Txt(m.ScG1); _scG2 = Num.Txt(m.ScG2); _scQ = Num.Txt(m.ScQ); _bCapa = Num.Txt(m.BCapa);
        foreach (var p in m.Pares) { var v = VmParI.De(p); Ligar(v); Pares.Add(v); }
        for (int i = 0; i < m.Pontuais.Length; i++)
        {
            var c = m.Pontuais[i];
            var v = VmPontual.De($"P{i + 1}", new Core.Vigas.VPL.CargaPontual { X = c.X, G1 = c.G1, G2 = c.G2, Q = c.Q });
            v.PropertyChanged += Filho;
            Pontuais.Add(v);
        }
        Avisar(string.Empty);
    }

    private void Ligar(VmParI p) { p.PropertyChanged += Filho; p.Esq.PropertyChanged += Filho; p.Dir.PropertyChanged += Filho; }
    private void Desligar(VmParI p) { p.PropertyChanged -= Filho; p.Esq.PropertyChanged -= Filho; p.Dir.PropertyChanged -= Filho; }
    private void Filho(object? s, PropertyChangedEventArgs e) => Alterou();

    public Action Instantaneo()
    {
        var c = (_sobrescrever, _caa, _fck, _fckj, _fckCp, _vao, _hPar, _engE, _engD);
        var sc = (_scG1, _scG2, _scQ, _bCapa);
        var ps = Pares.Select(p => (p.Capa, p.Uso, p.Esq.Modelo, p.Esq.VaoLajeCm, p.Esq.Rev, p.Esq.Acd,
                                    p.Dir.Modelo, p.Dir.VaoLajeCm, p.Dir.Rev, p.Dir.Acd)).ToList();
        var pts = Pontuais.Select(p => (p.X, p.G1, p.G2, p.Q)).ToList();
        return () =>
        {
            for (int i = 0; i < pts.Count; i++) (Pontuais[i].X, Pontuais[i].G1, Pontuais[i].G2, Pontuais[i].Q) = pts[i];
            (_sobrescrever, _caa, _fck, _fckj, _fckCp, _vao, _hPar, _engE, _engD) = c;
            (_scG1, _scG2, _scQ, _bCapa) = sc;
            for (int i = 0; i < ps.Count; i++)
            {
                var p = Pares[i]; var s = ps[i];
                (p.Capa, p.Uso, p.Esq.Modelo, p.Esq.VaoLajeCm, p.Esq.Rev, p.Esq.Acd) = (s.Item1, s.Item2, s.Item3, s.Item4, s.Item5, s.Item6);
                (p.Dir.Modelo, p.Dir.VaoLajeCm, p.Dir.Rev, p.Dir.Acd) = (s.Item7, s.Item8, s.Item9, s.Item10);
                p.Capa = s.Item1;   // de novo: o "0" nos dois lados (SL-b) não pode sobrescrever a capa restaurada
            }
            Avisar(string.Empty);
            Alterou();
        };
    }

    public void Alterou()
    {
        Avisar(nameof(Erros)); Avisar(nameof(TemErros)); Avisar(nameof(Desenho)); Avisar(nameof(BCapaReferencia));
        Alterada?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? Alterada;
    /// <summary>Só para notificar os desenhos (redesenham a cada PropertyChanged da marca).</summary>
    public object? Desenho => null;

    public EntradasMarcaI Entradas() => new()
    {
        Marca = Rotulo, SobrescreverObra = SobrescreverObra, Caa = Caa, Fck = Num.Ler(Fck), Fckj = Num.Ler(Fckj), FckCp = Num.Ler(FckCp),
        VaoCm = Num.TryLer(VaoCm, out var v) ? v : 0, HPar = Num.LerOuZero(HPar), EngE = Num.LerOuZero(EngE), EngD = Num.LerOuZero(EngD),
        ScG1 = Num.LerOuZero(ScG1), ScG2 = Num.LerOuZero(ScG2), ScQ = Num.LerOuZero(ScQ), BCapa = Num.TryLer(BCapa, out var bc) ? bc : 0,
        Pares = Pares.Select(p => p.Entradas()).ToList(),
        Pontuais = Pontuais.Select(p => p.Carga()).Select(c => new CargaPontualI(c.X, c.G1, c.G2, c.Q)).ToArray(),
    };

    public IReadOnlyList<string> Erros
    {
        get
        {
            if (!Editavel) return new[] { ResumoResultadoI.MotivoNaoPronto(Grupo) ?? "seção incompleta" };
            var e = new List<string>();
            void N1(string nome, string txt, bool opcional = false)
            {
                if (opcional && string.IsNullOrWhiteSpace(txt)) return;
                if (!Num.TryLer(txt, out _)) e.Add($"{nome}: número inválido \"{txt}\"");
            }
            if (SobrescreverObra) { N1("fck", Fck); N1("fckj", Fckj); N1("fck capa", FckCp); }
            if (!string.IsNullOrWhiteSpace(VaoCm)) N1("vão", VaoCm);
            N1("parede", HPar, true); N1("engaste esq.", EngE, true); N1("engaste dir.", EngD, true);
            N1("SC-G1", ScG1, true); N1("SC-G2", ScG2, true); N1("SC-Q", ScQ, true); N1("b.capa", BCapa);
            foreach (var p in Pontuais)
            { N1($"{p.Nome} x", p.X, true); N1($"{p.Nome} G1", p.G1, true); N1($"{p.Nome} G2", p.G2, true); N1($"{p.Nome} Q", p.Q, true); }
            foreach (var p in Pares)
            {
                N1($"{p.Rotulo} capa", p.Capa);
                foreach (var l in p.Lados) { N1($"{p.Rotulo} {l.Lado} vão", l.VaoLajeCm); N1($"{p.Rotulo} {l.Lado} rev", l.Rev); N1($"{p.Rotulo} {l.Lado} acd", l.Acd); }
            }
            if (e.Count > 0) return e;
            return EditorEntradasI.Validar(_dono.Obra(), Entradas());
        }
    }

    public bool TemErros => Erros.Count > 0;

    public GrupoVigaI GrupoAplicado() => Editavel && !TemErros ? EditorEntradasI.Aplicar(Grupo, _dono.Obra(), Entradas()) : Grupo;

    public VmParI? ParDesenho => Pares.FirstOrDefault();
    public double VaoDesenhoM => Num.TryLer(VaoCm, out var v) && v > 0 ? v / 100 : (Grupo.VaoCm ?? 0) / 100;
}

/// <summary>Configuração do otimizador da I (tetos da tipologia "I" + MRU/Ø; faixa −5…+5 da RI2).</summary>
public sealed class VmConfigI : Observavel
{
    private static readonly ConfigOtimizadorI Padrao = new();
    private readonly PadroesProjeto _padroes;
    private readonly PadroesVPI _padroesI;
    private string _fMin = Num.Txt(Padrao.FaixaMin), _fMax = Num.Txt(Padrao.FaixaMax), _mru = Num.Txt(Padrao.MruMsdMin), _mensagem = "";

    /// <param name="limitesCompartilhados">Janela unificada: a MESMA tabela de tetos das abas L/T (a linha "I" é
    /// carregada com os tetos efetivos da I — padroes_vpi.json, CP 50, salvo se o usuário mudou).</param>
    public VmConfigI(PadroesProjeto padroes, PadroesVPI padroesI, ObservableCollection<VmLimite>? limitesCompartilhados = null)
    {
        _padroes = padroes;
        _padroesI = padroesI;
        if (limitesCompartilhados is not null)
            Limites = limitesCompartilhados;
        else
            foreach (var (cod, nome) in LimitesTaxas.Tipologias)
            {
                var v = new VmLimite { Codigo = cod, Nome = nome, EmUso = cod is "L" or "T" or "I" };
                v.Carregar(padroes.Limites(cod));
                Limites.Add(v);
            }
        Limites.FirstOrDefault(v => v.Codigo == "I")?.Carregar(padroesI.LimitesEfetivos(padroes));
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
    public string FaixaMin { get => _fMin; set => Definir(ref _fMin, value); }
    public string FaixaMax { get => _fMax; set => Definir(ref _fMax, value); }
    public string MruMsdMin { get => _mru; set => Definir(ref _mru, value); }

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
            v.Carregar(v.Codigo == "I" ? _padroesI.Limites
                       : _padroes.LimitesTaxasObra.TryGetValue(v.Codigo, out var l) ? l : LimitesTaxa.Padrao);
        Mensagem = "padrão da obra restaurado (I: config/padroes_vpi.json) — clique Salvar para mantê-lo nas próximas vezes";
    }

    public (ConfigOtimizadorI? Cfg, string Erro) Montar()
    {
        if (!Num.TryLer(FaixaMin, out var fmin) || !Num.TryLer(FaixaMax, out var fmax) || fmin > fmax)
            return (null, "Configuração: faixa de σinf (C221) inválida");
        if (!Num.TryLer(MruMsdMin, out var mru) || mru <= 0) return (null, "Configuração: MRU/Msd mín. inválido");
        var phis = Phis.Where(p => p.Selecionado).Select(p => p.Phi).ToArray();
        if (phis.Length == 0) return (null, "Configuração: escolha ao menos um Ø de barra");
        var (lim, erroLim) = Limites.First(v => v.Codigo == "I").Ler();
        if (lim is null) return (null, $"Configuração: {erroLim}");
        return (DimensionadorGrupoI.ComLimites(Padrao with { FaixaMin = fmin, FaixaMax = fmax, MruMsdMin = mru, PhiBarraInf = phis }, lim), "");
    }
}

/// <summary>View-model da aba de entradas da I.</summary>
public sealed class VmEntradasI : Observavel
{
    private string _caa, _fck, _fckj, _fckCp;
    private VmMarcaI? _selecionada;

    public PadroesProjeto Obra0 { get; }
    public VmConfigI Config { get; }
    public ObservableCollection<VmMarcaI> Marcas { get; } = new();
    public IReadOnlyList<string> Caas => EditorEntradasI.Caas;
    public IReadOnlyList<string> Usos => EditorEntradasI.Usos;
    public IReadOnlyList<string> ModelosLaje => EditorEntradasI.ModelosLaje;
    public string Origem { get; }

    public VmEntradasI(IEnumerable<GrupoVigaI> grupos, PadroesProjeto obra, PadroesVPI padroesI, string origem = "",
                       ObservableCollection<VmLimite>? limitesCompartilhados = null)
    {
        Obra0 = obra;
        Origem = origem;
        Config = new VmConfigI(obra, padroesI, limitesCompartilhados);
        var o = EntradasObra.De(obra.Base);
        _caa = o.Caa; _fck = Num.Txt(o.Fck); _fckj = Num.Txt(o.Fckj); _fckCp = Num.Txt(o.FckCp);
        foreach (var g in grupos) Marcas.Add(new VmMarcaI(this, g));
        foreach (var m in Marcas) m.Alterada += (_, _) => Avisar(nameof(Resumo));
        _selecionada = Marcas.FirstOrDefault();
    }

    public string Caa { get => _caa; set { if (Definir(ref _caa, value)) ObraMudou(); } }
    public string Fck { get => _fck; set { if (Definir(ref _fck, value)) ObraMudou(); } }
    public string Fckj { get => _fckj; set { if (Definir(ref _fckj, value)) ObraMudou(); } }
    public string FckCp { get => _fckCp; set { if (Definir(ref _fckCp, value)) ObraMudou(); } }
    public VmMarcaI? Selecionada { get => _selecionada; set => Definir(ref _selecionada, value); }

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
            return $"{Marcas.Count} marca(s) I: {ok} pronta(s)" + (err > 0 ? $", {err} com pendência (não serão dimensionadas)" : "");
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
