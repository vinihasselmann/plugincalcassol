using System.IO;
using Cassol.Dimensionamento.Core.LajeAlveolar;
using Cassol.Dimensionamento.Core.Memorial;
using Cassol.Dimensionamento.Core.Vigas.Apoios;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Revit.LajeAlveolar;
using Cassol.Dimensionamento.Revit.UI.Unificada;

namespace Cassol.Dimensionamento.Revit.Memorial;

/// <summary>Um memorial a gerar: a planilha é montada só na hora de gravar (Gerar).</summary>
public sealed record ItemMemorial(TipologiaMemorial Tipologia, InfoMemorial Info, Func<InfoMemorial, byte[]> Gerar, string NomeArquivo);

public sealed record ResultadoMemoriais(int Gerados, string Pasta, string Resumo, IReadOnlyList<string> Ignoradas, IReadOnlyList<string> Erros);

/// <summary>
/// Etapa 8 (docs/15-memoriais.md, ME3/ME4): monta os memoriais a partir do que está nas janelas (solução final de cada marca,
/// com as entradas editadas) e grava "&lt;Marca&gt; - &lt;tipologia&gt;.xlsx" + "Resumo memoriais.xlsx". Só lê os view-models.
/// </summary>
public static class MontadorMemoriais
{
    public static string Versao => App.Versao;

