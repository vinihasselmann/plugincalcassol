using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Cassol.Dimensionamento.Revit.LajeAlveolar;

namespace Cassol.Dimensionamento.Revit.Comandos;

/// <summary>
/// J7a (docs/12-plano-lajes.md) — "Diagnóstico lajes": mede o vão de cálculo de cada piso LP na geometria (maior
/// comprimento de peça entre vigas na altura da laje) e mostra, por Marca de tipo, o vão, os comprimentos encontrados e o
/// resultado do OtimizadorLP. Seleção (pisos) ou modelo inteiro. SÓ LEITURA — nada é gravado. Relatório completo em %TEMP%.
/// </summary>
[Transaction(TransactionMode.ReadOnly)]
public class DiagnosticoLajesCmd : IExternalCommand
{
    private const string Titulo = "Cassol — Diagnóstico das lajes";
    private static string F(double v) => v.ToString("0.#", CultureInfo.GetCultureInfo("pt-BR"));

    public Result Execute(ExternalCommandData dados, ref string mensagem, ElementSet elementos)
    {
        var uidoc = dados.Application.ActiveUIDocument;
        if (uidoc is null) { TaskDialog.Show(Titulo, "Abra um modelo antes."); return Result.Cancelled; }
        var doc = uidoc.Document;
        var sel = uidoc.Selection.GetElementIds();

        List<MarcaLP> marcas;
        var cron = Stopwatch.StartNew();
        try { marcas = LeitorLajes.Ler(doc, sel.Count > 0 ? sel : null); }
        catch (Exception ex) { TaskDialog.Show(Titulo, $"Falha na leitura das lajes:\n{ex.Message}"); return Result.Failed; }
        cron.Stop();
        if (marcas.Count == 0)
        {
            TaskDialog.Show(Titulo, (sel.Count > 0 ? "Nenhum piso LP na seleção." : "Nenhum piso LP no modelo.") +
                                    "\n(Piso cujo tipo tem Modelo LPxx e LAJE-Sobrecarga preenchida.)");
            return Result.Cancelled;
        }

        var resumo = new StringBuilder();
        var det = new StringBuilder();
        det.AppendLine($"{Titulo} — {doc.Title} — {DateTime.Now:yyyy-MM-dd HH:mm} — {(sel.Count > 0 ? "seleção" : "modelo inteiro")} — {cron.Elapsed.TotalSeconds:0.0} s");
        foreach (var m in marcas)
        {
            var r = m.Resultado;
            string vao = r is null ? "?" : $"{F(r.Vao * 100)} cm";
            string res = r is null ? "não dimensionada" : r.Passou ? $"{r.Escolha}" : $"NÃO PASSA{(r.SugestaoLp is null ? "" : $" → sugere {r.SugestaoLp} {r.SugestaoEscolha}")}";
            string lp = m.Pisos[0].Lp;
            resumo.AppendLine($"{(r?.Passou == true ? "✓" : "✗")} {(m.Marca.Length > 0 ? m.Marca : "(sem marca)")} {lp} SC={F(m.Pisos[0].Sc ?? 0)}: " +
                              $"{m.Pisos.Count} piso(s), vão {vao} → {res}");

            det.AppendLine();
            det.AppendLine($"== {m.Marca} — {lp}, SC {F(m.Pisos[0].Sc ?? 0)} kgf/m², capa {F(m.Pisos[0].CapaCm ?? 0)} cm — {m.Pisos.Count} piso(s)");
            if (r is not null) det.AppendLine($"   resultado: {r.Mensagem}");
            if (r is not null) det.AppendLine($"   q {F(r.Q)} kgf/m² · M {F(r.Msd)} kgf·m/m · V {F(r.Vsd)} kgf/m (vão {F(r.Vao)} m)");
            foreach (var a in m.Avisos.Concat(r?.Avisos ?? new List<string>())) det.AppendLine($"   ! {a}");
            foreach (var p in m.Pisos)
            {
                var md = p.Medicao;
                det.AppendLine($"   piso {p.Id} ({p.Tipo}, {F(p.AreaM2)} m²): vão medido {(md.VaoCm is double v ? F(v) + " cm" : "—")}" +
                               $" · LAJE-Vão {(p.VaoParametroCm is double vp ? F(vp) + " cm" : "—")} · direção {F(md.DirecaoGraus)}°" +
                               $" · corte z {F(p.CorteZCm)} cm · {md.VigasApoio} viga(s) de apoio · {md.Linhas} linhas, {md.Trechos.Count} trechos," +
                               $" {md.TrechosIgnorados} ignorados (sem viga numa ponta), {md.TrechosIsolados} isolados");
                det.AppendLine($"      comprimentos (cm × linhas): {string.Join("; ", md.Histograma.Take(12).Select(h => $"{F(h.Cm)} ×{h.N}"))}" +
                               (md.Histograma.Count > 12 ? $"; … (+{md.Histograma.Count - 12})" : ""));
                foreach (var h in md.Histograma.Take(4))
                    det.AppendLine($"      {F(h.Cm)} cm entre: {p.VigasDoComprimento(h.Cm)}");
                foreach (var a in p.Avisos.Concat(md.Avisos)) det.AppendLine($"      ! {a}");
            }
        }

        string arq = Path.Combine(Path.GetTempPath(), $"Cassol diagnostico lajes - {DateTime.Now:yyyyMMdd-HHmmss}.txt");
        try { File.WriteAllText(arq, det.ToString(), new UTF8Encoding(true)); } catch (IOException) { arq = ""; }

        var td = new TaskDialog(Titulo)
        {
            MainInstruction = $"{marcas.Count} marca(s) de laje LP — vão medido na geometria (só leitura)",
            MainContent = resumo.ToString(),
            ExpandedContent = det.ToString(),
            FooterText = arq.Length > 0 ? $"Relatório: {arq}" : "",
        };
        td.Show();
        return Result.Succeeded;
    }
}
