using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Cassol.Dimensionamento.Core.Pilares;
using Cassol.Dimensionamento.Core.Pilares.Cargas;
using Cassol.Dimensionamento.Core.Pilares.Leitura;
using Cassol.Dimensionamento.Revit.Pilares;

namespace Cassol.Dimensionamento.Revit.Comandos;

/// <summary>
/// PI6a + PI4b (docs/21-plano-pilares.md) — "Diagnóstico pilares": lê o pórtico do corte (vista de corte ativa ou 2+ pilares
/// selecionados) — seção no plano (RP13), altura livre, faixa de vento (RP3), vigas apoiadas e face mínima (RP14) — e roda a
/// cadeia inteira com a fonte "plugin" das cargas verticais (reações das vigas com as entradas padrão + peso próprio, regras
/// da REV.09): pórtico (vento 2 sentidos + excentricidade RP6) → P-Calc (arranjo de menor custo, troca de seção RP14/RP15)
/// → TAXA-CA. SÓ LEITURA — nada é gravado; os pilares lidos ficam selecionados. Relatório completo em %TEMP%.
/// </summary>
[Transaction(TransactionMode.ReadOnly)]
public class DiagnosticoPilaresCmd : IExternalCommand
{
    private const string Titulo = "Cassol — Diagnóstico dos pilares";
    private static string F(double v, string fmt = "0.##") => v.ToString(fmt, CultureInfo.GetCultureInfo("pt-BR"));
    private static string F(double? v, string fmt = "0.##") => v is double d ? F(d, fmt) : "—";

