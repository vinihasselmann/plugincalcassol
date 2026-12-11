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
            LargeImage = Icones.Para("dimensionar-vigas", 32, "VP"),
            Image = Icones.Para("dimensionar-vigas", 16, "V"),
        };
        painel.AddItem(dados);

        // "Compatibilizar assento" (2026-12-04, docs/14-compatibilizar-assento.md)
        var compat = new PushButtonData(
            "Cassol.CompatibilizarAssento",
            "Compatibilizar\nassento",
            typeof(App).Assembly.Location,
            typeof(CompatibilizarAssentoCmd).FullName)
        {
            ToolTip = "Ajusta ASSENTO-Altura (L) e SOLIDARIZAÇÃO-Altura (T e I) dos tipos de viga para a laje apoiada: camada estrutural da LP + capa " +
                      "(maior lado / pior peça). Seleção ou modelo inteiro. Depois, opcionalmente, redimensiona as vigas alteradas.",
            LongDescription = "L mantém a altura total (o hinf muda). Altera o próprio tipo; o nome é refeito pelo Renumerar. " +
                              "Um Ctrl+Z desfaz; log CSV ao lado do .rvt.",
            LargeImage = Icones.Para("compatibilizar-assento", 32, "CA"),
            Image = Icones.Para("compatibilizar-assento", 16, "CA"),
        };
        painel.AddItem(compat);

        // "Dimensionar telhas W" (2026-12-09, W3 — docs/20-plano-J-W-persistencia.md)
        var telhasW = new PushButtonData(
            "Cassol.DimensionarTelhasW",
            "Dimensionar\ntelhas W",
            typeof(App).Assembly.Location,
            typeof(DimensionarTelhasWCmd).FullName)
        {
            ToolTip = "Telhas W da seleção (ou do modelo inteiro) por Marca de tipo: reação nas vigas de apoio (planilha REAÇÃO - TERÇAS W), " +
                      "vão ≤ vão máximo e troca para o tipo mais leve que atende (W37 → W53 → W53E). Cargas editáveis.",
            LongDescription = "Só troca o tipo das peças, para um tipo W já existente no projeto; um Ctrl+Z desfaz. Log CSV ao lado do .rvt.",
            LargeImage = Icones.Para("dimensionar-telhas-w", 32, "W"),
            Image = Icones.Para("dimensionar-telhas-w", 16, "W"),
        };
        painel.AddItem(telhasW);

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
            LargeImage = Icones.Para("conferir-parametros", 32, "?"),
            Image = Icones.Para("conferir-parametros", 16, "?"),
        };
        painel.AddItem(conferir);

        var leitura = new PushButtonData(
            "Cassol.DiagnosticoLeitura",
            "Diagnóstico\nleitura",
            typeof(App).Assembly.Location,
            typeof(DiagnosticoLeituraCmd).FullName)
        {
            ToolTip = "Lê as vigas VP-L (seleção ou vista ativa), agrupa por Marca de tipo e mostra seção, vão de cálculo, lajes e avisos. Só leitura.",
            LargeImage = Icones.Para("diagnostico-leitura", 32, "L"),
            Image = Icones.Para("diagnostico-leitura", 16, "L"),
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
            LargeImage = Icones.Para("renumerar-elementos", 32, "#"),
            Image = Icones.Para("renumerar-elementos", 16, "#"),
        };
        painelModelo.AddItem(renumerar);

        // Lajes LP (fase 2, docs/12-plano-lajes.md) — J7a: diagnóstico do vão geométrico (só leitura)
        var painelLajes = aplicacao.GetRibbonPanels(NomeAba).FirstOrDefault(p => p.Name == "Lajes")
                          ?? aplicacao.CreateRibbonPanel(NomeAba, "Lajes");
        var dimLajes = new PushButtonData(
            "Cassol.DimensionarLajes",
            "Dimensionar\nlajes",
            typeof(App).Assembly.Location,
            typeof(DimensionarLajesCmd).FullName)
        {
            ToolTip = "Dimensiona as lajes alveolares LP (seleção de pisos ou modelo inteiro): vão medido entre as vigas, cabos pela " +
                      "tabela da planilha de laje e gravação de LAJE-Número de Cabos / LAJE-Diâmetro dos Cabos nos tipos de piso.",
            LongDescription = "Não passa: mostra o motivo e sugere a próxima LP que passa + o assento das vigas (a troca é feita por você " +
                              "no modelo). Continuidade e alvéolos preenchidos: em breve. Um Ctrl+Z desfaz a gravação; log CSV ao lado do .rvt.",
            LargeImage = Icones.Para("dimensionar-lajes", 32, "LP"),
            Image = Icones.Para("dimensionar-lajes", 16, "LP"),
        };
        painelLajes.AddItem(dimLajes);
        var diagLajes = new PushButtonData(
            "Cassol.DiagnosticoLajes",
            "Diagnóstico\nlajes",
            typeof(App).Assembly.Location,
            typeof(DiagnosticoLajesCmd).FullName)
        {
            ToolTip = "Mede o vão de cálculo de cada laje LP (piso com Modelo LPxx) na geometria — maior comprimento de peça entre " +
                      "vigas na altura da laje — e mostra o resultado por Marca de tipo. Seleção de pisos ou modelo inteiro. Só leitura.",
            LargeImage = Icones.Para("diagnostico-lajes", 32, "LP"),
            Image = Icones.Para("diagnostico-lajes", 16, "LP"),
        };
        painelLajes.AddItem(diagLajes);

        // Pilares (fase 3, docs/21-plano-pilares.md) — PI6a: diagnóstico do pórtico (só leitura)
        var painelPilares = aplicacao.GetRibbonPanels(NomeAba).FirstOrDefault(p => p.Name == "Pilares")
                            ?? aplicacao.CreateRibbonPanel(NomeAba, "Pilares");
        var diagPilares = new PushButtonData(
            "Cassol.DiagnosticoPilares",
            "Diagnóstico\npilares",
            typeof(App).Assembly.Location,
            typeof(DiagnosticoPilaresCmd).FullName)
        {
            ToolTip = "Lê o pórtico de uma vista de corte (ou de 2+ pilares selecionados): pilares cortados, seção no plano, altura livre " +
                      "(peça − engastamento), faixa de vento até os pórticos vizinhos, vigas apoiadas (bw mínimo da face) e momentos do vento. Só leitura.",
            LongDescription = "Abra a vista de corte que atravessa o pórtico antes de clicar. Os pilares lidos ficam selecionados; relatório em %TEMP%.",
            LargeImage = Icones.Para("diagnostico-pilares", 32, "P"),
            Image = Icones.Para("diagnostico-pilares", 16, "P"),
        };
        painelPilares.AddItem(diagPilares);
        var dimPilares = new PushButtonData(
            "Cassol.DimensionarPilares",
            "Dimensionar\npilares",
            typeof(App).Assembly.Location,
            typeof(DimensionarPilaresCmd).FullName)
        {
            ToolTip = "Pórtico de uma vista de corte (ou de 2+ pilares selecionados): pórtico → P-Calc → seção por pilar. Seção manual " +
                      "(o pórtico é recalculado) e \"Abrir no P-Calc…\" para verificar, dimensionar e escolher o arranjo.",
            LongDescription = "Abra a vista de corte do pórtico antes de clicar. As escolhas manuais ficam gravadas no projeto. " +
                              "\"Aplicar no modelo…\" grava a TAXA-CA no tipo e, se a seção mudou, troca os pilares do pórtico para R-{Largura}x{Altura}cm-{marca}. " +
                              "\"Exportar memorial…\" gera a planilha REV.09 preenchida (uma aba por pilar) + o resultado do P-Calc.",
            LargeImage = Icones.Para("dimensionar-pilares", 32, "P"),
            Image = Icones.Para("dimensionar-pilares", 16, "P"),
        };
        painelPilares.AddItem(dimPilares);

        // Memoriais (etapa 8, docs/15-memoriais.md) — também há "Exportar memorial" nas janelas de vigas e lajes
        var painelMem = aplicacao.GetRibbonPanels(NomeAba).FirstOrDefault(p => p.Name == "Memoriais")
                        ?? aplicacao.CreateRibbonPanel(NomeAba, "Memoriais");
        var gerarMem = new PushButtonData(
            "Cassol.GerarMemoriais",
            "Gerar\nmemoriais",
            typeof(App).Assembly.Location,
            typeof(GerarMemoriaisCmd).FullName)
        {
            ToolTip = "Dimensiona as vigas L/T/I/R e as lajes LP (seleção ou modelo inteiro) com as ENTRADAS PADRÃO e gera, por marca, a planilha " +
                      "Cassol da tipologia preenchida com a solução + Resumo memoriais.xlsx. Não grava nada no modelo.",
            LongDescription = "Para usar entradas editadas (cargas, capa, vão…), use \"Exportar memorial\" dentro do Dimensionar vigas / Dimensionar lajes. " +
                              "Abra os memoriais no Excel: as fórmulas recalculam ao abrir.",
            LargeImage = Icones.Para("gerar-memoriais", 32, "ME"),
            Image = Icones.Para("gerar-memoriais", 16, "ME"),
        };
        painelMem.AddItem(gerarMem);
        return Result.Succeeded;
    }

    public Result OnShutdown(UIControlledApplication aplicacao) => Result.Succeeded;
}
