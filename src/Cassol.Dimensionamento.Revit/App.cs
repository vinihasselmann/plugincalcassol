using Autodesk.Revit.UI;
using Cassol.Dimensionamento.Revit.Comandos;

namespace Cassol.Dimensionamento.Revit;

/// <summary>Aplicação do add-in: cria a aba "Cassol" com o painel "Vigas".</summary>
public class App : IExternalApplication
{
    public const string NomeAba = "Cassol";
    public const string NomePainel = "Vigas";

    public static string Versao =>
        typeof(App).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    public Result OnStartup(UIControlledApplication aplicacao)
    {
        try
        {
            aplicacao.CreateRibbonTab(NomeAba);
        }
        catch (Autodesk.Revit.Exceptions.ArgumentException)
        {
            // aba já existe (outro add-in Cassol criou) — reaproveita
        }

        var painel = aplicacao.GetRibbonPanels(NomeAba).FirstOrDefault(p => p.Name == NomePainel)
                     ?? aplicacao.CreateRibbonPanel(NomeAba, NomePainel);

        var dados = new PushButtonData(
            "Cassol.DimensionarVigas",
            "Dimensionar\nvigas",
            typeof(App).Assembly.Location,
            typeof(DimensionarVigasCmd).FullName)
        {
            ToolTip = "Dimensiona as vigas pré-moldadas Cassol (VP-L) direto do modelo.",
            LongDescription = $"Cassol Dimensionamento v{Versao}",
            LargeImage = Icones.Botao(32, "VP"),
            Image = Icones.Botao(16, "V"),
        };
        painel.AddItem(dados);
        return Result.Succeeded;
    }

    public Result OnShutdown(UIControlledApplication aplicacao) => Result.Succeeded;
}
