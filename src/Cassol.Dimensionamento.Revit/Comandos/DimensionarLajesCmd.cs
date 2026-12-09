using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Cassol.Dimensionamento.Revit.LajeAlveolar;

namespace Cassol.Dimensionamento.Revit.Comandos;

/// <summary>
/// J7b (docs/12-plano-lajes.md) — botão "Dimensionar lajes": lê as lajes LP (seleção de pisos ou modelo inteiro), mede o
/// vão na geometria, abre a janela (vão/SC/capa editáveis, resultado ao vivo, sugestão de LP + assento) e grava os cabos
/// nos tipos de piso (RJ5) numa TransactionGroup só.
/// </summary>
[Transaction(TransactionMode.Manual)]
public class DimensionarLajesCmd : IExternalCommand
{
    private const string Titulo = "Cassol — Dimensionar lajes";

    public Result Execute(ExternalCommandData dados, ref string mensagem, ElementSet elementos)
    {
        var uiapp = dados.Application;
        var uidoc = uiapp.ActiveUIDocument;
        if (uidoc is null) { TaskDialog.Show(Titulo, "Abra um modelo antes."); return Result.Cancelled; }
        var doc = uidoc.Document;
        var sel = uidoc.Selection.GetElementIds();

        List<MarcaLP> marcas;
        try { marcas = LeitorLajes.Ler(doc, sel.Count > 0 ? sel : null); }
        catch (Exception ex) { TaskDialog.Show(Titulo, $"Falha na leitura das lajes:\n{ex.Message}"); return Result.Failed; }
        if (marcas.Count == 0)
        {
            TaskDialog.Show(Titulo, (sel.Count > 0 ? "Nenhum piso LP na seleção." : "Nenhum piso LP no modelo.") +
                                    "\n(Piso cujo tipo tem Modelo LPxx e LAJE-Sobrecarga preenchida.)");
            return Result.Cancelled;
        }

        var vm = new VmLajes(marcas, sel.Count > 0 ? $"{sel.Count} elemento(s) selecionado(s)" : "Modelo inteiro");
        var lpTrocada = new HashSet<long>();   // tipos de piso com troca de LP gravada (J17) → passo "Compatibilizar assento" (docs/14, CA1)
        var j = new JanelaLajes(vm)
        {
            Gravador = (plano, log) =>
            {
                var r = GravadorLajes.Gravar(doc, plano, log);
                if (r.Ok) foreach (var g in plano.Where(g => g.Muda && g.LpNova is not null)) lpTrocada.Add(g.TipoId);
                return r;
            },
            Obra = doc.Title,
            CaminhoModelo = doc.PathName,
        };
        j.MostrarPisos = (ids, rotulo) =>
        {
            var lista = ids.Select(i => new ElementId(i)).Where(id => doc.GetElement(id) is not null).ToList();
            if (lista.Count == 0) return;
            j.Visibility = System.Windows.Visibility.Hidden;
            try
            {
                uidoc.Selection.SetElementIds(lista);
                uidoc.ShowElements(lista);
                uidoc.RefreshActiveView();
                TaskDialog.Show(Titulo, $"{lista.Count} piso(s) selecionado(s): {rotulo}.\n\nEsc (ou Fechar) volta à janela.");
            }
            catch (Exception ex) { TaskDialog.Show(Titulo, $"Não foi possível mostrar os pisos: {ex.Message}"); }
            finally { j.Visibility = System.Windows.Visibility.Visible; j.Activate(); }
        };
        new WindowInteropHelper(j).Owner = uiapp.MainWindowHandle;
        // P1 (2026-12-09): entradas digitadas (vão, SC, capa, γM, P1, g3, fck capa) salvas no projeto por marca
        var sessao = Persistencia.SessoesJanelas.Lajes(doc, vm);
        vm.Salvas = sessao;
        j.ShowDialog();
        if (sessao.Gravar() is { Length: > 0 } erroSalvas)
            TaskDialog.Show(Titulo, $"As entradas não puderam ser gravadas no projeto (valeram só nesta sessão):\n{erroSalvas}");

        if (lpTrocada.Count > 0)
        {
            var td = new TaskDialog(Titulo)
            {
                MainInstruction = "A LP de uma ou mais lajes mudou.",
                MainContent = "Compatibilizar agora a altura do assento (L) / solidarização (T e I) das vigas que apoiam essas lajes?",
                CommonButtons = TaskDialogCommonButtons.Yes | TaskDialogCommonButtons.No,
                DefaultButton = TaskDialogResult.Yes,
            };
            if (td.Show() == TaskDialogResult.Yes)
                return FluxoCompatibilizar.Executar(dados, usarSelecao: false, tiposPisoAlterados: lpTrocada, ref mensagem, elementos);
        }
        return Result.Succeeded;
    }
}
