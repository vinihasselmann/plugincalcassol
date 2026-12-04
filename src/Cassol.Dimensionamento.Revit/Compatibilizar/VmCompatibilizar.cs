using Cassol.Dimensionamento.Core.Compatibilizar;
using Cassol.Dimensionamento.Revit.UI;

namespace Cassol.Dimensionamento.Revit.Compatibilizar;

/// <summary>Uma linha da janela (um TIPO de viga).</summary>
public sealed class VmLinhaCA : Observavel
{
    private readonly VmCompatibilizar _dono;
    private bool _incluir;
    public LinhaCA R { get; }

    public VmLinhaCA(VmCompatibilizar dono, LinhaCA r) { _dono = dono; R = r; _incluir = r.Muda; }

    public bool Incluir { get => _incluir; set { if (Definir(ref _incluir, value && R.Muda)) _dono.Contar(); } }
    public bool PodeIncluir => R.Muda;
    public string Tipologia => R.Tipologia.ToString();
    public string Marca => R.Marca;
    public string Tipo => R.NomeTipo;
    public string Parametro => R.Parametro;
    public string Atual => Num.Txt(R.Atual, "0.##");
    public string Novo => R.Erro is not null ? "✗" : R.Novo is null ? "—" : R.MudaAltura ? Num.Txt(R.Novo, "0.##") : "= (igual)";
    public string LarguraAtual => Num.Txt(R.LarguraAtual, "0.##");
    public string LarguraNova => R.LarguraNova is null ? "" : R.MudaLargura ? Num.Txt(R.LarguraNova, "0.##") : "= (igual)";
    public string Hinf => Num.Txt(R.HinfNovo, "0.##");
    public int NPecas => R.Pecas.Count;
    public string Lajes => R.Lajes;
    public string Avisos => string.Join(" · ", (R.Erro is null ? R.Avisos : R.Avisos.Prepend("ERRO: " + R.Erro)));
    /// <summary>"erro" | "muda" | "igual" — cor da linha.</summary>
    public string Estado => R.Erro is not null ? "erro" : R.Muda ? "muda" : "igual";
}

/// <summary>View-model da janela "Compatibilizar altura do assento" (docs/14).</summary>
public sealed class VmCompatibilizar : Observavel
{
    private string _resumo = "";
    private bool _redimensionar = true;
    public List<VmLinhaCA> Linhas { get; }
    public string Origem { get; }
    public VmLinhaCA? Selecionada { get; set; }

    /// <summary>Depois de aplicar, abrir o "Dimensionar vigas" com as peças alteradas (CA4).</summary>
    public bool Redimensionar { get => _redimensionar; set => Definir(ref _redimensionar, value); }
    public string Resumo { get => _resumo; private set => Definir(ref _resumo, value); }

    public VmCompatibilizar(IEnumerable<LinhaCA> linhas, string origem)
    {
        Origem = origem;
        Linhas = linhas.Select(l => new VmLinhaCA(this, l)).ToList();
        Contar();
    }

    public void Contar()
    {
        int muda = Linhas.Count(l => l.R.Muda), marc = Linhas.Count(l => l.Incluir), erro = Linhas.Count(l => l.R.Erro is not null);
        Resumo = $"{Linhas.Count} tipo(s) de viga · {muda} a ajustar · {marc} marcado(s)" + (erro > 0 ? $" · {erro} com erro" : "") + $"  —  {Origem}";
    }

    public List<LinhaCA> AGravar() => Linhas.Where(l => l.Incluir && l.R.Muda).Select(l => l.R).ToList();
}
