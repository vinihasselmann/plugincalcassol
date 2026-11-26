using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Cassol.Dimensionamento.Revit.Leitura;
using Cassol.Dimensionamento.Revit.UI;

namespace Cassol.Dimensionamento.Revit.Comandos;

/// <summary>
/// Comando "Dimensionar vigas" (etapa 6): lê as vigas VP-L (seleção ou vista ativa), abre a janela de
/// entradas e depois a janela de dimensionamento; "Aplicar" grava as linhas marcadas (GravadorResultados).
/// </summary>
[Transaction(TransactionMode.Manual)]
public class DimensionarVigasCmd : IExternalCommand
{
    private const string Titulo = "Cassol — Dimensionar vigas";

    public Result Execute(ExternalCommandData dadosComando, ref string mensagem, ElementSet elementos)
    {
        var uiapp = dadosComando.Application;
        var uidoc = uiapp.ActiveUIDocument;
        if (uidoc is null) { TaskDialog.Show(Titulo, "Abra um modelo antes."); return Result.Cancelled; }

        ResultadoLeitura r;
        Core.Vigas.Leitura.PadroesProjeto padroes;
        Core.Mapeamento.MapeamentoParametros mapa;
        try
        {
            (mapa, padroes) = LeitorVigas.CarregarConfig();
            r = LeitorVigas.Ler(uidoc, mapa, padroes);
        }
        catch (Exception ex)
        {
            TaskDialog.Show(Titulo, $"Falha na leitura do modelo:\n{ex.Message}");
            return Result.Failed;
        }
        if (r.NVigas == 0)
        {
            TaskDialog.Show(Titulo, $"Nenhuma viga VP-L na {r.Origem}.\n{string.Join("\n", r.AvisosGerais)}");
            return Result.Cancelled;
        }

        string origem = $"{r.NVigas} viga(s) VP-L ({r.Origem}) · {uidoc.Document.Title}";
        var vmE = new VmEntradas(r.Grupos, padroes, origem);
        var dono = uiapp.MainWindowHandle;

        var jE = new JanelaEntradas(vmE);
        new WindowInteropHelper(jE).Owner = dono;
        if (jE.ShowDialog() != true) return Result.Cancelled;

        var vmD = new VmDimensionamento(vmE, origem)
        {
            Gravador = alteracoes => Escrita.GravadorResultados.Gravar(uidoc.Document, mapa, alteracoes),
        };
        var jD = new JanelaDimensionamento(vmD);
        new WindowInteropHelper(jD).Owner = dono;
        jD.Loaded += async (_, _) => await vmD.Dimensionar();   // já abre dimensionando
        jD.ShowDialog();
        return Result.Succeeded;
    }
}
