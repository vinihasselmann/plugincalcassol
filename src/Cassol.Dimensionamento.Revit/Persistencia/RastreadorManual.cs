using Cassol.Dimensionamento.Core.Persistencia;
using Cassol.Dimensionamento.Core.Vigas.Manual;
using Cassol.Dimensionamento.Revit.UI.Unificada;

namespace Cassol.Dimensionamento.Revit.Persistencia;

/// <summary>
/// AM4 / AM-V3 (docs/22): a solução manual de uma marca fica gravada no projeto (mesmo armazenamento do P1, grupo
/// "manual:L", "manual:T"…). Ao reabrir, a marca volta em manual (pendente) e o Dimensionar reavalia a solução.
/// </summary>
public sealed class RastreadorManual : IRastreador
{
    private readonly Func<SolucaoManual?> _obter;
    private readonly Action<SolucaoManual> _restaurar;
    private readonly Action _voltar;
    private List<string> _campos = new();

    public RastreadorManual(string tipologia, string marca, Func<SolucaoManual?> obter, Action<SolucaoManual> restaurar, Action voltar)
    {
        Grupo = GravacaoManual.Grupo(tipologia); Chave = marca; _obter = obter; _restaurar = restaurar; _voltar = voltar;
    }

    public string Grupo { get; }
    public string Chave { get; }
    public bool EhConfig => false;
    public IReadOnlyList<string> CamposSalvos => _campos;

    public void Restaurar(DocEntradasSalvas d, List<string> avisos)
    {
        _campos = new();
        if (d.Marca(Grupo, Chave) is not { } o) return;
        if (GravacaoManual.DeJson(o) is { } s) { _restaurar(s); _campos = new() { "solução manual" }; }
        else avisos.Add($"{Grupo} {Chave}: solução manual salva ilegível — ignorada");
    }

    public void Coletar(DocEntradasSalvas d) =>
        d.DefinirMarca(Grupo, Chave, _obter() is { } s ? GravacaoManual.ParaJson(s) : null);

    public void VoltarAoModelo() { _voltar(); _campos = new(); }

    /// <summary>Rastreadores das linhas (com marca) das 5 abas — chamar depois de <see cref="VmTodas.CriarDimensionamento"/>.</summary>
    public static List<IRastreador> DasLinhas(VmTodas vm)
    {
        var r = new List<IRastreador>();
        foreach (var l in vm.DL?.Linhas.Where(l => l.Grupo.Marca.Length > 0) ?? Enumerable.Empty<UI.VmLinha>())
            r.Add(new RastreadorManual("L", l.Grupo.Marca, () => l.Manual.Solucao, l.RestaurarManual, l.VoltarAutomatico));
        foreach (var l in vm.DT?.Linhas.Where(l => l.Grupo.Marca.Length > 0) ?? Enumerable.Empty<VPT.UI.VmLinhaT>())
            r.Add(new RastreadorManual("T", l.Grupo.Marca, () => l.Manual.Solucao, l.RestaurarManual, l.VoltarAutomatico));
        foreach (var l in vm.DI?.Linhas.Where(l => l.Grupo.Marca.Length > 0) ?? Enumerable.Empty<VPI.UI.VmLinhaI>())
            r.Add(new RastreadorManual("I", l.Grupo.Marca, () => l.Manual.Solucao, l.RestaurarManual, l.VoltarAutomatico));
        foreach (var l in vm.DR?.Linhas.Where(l => l.Grupo.Marca.Length > 0) ?? Enumerable.Empty<VPR.UI.VmLinhaR>())
            r.Add(new RastreadorManual("R", l.Grupo.Marca, () => l.Manual.Solucao, l.RestaurarManual, l.VoltarAutomatico));
        foreach (var l in vm.DJ?.Linhas.Where(l => l.Grupo.Marca.Length > 0) ?? Enumerable.Empty<VPJ.UI.VmLinhaJ>())
            r.Add(new RastreadorManual("J", l.Grupo.Marca, () => l.Manual.Solucao, l.RestaurarManual, l.VoltarAutomatico));
        return r;
    }
}
