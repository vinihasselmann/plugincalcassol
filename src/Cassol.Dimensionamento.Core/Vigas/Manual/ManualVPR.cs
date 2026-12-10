using Cassol.Dimensionamento.Core.Vigas.VPR;

namespace Cassol.Dimensionamento.Core.Vigas.Manual;

/// <summary>
/// Ajuste manual da VP-R (docs/22, AM-V0) — seção livre (AM3: bw × h digitados; bw tem de ter limites de camada) e as
/// regras do otimizador da R: só barras → aprovação relaxada (<see cref="OtimizadorVPR.ConfigSoBarras"/>, RR2); protensão
/// só com bw ≥ BwMinProtensao.
/// </summary>
public static class ManualVPR
{
    public static AvaliacaoManual<ResultadoOtimizacaoR> Avaliar(EntradaVPR b, SecaoR sec, ArmaduraManual a, ConfigOtimizadorR? cfg = null)
    {
        cfg ??= new ConfigOtimizadorR();
        int k = (int)Math.Round(sec.Bw, MidpointRounding.ToEven);
        if (!(sec.H > 0)) return new() { ErrosDetalhamento = new[] { "altura inválida" } };
        if (!OtimizadorVPR.MaxCamada.TryGetValue(k, out var max))
            return new() { ErrosDetalhamento = new[] { $"bw {OtimizadorVPR.G(sec.Bw)} sem limites de camada cadastrados " +
                $"({string.Join(", ", OtimizadorVPR.MaxCamada.Keys)})" } };
        bool prot = sec.Bw >= cfg.BwMinProtensao;
        var erros = RegrasDetalhamento.Validar(a, max, cfg.PhiBarraInf, prot, $"bw {k}",
            $"R|{RegrasDetalhamento.R(sec.Bw)}|{RegrasDetalhamento.R(cfg.PhiCord)}|{RegrasDetalhamento.Phis(cfg.PhiBarraInf)}|" +
            RegrasDetalhamento.R(cfg.BwMinProtensao),
            () => OtimizadorVPR.Layouts(sec.Bw, cfg).Select(l => (l.Cord, l.Barras, l.PhiBarras)));
        if (!prot && a.NCord > 0) erros = erros.Select(x => x == "protensão não permitida nesta largura"
            ? $"protensão só com bw ≥ {OtimizadorVPR.G(cfg.BwMinProtensao)} (R)" : x).ToList();
        if (erros.Count > 0) return new() { ErrosDetalhamento = erros };

        var L = new LayoutVPR((int[])a.Cord.Clone(), (int[])a.Barras.Clone(), (double[])a.PhiBarras.Clone());
        var e = OtimizadorVPR.Montar(b, sec, L, cfg);
        ResultadoVPR r;
        try { r = MotorVPR.Calcular(e); }
        catch (Exception ex) when (ex is DivideByZeroException or ArgumentException)
        {
            return new() { Motivos = new[] { "cálculo inválido (#DIV/0! ou #NUM! na planilha)" } };
        }
        var cfgAp = L.NCord > 0 ? cfg : OtimizadorVPR.ConfigSoBarras(cfg);     // RR2
        bool passa = OtimizadorVPR.Aprovado(r, L, cfgAp);
        string original = b.Bw > 0 && b.H > 0 ? new SecaoR(b.Bw, b.H).Nome : "";
        var res = new ResultadoOtimizacaoR
        {
            Passou = passa, Modo = L.NCord > 0 ? "CP" : "CA", Secao = sec, SecaoEstrutural = sec, Entrada = e, Calc = r, Layout = L,
            SecaoOriginal = original, Mensagem = ManualVPL.Mensagem(original, sec.Nome, passa),
        };
        if (!r.Check("ato_sup")) res.Avisos.Add(OtimizadorVPR.AvisoAtoSup);
        if (L.NCord == 0 && !r.Check("montagem_inf")) res.Avisos.Add("só barras: σinf na montagem não exigida (regra da R)");
        if (sec.Bw < cfg.BwMin || sec.Bw > cfg.BwMax || sec.H < cfg.HMin || sec.H > cfg.HMax)
            res.Avisos.Add($"seção fora da faixa do otimizador (bw {OtimizadorVPR.G(cfg.BwMin)}–{OtimizadorVPR.G(cfg.BwMax)}, " +
                           $"h {OtimizadorVPR.G(cfg.HMin)}–{OtimizadorVPR.G(cfg.HMax)})");
        var motivos = OtimizadorVPR.MotivosReprovacao(r, L, cfgAp);
        if (!passa) res.Avisos.Add($"{ManualVPL.Marca} — NÃO PASSA: {string.Join("; ", motivos)}");
        return new() { Resultado = res, Passa = passa, Motivos = motivos, TaxaPassiva = r.TxPassiva, TaxaProtendida = r.TxProt };
    }
}
