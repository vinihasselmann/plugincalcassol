using Cassol.Dimensionamento.Core.Catalogo;
using Cassol.Dimensionamento.Core.Vigas.VPT;

namespace Cassol.Dimensionamento.Core.Vigas.Manual;

/// <summary>Ajuste manual da VP-T (docs/22, AM-V0) — motor e regras do otimizador da T, sem alterá-los.</summary>
public static class ManualVPT
{
    /// <summary>AM3: candidatas do otimizador (catálogo do bw modelado + modelada) e o resto do catálogo T; por bw e altura.</summary>
    public static List<SecaoT> Secoes(EntradaVPT b, CatalogoSecoes? catalogo = null)
    {
        var lista = new List<SecaoT>(OtimizadorVPT.SequenciaSecoes(b, catalogo).Secoes);
        lista.AddRange(OtimizadorVPT.CatalogoT(catalogo).Where(s => Math.Abs(s.Bw - b.Bw) > 1e-6
            && OtimizadorVPT.MaxCamada.ContainsKey((int)Math.Round(s.Bw, MidpointRounding.ToEven))));
        return lista.GroupBy(s => (s.Bw, s.Hinf, s.H3)).Select(g => g.First())
                    .OrderBy(s => s.Bw).ThenBy(s => s.H).ThenBy(s => s.Area).ToList();
    }

    public static AvaliacaoManual<ResultadoOtimizacaoT> Avaliar(EntradaVPT b, SecaoT sec, ArmaduraManual a,
                                                                 ConfigOtimizadorT? cfg = null, CatalogoSecoes? catalogo = null)
    {
        cfg ??= new ConfigOtimizadorT();
        if (!(b.Capa >= 0)) return new() { ErrosDetalhamento = new[] { $"capa {OtimizadorVPT.G(b.Capa)} cm inválida (negativa)" } };
        var avisos = new List<string>();
        string original = OtimizadorVPT.SequenciaSecoes(b, catalogo).Secoes.FirstOrDefault(s => s.Hinf == b.H1 && s.H3 == b.H3)?.Nome ?? "";
        if (b.LajeE == "0" && b.LajeD == "0" && b.Capa == 0)            // SL-e, como o otimizador
        {
            b = b with { Capa = TabelasVPT.CapaZero };
            avisos.Add(OtimizadorVPT.AvisoCapaZero);
        }
        int k = (int)Math.Round(sec.Bw, MidpointRounding.ToEven);
        if (!OtimizadorVPT.MaxCamada.TryGetValue(k, out var max))
            return new() { ErrosDetalhamento = new[] { $"bw {OtimizadorVPT.G(sec.Bw)} sem limites de camada cadastrados" } };
        var erros = RegrasDetalhamento.Validar(a, max, cfg.PhiBarraInf, true, $"bw {k}",
            $"T|{RegrasDetalhamento.R(sec.Bw)}|{RegrasDetalhamento.R(cfg.PhiCord)}|{RegrasDetalhamento.Phis(cfg.PhiBarraInf)}",
            () => OtimizadorVPT.Layouts(sec.Bw, cfg).Select(l => (l.Cord, l.Barras, l.PhiBarras)));
        if (erros.Count > 0) return new() { ErrosDetalhamento = erros };

        var L = new LayoutVPT((int[])a.Cord.Clone(), (int[])a.Barras.Clone(), (double[])a.PhiBarras.Clone());
        var e = OtimizadorVPT.Montar(b, sec, L, cfg);
        ResultadoVPT r;
        try { r = MotorVPT.Calcular(e); }
        catch (Exception ex) when (ex is DivideByZeroException or ArgumentException)
        {
            return new() { Motivos = new[] { "cálculo inválido (#DIV/0! ou #NUM! na planilha)" } };
        }
        bool passa = OtimizadorVPT.Aprovado(r, L, cfg);
        var res = new ResultadoOtimizacaoT
        {
            Passou = passa, Modo = L.NCord > 0 ? "CP" : "CA", Secao = sec, Entrada = e, Calc = r, Layout = L, SecaoOriginal = original,
            Mensagem = ManualVPL.Mensagem(original, sec.Nome, passa),
        };
        res.Avisos.AddRange(avisos);
        if (!r.Checks["ato_sup"]) res.Avisos.Add(OtimizadorVPT.AvisoAtoSup);
        var motivos = OtimizadorVPT.MotivosReprovacao(r, L, cfg);
        if (!passa) res.Avisos.Add($"{ManualVPL.Marca} — NÃO PASSA: {string.Join("; ", motivos)}");
        return new() { Resultado = res, Passa = passa, Motivos = motivos, TaxaPassiva = r.TxPassiva, TaxaProtendida = r.TxProt };
    }
}
