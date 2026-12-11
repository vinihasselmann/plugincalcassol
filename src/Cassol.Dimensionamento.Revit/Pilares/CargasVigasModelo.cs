using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Cassol.Dimensionamento.Core.Vigas.Apoios;
using Cassol.Dimensionamento.Revit.Leitura;
using Cassol.Dimensionamento.Revit.UI;
using Cassol.Dimensionamento.Revit.UI.Unificada;
using Cassol.Dimensionamento.Revit.VPT.UI;
using Cassol.Dimensionamento.Revit.VPI.UI;
using Cassol.Dimensionamento.Revit.VPR.UI;
using Cassol.Dimensionamento.Revit.VPJ.UI;
using Cassol.Dimensionamento.Revit.VPI;
using Cassol.Dimensionamento.Revit.VPJ;
using Cassol.Dimensionamento.Revit.VPR;
using Cassol.Dimensionamento.Revit.VPT;

namespace Cassol.Dimensionamento.Revit.Pilares;

/// <summary>Cargas de uma peça de viga (cenários de laje da marca) — reação no pilar (PI4b). <c>Salvas</c> = com as entradas
/// gravadas no projeto pelo "Dimensionar vigas" (P1).</summary>
public sealed record CargasPeca(string Tipologia, string Marca, IReadOnlyList<CargasViga> Cenarios, bool Salvas = false);

