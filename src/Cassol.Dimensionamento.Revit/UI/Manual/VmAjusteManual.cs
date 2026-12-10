using System.Collections.ObjectModel;
using Cassol.Dimensionamento.Core.Vigas.Manual;

namespace Cassol.Dimensionamento.Revit.UI.Manual;

/// <summary>
/// Estado manual de uma linha (marca) da janela de dimensionamento (docs/22, AM-V2): a solução digitada e o resultado
/// automático que ela substituiu (para "Voltar ao automático").
/// </summary>
public sealed class EstadoManual<TGrupo> where TGrupo : class
{
    public SolucaoManual? Solucao { get; private set; }
    public TGrupo? Auto { get; private set; }
    public object? CfgAuto { get; private set; }
    public bool Ativo => Solucao is not null;

    /// <summary>Entra (ou troca) a solução manual; guarda o automático só na 1ª vez.</summary>
    public void Entrar(SolucaoManual s, TGrupo? autoAtual, object? cfgAtual)
    {
        if (Solucao is null) (Auto, CfgAuto) = (autoAtual, cfgAtual);
        Solucao = s;
    }

    /// <summary>Sai do manual e devolve o automático guardado (null = redimensionar).</summary>
    public (TGrupo? Auto, object? Cfg) Sair()
    {
        var r = (Auto, CfgAuto);
        (Solucao, Auto, CfgAuto) = (null, null, null);
        return r;
    }

    /// <summary>Entradas da marca mudaram: o automático guardado deixa de valer (a solução manual fica).</summary>
    public void Invalidar() => (Auto, CfgAuto) = (null, null);
}

/// <summary>Resultado de uma avaliação para a janela. <see cref="Aceitar"/> aplica na linha (null = inválida).</summary>
public sealed record AvaliacaoUi(bool Valida, bool Passa, IReadOnlyList<string> Erros, IReadOnlyList<string> Motivos,
                                 double? TaxaCA, double? TaxaCP, double? MruMsd, string Texto, Action? Aceitar);

/// <summary>Uma tipologia vista pelo editor manual (FontesManual.cs).</summary>
public interface IFonteManual
{
    string Titulo { get; }
    /// <summary>R, J/U: bw × h digitados; L/T/I: lista do catálogo (AM3).</summary>
    bool SecaoLivre { get; }
    IReadOnlyList<string> Secoes { get; }
    string SecaoInicial { get; }
    double BwInicial { get; }
    double HInicial { get; }
    string RotuloH { get; }
    ArmaduraManual ArmaduraInicial { get; }
    IReadOnlyList<double> Phis { get; }
    /// <summary>Texto fixo da armadura superior (R6 — não editável).</summary>
    string Superior { get; }
    string Limites(string secao, double bw);
    AvaliacaoUi Avaliar(string secao, double bw, double h, ArmaduraManual a);
}

/// <summary>View-model da janela "Ajustar seção / armadura" — recalcula a cada mudança.</summary>
public sealed class VmAjusteManual : Observavel
{
    private readonly IFonteManual _f;
    private string _secao, _bw, _h;
    private AvaliacaoUi? _av;

    public sealed class Camada : Observavel
    {
        private readonly VmAjusteManual _dono;
        private string _cord, _barras;
        private double _phi;
        public int Numero { get; init; }
        public Camada(VmAjusteManual dono, int c, int b, double phi) { _dono = dono; _cord = c.ToString(); _barras = b.ToString(); _phi = phi; }
        public string Cord { get => _cord; set { if (Definir(ref _cord, value)) _dono.Recalcular(); } }
        public string Barras { get => _barras; set { if (Definir(ref _barras, value)) _dono.Recalcular(); } }
        public double Phi { get => _phi; set { if (Definir(ref _phi, value)) _dono.Recalcular(); } }
        public IReadOnlyList<double> Phis => _dono._f.Phis;
    }

