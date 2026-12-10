using Cassol.Dimensionamento.Core.Vigas.VPI;

namespace Cassol.Dimensionamento.Core.Vigas.Manual;

/// <summary>Ajuste manual da VP-I (docs/22, AM-V0) — motor e regras do otimizador da I, sem alterá-los.</summary>
public static class ManualVPI
{
    /// <summary>AM3: candidatas do otimizador (catálogo do b modelado + modelada) e o resto do catálogo I; por b e altura.</summary>
    public static List<SecaoI> Secoes(EntradaVPI b, IReadOnlyList<SecaoI>? catalogo = null)
    {
        catalogo ??= OtimizadorVPI.CatalogoI;
        var lista = new List<SecaoI>(OtimizadorVPI.SequenciaSecoes(b, catalogo).Secoes);
        lista.AddRange(catalogo.Where(s => Math.Abs(s.Bw - b.Bw) > 1e-6
            && OtimizadorVPI.MaxCamada.ContainsKey((int)Math.Round(s.Bw, MidpointRounding.ToEven))));
        return lista.GroupBy(s => s.Geometria).Select(g => g.First())
                    .OrderBy(s => s.Bw).ThenBy(s => s.H).ThenBy(s => s.Area).ThenBy(s => s.Nome, StringComparer.Ordinal).ToList();
    }

    public static AvaliacaoManual<ResultadoOtimizacaoI> Avaliar(EntradaVPI b, SecaoI sec, ArmaduraManual a,
                                                                 ConfigOtimizadorI? cfg = null, IReadOnlyList<SecaoI>? catalogo = null)
    {
        cfg ??= new ConfigOtimizadorI();
        catalogo ??= OtimizadorVPI.CatalogoI;
        if (!(b.Capa >= 0)) return new() { ErrosDetalhamento = new[] { $"capa {OtimizadorVPI.G(b.Capa)} cm inválida (negativa)" } };
        int k = (int)Math.Round(sec.Bw, MidpointRounding.ToEven);
        if (!OtimizadorVPI.MaxCamada.TryGetValue(k, out var max))
            return new() { ErrosDetalhamento = new[] { $"b {OtimizadorVPI.G(sec.Bw)} (mesa inferior) sem limites de camada cadastrados" } };
        var erros = RegrasDetalhamento.Validar(a, max, cfg.PhiBarraInf, true, $"b {k}",
            $"I|{RegrasDetalhamento.R(sec.Bw)}|{RegrasDetalhamento.R(cfg.PhiCord)}|{RegrasDetalhamento.Phis(cfg.PhiBarraInf)}",
            () => OtimizadorVPI.Layouts(sec.Bw, cfg).Select(l => (l.Cord, l.Barras, l.PhiBarras)));
        if (erros.Count > 0) return new() { ErrosDetalhamento = erros };

        var L = new LayoutVPI((int[])a.Cord.Clone(), (int[])a.Barras.Clone(), (double[])a.PhiBarras.Clone());
        var e = OtimizadorVPI.Montar(b, sec, L, cfg);
        ResultadoVPI r;
        try { r = MotorVPI.Calcular(e); }
        catch (Exception ex) when (ex is DivideByZeroException or ArgumentException)
        {
            return new() { Motivos = new[] { "cálculo inválido (#DIV/0! ou #NUM! na planilha)" } };
        }
        bool passa = OtimizadorVPI.Aprovado(r, L, cfg);
        string original = OtimizadorVPI.SecaoDaEntrada(b, catalogo).Nome;
        var res = new ResultadoOtimizacaoI
        {
            Passou = passa, Modo = L.NCord > 0 ? "CP" : "CA", Secao = sec, Entrada = e, Calc = r, Layout = L, SecaoOriginal = original,
            Mensagem = ManualVPL.Mensagem(original, sec.Nome, passa),
        };
        if (!r.Checks["ato_sup"]) res.Avisos.Add(OtimizadorVPI.AvisoAtoSup);
        var motivos = OtimizadorVPI.MotivosReprovacao(r, L, cfg);
        if (!passa) res.Avisos.Add($"{ManualVPL.Marca} — NÃO PASSA: {string.Join("; ", motivos)}");
        return new() { Resultado = res, Passa = passa, Motivos = motivos, TaxaPassiva = r.TxPassiva, TaxaProtendida = r.TxProt };
    }
}
