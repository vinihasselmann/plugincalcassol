using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Cassol.Dimensionamento.Revit.Telhas;

namespace Cassol.Dimensionamento.Revit.Comandos;

/// <summary>
/// Botão "Dimensionar telhas W" (W3, docs/20): telhas W da seleção (ou do modelo inteiro) por Marca de tipo — reação nas vigas
/// de apoio (planilha REAÇÃO), vão ≤ vão máximo e troca de tipo (RW2/RW3). Não grava parâmetros na W (DW2).
/// </summary>
[Transaction(TransactionMode.Manual)]
public class DimensionarTelhasWCmd : IExternalCommand
{
    public const string Titulo = "Cassol — Dimensionar telhas W";

    public Result Execute(ExternalCommandData dados, ref string mensagem, ElementSet elementos)
    {
        var uiapp = dados.Application;
        var uidoc = uiapp.ActiveUIDocument;
        if (uidoc is null) { TaskDialog.Show(Titulo, "Abra um modelo antes."); return Result.Cancelled; }
        var doc = uidoc.Document;

        LeituraW leitura;
        try { leitura = LeitorTelhasW.Ler(uidoc); }
        catch (Exception ex) { TaskDialog.Show(Titulo, $"Falha na leitura das telhas W:\n{ex.Message}"); return Result.Failed; }
        if (leitura.Grupos.Count == 0)
        {
            TaskDialog.Show(Titulo, $"Nenhuma telha W ({LeitorTelhasW.Familia}) na {leitura.Origem}.");
            return Result.Cancelled;
        }

        var vm = new VmTelhasW(leitura, doc.Title);
        var j = new JanelaTelhasW(vm) { Gravador = a => GravadorTelhasW.Gravar(doc, a), Obra = doc.Title, CaminhoModelo = doc.PathName };
        j.MostrarPecas = (ids, rotulo) =>
        {
            var lista = ids.Select(i => new ElementId(i)).Where(id => doc.GetElement(id) is not null).ToList();
            if (lista.Count == 0) return;
            j.Visibility = System.Windows.Visibility.Hidden;
            try
            {
                uidoc.Selection.SetElementIds(lista);
                uidoc.ShowElements(lista);
                uidoc.RefreshActiveView();
                TaskDialog.Show(Titulo, $"{lista.Count} peça(s) selecionada(s): {rotulo}.\n\nEsc (ou Fechar) volta à janela.");
            }
            catch (Exception ex) { TaskDialog.Show(Titulo, $"Não foi possível mostrar as peças: {ex.Message}"); }
            finally { j.Visibility = System.Windows.Visibility.Visible; j.Activate(); }
        };
        new WindowInteropHelper(j).Owner = uiapp.MainWindowHandle;
        // P1 (2026-12-09): entradas digitadas (vão, tipo, peso, cargas) salvas no projeto por marca
        var sessao = Persistencia.SessoesJanelas.Telhas(doc, vm);
        vm.Salvas = sessao;
        j.ShowDialog();
        if (sessao.Gravar() is { Length: > 0 } erro)
            TaskDialog.Show(Titulo, $"As entradas não puderam ser gravadas no projeto (valeram só nesta sessão):\n{erro}");
        return Result.Succeeded;
    }
}