    public Result Execute(ExternalCommandData dados, ref string mensagem, ElementSet elementos)
    {
        var uidoc = dados.Application.ActiveUIDocument;
        if (uidoc is null) { TaskDialog.Show(Titulo, "Abra um modelo antes."); return Result.Cancelled; }
        var doc = uidoc.Document;
        var cron = Stopwatch.StartNew();

        List<PilarModelo> pilares;
        List<VigaModelo> vigas;
        try { pilares = LeitorPilares.Pilares(doc); vigas = LeitorPilares.Vigas(doc); }
        catch (Exception ex) { TaskDialog.Show(Titulo, $"Falha na leitura:\n{ex.Message}"); return Result.Failed; }
        if (pilares.Count == 0)
        {
            TaskDialog.Show(Titulo, "Nenhum pilar Cassol (família CASSOL-PREO-Pilar*, com SEÇÃO-Largura/SEÇÃO-Altura) no modelo.");
            return Result.Cancelled;
        }
        var (origem, msg) = LeitorPilares.Plano(uidoc, pilares);
        if (origem is null) { TaskDialog.Show(Titulo, msg); return Result.Cancelled; }

        var r = LeitorPortico.Ler(origem.Plano, pilares, vigas, somente: origem.Somente);
        if (r.Pilares.Count == 0)
        {
            TaskDialog.Show(Titulo, $"{origem.Descricao}: nenhum pilar Cassol cortado pelo plano.");
            return Result.Cancelled;
        }
        double faixa = r.FaixaVentoM ?? new EntradaPortico().FaixaVento;
        var avisosCargas = new List<string>();
        double tLeitura = cron.Elapsed.TotalSeconds;

        // PI4b: cargas verticais pela fonte "plugin"
        var cargas = CargasVigasModelo.Ler(uidoc, avisosCargas);
        var fzs = CargasPilar.Montar(r, id => cargas.TryGetValue(id, out var c)
            ? ($"{c.Tipologia} {c.Marca}", c.Cenarios) : null, avisosCargas, ConfigPilares.Cobertura(avisosCargas));
        double tCargas = cron.Elapsed.TotalSeconds - tLeitura;

        while (true)
        {
            var avisosConfig = new List<string>();
            var limites = ConfigPilares.Carregar(avisosConfig);
            cron.Restart();
            // pórtico + P-Calc + troca de seção (só se todos têm altura livre)
            ResultadoDimPortico? dim = null;
            ResultadoPorticoCassol? soVento = null;
            string erro = "";
            if (r.Pilares.All(p => p.AlturaLivreCm is > 0))
            {
                try
                {
                    dim = OtimizadorPilar.DimensionarPortico(r.ParaPortico(faixa), r.Pilares.Select(p => p.Secao).ToList(),
                        r.Pilares.Select(p => (RegraSecoes?)limites.Aplicar(p.Regra())).ToList(),
                        (k, s) => { var f = CargasPilar.ComSecao(fzs[k], r.Pilares[k], s); return (f.FzMax, f.FzMin); },
                        (k, s) => fzs[k].MomentoTopo, paralelo: Math.Max(1, Environment.ProcessorCount));
                }
                catch (Exception ex)
                {
                    erro = ex.Message;
                    try { soVento = PorticoCassol.Calcular(r.ParaPortico(faixa)); } catch { /* fica sem */ }
                }
            }
            else erro = "algum pilar sem altura livre — só a leitura";
            cron.Stop();
            var rp = dim?.Portico ?? soVento;

            var resumo = new StringBuilder();
            var det = new StringBuilder();
            det.AppendLine($"{Titulo} — {doc.Title} — {DateTime.Now:yyyy-MM-dd HH:mm} — {origem.Descricao} — {cron.Elapsed.TotalSeconds:0.0} s " +
                           $"(leitura {tLeitura:0.0} s, cargas das vigas {tCargas:0.0} s) — {limites.Texto()}");
            det.AppendLine($"Plano: origem ({F(origem.Plano.OrigemX, "0.#")}; {F(origem.Plano.OrigemY, "0.#")}) cm, direção " +
                           $"({F(origem.Plano.DirX, "0.###")}; {F(origem.Plano.DirY, "0.###")})" +
                           (origem.Plano.XMin is double a && origem.Plano.XMax is double b ? $", região de corte {F(a, "0")}…{F(b, "0")} cm ignorada — linha inteira (PQ24)" : ""));
            var fach = new List<string>();
            if (r.VentoInicio) fach.Add($"{r.Pilares[0].Nome} (faixa {F(r.Pilares[0].FaixaVentoCm / 100)} m)");
            if (r.VentoFim && r.Pilares.Count > 1) fach.Add($"{r.Pilares[^1].Nome} (faixa {F(r.Pilares[^1].FaixaVentoCm / 100)} m)");
            det.AppendLine($"Vento (RP3): só nos pilares de fachada — {(fach.Count == 0 ? "NENHUM (os extremos do pórtico têm pilares além deles na linha)" : string.Join(" e ", fach))}; " +
                           $"80 kgf/m² × faixa do pilar × 0,7 (barlavento) / 0,4 (sotavento), nos 2 sentidos. Faixa sem medida → {F(faixa)} m.");
            if (dim is not null) det.AppendLine($"Pórtico ↔ seções: {dim.Iteracoes} rodada(s).");
            foreach (var av in r.Avisos.Concat(avisosCargas).Concat(avisosConfig)) det.AppendLine($"! {av}");
            if (erro.Length > 0) det.AppendLine($"! dimensionamento não feito: {erro}");
            det.AppendLine("Cargas verticais = fonte \"plugin\" (reações das vigas com as entradas PADRÃO da leitura + peso próprio; " +
                           "Fz máx = total × 1,1; Fz mín = permanente − 0,08 × área de influência) — comparar com a REV.09 (PI4b).");
            det.AppendLine();

            for (int k = 0; k < r.Pilares.Count; k++)
            {
                var p = r.Pilares[k];
                var secaoFinal = dim?.Secoes[k] ?? p.Secao;
                var fz = CargasPilar.ComSecao(fzs[k], p, secaoFinal);
                var rpil = dim?.Pilares[k];
                var fin = rpil?.Final;
                string res = rpil is null ? "—" : fin is null ? "NÃO ARMA em nenhuma seção" :
                    $"{fin.Secao.Nome}{(fin.Secao.Nome != p.Secao.Nome ? $" (modelo {p.Secao.Nome})" : "")} {fin.NBarras} Ø{F(fin.Fi * 10, "0.#")} " +
                    $"ρ {F(fin.Rho * 100, "0.00")} % TAXA {F(fin.Taxa, "0")}";
                resumo.AppendLine($"{(fin is not null && p.Avisos.Count == 0 ? "✓" : "!")} {p.Nome}: Fz {F(fz.FzMax, "0.0")}/{F(fz.FzMin, "0.0")} tf, " +
                                  $"M base {F(rp?.Pior[k].MBase, "0.0")} tf·m → {res}");

                det.AppendLine($"== {p.Nome} — id {p.Pilar.Id} — {p.Pilar.Familia} : {p.Pilar.Tipo}");
                det.AppendLine($"   posição {F(p.PosicaoCm, "0.#")} cm · seção b {F(p.BCm, "0.#")} (fora) × h {F(p.HCm, "0.#")} (no plano) cm" +
                               $" · SEÇÃO-Largura {F(p.Pilar.LarguraCm, "0.#")} / SEÇÃO-Altura {F(p.Pilar.AlturaCm, "0.#")}" +
                               (p.Pilar.DiametroCondutorCm is double dc ? $" · condutor Ø{F(dc * 10, "0")}" : ""));
                det.AppendLine($"   altura livre {F(p.AlturaLivreCm, "0.#")} cm ({p.OrigemAltura}) · PEÇA-Comprimento {F(p.Pilar.ComprimentoPecaCm, "0.#")}" +
                               $" · engastamento {F(p.Pilar.EngastamentoCm, "0.#")} · Comprimento {F(p.Pilar.ComprimentoCm, "0.#")} · base z {F(p.Pilar.ZBase, "0.#")} cm");
                det.AppendLine($"   pórticos vizinhos: antes {F(p.VizinhoAntesCm, "0.#")} cm, depois {F(p.VizinhoDepoisCm, "0.#")} cm → faixa {F(p.FaixaVentoCm, "0.#")} cm" +
                               $" · na linha do corte: antes {F(p.AoLongoAntesCm, "0.#")} cm, depois {F(p.AoLongoDepoisCm, "0.#")} cm" +
                               ((k == 0 && r.VentoInicio) || (k == r.Pilares.Count - 1 && r.VentoFim) ? " · FACHADA (recebe vento)" : " · interno (sem vento)"));
                det.AppendLine($"   vigas apoiadas: {(p.Vigas.Count == 0 ? "nenhuma" : string.Join("; ", p.Vigas.Select(v => $"{v.Marca} ({v.Familia.Replace(LeitorPilares.PrefixoVigas, "")}, bw {F(v.BwCm, "0.#")})")))}" +
                               $" → face mín. {F(Math.Max(20, p.BwVigasCm), "0.#")} cm");
                det.AppendLine($"   CARGAS (características, tf) — seção {secaoFinal.Nome}: peso próprio {F(fz.PesoProprio, "0.###")}");
                foreach (var c in fz.Cargas)
                    det.AppendLine($"      {c.Origem}: G1 {F(c.G1, "0.###")} · G2 {F(c.G2, "0.###")} · Q {F(c.Q, "0.###")}" +
                                   (c.ExcentricidadeM != 0 ? $" · e {F(c.ExcentricidadeM, "0.###")} m" : ""));
                det.AppendLine($"      permanente {F(fz.Permanente, "0.###")} · acidental {F(fz.Acidental, "0.###")} · total {F(fz.Total, "0.###")} · " +
                               $"área de influência {F(fz.AreaCoberturaM2, "0.##")} m² → sucção {F(fz.Succao, "0.###")}");
                det.AppendLine($"      Fz máx {F(fz.FzMax, "0.###")} · Fz mín {F(fz.FzMin, "0.###")} · M topo excentricidade {F(fz.MomentoTopo, "0.###")} tf·m");
                if (rp is not null)
                    foreach (var caso in rp.Casos)
                    {
                        var e = caso.Value[k];
                        det.AppendLine($"   {caso.Key}: M base {F(e.MBase, "0.###")} · M topo {F(e.MTopo, "0.###")} tf·m · V base {F(e.VBase, "0.###")} tf");
                    }
                if (rpil is not null)
                {
                    det.AppendLine($"   P-Calc — esforços: {string.Join(" | ", rpil.Esforcos.Select(x => string.Join("; ", x.Select(v => F(v, "0.##")))))} (N; Mx topo; My topo; Mx base; My base)");
                    foreach (var t in rpil.Tentativas)
                        det.AppendLine($"      {t.Secao.Nome}: {(t.Arma ? "ARMA" : "não")}" +
                                       (t.NBarras > 0 ? $" — {t.NBarras} Ø{F(t.Fi * 10, "0.#")} (As {F(t.AreaAs, "0.00")} cm², ρ {F(t.Rho * 100, "0.00")} %, TAXA {F(t.Taxa, "0")}, FS {F(t.FsMin, "0.00")})" : "") +
                                       (t.Motivo.Length > 0 ? $" — {t.Motivo}" : ""));
                    det.AppendLine($"   RESULTADO: {res}");
                }
                foreach (var av in p.Avisos) det.AppendLine($"   ! {av}");
                det.AppendLine();
            }

            string arq = Path.Combine(Path.GetTempPath(), $"Cassol diagnostico pilares - {DateTime.Now:yyyyMMdd-HHmmss}.txt");
            try { File.WriteAllText(arq, det.ToString(), new UTF8Encoding(true)); } catch (IOException) { arq = ""; }
            try { uidoc.Selection.SetElementIds(r.Pilares.Select(p => new ElementId(p.Pilar.Id)).ToList()); } catch { /* seleção é só conveniência */ }

            var td = new TaskDialog(Titulo)
            {
                MainInstruction = $"{origem.Descricao}: {r.Pilares.Count} pilar(es) — {limites.Texto()} — {cron.Elapsed.TotalSeconds:0} s (só leitura)",
                MainContent = resumo.ToString() +
                              (r.Avisos.Count + avisosCargas.Count > 0 ? "\n" + string.Join("\n", r.Avisos.Concat(avisosCargas).Take(8).Select(a => "! " + a)) : "") +
                              (erro.Length > 0 ? $"\n! {erro}" : "") +
                              "\n\nCargas = reações das vigas com as entradas padrão (fonte \"plugin\"); compare com a REV.09.",
                ExpandedContent = det.ToString(),
                FooterText = arq.Length > 0 ? $"Relatório: {arq}" : "",
            };
            td.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, $"Alterar os limites dos pilares (atual: {limites.Texto()})",
                "Salva para as próximas vezes (como os tetos das vigas) e recalcula.");
            td.AddCommandLink(TaskDialogCommandLinkId.CommandLink2, "Fechar");
            if (td.Show() != TaskDialogResult.CommandLink1) return Result.Succeeded;

            var padrao = LimitesPilares.Carregar(ConfigPilares.ArquivoPadrao, null);
            var j = new JanelaLimitesPilares(limites, padrao);
            if (j.ShowDialog() != true || j.Resultado is null) return Result.Succeeded;
            try
            {
                if (j.RestaurarPadrao) ConfigPilares.Restaurar();
                else ConfigPilares.Salvar(j.Resultado);
            }
            catch (Exception ex) { TaskDialog.Show(Titulo, $"Não foi possível salvar os limites:\n{ex.Message}"); return Result.Failed; }
        }
    }
}
