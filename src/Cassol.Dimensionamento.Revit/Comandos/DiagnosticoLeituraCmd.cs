using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Revit.Leitura;
using static Cassol.Dimensionamento.Core.Vigas.Leitura.AgrupadorVigas;

namespace Cassol.Dimensionamento.Revit.Comandos;

/// <summary>
/// Etapa 5 — diagnóstico da leitura: roda o LeitorVigas (seleção ou vista ativa) e mostra o resumo
/// por Marca de tipo (peças, seção, vão de cálculo, lajes/cenários, avisos). Só leitura.
/// O texto completo também vai para um .txt em %TEMP%.
/// </summary>
[Transaction(TransactionMode.ReadOnly)]
public class DiagnosticoLeituraCmd : IExternalCommand
{
    private const string Titulo = "Cassol — Diagnóstico da leitura";

    public Result Execute(ExternalCommandData dados, ref string mensagem, ElementSet elementos)
    {
        var uidoc = dados.Application.ActiveUIDocument;
        if (uidoc is null) { TaskDialog.Show(Titulo, "Abra um modelo antes."); return Result.Cancelled; }

        ResultadoLeitura r;
        try
        {
            var (mapa, padroes) = LeitorVigas.CarregarConfig();
            r = LeitorVigas.Ler(uidoc, mapa, padroes);
        }
        catch (Exception ex)
        {
            TaskDialog.Show(Titulo, $"Falha na leitura:\n{ex.Message}");
            return Result.Failed;
        }
        if (r.NVigas == 0)
        {
            TaskDialog.Show(Titulo, $"Nenhuma viga VP-L na {r.Origem}.\n{string.Join("\n", r.AvisosGerais)}");
            return Result.Cancelled;
        }

        var resumo = new StringBuilder();
        var detalhe = new StringBuilder();
        foreach (var g in r.Grupos)
        {
            string vao = g.VaoCm is double v ? $"{F(v)} cm" : "?";
            string lajes = g.Cenarios.Count == 0 ? "sem laje LP"
                : string.Join(", ", g.Cenarios.Select(c => $"{c.Laje.Rotulo} ×{c.NPecas}{(c.Incompativel ? " (INCOMPATÍVEL)" : "")}"));
            int nAv = g.Avisos.Count + g.Cenarios.Sum(c => c.Avisos.Count);
            resumo.AppendLine($"{(g.Pronto ? "✓" : "✗")} {g.Rotulo}: {g.Instancias.Count} peça(s), {g.Secao?.NomeTipo}, " +
                              $"vão {vao}, {lajes}{(nAv > 0 ? $" — {nAv} aviso(s)" : "")}");

            detalhe.AppendLine($"== {g.Rotulo} — {g.Instancias.Count} peça(s), tipo {g.Secao?.NomeTipo}");
            if (g.Secao is { } s)
                detalhe.AppendLine($"   seção: h {Fn(s.H)}  bw {Fn(s.Bw)}  bf {Fn(s.Bf)}  hsup {Fn(s.Hsup)} cm");
            detalhe.AppendLine($"   comprimentos: {string.Join("; ", g.Histograma.Select(t => $"{t.N}× {F(t.Cm)}"))} cm → vão {vao}");
            foreach (var c in g.Cenarios)
            {
                var e = c.Entrada;
                detalhe.AppendLine($"   laje {c.Laje.Rotulo} ×{c.NPecas}{(c.Incompativel ? " — INCOMPATÍVEL, fora do pior caso" : "")}: {e.Laje}, capa {F(e.Capa)} cm, vão laje {F(e.VaoLaje * 100)} cm, " +
                                   $"rev {F(e.Rev)} + acd {F(e.Acd)} kgf/m²");
                foreach (var a in c.Avisos) detalhe.AppendLine($"     ! {a}");
            }
            foreach (var a in g.Avisos) detalhe.AppendLine($"   ! {a}");
            detalhe.AppendLine();
        }

        string txt = Path.Combine(Path.GetTempPath(),
            $"Cassol_Leitura_{DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture)}.txt");
        File.WriteAllText(txt, $"Vigas VP-L: {r.NVigas} ({r.Origem}); pisos no modelo: {r.NPisos}\n" +
                               string.Join("\n", r.AvisosGerais) + "\n\n" + resumo + "\n" + detalhe, new UTF8Encoding(true));

        var td = new TaskDialog(Titulo)
        {
            MainInstruction = $"{r.NVigas} viga(s) VP-L ({r.Origem}) em {r.Grupos.Count} marca(s); " +
                              $"{r.Grupos.Count(g => g.Pronto)} pronta(s) para dimensionar",
            MainContent = resumo.ToString() + (r.AvisosGerais.Count > 0 ? "\n" + string.Join("\n", r.AvisosGerais) : ""),
            ExpandedContent = detalhe.ToString(),
            FooterText = txt,
        };
        td.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Abrir o relatório completo (.txt)");
        if (td.Show() == TaskDialogResult.CommandLink1)
            try { Process.Start(new ProcessStartInfo(txt) { UseShellExecute = true }); } catch { /* sem app associado */ }
        return Result.Succeeded;
    }

    private static string Fn(double? v) => v is double d ? F(d) : "?";
}
