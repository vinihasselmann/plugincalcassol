using System.Collections.ObjectModel;
using System.ComponentModel;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPL;

namespace Cassol.Dimensionamento.Revit.UI;

/// <summary>Carga pontual editável (x em m; G1/G2/Q em tf).</summary>
public sealed class VmPontual : Observavel
{
    private string _x = "", _g1 = "", _g2 = "", _q = "";
    public string Nome { get; init; } = "";
    public string X { get => _x; set => Definir(ref _x, value); }
    public string G1 { get => _g1; set => Definir(ref _g1, value); }
    public string G2 { get => _g2; set => Definir(ref _g2, value); }
    public string Q { get => _q; set => Definir(ref _q, value); }

    public static VmPontual De(string nome, CargaPontual p) => new()
    {
        Nome = nome,
        X = p.X == 0 ? "" : Num.Txt(p.X), G1 = p.G1 == 0 ? "" : Num.Txt(p.G1),
        G2 = p.G2 == 0 ? "" : Num.Txt(p.G2), Q = p.Q == 0 ? "" : Num.Txt(p.Q),
    };

    public CargaPontual Carga() => new()
    {
        X = Num.LerOuZero(X), G1 = Num.LerOuZero(G1), G2 = Num.LerOuZero(G2), Q = Num.LerOuZero(Q),
    };

    public bool Ativa => Carga() is { } c && (c.G1 > 0 || c.G2 > 0 || c.Q > 0);
}

/// <summary>Laje de um cenário da marca, editável.</summary>
public sealed class VmLaje : Observavel
{
    private string _modelo = "LP20", _vao = "", _rev = "", _acd = "", _uso = "comercial";
    public EntradasLaje Original { get; init; } = new();
    public string Rotulo => Original.Rotulo;
    public int NPecas => Original.NPecas;
    public double Capa => Original.Capa;
    public bool Incompativel => Original.Incompativel;
    public bool Manual => Original.Manual;
    public bool Editavel => !Incompativel;
    public string Situacao => Incompativel ? "INCOMPATÍVEL (fora do pior caso)" : Manual ? "informada à mão" : "do modelo";
    public string Modelo { get => _modelo; set => Definir(ref _modelo, value); }
    public string VaoLajeCm { get => _vao; set => Definir(ref _vao, value); }
    public string Rev { get => _rev; set => Definir(ref _rev, value); }
    public string Acd { get => _acd; set => Definir(ref _acd, value); }
    public string Uso { get => _uso; set => Definir(ref _uso, value); }

    public static VmLaje De(EntradasLaje l) => new()
    {
        Original = l, Modelo = l.Modelo, VaoLajeCm = Num.Txt(l.VaoLajeCm), Rev = Num.Txt(l.Rev),
        Acd = Num.Txt(l.Acd), Uso = l.Uso,
    };

    public EntradasLaje Entradas() => Original with
    {
        Modelo = Modelo, VaoLajeCm = Num.Ler(VaoLajeCm), Rev = Num.Ler(Rev), Acd = Num.Ler(Acd), Uso = Uso,
    };
}

/// <summary>
/// Entradas de uma Marca de tipo na janela de entradas. Os números ficam como texto (aceita vírgula ou
/// ponto); <see cref="Erros"/> junta os erros de digitação e os de <see cref="EditorEntradas.Validar"/>.
/// Qualquer alteração (inclusive nas lajes/cargas) avisa "Desenho" para redesenhar.
/// </summary>
public sealed class VmMarca : Observavel
{
    private readonly VmEntradas _dono;
    private bool _sobrescrever, _semProt = true;
    private string _caa = "II", _fck = "", _fckj = "", _fckCp = "", _vao = "", _hPar = "", _bCapa = "";

    public GrupoViga Grupo { get; }
    public ObservableCollection<VmPontual> Pontuais { get; } = new();
    public ObservableCollection<VmLaje> Lajes { get; } = new();

    public VmMarca(VmEntradas dono, GrupoViga grupo)
    {
        _dono = dono;
        Grupo = grupo;
        _semProt = dono.Config.TestarSemProtensao;
        Carregar(EditorEntradas.Inicial(grupo, dono.Obra(), dono.Padroes));
    }

