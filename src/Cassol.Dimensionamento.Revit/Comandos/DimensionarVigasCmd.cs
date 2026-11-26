using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Cassol.Dimensionamento.Core;

namespace Cassol.Dimensionamento.Revit.Comandos;

/// <summary>Comando "Dimensionar vigas". Etapa 1: só confirma que o add-in carregou.</summary>
[Transaction(TransactionMode.Manual)]
public class DimensionarVigasCmd : IExternalCommand
{
    public Result Execute(ExternalCommandData dadosComando, ref string mensagem, ElementSet elementos)
    {
        var doc = dadosComando.Application.ActiveUIDocument?.Document;
        TaskDialog.Show("Cassol — Dimensionar vigas",
            $"Olá! Cassol Dimensionamento v{App.Versao} (núcleo v{InfoNucleo.Versao}).\n\n" +
            $"Modelo ativo: {doc?.Title ?? "(nenhum)"}");
        return Result.Succeeded;
    }
}
