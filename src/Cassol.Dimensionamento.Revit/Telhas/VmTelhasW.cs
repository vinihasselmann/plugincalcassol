using System.Collections.ObjectModel;
using Cassol.Dimensionamento.Core.Telhas;
using Cassol.Dimensionamento.Revit.UI;

namespace Cassol.Dimensionamento.Revit.Telhas;

/// <summary>
/// Uma marca W na janela (W3): entradas editáveis (RW1 — vão, tipo, peso vazio = tabela, cargas da planilha REAÇÃO), resultado
/// recalculado a cada edição (reação por metro de viga de apoio, 1 e 2 lados; vão ≤ máximo; RW2 tipo) e a troca planejada (RW3).
/// </summary>
public sealed class VmLinhaW : Observavel
{
    private readonly IReadOnlyList<TipoWExistente> _tipos;
    private string _vao = "", _tipo = "W37", _peso = "", _met = "", _ilum = "", _dutos = "", _spk = "", _forro = "", _acd = "";
    private bool _incluir;

    public GrupoTelhaW Grupo { get; }
    public ResultadoW? Resultado { get; private set; }
    public AcaoW? Acao { get; private set; }
    public IReadOnlyList<string> Erros { get; private set; } = Array.Empty<string>();

    public VmLinhaW(GrupoTelhaW g, IReadOnlyList<TipoWExistente> tipos)
    {
        Grupo = g;
        _tipos = tipos;
        Carregar(EditorEntradasW.Inicial(g));
    }

    public string Marca => Grupo.Rotulo;
    public int NPecas => Grupo.Instancias.Count;
    public string TipoModelo => Grupo.NomeTipo;
    public string Apoios => Grupo.ApoiosTexto;
    public string VaoCm { get => _vao; set { if (Definir(ref _vao, value)) Recalcular(); } }
    public string Tipo { get => _tipo; set { if (Definir(ref _tipo, value)) Recalcular(); } }
    /// <summary>Vazio = peso da tabela do tipo (W37 160, W53 195, W53E 210 kgf/m²).</summary>
    public string PesoW { get => _peso; set { if (Definir(ref _peso, value)) Recalcular(); } }
    public string TelhaMet { get => _met; set { if (Definir(ref _met, value)) Recalcular(); } }
    public string Iluminacao { get => _ilum; set { if (Definir(ref _ilum, value)) Recalcular(); } }
    public string Dutos { get => _dutos; set { if (Definir(ref _dutos, value)) Recalcular(); } }
    public string Sprinkler { get => _spk; set { if (Definir(ref _spk, value)) Recalcular(); } }
    public string Forro { get => _forro; set { if (Definir(ref _forro, value)) Recalcular(); } }
    public string Acidental { get => _acd; set { if (Definir(ref _acd, value)) Recalcular(); } }
    public bool Incluir { get => _incluir; set => Definir(ref _incluir, value && PodeIncluir); }
    public bool PodeIncluir => Acao?.Troca == true;

    public string Status => Erros.Count > 0 ? "ERRO" : Resultado is null ? "—" : !Resultado.Passou ? "NÃO PASSA"
                          : Resultado.Tipo != Grupo.Tipo ? "TROCA" : "PASSA";
    public string TipoFinal => Resultado?.Tipo ?? "—";
    public string VaoMax => Resultado?.Calc?.VaoMax is double m ? Num.Txt(m) : "—";
    public string Reacao1 => Resultado?.Calc is { } c ? $"{c.C16:0.###} / {c.C17:0.###} / {c.C18:0.###}" : "—";
    public string Reacao2 => Resultado?.Calc is { } c ? $"{c.C23:0.###} / {c.C24:0.###} / {c.C25:0.###}" : "—";
    public string Total1 => Resultado?.Calc is { } c ? Num.Txt(Math.Round(c.C20, 3)) : "—";
    public string NovoTipo => Acao is null ? "" : Acao.Troca ? Acao.NomeTipoPara : "(sem tipo no projeto)";
    public string Mensagens => string.Join(" · ", new[] { string.Join("; ", Erros), Resultado?.Mensagem ?? "", Acao?.Aviso ?? "" }
                                                     .Concat(Grupo.Avisos).Where(s => s.Length > 0));