    /// <summary>"Testar viga sem protensão" nesta marca (2026-12-03, último recurso — só age se a marca der NÃO PASSA).
    /// Vem da opção geral da Configuração do otimizador; pode ser trocada só nesta marca.</summary>
    public bool TestarSemProtensao { get => _semProt; set { if (Definir(ref _semProt, value)) Alterada?.Invoke(this, EventArgs.Empty); } }

    /// <summary>A seção do modelo está completa (dá para editar e dimensionar).</summary>
    public bool Editavel => Grupo.EntradaBase is not null;
    public string Rotulo => Grupo.Rotulo;
    public int NPecas => Grupo.Instancias.Count;
    public string Tipo => Grupo.Secao?.NomeTipo ?? "";
    public double? H => Grupo.Secao?.H;
    public double? Bw => Grupo.Secao?.Bw;
    public double? Bf => Grupo.Secao?.Bf;
    public double? Hsup => Grupo.Secao?.Hsup;
    public double? Hinf => H is double h && Hsup is double s ? h - s : null;
    public string SecaoTexto => Grupo.Secao is null ? "—"
        : $"{Tipo}   h {T(H)}  ·  bw {T(Bw)}  ·  bf {T(Bf)}  ·  assento {T(Hsup)} (hinf {T(Hinf)}) cm";
    public string Comprimentos => Grupo.Histograma.Count == 0 ? "sem PEÇA-Comprimento"
        : string.Join("; ", Grupo.Histograma.Select(t => $"{t.N}× {Num.Txt(t.Cm)}")) + " cm";
    public string VaoModelo => Grupo.VaoCm is double v ? $"{Num.Txt(v)} cm (moda por faixas de 10 cm)" : "—";
    public IReadOnlyList<string> AvisosLeitura =>
        Grupo.Avisos.Concat(Grupo.Cenarios.SelectMany(c => c.Avisos)).ToList();

    private static string T(double? v) => v is double d ? Num.Txt(d) : "?";

    public bool SobrescreverObra
    {
        get => _sobrescrever;
        set
        {
            if (!Definir(ref _sobrescrever, value)) return;
            if (value)
            {   // começa dos valores da obra
                Caa = _dono.Caa; Fck = _dono.Fck; Fckj = _dono.Fckj; FckCp = _dono.FckCp;
            }
            Alterou();
        }
    }
    public string Caa { get => _caa; set { if (Definir(ref _caa, value)) Alterou(); } }
    public string Fck { get => _fck; set { if (Definir(ref _fck, value)) Alterou(); } }
    public string Fckj { get => _fckj; set { if (Definir(ref _fckj, value)) Alterou(); } }
    public string FckCp { get => _fckCp; set { if (Definir(ref _fckCp, value)) Alterou(); } }
    public string VaoCm { get => _vao; set { if (Definir(ref _vao, value)) Alterou(); } }
    public string HPar { get => _hPar; set { if (Definir(ref _hPar, value)) Alterou(); } }
    /// <summary>b.capa (C31, cm) — digitável (M1, 2026-12-03); padrão da obra (0).</summary>
    public string BCapa { get => _bCapa; set { if (Definir(ref _bCapa, value)) Alterou(); } }

    /// <summary>Recarrega a partir de entradas (valores iniciais ou instantâneo salvo).</summary>
    public void Carregar(EntradasMarca m)
    {
        foreach (var p in Pontuais) p.PropertyChanged -= Filho;
        foreach (var l in Lajes) l.PropertyChanged -= Filho;
        Pontuais.Clear(); Lajes.Clear();
        _sobrescrever = m.SobrescreverObra;
        _caa = m.Caa; _fck = Num.Txt(m.Fck); _fckj = Num.Txt(m.Fckj); _fckCp = Num.Txt(m.FckCp);
        _vao = m.VaoCm > 0 ? Num.Txt(m.VaoCm) : ""; _hPar = Num.Txt(m.HPar); _bCapa = Num.Txt(m.BCapa);
        for (int i = 0; i < m.Pontuais.Length; i++) Pontuais.Add(VmPontual.De($"P{i + 1}", m.Pontuais[i]));
        foreach (var l in m.Lajes) Lajes.Add(VmLaje.De(l));
        foreach (var p in Pontuais) p.PropertyChanged += Filho;
        foreach (var l in Lajes) l.PropertyChanged += Filho;
        Avisar(string.Empty);   // tudo mudou
    }

