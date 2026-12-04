namespace Cassol.Dimensionamento.Core.LajeAlveolar;

/// <summary>Um tipo de piso (FloorType) de uma marca, com os valores atuais dos parâmetros.</summary>
public sealed record TipoPisoLP(long TipoId, string Nome, int? NCabosAtual, double? DiametroAtualMm, double? VaoAtualCm,
                                double? ScAtual = null, string Lp = "");

/// <summary>
/// O que gravar num tipo de piso (J7b): cabos; LAJE-Vão só se pedido; LAJE-Sobrecarga se editada na janela (J19);
/// LpNova/EspessuraNovaCm quando a troca de LP foi aceita (J17: altera o próprio tipo — camada estrutural + Modelo).
/// </summary>
public sealed record GravacaoTipoLP(long TipoId, string Tipo, string Marca, int NCabos, double DiametroMm, double? VaoCm,
                                    int? NCabosAntes, double? DiametroAntesMm, double? VaoAntesCm,
                                    double? Sc = null, double? ScAntes = null,
                                    string? LpNova = null, double? EspessuraNovaCm = null, string LpAntes = "")
{
    public bool TrocaLp => LpNova is not null;
    public bool Muda => NCabos != NCabosAntes || DiametroMm != DiametroAntesMm || TrocaLp
                        || (VaoCm is double v && (VaoAntesCm is not double va || Math.Abs(v - va) > 1e-6))
                        || (Sc is double s && (ScAntes is not double sa || Math.Abs(s - sa) > 1e-6));
}

/// <summary>Uma marca para o plano: resultado do otimizador, tipos de piso e decisões da janela.</summary>
public sealed record MarcaParaGravar(ResultadoMarcaLP R, IReadOnlyList<TipoPisoLP> Tipos, bool Gravar, bool AceitarTroca);

/// <summary>
/// J7b — plano de gravação das lajes (sem Revit), regras RJ5/RJ6 + decisões do usuário 2026-12-04 (docs/12 J17–J19):
///  - passa e "Gravar" marcado → LAJE-Número/Diâmetro dos Cabos em todos os tipos da marca;
///  - não passa e "Aumentar LP?" aceito → altera o PRÓPRIO tipo: LP sugerida (camada estrutural + Modelo) + cabos da
///    sugestão (J17); o assento das vigas fica só como aviso;
///  - não passa sem troca → nada;
///  - LAJE-Vão = vão de cálculo só com gravarVao (J18); LAJE-Sobrecarga = SC usada no cálculo (J19 — grava se editada).
/// </summary>
public static class PlanoGravacaoLP
{
    public static List<GravacaoTipoLP> Montar(IEnumerable<MarcaParaGravar> marcas, bool gravarVao)
    {
        var r = new List<GravacaoTipoLP>();
        foreach (var (res, tipos, gravar, aceitar) in marcas)
        {
            int n; double d; string? lpNova = null; double? espNova = null;
            if (res.Passou && gravar && res.NCabos is int n0 && res.Diametro is double d0) (n, d) = (n0, d0);
            else if (!res.Passou && aceitar && res.SugestaoLp is string lp && res.SugestaoNCabos is int n1 && res.SugestaoDiametro is double d1)
                (n, d, lpNova, espNova) = (n1, d1, lp, OtimizadorLP.Espessura(lp));
            else continue;
            double? vao = gravarVao ? Math.Round(res.Vao * 100, 1) : null;
            foreach (var t in tipos.DistinctBy(t => t.TipoId))
                r.Add(new GravacaoTipoLP(t.TipoId, t.Nome, res.Marca, n, d, vao, t.NCabosAtual, t.DiametroAtualMm, t.VaoAtualCm,
                                         res.Sc, t.ScAtual, lpNova, espNova, t.Lp));
        }
        return r;
    }
}