    private void Carregar(EntradasMarcaW m)
    {
        _vao = m.VaoCm > 0 ? Num.Txt(m.VaoCm) : ""; _tipo = m.Tipo; _peso = m.PesoW is double p ? Num.Txt(p) : "";
        _met = Num.Txt(m.TelhaMet); _ilum = Num.Txt(m.Iluminacao); _dutos = Num.Txt(m.Dutos); _spk = Num.Txt(m.Sprinkler);
        _forro = Num.Txt(m.Forro); _acd = Num.Txt(m.Acidental);
        Recalcular();
        _incluir = PodeIncluir;
    }

    public EntradasMarcaW? Entradas(List<string> erros)
    {
        double N(string nome, string txt)
        {
            if (Num.TryLer(txt, out var v)) return v;
            erros.Add($"{nome}: número inválido \"{txt}\"");
            return 0;
        }
        var m = new EntradasMarcaW
        {
            Marca = Marca, VaoCm = N("vão", VaoCm), Tipo = Tipo,
            PesoW = string.IsNullOrWhiteSpace(PesoW) ? null : N("peso da W", PesoW),
            TelhaMet = N("telha metálica", TelhaMet), Iluminacao = N("iluminação", Iluminacao), Dutos = N("dutos", Dutos),
            Sprinkler = N("sprinkler", Sprinkler), Forro = N("forro", Forro), Acidental = N("acidental", Acidental),
        };
        if (erros.Count > 0) return null;
        erros.AddRange(EditorEntradasW.Validar(m));
        return erros.Count > 0 ? null : m;
    }

    private void Recalcular()
    {
        var erros = new List<string>();
        var m = Entradas(erros);
        Erros = erros;
        Resultado = m is null ? null : EditorEntradasW.Dimensionar(m);
        Acao = Resultado is null ? null : PlanoGravacaoW.Montar(Grupo, Resultado, _tipos);
        if (!PodeIncluir) _incluir = false;
        Avisar(string.Empty);
        Mudou?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? Mudou;
}

/// <summary>View-model da janela "Dimensionar telhas W".</summary>
public sealed class VmTelhasW : Observavel
{
    private VmLinhaW? _selecionada;
    public ObservableCollection<VmLinhaW> Linhas { get; } = new();
    public IReadOnlyList<string> Tipos => EditorEntradasW.Tipos;
    public string Origem { get; }
    public VmLinhaW? Selecionada { get => _selecionada; set => Definir(ref _selecionada, value); }


    // ---- P1 (2026-12-09): entradas salvas no projeto
    private Persistencia.SessaoEntradas? _salvas;
    public Persistencia.SessaoEntradas? Salvas
    {
        get => _salvas;
        set
        {
            _salvas = value;
            if (value is not null) value.PropertyChanged += (_, _) => Avisar(nameof(TemSalvos));
            Avisar(); Avisar(nameof(TemSalvos));
        }
    }
    public bool TemSalvos => _salvas is { Texto.Length: > 0 };
    private Comando? _voltarSel;
    public Comando VoltarSelecionadaCmd => _voltarSel ??= new Comando(
        () => { if (ChaveSelecionada() is { Length: > 0 } c) Salvas?.VoltarAoModelo(GrupoSalvo, c); },
        () => ChaveSelecionada() is { Length: > 0 } c && Salvas?.Campos(GrupoSalvo, c).Count > 0);
    public const string GrupoSalvo = "W";
    private string ChaveSelecionada() => Selecionada?.Grupo.Marca ?? "";

    public VmTelhasW(LeituraW l, string titulo)
    {
        Origem = $"{l.NTelhas} telha(s) W ({l.Origem}) · {l.NVigasApoio} viga(s) Cassol no modelo · {titulo}";
        foreach (var g in l.Grupos)
        {
            var v = new VmLinhaW(g, l.Tipos);
            v.Mudou += (_, _) => Avisar(nameof(Resumo));
            Linhas.Add(v);
        }
    }

    public string Resumo
    {
        get
        {
            int ok = Linhas.Count(l => l.Status == "PASSA"), troca = Linhas.Count(l => l.Status == "TROCA"),
                nao = Linhas.Count(l => l.Status == "NÃO PASSA"), err = Linhas.Count(l => l.Status == "ERRO");
            return $"{Linhas.Count} marca(s) W: {ok} passa(m) com o tipo modelado, {troca} trocar tipo, {nao} não passa(m)" +
                   (err > 0 ? $", {err} com erro nas entradas" : "");
        }
    }

    public List<(AcaoW Acao, string Detalhe)> AGravar() =>
        Linhas.Where(l => l.Incluir && l.Acao?.Troca == true)
              .Select(l => (l.Acao!, $"vão {l.VaoCm} cm · máx. {l.TipoFinal} {l.VaoMax} m")).ToList();
}