    private void Filho(object? s, PropertyChangedEventArgs e) => Alterou();

    /// <summary>Guarda o texto digitado; a ação devolvida restaura.</summary>
    public Action Instantaneo()
    {
        var c = (_sobrescrever, _caa, _fck, _fckj, _fckCp, _vao, _hPar, _bCapa);
        var sp = _semProt;
        var pts = Pontuais.Select(p => (p.X, p.G1, p.G2, p.Q)).ToList();
        var ljs = Lajes.Select(l => (l.Modelo, l.VaoLajeCm, l.Rev, l.Acd, l.Uso)).ToList();
        return () =>
        {
            (_sobrescrever, _caa, _fck, _fckj, _fckCp, _vao, _hPar, _bCapa) = c;
            _semProt = sp;
            for (int i = 0; i < pts.Count; i++) (Pontuais[i].X, Pontuais[i].G1, Pontuais[i].G2, Pontuais[i].Q) = pts[i];
            for (int i = 0; i < ljs.Count; i++)
                (Lajes[i].Modelo, Lajes[i].VaoLajeCm, Lajes[i].Rev, Lajes[i].Acd, Lajes[i].Uso) = ljs[i];
            Avisar(string.Empty);
            Alterou();
        };
    }

    /// <summary>Recalcula erros e pede redesenho (também chamado quando os padrões da obra mudam).</summary>
    public void Alterou()
    {
        Avisar(nameof(Erros));
        Avisar(nameof(TemErros));
        Avisar(nameof(Desenho));
        Alterada?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? Alterada;

    /// <summary>Token só para notificar os desenhos.</summary>
    public object? Desenho => null;

    public EntradasMarca Entradas() => new()
    {
        Marca = Rotulo, SobrescreverObra = SobrescreverObra, Caa = Caa,
        Fck = Num.Ler(Fck), Fckj = Num.Ler(Fckj), FckCp = Num.Ler(FckCp),
        VaoCm = Num.TryLer(VaoCm, out var v) ? v : 0, HPar = Num.LerOuZero(HPar), BCapa = Num.LerOuZero(BCapa),
        Pontuais = Pontuais.Select(p => p.Carga()).ToArray(),
        Lajes = Lajes.Select(l => l.Entradas()).ToList(),
    };

    public IReadOnlyList<string> Erros
    {
        get
        {
            if (!Editavel) return new[] { ResumoResultado.MotivoNaoPronto(Grupo) ?? "seção incompleta" };
            var e = new List<string>();
            void Num1(string nome, string txt, bool opcional = false)
            {
                if (opcional && string.IsNullOrWhiteSpace(txt)) return;
                if (!UI.Num.TryLer(txt, out _)) e.Add($"{nome}: número inválido \"{txt}\"");
            }
            if (SobrescreverObra) { Num1("fck", Fck); Num1("fckj", Fckj); Num1("fck capa", FckCp); }
            if (!string.IsNullOrWhiteSpace(VaoCm)) Num1("vão", VaoCm);
            Num1("parede", HPar, true); Num1("b.capa", BCapa, true);
            foreach (var p in Pontuais)
            { Num1($"{p.Nome} x", p.X, true); Num1($"{p.Nome} G1", p.G1, true); Num1($"{p.Nome} G2", p.G2, true); Num1($"{p.Nome} Q", p.Q, true); }
            foreach (var l in Lajes.Where(l => !l.Incompativel))
            { Num1($"{l.Rotulo} vão", l.VaoLajeCm); Num1($"{l.Rotulo} rev", l.Rev); Num1($"{l.Rotulo} acd", l.Acd); }
            if (e.Count > 0) return e;
            return EditorEntradas.Validar(_dono.Obra(), Entradas());
        }
    }

    public bool TemErros => Erros.Count > 0;

    /// <summary>Grupo com as entradas aplicadas (ou o original se há erros / seção incompleta).</summary>
    public GrupoViga GrupoAplicado() =>
        Editavel && !TemErros ? EditorEntradas.Aplicar(Grupo, _dono.Obra(), Entradas()) : Grupo;

    // --- dados para os desenhos (valores atuais, com reserva) ---
    public VmLaje? LajeDesenho => Lajes.FirstOrDefault(l => !l.Incompativel) ?? Lajes.FirstOrDefault();
    public double VaoDesenhoM => Num.TryLer(VaoCm, out var v) && v > 0 ? v / 100 : (Grupo.VaoCm ?? 0) / 100;
}

/// <summary>View-model da janela de entradas: padrões da obra + uma VmMarca por Marca de tipo.</summary>
public sealed class VmEntradas : Observavel
{
    private string _caa, _fck, _fckj, _fckCp;
    private VmMarca? _selecionada;

