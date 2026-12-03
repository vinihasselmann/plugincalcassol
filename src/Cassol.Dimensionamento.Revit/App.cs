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
            typeof(DimensionarTodasCmd).FullName)   // L e T juntas, abas (2026-11-27); cálculo: motores próprios de cada tipologia
        {
            ToolTip = "Dimensiona todas as vigas pré-moldadas Cassol (VP-L e VP-T) da seleção — ou do modelo inteiro, se nada estiver selecionado. Abas L e T; Aplicar grava as duas juntas.",
            LongDescription = $"Cassol Dimensionamento v{Versao}",
            LargeImage = Icones.Botao(32, "VP"),
            Image = Icones.Botao(16, "V"),
        };
        painel.AddItem(dados);

        var conferir = new PushButtonData(
            "Cassol.ConferirParametros",
            "Conferir\nparâmetros",
            typeof(App).Assembly.Location,
            typeof(ConferirParametrosCmd).FullName)
        {
            ToolTip = "Confere os parâmetros do mapeamento nas vigas selecionadas (ou da vista ativa) e nos pisos apoiados nelas. Só leitura: gera CSVs em %TEMP%.",
            LongDescription = "Verifica se cada parâmetro de mapeamento_parametros.json existe, se é de instância ou de tipo, " +
                              "o tipo de armazenamento, a unidade e o valor convertido; detecta os pisos apoiados em cada lado da viga " +
                              "e lê a capa das camadas do piso.",
            LargeImage = Icones.Botao(32, "?"),
            Image = Icones.Botao(16, "?"),
        };
        painel.AddItem(conferir);

        var leitura = new PushButtonData(
            "Cassol.DiagnosticoLeitura",
            "Diagnóstico\nleitura",
            typeof(App).Assembly.Location,
            typeof(DiagnosticoLeituraCmd).FullName)
        {
            ToolTip = "Lê as vigas VP-L (seleção ou vista ativa), agrupa por Marca de tipo e mostra seção, vão de cálculo, lajes e avisos. Só leitura.",
            LargeImage = Icones.Botao(32, "L"),
            Image = Icones.Botao(16, "L"),
        };
        painel.AddItem(leitura);

        // "Renumerar elementos" (2026-12-03, docs/11-renumerar.md) — substitui a rotina Dynamo RenomearElementos.dyn
        var painelModelo = aplicacao.GetRibbonPanels(NomeAba).FirstOrDefault(p => p.Name == "Modelo")
                           ?? aplicacao.CreateRibbonPanel(NomeAba, "Modelo");
        var renumerar = new PushButtonData(
            "Cassol.RenumerarElementos",
            "Renumerar\nelementos",
            typeof(App).Assembly.Location,
            typeof(RenumerarCmd).FullName)
        {
            ToolTip = "Lista os tipos usados de vigas (L/T/R/I), pilares (R) e lajes (LP) com a Marca de tipo editável e o nome novo " +
                      "(mesma regra da rotina Dynamo RenomearElementos). Renumerar grava marca e nome; um Ctrl+Z desfaz tudo.",
            LongDescription = "Marcas automáticas: V (vigas), P (pilares), LA (lajes). Nomes repetidos são marcados antes de gravar. " +
                              "Viga I mantém o sufixo _MS. Log CSV ao lado do .rvt.",
            LargeImage = Icones.Botao(32, "#"),
            Image = Icones.Botao(16, "#"),
        };
        painelModelo.AddItem(renumerar);
        return Result.Succeeded;
    }

    public Result OnShutdown(UIControlledApplication aplicacao) => Result.Succeeded;
}
