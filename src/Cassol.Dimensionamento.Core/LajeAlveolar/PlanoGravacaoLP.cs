using Cassol.Dimensionamento.Core.Renumerar;

namespace Cassol.Dimensionamento.Core.LajeAlveolar;

/// <summary>Um tipo de piso (FloorType) de uma marca, com os valores atuais dos parâmetros e os pisos que o usam.</summary>
public sealed record TipoPisoLP(long TipoId, string Nome, int? NCabosAtual, double? DiametroAtualMm, double? VaoAtualCm,
                                double? ScAtual = null, string Lp = "",
                                int? NAlveolosAtual = null, double? CompAlveolosAtualCm = null, double? TipoAlveolosAtualCm = null,
                                IReadOnlyList<long>? Pisos = null, double? TaxaCaAtual = null)
{
    public bool TemAlveolos => NAlveolosAtual is int n && n > 0;
}

/// <summary>
/// O que gravar num tipo de piso (J7b): cabos; LAJE-Vão só se pedido; LAJE-Sobrecarga se editada na janela (J19);
/// LpNova/EspessuraNovaCm quando a troca de LP foi aceita (J17: altera o tipo — camada estrutural + Modelo);
/// NAlveolos/CompAlveolosCm/TipoAlveolosCm quando a solução com alvéolos preenchidos foi aceita (JA5, RA5). Parâmetros da família
/// (usuário, 2026-12-08): comprimento em cm; quantidade = nº de alvéolos; tipo = espessura da LP (20, 26,5 …).
/// NomeDestino (JA5, usuário 2026-12-08): os pisos (Pisos) passam para o tipo com esse nome — achado ou duplicado do atual:
///  - com alvéolos: tipo próprio "LA01-LP26.5+2AP69cm";
///  - VoltarSemAlveolos: os pisos estão num tipo com alvéolos e a marca agora passa sem eles (ou a LP foi trocada) → tipo normal
///    da marca ("LA01-LP26.5 SC=2000" ou outro da mesma marca sem alvéolos), com os ALVEOLO-* zerados.
/// NomeDestino nulo = grava no próprio tipo (como antes).
/// TaxaCa (JC5, usuário 2026-12-08): TAXA-CA (kg/m²) da continuidade quando a solução da calculadora NBR foi aceita (0 sem γM).
/// </summary>
public sealed record GravacaoTipoLP(long TipoId, string Tipo, string Marca, int NCabos, double DiametroMm, double? VaoCm,
                                    int? NCabosAntes, double? DiametroAntesMm, double? VaoAntesCm,
                                    double? Sc = null, double? ScAntes = null,
                                    string? LpNova = null, double? EspessuraNovaCm = null, string LpAntes = "",
                                    int? NAlveolos = null, double? CompAlveolosCm = null, double? TipoAlveolosCm = null,
                                    int? NAlveolosAntes = null, double? CompAlveolosAntesCm = null, double? TipoAlveolosAntesCm = null,
                                    string? NomeDestino = null, bool VoltarSemAlveolos = false, IReadOnlyList<long>? Pisos = null,
                                    double? TaxaCa = null, double? TaxaCaAntes = null)
{
    public bool MudaTaxaCa => TaxaCa is double t && Math.Abs(t - (TaxaCaAntes ?? 0)) > 1e-6;
    public bool TrocaLp => LpNova is not null;
    public bool ComAlveolos => NAlveolos is not null;
    public bool TrocaTipo => NomeDestino is not null && NomeDestino != Tipo;
    public bool MudaAlveolos => ComAlveolos && (NAlveolos != NAlveolosAntes
                                                || TipoAlveolosAntesCm is not double ta || Math.Abs(TipoAlveolosCm!.Value - ta) > 1e-6
                                                || CompAlveolosAntesCm is not double ca || Math.Abs(CompAlveolosCm!.Value - ca) > 1e-6);
    public bool Muda => NCabos != NCabosAntes || DiametroMm != DiametroAntesMm || TrocaLp || MudaAlveolos || TrocaTipo || VoltarSemAlveolos || MudaTaxaCa
                        || (VaoCm is double v && (VaoAntesCm is not double va || Math.Abs(v - va) > 1e-6))
                        || (Sc is double s && (ScAntes is not double sa || Math.Abs(s - sa) > 1e-6));
}

/// <summary>Uma marca para o plano: resultado do otimizador, tipos de piso e decisões da janela.
/// AceitarTroca, AceitarContinuidade e AceitarAlveolos são exclusivos (a janela garante; se vierem juntos, vale nesta ordem — J15).</summary>
public sealed record MarcaParaGravar(ResultadoMarcaLP R, IReadOnlyList<TipoPisoLP> Tipos, bool Gravar, bool AceitarTroca,
                                     bool AceitarAlveolos = false, bool AceitarContinuidade = false);

