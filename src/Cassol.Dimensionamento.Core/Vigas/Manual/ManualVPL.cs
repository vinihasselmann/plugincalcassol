using Cassol.Dimensionamento.Core.Catalogo;
using Cassol.Dimensionamento.Core.Vigas.VPL;

namespace Cassol.Dimensionamento.Core.Vigas.Manual;

/// <summary>
/// Ajuste manual da VP-L (docs/22, AM-V0). Código novo em volta do otimizador/motor da L — nada da L é alterado
/// (trava tests/test_vpl_intocavel.py): usa <see cref="OtimizadorVPL.Montar"/>, <see cref="MotorVPL.Calcular"/>,
/// <see cref="OtimizadorVPL.Aprovado"/> e <see cref="OtimizadorVPL.MotivosReprovacao"/> como o otimizador.
/// </summary>
public static class ManualVPL
{
    public const string Marca = "MANUAL";

    /// <summary>
    /// AM3: seções do catálogo L (lista) — as candidatas do otimizador para o bw modelado (catálogo + modelada + L estendida)
    /// e, depois, as das outras larguras do catálogo; por bw e altura.
    /// </summary>
    public static List<SecaoL> Secoes(EntradaVPL b, ConfigOtimizador? cfg = null, CatalogoSecoes? catalogo = null)
    {
        cfg ??= new ConfigOtimizador();
        catalogo ??= CatalogoSecoes.Padrao;
        var lista = new List<SecaoL>(OtimizadorVPL.SequenciaSecoes(b, catalogo, cfg).Secoes);
        foreach (var bw in catalogo.LFixa.Select(s => s.Bw).Distinct().Where(bw => Math.Abs(bw - b.Bw) > 1e-6))
        {
            if (!OtimizadorVPL.MaxCamada.ContainsKey((int)Math.Round(bw, MidpointRounding.ToEven))) continue;
            lista.AddRange(OtimizadorVPL.SequenciaSecoes(b with { Bw = bw }, catalogo, cfg).Secoes.Where(s => s.Tipo != "modelada"));
        }
        return lista.GroupBy(s => (s.H, s.Bw)).Select(g => g.First()).OrderBy(s => s.Bw).ThenBy(s => s.H).ToList();
    }

    public static AvaliacaoManual<ResultadoOtimizacao> Avaliar(EntradaVPL b, SecaoL sec, ArmaduraManual a,
                                                                ConfigOtimizador? cfg = null, CatalogoSecoes? catalogo = null)
    {
        cfg ??= new ConfigOtimizador();
        int k = (int)Math.Round(sec.Bw, MidpointRounding.ToEven);
        if (!OtimizadorVPL.MaxCamada.TryGetValue(k, out var max))
            return new() { ErrosDetalhamento = new[] { $"bw {OtimizadorVPL.G(sec.Bw)} sem limites de camada cadastrados" } };
        var erros = RegrasDetalhamento.Validar(a, max, cfg.PhiBarraInf, true, $"bw {k}",
            $"L|{RegrasDetalhamento.R(sec.Bw)}|{RegrasDetalhamento.R(cfg.PhiCord)}|{RegrasDetalhamento.Phis(cfg.PhiBarraInf)}",
            () => OtimizadorVPL.LayoutsCache(sec.Bw, cfg).Select(l => (l.Cord, l.Barras, l.PhiBarras)));
        if (erros.Count > 0) return new() { ErrosDetalhamento = erros };

        var L = new LayoutVPL((int[])a.Cord.Clone(), (int[])a.Barras.Clone(), (double[])a.PhiBarras.Clone());
        var e = OtimizadorVPL.Montar(b, sec, L, cfg);
        ResultadoVPL r;
        try { r = MotorVPL.Calcular(e); }
        catch (Exception ex) when (ex is DivideByZeroException or ArgumentException)
        {
            return new() { ErrosDetalhamento = Array.Empty<string>(), Motivos = new[] { "cálculo inválido (#DIV/0! ou #NUM! na planilha)" } };
        }

        bool passa = OtimizadorVPL.Aprovado(r, L, cfg);
        var res = new ResultadoOtimizacao
        {
            Passou = passa, Modo = L.NCord > 0 ? "CP" : "CA", Secao = sec, Entrada = e, Calc = r, Layout = L,
            SecaoOriginal = OriginalNome(b, catalogo, cfg),
        };
        res.Mensagem = Mensagem(res.SecaoOriginal, sec.Nome, passa);
        if (!r.Check("ato_sup")) res.Avisos.Add(OtimizadorVPL.AvisoAtoSup);
        if (sec.Tipo == "estendida")
            res.Avisos.Add($"{sec.Nome} é uma L estendida acima do catálogo — conferir a forma");
        var motivos = OtimizadorVPL.MotivosReprovacao(r, L, cfg);
        if (!passa) res.Avisos.Add($"{Marca} — NÃO PASSA: {string.Join("; ", motivos)}");
        return new() { Resultado = res, Passa = passa, Motivos = motivos, TaxaPassiva = r.TxPassiva, TaxaProtendida = r.TxProt };
    }

    private static string OriginalNome(EntradaVPL b, CatalogoSecoes? catalogo, ConfigOtimizador cfg) =>
        OtimizadorVPL.SequenciaSecoes(b, catalogo, cfg).Secoes.FirstOrDefault(s => s.H == b.H && s.Bw == b.Bw)?.Nome ?? "";

    /// <summary>Mensagem do resultado manual (comum às tipologias).</summary>
    internal static string Mensagem(string original, string escolhida, bool passa) =>
        $"{Marca}{(escolhida != original && original.Length > 0 ? $": seção {escolhida} (modelada {original})" : $": seção {escolhida}")}" +
        (passa ? "" : " — NÃO PASSA");
}
