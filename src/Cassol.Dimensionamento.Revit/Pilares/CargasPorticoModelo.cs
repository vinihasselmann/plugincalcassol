using Autodesk.Revit.UI;
using Cassol.Dimensionamento.Core.Pilares.Cargas;
using Cassol.Dimensionamento.Core.Pilares.Leitura;

namespace Cassol.Dimensionamento.Revit.Pilares;

/// <summary>Cargas dos pilares do pórtico lidas do modelo.</summary>
/// <param name="Rev09">PI4c (fonte das cargas = REV.09 montada do modelo — RP5, usuário 2026-12-11): entradas automáticas.</param>
/// <param name="Excentricidade">FzPilar das reações das vigas — só para o momento de excentricidade no topo (RP6).</param>
public sealed record CargasPortico(List<CargasRev09> Rev09, List<FzPilar> Excentricidade);

public static class CargasPorticoModelo
{
    public static CargasPortico Ler(UIDocument uidoc, LeituraPortico r, IReadOnlyList<PilarModelo> pilares,
                                    IReadOnlyList<VigaModelo> vigas, List<string> avisos)
    {
        var doc = uidoc.Document;
        var cargas = CargasVigasModelo.Ler(uidoc, avisos);
        var fzs = CargasPilar.Montar(r, id => cargas.TryGetValue(id, out var c) ? ($"{c.Tipologia} {c.Marca}", c.Cenarios) : null,
                                     new List<string>());
        var lajes = LajesPilares.Ler(doc, avisos);
        var porId = vigas.ToDictionary(v => v.Id);
        VigaRev09? Viga(long id)
        {
            if (!porId.TryGetValue(id, out var v) || v.SecaoM2 is not double s || v.ComprimentoM is not double cm) return null;
            if (!cargas.TryGetValue(id, out var c) || c.Cenarios.Count == 0) return null;
            return new VigaRev09($"{c.Tipologia} {c.Marca}{(c.Salvas ? "" : " (entr. padrão)")}", s, cm, CargasRev09Modelo.Vsd(c.Cenarios));
        }
        var cob = ConfigPilares.Cobertura(avisos);
        var rev = Enumerable.Range(0, r.Pilares.Count)
            .Select(k => CargasRev09Modelo.Montar(r, k, pilares, lajes, Viga, cob)).ToList();
        return new CargasPortico(rev, fzs);
    }
}