    public VmAjusteManual(IFonteManual fonte)
    {
        _f = fonte;
        _secao = fonte.SecaoInicial;
        _bw = Num.Txt(fonte.BwInicial);
        _h = Num.Txt(fonte.HInicial);
        var a = fonte.ArmaduraInicial;
        for (int i = 0; i < 3; i++)
        {
            double phi = fonte.Phis.Contains(a.PhiBarras[i]) ? a.PhiBarras[i] : fonte.Phis.FirstOrDefault();
            Camadas.Add(new Camada(this, a.Cord[i], a.Barras[i], phi) { Numero = i + 1 });
        }
        AceitarCmd = new Comando(() => { _av?.Aceitar?.Invoke(); Fechar?.Invoke(true); }, () => _av?.Aceitar is not null);
        Recalcular();
    }

    public event Action<bool>? Fechar;
    public Comando AceitarCmd { get; }

    public string Titulo => _f.Titulo;
    public bool SecaoLivre => _f.SecaoLivre;
    public bool SecaoCatalogo => !_f.SecaoLivre;
    public IReadOnlyList<string> Secoes => _f.Secoes;
    public string RotuloH => _f.RotuloH;
    public string Superior => _f.Superior;
    public string Secao { get => _secao; set { if (Definir(ref _secao, value)) Recalcular(); } }
    public string Bw { get => _bw; set { if (Definir(ref _bw, value)) Recalcular(); } }
    public string H { get => _h; set { if (Definir(ref _h, value)) Recalcular(); } }
    public ObservableCollection<Camada> Camadas { get; } = new();

    // ---- resultado
    public bool Valida => _av?.Valida == true;
    public bool Passa => _av?.Passa == true;
    public string Status => _av is null ? "" : !_av.Valida ? "INVÁLIDA" : _av.Passa ? "PASSA" : "NÃO PASSA (grava com aviso)";
    public string Erros => _av is null ? "" : string.Join(Environment.NewLine, _av.Erros.Select(e => "✗ " + e));
    public string Motivos => _av is null ? "" : string.Join(Environment.NewLine, _av.Motivos.Select(e => "• " + e));
    public string TaxaCA => Num.Txt(_av?.TaxaCA, "0.0");
    public string TaxaCP => Num.Txt(_av?.TaxaCP, "0.0");
    public string MruMsd => Num.Txt(_av?.MruMsd, "0.00");
    public string Texto => _av?.Texto ?? "";
    public string Limites { get; private set; } = "";

    private static bool Inteiro(string s, out int v) => int.TryParse(s?.Trim(), out v) && v >= 0;

    internal void Recalcular()
    {
        if (Camadas.Count < 3) return;
        double bw = Num.Ler(_bw), h = Num.Ler(_h);
        Limites = _f.Limites(_secao, bw);
        var ruins = new List<string>();
        int[] c = new int[3], b = new int[3];
        for (int i = 0; i < 3; i++)
        {
            if (!Inteiro(Camadas[i].Cord, out c[i])) ruins.Add($"camada {i + 1}: nº de cordoalhas inválido");
            if (!Inteiro(Camadas[i].Barras, out b[i])) ruins.Add($"camada {i + 1}: nº de barras inválido");
        }
        if (_f.SecaoLivre && (!(bw > 0) || !(h > 0))) ruins.Add("medidas da seção inválidas");
        if (!_f.SecaoLivre && string.IsNullOrEmpty(_secao)) ruins.Add("escolha a seção");
        _av = ruins.Count > 0
            ? new AvaliacaoUi(false, false, ruins, Array.Empty<string>(), null, null, null, "", null)
            : _f.Avaliar(_secao, bw, h, ArmaduraManual.De(c, b, Camadas.Select(x => x.Phi).ToArray()));
        Avisar(string.Empty);
        System.Windows.Input.CommandManager.InvalidateRequerySuggested();
    }
}