    /// <summary>Pasta padrão: "Memoriais AAAA-MM-DD HHMM" ao lado do .rvt (ou em Documentos, se o modelo não foi salvo).</summary>
    public static string PastaPadrao(string caminhoModelo)
    {
        string baseDir = string.IsNullOrEmpty(caminhoModelo)
            ? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) : Path.GetDirectoryName(caminhoModelo)!;
        return Path.Combine(baseDir, $"Memoriais {DateTime.Now:yyyy-MM-dd HHmm}");
    }

    private static string Resultado(StatusLinha s, string statusTexto, string protensao) =>
        statusTexto + (s == StatusLinha.Passa && protensao.Length > 0 ? $" ({protensao})" : "");

    private static IReadOnlyList<string> Obs(StatusLinha s, string mensagem) =>
        s == StatusLinha.NaoPassa
            ? new[] { "NÃO PASSA — a planilha mostra a melhor tentativa do plugin." + (mensagem.Length > 0 ? " " + mensagem : "") }
            : Array.Empty<string>();

    /// <summary>Marcas dimensionadas das abas L, T, I e R (PASSA ou NÃO PASSA com tentativa). Pendentes/erros vão para "ignoradas".</summary>
    public static List<ItemMemorial> DeVigas(VmTodas vm, string obra, List<string> ignoradas)
    {
        var itens = new List<ItemMemorial>();
        // vigas apoiadas (2026-12-07): reação com a solução final da marca apoiada (seção dimensionada); fora da janela = leitura
        var finais = new Dictionary<(string, string), IReadOnlyList<CargasViga>>();
        void Final(string tip, string marca, Func<CargasViga> f) { if (ApoiosVigas.Tentar(f) is { } c) finais[(tip, marca)] = new[] { c }; }
        foreach (var l in vm.DL?.Linhas ?? Enumerable.Empty<UI.VmLinha>())
            if (l.Resultado?.Escolhido?.Resultado.Entrada is { } e) Final("L", l.Grupo.Marca, () => ApoiosVigas.Cargas(e));
        foreach (var l in vm.DT?.Linhas ?? Enumerable.Empty<VPT.UI.VmLinhaT>())
            if (l.Resultado?.Escolhido?.Resultado.Entrada is { } e) Final("T", l.Grupo.Marca, () => ApoiosVigas.Cargas(e));
        foreach (var l in vm.DI?.Linhas ?? Enumerable.Empty<VPI.UI.VmLinhaI>())
            if (l.Resultado?.Escolhido?.Resultado.Entrada is { } e) Final("I", l.Grupo.Marca, () => ApoiosVigas.Cargas(e));
        foreach (var l in vm.DR?.Linhas ?? Enumerable.Empty<VPR.UI.VmLinhaR>())
            if (l.Resultado?.Resultado?.Entrada is { } e) Final("R", l.Grupo.Marca, () => ApoiosVigas.Cargas(e));
        IReadOnlyList<string> Apoiadas(string tip, string marca) =>
            vm.Apoios?.Linhas(tip, marca, (t, m) => finais.TryGetValue((t, m), out var c) ? c : null) ?? Array.Empty<string>();
        foreach (var l in vm.DL?.Linhas ?? Enumerable.Empty<UI.VmLinha>())
        {
            var r = l.R;
            if (l.Resultado?.Escolhido?.Resultado.Entrada is not { } e) { ignoradas.Add($"L {l.Rotulo}: {r.StatusTexto} {r.Mensagem}".TrimEnd()); continue; }
            var (at, pa) = Memoriais.Armaduras(e);
            var info = new InfoMemorial
            {
                Obra = obra, Marca = l.Grupo.Marca, NPecas = l.NPecas, Secao = r.SecaoFinal, Laje = $"{r.LajeEscolhida} {e.Laje}".Trim(),
                VaoM = e.Vao, ArmaduraAtiva = at, ArmaduraPassiva = pa, TaxaCP = r.TaxaCP, TaxaCA = r.TaxaCA,
                Resultado = Resultado(r.Status, r.StatusTexto, r.Protensao), Avisos = r.TodosAvisos, Observacoes = Obs(r.Status, r.Mensagem),
                Versao = Versao, VigasApoiadas = Apoiadas("L", l.Grupo.Marca),
            };
            itens.Add(new ItemMemorial(TipologiaMemorial.L, info, i => Memoriais.Gerar(e, i), Memoriais.NomeArquivoViga(info.Marca, TipologiaMemorial.L, e.Bw, e.H)));
        }
        foreach (var l in vm.DT?.Linhas ?? Enumerable.Empty<VPT.UI.VmLinhaT>())
        {
            var r = l.R;
            if (l.Resultado?.Escolhido?.Resultado.Entrada is not { } e) { ignoradas.Add($"T {l.Rotulo}: {r.StatusTexto} {r.Mensagem}".TrimEnd()); continue; }
            var (at, pa) = Memoriais.Armaduras(e);
            var info = new InfoMemorial
            {
                Obra = obra, Marca = l.Grupo.Marca, NPecas = l.NPecas, Secao = r.SecaoFinal, Laje = $"{e.LajeE} | {e.LajeD}",
                VaoM = e.Vao, ArmaduraAtiva = at, ArmaduraPassiva = pa, TaxaCP = r.TaxaCP, TaxaCA = r.TaxaCA,
                Resultado = Resultado(r.Status, r.StatusTexto, r.Protensao), Avisos = r.TodosAvisos, Observacoes = Obs(r.Status, r.Mensagem),
                Versao = Versao, VigasApoiadas = Apoiadas("T", l.Grupo.Marca),
            };
            itens.Add(new ItemMemorial(TipologiaMemorial.T, info, i => Memoriais.Gerar(e, i), Memoriais.NomeArquivoViga(info.Marca, TipologiaMemorial.T, e.Bw, e.H1 + e.H2 + e.H3)));
        }
        foreach (var l in vm.DI?.Linhas ?? Enumerable.Empty<VPI.UI.VmLinhaI>())
        {
            var r = l.R;
            if (l.Resultado?.Escolhido?.Resultado.Entrada is not { } e) { ignoradas.Add($"I {l.Rotulo}: {r.StatusTexto} {r.Mensagem}".TrimEnd()); continue; }
            var (at, pa) = Memoriais.Armaduras(e);
            var info = new InfoMemorial
            {
                Obra = obra, Marca = l.Grupo.Marca, NPecas = l.NPecas, Secao = r.SecaoFinal, Laje = $"{e.LajeE} | {e.LajeD}",
                VaoM = e.Vao, ArmaduraAtiva = at, ArmaduraPassiva = pa, TaxaCP = r.TaxaCP, TaxaCA = r.TaxaCA,
                Resultado = Resultado(r.Status, r.StatusTexto, r.Protensao), Avisos = r.TodosAvisos, Observacoes = Obs(r.Status, r.Mensagem),
                Versao = Versao, VigasApoiadas = Apoiadas("I", l.Grupo.Marca),
            };
            itens.Add(new ItemMemorial(TipologiaMemorial.I, info, i => Memoriais.Gerar(e, i), Memoriais.NomeArquivoViga(info.Marca, TipologiaMemorial.I, e.Bw, e.H1 + e.H2 + e.H3 + e.H4 + e.H5)));
        }
        foreach (var l in vm.DR?.Linhas ?? Enumerable.Empty<VPR.UI.VmLinhaR>())
        {
            var r = l.R;
            if (l.Resultado?.Resultado?.Entrada is not { } e) { ignoradas.Add($"R {l.Rotulo}: {r.StatusTexto} {r.Mensagem}".TrimEnd()); continue; }
            var (at, pa) = Memoriais.Armaduras(e);
            var info = new InfoMemorial
            {
                Obra = obra, Marca = l.Grupo.Marca, NPecas = l.NPecas, Secao = r.SecaoFinal, Laje = e.Laje == "0" ? "sem laje" : e.Laje,
                VaoM = e.Vao, ArmaduraAtiva = at, ArmaduraPassiva = pa, TaxaCP = r.TaxaCP, TaxaCA = r.TaxaCA,
                Resultado = Resultado(r.Status, r.StatusTexto, r.Protensao), Avisos = r.TodosAvisos, Observacoes = Obs(r.Status, r.Mensagem),
                Versao = Versao, VigasApoiadas = Apoiadas("R", l.Grupo.Marca),
            };
            itens.Add(new ItemMemorial(TipologiaMemorial.R, info, i => Memoriais.Gerar(e, i), Memoriais.NomeArquivoViga(info.Marca, TipologiaMemorial.R, e.Bw, e.H)));
        }
        return itens;
    }

    /// <summary>Marcas de laje LP com resultado (passa ou não passa).</summary>
    public static List<ItemMemorial> DeLajes(VmLajes vm, string obra, List<string> ignoradas)
    {
        var itens = new List<ItemMemorial>();
        foreach (var m in vm.Marcas)
        {
            if (m.Resultado is not { } r) { ignoradas.Add($"LP {m.Rotulo}: {m.ResultadoTexto}"); continue; }
            var e = new EntradaLP(r.Sc, r.Vao, r.Capa);
            var obs = new List<string>();
            if (!r.Passou)
                obs.Add((r.Alveolos?.Nbr is not null ? "Não passa pela tabela. " : "NÃO PASSA. ") + string.Join("; ", r.Motivos) + (r.SugestaoLp is null ? "" : $" Sugestão: {m.Sugestao}"));
            // Usuário 2026-12-08: passa sem a calculadora → planilha simples; precisa da calculadora NBR (alvéolos/continuidade,
            // LP20/LP26,5) → o memorial é a planilha PREENCHIM+CONT preenchida (se embutida neste build).
            var nbr = !r.Passou ? r.Alveolos?.Nbr : null;
            bool usaNbr = nbr is not null && Memoriais.TemModeloNbr(r.Lp);
            if (!r.Passou && r.Alveolos is { } alv)
            {
                if (nbr is not null)
                    obs.Add($"Solução pela {alv.Metodo}: {alv.Texto} — sobrecarga crítica {Memoriais.F(Math.Round(nbr.Critica, 2))} ≥ " +
                            $"0,98·{Memoriais.F(Math.Round(nbr.Solicitante, 2))} kN/m² (q {Memoriais.F(nbr.Q)} + g3 {Memoriais.F(nbr.G3)}; " +
                            $"γM,A {Memoriais.F(nbr.GamaA)}, γM,B {Memoriais.F(nbr.GamaB)}" +
                            (nbr.TaxaCa > 0 ? $"; TAXA-CA {Memoriais.F(nbr.TaxaCa)} kg/m²" : "") + ")." +
                            (usaNbr ? " Esta planilha é a calculadora PREENCHIM+CONT (decisão do plugin: cortante COM preenchimento — a caixa " +
                                      "E34 da planilha usa a cortante sem preenchimento)." :
                                      " A planilha da calculadora não está embutida neste build — memorial pela planilha simples."));
                else
                    obs.Add($"Alternativa com alvéolos preenchidos: {alv.Texto} — VRk {Memoriais.F(alv.VrkFabrica)} ≥ V {Memoriais.F(alv.V)} kgf/m " +
                            "(planilha \"LAJES DIMENSIONAMENTO A CORTANTE\").");
            }
            if (nbr is null) obs.Add("Continuidade não considerada (só pela calculadora NBR, LP20/LP26,5, quando a tabela não passa).");
            if (r.Capa != 5 || r.Lp == "LP32")   // JQ10 (2026-12-07): plugin usa a tabela de esforços na capa real
                obs.Add($"A escolha do plugin usa a tabela de esforços da Cassol na capa real ({Memoriais.F(r.Capa)} cm); a planilha escolhe " +
                        "pela tabela de capa 5 (LP32: capa 7) — a célula J da planilha pode divergir.");
            var info = new InfoMemorial
            {
                Obra = obra, Marca = m.Marca.Marca, NPecas = m.NPisos, Secao = r.Lp, Laje = $"{r.Lp} SC {Memoriais.F(r.Sc)} kgf/m² · capa {Memoriais.F(r.Capa)} cm",
                VaoM = r.Vao,
                ArmaduraAtiva = usaNbr ? $"{r.Alveolos!.NCabos} cabos Ø{Memoriais.F(r.Alveolos.Diametro)}" +
                                         (r.Alveolos.NAlveolos > 0 ? $" + {r.Alveolos.NAlveolos} alvéolos preenchidos" : "")
                              : r.NCabos is int n ? $"{n} cabos Ø{Memoriais.F(r.Diametro ?? 0)}" : "—",
                TaxaCA = usaNbr && nbr!.TaxaCa > 0 ? nbr.TaxaCa : null,
                Resultado = r.Passou ? $"PASSA ({r.Escolha})" : usaNbr ? "PASSA pela calculadora NBR (tabela não passa)" : "NÃO PASSA", Avisos = r.Avisos.Concat(m.Marca.Avisos).ToList(), Observacoes = obs,
                Versao = Versao,
            };
            itens.Add(new ItemMemorial(TipologiaMemorial.LP, info, i => usaNbr ? Memoriais.GerarNbr(nbr!, i) : Memoriais.Gerar(e, i), Memoriais.NomeArquivoLaje(info.Marca, r.Lp, r.Sc, r.Vao)));
        }
        return itens;
    }

    /// <summary>Grava os memoriais e o resumo na pasta (criada se não existir). Arquivo aberto no Excel → erro daquele item.</summary>
    public static ResultadoMemoriais Gravar(IReadOnlyList<ItemMemorial> itens, string pasta, string obra, IReadOnlyList<string> ignoradas,
                                            IProgress<(int Feitos, int Total)>? progresso = null)
    {
        Directory.CreateDirectory(pasta);
        var erros = new List<string>();
        var resumo = new List<Memoriais.LinhaResumo>();
        var nomes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int feitos = 0;
        foreach (var it in itens)
        {
            string nome = it.NomeArquivo;
            for (int k = 2; !nomes.Add(nome); k++) nome = Path.GetFileNameWithoutExtension(it.NomeArquivo) + $" ({k}).xlsx";   // mesma marca/seção repetida
            var info = it.Info with { Data = DateTime.Now };
            try
            {
                File.WriteAllBytes(Path.Combine(pasta, nome), it.Gerar(info));
                resumo.Add(new Memoriais.LinhaResumo(it.Tipologia, info, nome));
            }
            catch (Exception ex) { erros.Add($"{nome}: {ex.Message}"); }
            progresso?.Report((++feitos, itens.Count));
        }
        string caminhoResumo = Path.Combine(pasta, "Resumo memoriais.xlsx");
        try { File.WriteAllBytes(caminhoResumo, Memoriais.Resumo(obra, resumo, Versao, DateTime.Now)); }
        catch (Exception ex) { erros.Add($"Resumo memoriais.xlsx: {ex.Message}"); caminhoResumo = ""; }
        return new ResultadoMemoriais(resumo.Count, pasta, caminhoResumo, ignoradas, erros);
    }

    public static string Mensagem(ResultadoMemoriais r)
    {
        var sb = new System.Text.StringBuilder($"{r.Gerados} memorial(is) gerado(s) em:\n{r.Pasta}");
        if (r.Resumo.Length > 0) sb.Append("\n+ Resumo memoriais.xlsx");
        sb.Append("\n\nAbra no Excel: as fórmulas recalculam ao abrir (a planilha pode pedir para salvar ao fechar).");
        if (r.Ignoradas.Count > 0)
            sb.Append($"\n\nSem memorial ({r.Ignoradas.Count} — não dimensionadas ou com erro):\n• " + string.Join("\n• ", r.Ignoradas.Take(15)) +
                      (r.Ignoradas.Count > 15 ? $"\n… e mais {r.Ignoradas.Count - 15}" : ""));
        if (r.Erros.Count > 0)
            sb.Append("\n\nERROS (arquivo aberto no Excel?):\n• " + string.Join("\n• ", r.Erros.Take(10)));
        return sb.ToString();
    }
}
