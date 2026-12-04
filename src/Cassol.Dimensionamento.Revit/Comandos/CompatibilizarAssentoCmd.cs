using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Cassol.Dimensionamento.Core.Compatibilizar;
using Cassol.Dimensionamento.Revit.Compatibilizar;

namespace Cassol.Dimensionamento.Revit.Comandos;

/// <summary>
/// Botão "Compatibilizar assento" (docs/14-compatibilizar-assento.md, CA1): vigas L/T/I da seleção (ou do modelo inteiro).
/// </summary>
[Transaction(TransactionMode.Manual)]
public class CompatibilizarAssentoCmd : IExternalCommand
{
    public Result Execute(ExternalCommandData dados, ref string mensagem, ElementSet elementos) =>
        FluxoCompatibilizar.Executar(dados, usarSelecao: true, tiposPisoAlterados: null, ref mensagem, elementos);
}

/// <summary>
/// Fluxo da compatibilização, usado pelo botão próprio e pelo passo a mais do "Dimensionar lajes" (CA1): lê, mostra a
/// janela, grava no tipo (CA3) e, se pedido, abre o "Dimensionar vigas" com as peças alteradas selecionadas (CA4 —
/// o DimensionarTodasCmd é chamado como está, sem alteração).
/// </summary>
public static class FluxoCompatibilizar
{
    public const string Titulo = "Cassol — Compatibilizar altura do assento";

    /// <param name="tiposPisoAlterados">Se dado (passo do "Dimensionar lajes"), só aparecem os tipos de viga que apoiam pisos
    /// desses tipos; o valor de cada tipo continua considerando todas as suas peças.</param>
    public static Result Executar(ExternalCommandData dados, bool usarSelecao, ISet<long>? tiposPisoAlterados,
                                  ref string mensagem, ElementSet elementos)
    {
        var uiapp = dados.Application;
        var uidoc = uiapp.ActiveUIDocument;
        if (uidoc is null) { TaskDialog.Show(Titulo, "Abra um modelo antes."); return Result.Cancelled; }
        var doc = uidoc.Document;
        var sel = usarSelecao ? uidoc.Selection.GetElementIds() : null;

        LeituraCA leitura;
        try { leitura = LeitorCompatibilizar.Ler(doc, sel); }
        catch (Exception ex) { TaskDialog.Show(Titulo, $"Falha na leitura das vigas:\n{ex.Message}"); return Result.Failed; }

        var linhas = Compatibilizador.Montar(leitura.Pecas, leitura.CapaPadrao);
        if (tiposPisoAlterados is not null)
            linhas = linhas.Where(l => l.TiposPiso.Overlaps(tiposPisoAlterados)).ToList();
        if (linhas.Count == 0)
        {
            TaskDialog.Show(Titulo, tiposPisoAlterados is not null
                ? "Nenhuma viga L, T ou I apoia os pisos alterados."
                : $"Nenhuma viga L, T ou I na {leitura.Origem}.");
            return Result.Cancelled;
        }

        var vm = new VmCompatibilizar(linhas, $"{leitura.Pecas.Count} peça(s) L/T/I ({leitura.Origem}) · {doc.Title}");
        var j = new JanelaCompatibilizar(vm) { Gravador = l => GravadorCompatibilizar.Gravar(doc, l) };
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
        if (j.ShowDialog() != true || j.Gravadas.Count == 0) return Result.Succeeded;
        if (!vm.Redimensionar) return Result.Succeeded;

        // CA4 — redimensiona as peças dos tipos alterados (o "Dimensionar vigas" lê a seleção)
        if (!j.Gravadas.Any(l => l.MudaAltura)) return Result.Succeeded;   // só a largura mudou: não afeta o cálculo
        var pecas = j.Gravadas.Where(l => l.MudaAltura).SelectMany(l => l.Pecas).Distinct().Select(i => new ElementId(i))
                     .Where(id => doc.GetElement(id) is not null).ToList();
        uidoc.Selection.SetElementIds(pecas);
        return new DimensionarTodasCmd().Execute(dados, ref mensagem, elementos);
    }
}
