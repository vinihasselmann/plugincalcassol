using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Cassol.Dimensionamento.Revit.Renumerar;

namespace Cassol.Dimensionamento.Revit.Comandos;

/// <summary>
/// Botão "Renumerar elementos" (N3, docs/11-renumerar.md): substitui a rotina Dynamo referencias/RenomearElementos.dyn.
/// Lê os tipos usados (vigas L/T/R/I, pilares R, lajes LP), abre a janela com a Marca de tipo editável e o nome novo
/// calculado (= rotina, 108/108 no golden), e grava marca + nome numa TransactionGroup só.
/// </summary>
[Transaction(TransactionMode.Manual)]
public class RenumerarCmd : IExternalCommand
{
    private const string Titulo = "Cassol — Renumerar elementos";

    public Result Execute(ExternalCommandData dadosComando, ref string mensagem, ElementSet elementos)
    {
        var uiapp = dadosComando.Application;
        var uidoc = uiapp.ActiveUIDocument;
        if (uidoc is null) { TaskDialog.Show(Titulo, "Abra um modelo antes."); return Result.Cancelled; }
        var doc = uidoc.Document;

        LeituraRenumerar leitura;
        try { leitura = LeitorRenumerar.Ler(doc); }
        catch (Exception ex) { TaskDialog.Show(Titulo, $"Falha na leitura dos tipos:\n{ex.Message}"); return Result.Failed; }
        if (leitura.Tipos.Count == 0)
        {
            TaskDialog.Show(Titulo, "Nenhum tipo Cassol (vigas L/T/R/I, pilar R ou laje LP) com peças no modelo.");
            return Result.Cancelled;
        }

        var j = new JanelaRenumerar(new VmRenumerar(leitura))
        {
            Gravador = linhas => GravadorRenumerar.Gravar(doc, linhas),
        };
        j.MostrarPecas = (ids, rotulo) =>
        {
            var lista = ids.Select(i => new ElementId(i)).Where(id => doc.GetElement(id) is not null).ToList();
            if (lista.Count == 0) { TaskDialog.Show(Titulo, $"Nenhuma peça de {rotulo} encontrada no modelo."); return; }
            j.Visibility = System.Windows.Visibility.Hidden;
            try
            {
                uidoc.Selection.SetElementIds(lista);
                uidoc.ShowElements(lista);
                uidoc.RefreshActiveView();
                TaskDialog.Show(Titulo, $"{lista.Count} peça(s) selecionada(s): {rotulo}.\n\n" +
                                        "Esc (ou Fechar) volta à janela. A seleção continua no Revit depois de fechá-la.");
            }
            catch (Exception ex) { TaskDialog.Show(Titulo, $"Não foi possível mostrar as peças: {ex.Message}"); }
            finally { j.Visibility = System.Windows.Visibility.Visible; j.Activate(); }
        };
        new WindowInteropHelper(j).Owner = uiapp.MainWindowHandle;
        j.ShowDialog();
        return Result.Succeeded;
    }
}