/// <summary>
/// J7b — plano de gravação das lajes (sem Revit), regras RJ5/RJ6 + decisões do usuário 2026-12-04 (docs/12 J17–J19) e
/// 2026-12-08 (JA5, docs/17):
///  - passa e "Gravar" marcado → LAJE-Número/Diâmetro dos Cabos em todos os tipos da marca;
///  - não passa e "Aumentar LP?" aceito → altera o tipo: LP sugerida (camada estrutural + Modelo) + cabos da sugestão (J17);
///    o assento das vigas fica só como aviso;
///  - não passa e "Continuidade" aceita (JK2) → cabos da solução + TAXA-CA (kg/m², 2 casas) nos tipos da marca (tipo normal);
///  - não passa e "Alvéolos preenchidos" aceito → os pisos passam para o tipo próprio "LAxx-LPxx+nAPccm" (achado ou duplicado)
///    com os cabos da solução e ALVEOLO-Quantidade/Comprimento (cm, cada apoio, arredondado para cima)/Tipo (= espessura da LP);
///  - pisos num tipo com alvéolos e a marca passa (ou a LP é trocada) → voltam para o tipo normal da marca (aviso na janela);
///  - não passa sem nenhuma das duas → nada;
///  - LAJE-Vão = vão de cálculo só com gravarVao (J18); LAJE-Sobrecarga = SC usada no cálculo (J19 — grava se editada).
/// </summary>
public static class PlanoGravacaoLP
{
    /// <summary>Comprimento a preencher: m (planilha, W7) → cm inteiros, arredondado para cima (a favor da segurança).</summary>
    public static double ComprimentoGravadoCm(double m) => Math.Ceiling(Math.Round(m * 100, 6));

    public static List<GravacaoTipoLP> Montar(IEnumerable<MarcaParaGravar> marcas, bool gravarVao)
    {
        var r = new List<GravacaoTipoLP>();
        foreach (var (res, tipos, gravar, aceitar, aceitarAlv, aceitarCont) in marcas)
        {
            int n; double d; string? lpNova = null; double? espNova = null;
            SolucaoAlveolosLP? alv = null;
            double? taxaCa = null;
            if (res.Passou && gravar && res.NCabos is int n0 && res.Diametro is double d0) (n, d) = (n0, d0);
            else if (!res.Passou && aceitar && res.SugestaoLp is string lp && res.SugestaoNCabos is int n1 && res.SugestaoDiametro is double d1)
                (n, d, lpNova, espNova) = (n1, d1, lp, OtimizadorLP.Espessura(lp));
            else if (!res.Passou && aceitarCont && res.Continuidade is { } k)
                (n, d, taxaCa) = (k.NCabos, k.Diametro, Math.Round(k.TaxaCa, 2));   // JK2: tipo normal (pisos com AP voltam)
            else if (!res.Passou && aceitarAlv && res.Alveolos is { } a)
                // JC5: a calculadora NBR pode passar sem preencher (n = 0) → só os cabos, tipo normal (sem tipo AP)
                (n, d, alv, taxaCa) = (a.NCabos, a.Diametro, a.NAlveolos > 0 ? a : null, a.Nbr?.TaxaCa);
            else continue;
            double? vao = gravarVao ? Math.Round(res.Vao * 100, 1) : null;
            double espLp = OtimizadorLP.Espessura(res.Lp);
            double? compCm = alv is null ? null : ComprimentoGravadoCm(alv.Comprimento);
            foreach (var t in tipos.DistinctBy(t => t.TipoId))
            {
                string? destino = null;
                bool voltar = false;
                if (alv is not null) destino = Renumerador.NomeLajeAlveolos(res.Marca, espLp, alv.NAlveolos, compCm!.Value);
                else if (t.TemAlveolos) (destino, voltar) = (Renumerador.NomeLaje(res.Marca, espNova ?? espLp, res.Sc), true);
                r.Add(new GravacaoTipoLP(t.TipoId, t.Nome, res.Marca, n, d, vao, t.NCabosAtual, t.DiametroAtualMm, t.VaoAtualCm,
                                         res.Sc, t.ScAtual, lpNova, espNova, t.Lp,
                                         alv?.NAlveolos, compCm, alv is null ? null : espLp,
                                         t.NAlveolosAtual, t.CompAlveolosAtualCm, t.TipoAlveolosAtualCm,
                                         destino, voltar, t.Pisos ?? Array.Empty<long>(), taxaCa, t.TaxaCaAtual));
            }
        }
        return r;
    }
}
