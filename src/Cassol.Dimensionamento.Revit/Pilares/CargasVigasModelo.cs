using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Cassol.Dimensionamento.Core.Vigas.Apoios;
using Cassol.Dimensionamento.Revit.Leitura;
using Cassol.Dimensionamento.Revit.VPI;
using Cassol.Dimensionamento.Revit.VPJ;
using Cassol.Dimensionamento.Revit.VPR;
using Cassol.Dimensionamento.Revit.VPT;

namespace Cassol.Dimensionamento.Revit.Pilares;

/// <summary>Cargas de uma peça de viga (cenários de laje da marca) — reação no pilar (PI4b).</summary>
public sealed record CargasPeca(string Tipologia, string Marca, IReadOnlyList<CargasViga> Cenarios);

/// <summary>
/// PI4b (docs/21, RP5) — cargas de TODAS as vigas Cassol do modelo (L, T, I, R, J/U) com as entradas padrão da leitura (as mesmas
/// que abrem na janela do "Dimensionar vigas" antes de editar), por id da peça. Motores só lidos (nada muda nas vigas).
/// Entradas editadas/salvas no projeto ainda não entram (PI6b). Falha de uma tipologia → aviso e segue.
/// </summary>
public static class CargasVigasModelo
{
    public static Dictionary<long, CargasPeca> Ler(UIDocument uidoc, List<string> avisos)
    {
        var porPeca = new Dictionary<long, CargasPeca>();
        void Add(string tip, string marca, IEnumerable<long> ids, IEnumerable<CargasViga?> cen)
        {
            var c = cen.OfType<CargasViga>().ToList();
            foreach (var id in ids) porPeca[id] = new CargasPeca(tip, marca, c);
        }
        var sel = uidoc.Selection.GetElementIds();
        try
        {
            uidoc.Selection.SetElementIds(new List<ElementId>());     // os leitores usam a seleção quando há
            Tentar("L", avisos, () =>
            {
                var (mapa, padroes) = LeitorVigas.CarregarConfig();
                foreach (var g in LeitorVigas.Ler(uidoc, mapa, padroes, modeloInteiro: true).Grupos)
                    Add("L", g.Marca, g.Instancias.Select(v => v.Id),
                        g.Cenarios.Where(c => !c.Incompativel).Select(c => ApoiosVigas.Tentar(() => ApoiosVigas.Cargas(c.Entrada))));
            });
            Tentar("T", avisos, () =>
            {
                foreach (var g in LeitorVigasT.Ler(uidoc, LeitorVigasT.CarregarConfig(), modeloInteiro: true).Grupos)
                    Add("T", g.Marca, g.Instancias.Select(v => v.Id),
                        g.Cenarios.Where(c => !c.Incompleto).Select(c => ApoiosVigas.Tentar(() => ApoiosVigas.Cargas(c.Entrada))));
            });
            Tentar("I", avisos, () =>
            {
                foreach (var g in LeitorVigasI.Ler(uidoc, LeitorVigasI.CarregarConfig(), modeloInteiro: true).Grupos)
                    Add("I", g.Marca, g.Instancias.Select(v => v.Id),
                        (g.Bloqueio is null ? g.Cenarios.Where(c => !c.Incompleto).ToList() : new())
                        .Select(c => ApoiosVigas.Tentar(() => ApoiosVigas.Cargas(c.Entrada))));
            });
            Tentar("R", avisos, () =>
            {
                foreach (var g in LeitorVigasR.Ler(uidoc, LeitorVigasR.CarregarConfig(), modeloInteiro: true).Grupos)
                    Add("R", g.Marca, g.Instancias.Select(v => v.Id),
                        new[] { g.EntradaBase is { Vao: > 0 } e ? ApoiosVigas.Tentar(() => ApoiosVigas.Cargas(e)) : null });
            });
            Tentar("J", avisos, () =>
            {
                foreach (var g in LeitorVigasJ.Ler(uidoc, LeitorVigasJ.CarregarConfig(), modeloInteiro: true).Grupos)
                    Add(g.EhU ? "U" : "J", g.Marca, g.Instancias.Select(v => v.Id),
                        new[] { g.EntradaBase is { Vao: > 0 } e ? ApoiosVigas.Tentar(() => ApoiosVigas.Cargas(e)) : null });
            });
        }
        finally { uidoc.Selection.SetElementIds(sel); }
        return porPeca;
    }

    private static void Tentar(string tip, List<string> avisos, Action a)
    {
        try { a(); }
        catch (Exception ex) { avisos.Add($"vigas {tip}: cargas não lidas ({ex.Message}) — reação dessas vigas fica fora do Fz"); }
    }
}
