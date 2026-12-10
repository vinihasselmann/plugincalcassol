using System.Globalization;
using Cassol.Dimensionamento.Core.Vigas.VPJ;

namespace Cassol.Dimensionamento.Core.Vigas.Manual;

/// <summary>
/// Ajuste manual da calha J e da U (a U usa o motor da J — docs/20 §U1) (docs/22, AM-V0). Seção livre (AM3): bw e h
/// (lado menor) digitados; o lado maior acompanha (h + desnível modelado). Geometria do canal abaixo do mínimo (QC14) = aviso;
/// canal que não cabe (parede ou maciço ≤ 0) = erro.
/// </summary>
public static class ManualVPJ
{
    public static SecaoJ Secao(EntradaVPJ b, double bw, double h) => new(bw, h, h + (b.HMaior - b.H), "manual");

    public static AvaliacaoManual<ResultadoOtimizacaoJ> Avaliar(EntradaVPJ b, SecaoJ sec, ArmaduraManual a, ConfigOtimizadorJ? cfg = null)
    {
        cfg ??= new ConfigOtimizadorJ();
        int k = (int)Math.Round(sec.Bw, MidpointRounding.ToEven);
        var erros = new List<string>();
        if (!(sec.H > 0)) erros.Add("altura inválida");
        if ((sec.Bw - b.CanalTopo) / 2 <= 0) erros.Add("o canal não cabe na largura (parede ≤ 0)");
        if (sec.H - b.Capa - b.CanalProf <= 0) erros.Add("o canal não cabe na altura (maciço abaixo do canal ≤ 0)");
        if (!OtimizadorVPJ.MaxCamada.TryGetValue(k, out var max))
            erros.Add($"bw {OtimizadorVPJ.G(sec.Bw)} sem limites de camada cadastrados ({string.Join(", ", OtimizadorVPJ.MaxCamada.Keys)})");
        if (erros.Count > 0) return new() { ErrosDetalhamento = erros };
        erros = RegrasDetalhamento.Validar(a, max, cfg.PhiBarraInf, true, $"bw {k}",
            $"J|{RegrasDetalhamento.R(sec.Bw)}|{RegrasDetalhamento.R(cfg.PhiCord)}|{RegrasDetalhamento.Phis(cfg.PhiBarraInf)}",
            () => OtimizadorVPJ.Layouts(sec.Bw, cfg).Select(l => (l.Cord, l.Barras, l.PhiBarras)));
        if (erros.Count > 0) return new() { ErrosDetalhamento = erros };

        var L = new LayoutVPJ((int[])a.Cord.Clone(), (int[])a.Barras.Clone(), (double[])a.PhiBarras.Clone());
        var e = OtimizadorVPJ.Montar(b, sec, L, cfg);
        ResultadoVPJ r;
        try { r = MotorVPJ.Calcular(e); }
        catch (Exception ex) when (ex is DivideByZeroException or ArgumentException)
        {
            return new() { Motivos = new[] { "cálculo inválido (#DIV/0! ou #NUM! na planilha)" } };
        }
        bool passa = OtimizadorVPJ.Aprovado(r, L, cfg);
        string original = b.Bw > 0 && b.H > 0 ? new SecaoJ(b.Bw, b.H, b.HMaior, "modelada").TipoRevit : "";
        var res = new ResultadoOtimizacaoJ
        {
            Passou = passa, Modo = L.NCord > 0 ? "CP" : "CA", Secao = sec, Entrada = e, Calc = r, Layout = L,
            SecaoOriginal = original, Mensagem = ManualVPL.Mensagem(original, sec.TipoRevit, passa),
        };
        if (OtimizadorVPJ.LajeDeUmLadoSo(b)) res.Avisos.Add(OtimizadorVPJ.AvisoTorcao);
        if (!r.Check("ato_sup")) res.Avisos.Add(OtimizadorVPJ.AvisoAtoSup);
        if (!OtimizadorVPJ.GeometriaOk(b, sec.Bw, sec.H, cfg))
            res.Avisos.Add($"geometria abaixo do mínimo (parede ≥ {OtimizadorVPJ.G(cfg.ParedeMin)}, maciço ≥ {OtimizadorVPJ.G(cfg.HinfMin)} cm — QC14)");
        var motivos = Motivos(r, L, cfg);
        if (!passa) res.Avisos.Add($"{ManualVPL.Marca} — NÃO PASSA: {string.Join("; ", motivos)}");
        return new() { Resultado = res, Passa = passa, Motivos = motivos, TaxaPassiva = r.TxPassiva, TaxaProtendida = r.TxProt };
    }

    /// <summary>Motivos de reprovação da J — mesmos critérios de <see cref="OtimizadorVPJ.Aprovado"/> (a J não tem o método).</summary>
    public static List<string> Motivos(ResultadoVPJ r, LayoutVPJ L, ConfigOtimizadorJ cfg)
    {
        static string F1(double x) => x.ToString("0.0", CultureInfo.InvariantCulture);
        var m = cfg.Checks.Where(k => !r.Check(k)).Select(k => $"verificação {k} da planilha").ToList();
        if (r.TxPassiva > cfg.TaxaPassivaMax) m.Add($"taxa CA {F1(r.TxPassiva)} > {OtimizadorVPJ.G(cfg.TaxaPassivaMax)}");
        if (L.NCord == 0 && r.TxPassiva > cfg.TaxaPassivaMaxSemProtensao)
            m.Add($"taxa CA {F1(r.TxPassiva)} > {OtimizadorVPJ.G(cfg.TaxaPassivaMaxSemProtensao)} (sem protensão)");
        if (r.TxProt > cfg.TaxaProtendidaMax) m.Add($"taxa CP {F1(r.TxProt)} > {OtimizadorVPJ.G(cfg.TaxaProtendidaMax)}");
        if (r.MRU / r.Msd < cfg.MruMsdMin)
            m.Add($"MRU/Msd {(r.MRU / r.Msd).ToString("0.00", CultureInfo.InvariantCulture)} < {OtimizadorVPJ.G(cfg.MruMsdMin)}");
        if (OtimizadorVPJ.DistanciaFaixa(r, cfg) > 0)
            m.Add($"C143 {F1(r.C143)} fora da faixa H140 {F1(r.H140)} ± {OtimizadorVPJ.G(cfg.TolC143)}");
        return m;
    }
}
