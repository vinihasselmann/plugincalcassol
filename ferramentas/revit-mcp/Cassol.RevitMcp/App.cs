using Autodesk.Revit.UI;

namespace Cassol.RevitMcp;

/// <summary>
/// Sobe um servidor TCP só em 127.0.0.1 (porta e token em %AppData%\Cassol\RevitMcp\config.json).
/// Os pedidos são executados na thread do Revit via ExternalEvent. Escritas pedem confirmação.
/// </summary>
public class App : IExternalApplication
{
    private Servidor? _servidor;

    public Result OnStartup(UIControlledApplication aplicacao)
    {
        try
        {
            var executor = new Executor();
            var evento = ExternalEvent.Create(executor);
            _servidor = new Servidor(executor, evento);
            _servidor.Iniciar();
        }
        catch (Exception ex)
        {
            TaskDialog.Show("Cassol RevitMcp", "Não foi possível iniciar a ponte MCP:\n" + ex.Message);
        }
        return Result.Succeeded;
    }

    public Result OnShutdown(UIControlledApplication aplicacao)
    {
        _servidor?.Parar();
        return Result.Succeeded;
    }
}
