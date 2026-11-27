using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Cassol.Dimensionamento.Revit.VPT.UI;

namespace Cassol.Dimensionamento.Revit.VPT;

/// <summary>
/// Fluxo da VP-T (T7b): lê as vigas T (seleção ou vista ativa), janela de entradas da T e janela de dimensionamento
/// da T; "Aplicar" grava pelo GravadorResultadosT. Chamado pelo roteador do botão "Dimensionar vigas".
/// </summary>
[Transaction(TransactionMode.Manual)]
public class DimensionarVigasTCmd : IExternalCommand
{
    private const string Titulo = "Cassol — Dimensionar vigas T";

    public Result Execute(ExternalCommandData dadosComando, ref string mensagem, ElementSet elementos) =>
        Executar(dadosComando.Application);

    public static Result Executar(UIApplication uiapp)
    {
        var uidoc = uiapp.ActiveUIDocument;
        if (uidoc is null) { TaskDialog.Show(Titulo, "Abra um modelo antes."); return Result.Cancelled; }

        ConfigT cfg;
        ResultadoLeituraT r;
        try
        {
            cfg = LeitorVigasT.CarregarConfig();
            r = LeitorVigasT.Ler(uidoc, cfg);
        }
        catch (Exception ex)
        {
            TaskDialog.Show(Titulo, $"Falha na leitura do modelo:\n{ex.Message}");
            return Result.Failed;
        }
        if (r.NVigas == 0)
        {
            TaskDialog.Show(Titulo, $"Nenhuma viga VP-T na {r.Origem}.\n{string.Join("\n", r.AvisosGerais)}");
            return Result.Cancelled;
        }

        string origem = $"{r.NVigas} viga(s) VP-T ({r.Origem}) · {uidoc.Document.Title}";
        var vmE = new VmEntradasT(r.Grupos, cfg.Obra, origem);
        var dono = uiapp.MainWindowHandle;
        var jE = new JanelaEntradasT(vmE);
        new WindowInteropHelper(jE).Owner = dono;
        if (jE.ShowDialog() != true) return Result.Cancelled;

        var vmD = new VmDimensionamentoT(vmE, origem)
        {
            Gravador = alteracoes => GravadorResultadosT.Gravar(uidoc.Document, cfg.MapaT, alteracoes),
        };
        var jD = new JanelaDimensionamentoT(vmD);
        new WindowInteropHelper(jD).Owner = dono;
        jD.Loaded += async (_, _) => await vmD.Dimensionar();
        jD.ShowDialog();
        return Result.Succeeded;
    }
}