    public PadroesProjeto Padroes { get; }
    /// <summary>Configuração do otimizador (inclui os tetos de taxa por tipologia) — a mesma da janela de dimensionamento.</summary>
    public VmConfig Config { get; }
    public ObservableCollection<VmMarca> Marcas { get; } = new();
    public IReadOnlyList<string> Caas => EditorEntradas.Caas;
    public IReadOnlyList<string> Usos => EditorEntradas.Usos;
    public IReadOnlyList<string> ModelosLaje => EditorEntradas.ModelosLaje;
    public string Origem { get; }

    public VmEntradas(IEnumerable<GrupoViga> grupos, PadroesProjeto padroes, string origem = "")
    {
        Padroes = padroes;
        Origem = origem;
        Config = new VmConfig(padroes);
        var o = EntradasObra.De(padroes.Base);
        _caa = o.Caa; _fck = Num.Txt(o.Fck); _fckj = Num.Txt(o.Fckj); _fckCp = Num.Txt(o.FckCp);
        foreach (var g in grupos) Marcas.Add(new VmMarca(this, g));
        foreach (var m in Marcas) m.Alterada += (_, _) => Avisar(nameof(Resumo));
        // opção geral "Testar viga sem protensão" → copia para todas as marcas (cada uma pode ser trocada depois)
        Config.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(VmConfig.TestarSemProtensao))
                foreach (var m in Marcas) m.TestarSemProtensao = Config.TestarSemProtensao;
        };
        _selecionada = Marcas.FirstOrDefault();
    }

    public string Caa { get => _caa; set { if (Definir(ref _caa, value)) ObraMudou(); } }
    public string Fck { get => _fck; set { if (Definir(ref _fck, value)) ObraMudou(); } }
    public string Fckj { get => _fckj; set { if (Definir(ref _fckj, value)) ObraMudou(); } }
    public string FckCp { get => _fckCp; set { if (Definir(ref _fckCp, value)) ObraMudou(); } }

    public VmMarca? Selecionada { get => _selecionada; set => Definir(ref _selecionada, value); }

    private void ObraMudou()
    {
        foreach (var m in Marcas) m.Alterou();
        Avisar(nameof(ErrosObra));
        Avisar(nameof(Resumo));
    }

    public EntradasObra Obra() => new()
    {
        Caa = Caa, Fck = Num.Ler(Fck), Fckj = Num.Ler(Fckj), FckCp = Num.Ler(FckCp),
    };

    public string ErrosObra =>
        new[] { ("fck", Fck), ("fckj", Fckj), ("fck capa", FckCp) }.Where(t => !Num.TryLer(t.Item2, out _))
            .Select(t => $"{t.Item1} da obra inválido").FirstOrDefault() ?? "";

    public string Resumo
    {
        get
        {
            int ok = Marcas.Count(m => m.Editavel && !m.TemErros);
            int err = Marcas.Count - ok;
            return $"{Marcas.Count} marca(s): {ok} pronta(s)" + (err > 0 ? $", {err} com pendência (não serão dimensionadas)" : "");
        }
    }

    /// <summary>Guarda o texto digitado; a ação devolvida desfaz tudo (cancelar a reabertura da janela).</summary>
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