/// <summary>
/// PI4b/PI4c (docs/21) — cargas de TODAS as vigas Cassol do modelo (L, T, I, R, J/U) por id da peça, COMO NO "Dimensionar vigas"
/// (usuário 2026-12-11: o Vsd do pilar vem do dimensionamento das vigas): mesmas leituras e telas de entrada, com as entradas
/// gravadas no projeto (P1) reaplicadas; cada marca usa o grupo com as entradas aplicadas. Motores só lidos (nada muda nas
/// vigas, nada é gravado). Falha de uma tipologia → aviso e segue.
/// </summary>
public static class CargasVigasModelo
{
    public static Dictionary<long, CargasPeca> Ler(UIDocument uidoc, List<string> avisos)
    {
        var doc = uidoc.Document;
        var porPeca = new Dictionary<long, CargasPeca>();
        void Add(string tip, string marca, IEnumerable<long> ids, IEnumerable<CargasViga?> cen, bool salvas)
        {
            var c = cen.OfType<CargasViga>().ToList();
            foreach (var id in ids) porPeca[id] = new CargasPeca(tip, marca, c, salvas);
        }
        var sel = uidoc.Selection.GetElementIds();
        try
        {
            uidoc.Selection.SetElementIds(new List<ElementId>());     // os leitores usam a seleção quando há
            // leituras (como o DimensionarTodasCmd)
            var (mapaL, padroes) = LeitorVigas.CarregarConfig();
            var rL = Tentar("L", avisos, () => LeitorVigas.Ler(uidoc, mapaL, padroes, modeloInteiro: true));
            var cfgT = Tentar("T", avisos, () => LeitorVigasT.CarregarConfig());
            var rT = cfgT is null ? null : Tentar("T", avisos, () => LeitorVigasT.Ler(uidoc, cfgT, modeloInteiro: true));
            var cfgI = Tentar("I", avisos, () => LeitorVigasI.CarregarConfig());
            var rI = cfgI is null ? null : Tentar("I", avisos, () => LeitorVigasI.Ler(uidoc, cfgI, modeloInteiro: true));
            var cfgR = Tentar("R", avisos, () => LeitorVigasR.CarregarConfig());
            var rR = cfgR is null ? null : Tentar("R", avisos, () => LeitorVigasR.Ler(uidoc, cfgR, modeloInteiro: true));
            var cfgJ = Tentar("J", avisos, () => LeitorVigasJ.CarregarConfig());
            var rJ = cfgJ is null ? null : Tentar("J", avisos, () => LeitorVigasJ.Ler(uidoc, cfgJ, modeloInteiro: true));

            // telas de entrada (sem mostrar) + entradas salvas no projeto
            var vmL = rL is { NVigas: > 0 } ? new VmEntradas(rL.Grupos, padroes, "") : null;
            var vmT = rT is { NVigas: > 0 } ? new VmEntradasT(rT.Grupos, cfgT!.Obra, "", vmL?.Config.Limites) : null;
            var vmI = rI is { NVigas: > 0 } ? new VmEntradasI(rI.Grupos, cfgI!.Obra, cfgI.Padroes, "", vmL?.Config.Limites ?? vmT?.Config.Limites) : null;
            var vmR = rR is { NVigas: > 0 } ? new VmEntradasR(rR.Grupos, cfgR!.Obra, "", vmL?.Config.Limites ?? vmT?.Config.Limites ?? vmI?.Config.Limites) : null;
            var vmJ = rJ is { NVigas: > 0 } ? new VmEntradasJ(rJ.Grupos, cfgJ!.Obra, "",
                vmL?.Config.Limites ?? vmT?.Config.Limites ?? vmI?.Config.Limites ?? vmR?.Config.Limites) : null;
            var vm = new VmTodas(vmL, vmT, "", vmI, vmR, vmJ);
            Persistencia.SessaoEntradas? sessao = null;
            try { sessao = Persistencia.SessoesJanelas.Vigas(doc, vm); }
            catch (Exception ex) { avisos.Add($"entradas salvas das vigas não reaplicadas ({ex.Message}) — Vsd com as entradas padrão"); }
            bool Salvo(string grupo, string marca) => sessao?.Campos(grupo, marca).Count > 0;

            if (vmL is not null)
                Tentar("L", avisos, () => { foreach (var m in vmL.Marcas)
                {
                    var g = m.GrupoAplicado();
                    Add("L", g.Marca, g.Instancias.Select(v => v.Id),
                        g.Cenarios.Where(c => !c.Incompativel).Select(c => ApoiosVigas.Tentar(() => ApoiosVigas.Cargas(c.Entrada))), Salvo("L", g.Marca));
                } return 0; });
            if (vmT is not null)
                Tentar("T", avisos, () => { foreach (var m in vmT.Marcas)
                {
                    var g = m.GrupoAplicado();
                    Add("T", g.Marca, g.Instancias.Select(v => v.Id),
                        g.Cenarios.Where(c => !c.Incompleto).Select(c => ApoiosVigas.Tentar(() => ApoiosVigas.Cargas(c.Entrada))), Salvo("T", g.Marca));
                } return 0; });
            if (vmI is not null)
                Tentar("I", avisos, () => { foreach (var m in vmI.Marcas)
                {
                    var g = m.GrupoAplicado();
                    Add("I", g.Marca, g.Instancias.Select(v => v.Id),
                        (g.Bloqueio is null ? g.Cenarios.Where(c => !c.Incompleto).ToList() : new())
                        .Select(c => ApoiosVigas.Tentar(() => ApoiosVigas.Cargas(c.Entrada))), Salvo("I", g.Marca));
                } return 0; });
            if (vmR is not null)
                Tentar("R", avisos, () => { foreach (var m in vmR.Marcas)
                {
                    var g = m.GrupoAplicado();
                    Add("R", g.Marca, g.Instancias.Select(v => v.Id),
                        new[] { g.EntradaBase is { Vao: > 0 } e ? ApoiosVigas.Tentar(() => ApoiosVigas.Cargas(e)) : null }, Salvo("R", g.Marca));
                } return 0; });
            if (vmJ is not null)
                Tentar("J", avisos, () => { foreach (var m in vmJ.Marcas)
                {
                    var g = m.GrupoAplicado();
                    Add(g.EhU ? "U" : "J", g.Marca, g.Instancias.Select(v => v.Id),
                        new[] { g.EntradaBase is { Vao: > 0 } e ? ApoiosVigas.Tentar(() => ApoiosVigas.Cargas(e)) : null }, Salvo("J", g.Marca));
                } return 0; });
        }
        finally { uidoc.Selection.SetElementIds(sel); }
        return porPeca;
    }

    private static T? Tentar<T>(string tip, List<string> avisos, Func<T> f) where T : class?
    {
        try { return f(); }
        catch (Exception ex) { avisos.Add($"vigas {tip}: cargas não lidas ({ex.Message}) — reação/Vsd dessas vigas fica fora do Fz"); return null; }
    }

    private static void Tentar(string tip, List<string> avisos, Func<int> f)
    {
        try { f(); }
        catch (Exception ex) { avisos.Add($"vigas {tip}: cargas não lidas ({ex.Message}) — reação/Vsd dessas vigas fica fora do Fz"); }
    }
}
