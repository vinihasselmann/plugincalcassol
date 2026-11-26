using Autodesk.Revit.DB;
using Cassol.Dimensionamento.Core.Mapeamento;

namespace Cassol.Dimensionamento.Revit.Leitura;

/// <summary>Piso detectado em um lado da viga.</summary>
public sealed record LadoDetectado(PisoInfo? Piso, bool Ambiguo, string Detalhe, int Amostras);

/// <summary>Resultado da detecção para uma viga.</summary>
public sealed record DeteccaoPisos(LadoDetectado Esquerda, LadoDetectado Direita, string Status, string Mensagem);

/// <summary>
/// Detecta os pisos apoiados em cada lado da viga — mesma lógica do script Dynamo do app anterior
/// (calcvigas-main/revit_laje_viga_dynamo), mas sobre a categoria Pisos:
/// 5 amostras ao longo do eixo (15/35/50/65/85 %), ponto a meia largura + folga de cada lado,
/// sonda vertical ±tolerância contra os sólidos dos pisos; a marca mais votada vence; empate = AMBÍGUO.
/// "Esquerda" acompanha o sentido da curva da viga no Revit.
/// </summary>
public static class DetectorPisos
{
    public static readonly double[] Fracoes = { 0.15, 0.35, 0.50, 0.65, 0.85 };

    public static DeteccaoPisos Detectar(FamilyInstance viga, IReadOnlyList<PisoInfo> pisos, double meiaLarguraCm,
                                         double folgaCm = 5, double toleranciaVerticalCm = 150)
    {
        if (viga.Location is not LocationCurve lc)
            return new DeteccaoPisos(Vazio(), Vazio(), "ERRO", "A viga não possui LocationCurve.");
        var curva = lc.Curve;
        double desloc = RevitParametros.CmParaPes(meiaLarguraCm + folgaCm);
        double tolZ = RevitParametros.CmParaPes(toleranciaVerticalCm);
        var esq = new List<PisoInfo>();
        var dir = new List<PisoInfo>();
        foreach (var f in Fracoes)
        {
            var ponto = curva.Evaluate(f, true);
            var tang = curva.ComputeDerivatives(f, true).BasisX;
            var th = new XYZ(tang.X, tang.Y, 0);
            if (th.GetLength() < 1e-9)
                return new DeteccaoPisos(Vazio(), Vazio(), "ERRO", "Eixo da viga sem direção horizontal válida.");
            th = th.Normalize();
            var normal = new XYZ(-th.Y, th.X, 0);
            if (PisoNoPonto(ponto + normal * desloc, pisos, tolZ) is { } pe) esq.Add(pe);
            if (PisoNoPonto(ponto - normal * desloc, pisos, tolZ) is { } pd) dir.Add(pd);
        }
        var ladoE = Escolher(esq);
        var ladoD = Escolher(dir);
        string status = (ladoE.Ambiguo || ladoD.Ambiguo) ? "AMBIGUO"
                      : (ladoE.Piso is null && ladoD.Piso is null) ? "SEM_LAJE" : "OK";
        string msg = string.Join("; ", new[] { ladoE.Detalhe, ladoD.Detalhe }.Where(s => s.Length > 0));
        return new DeteccaoPisos(ladoE, ladoD, status, msg);
    }

    private static LadoDetectado Vazio() => new(null, false, "", 0);

    private static LadoDetectado Escolher(List<PisoInfo> amostras)
    {
        // agrupa por marca do tipo (várias peças/pisos com a mesma marca = mesma laje)
        var voto = Votacao.EscolherMaioria(amostras.Select(p => p.Rotulo));
        var piso = voto.Vencedor is null ? null : amostras.First(p => p.Rotulo == voto.Vencedor);
        return new LadoDetectado(piso, voto.Ambiguo, voto.Ambiguo ? $"empate: {voto.Detalhe}" : "", amostras.Count);
    }

    private static PisoInfo? PisoNoPonto(XYZ p, IReadOnlyList<PisoInfo> pisos, double tolZ)
    {
        double margem = RevitParametros.CmParaPes(2);
        PisoInfo? melhor = null;
        double melhorDist = double.MaxValue;
        foreach (var piso in pisos)
        {
            var b = piso.Caixa;
            if (p.X < b.Min.X - margem || p.X > b.Max.X + margem || p.Y < b.Min.Y - margem || p.Y > b.Max.Y + margem) continue;
            if (b.Max.Z < p.Z - tolZ || b.Min.Z > p.Z + tolZ) continue;
            var linha = Line.CreateBound(new XYZ(p.X, p.Y, p.Z - tolZ), new XYZ(p.X, p.Y, p.Z + tolZ));
            bool cruza = false;
            foreach (var s in piso.Solidos)
            {
                try
                {
                    if (s.IntersectWithCurve(linha, new SolidCurveIntersectionOptions()).SegmentCount > 0) { cruza = true; break; }
                }
                catch (Autodesk.Revit.Exceptions.InvalidOperationException) { /* sólido inválido: ignora */ }
            }
            if (!cruza) continue;
            double dist = (b.Min.Z <= p.Z && p.Z <= b.Max.Z) ? 0 : Math.Min(Math.Abs(p.Z - b.Min.Z), Math.Abs(p.Z - b.Max.Z));
            if (dist < melhorDist) { melhor = piso; melhorDist = dist; }
        }
        return melhor;
    }
}
