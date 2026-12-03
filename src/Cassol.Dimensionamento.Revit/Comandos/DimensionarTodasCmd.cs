using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Cassol.Dimensionamento.Revit.Escrita;
using Cassol.Dimensionamento.Revit.Leitura;
using Cassol.Dimensionamento.Revit.UI;
using Cassol.Dimensionamento.Revit.UI.Unificada;
using Cassol.Dimensionamento.Revit.VPI;
using Cassol.Dimensionamento.Revit.VPI.UI;
using Cassol.Dimensionamento.Revit.VPT;
using Cassol.Dimensionamento.Revit.VPT.UI;

namespace Cassol.Dimensionamento.Revit.Comandos;

/// <summary>
/// Botão "Dimensionar vigas" (decisão 2026-11-27; I na I7b, 2026-12-03): lê TODAS as vigas L, T e I — a seleção, ou o
/// modelo inteiro se nada está selecionado —, abre a janela de entradas com abas L | T | I e a de dimensionamento
/// (dimensiona tudo); "Aplicar" grava L, T e I numa TransactionGroup só. Cálculo: MotorVPL/OtimizadorVPL (L, inalterados),
/// MotorVPT/OtimizadorVPT (T) e MotorVPI/OtimizadorVPI (I).
/// </summary>
[Transaction(TransactionMode.Manual)]
public class DimensionarTodasCmd : IExternalCommand
{
    private const string Titulo = "Cassol — Dimensionar vigas";
    public const string NomeGrupo = "Cassol - Dimensionamento de vigas (L, T e I)";

    public Result Execute(ExternalCommandData dadosComando, ref string mensagem, ElementSet elementos)
    {
        var uiapp = dadosComando.Application;
        var uidoc = uiapp.ActiveUIDocument;
        if (uidoc is null) { TaskDialog.Show(Titulo, "Abra um modelo antes."); return Result.Cancelled; }
        var doc = uidoc.Document;

        ResultadoLeitura rL;
        Core.Vigas.Leitura.PadroesProjeto padroes;
        Core.Mapeamento.MapeamentoParametros mapaL;
        try
        {
            (mapaL, padroes) = LeitorVigas.CarregarConfig();
            rL = LeitorVigas.Ler(uidoc, mapaL, padroes, modeloInteiro: true);
        }
        catch (Exception ex)
        {
            TaskDialog.Show(Titulo, $"Falha na leitura das vigas L:\n{ex.Message}");
            return Result.Failed;
        }

        ConfigT? cfgT = null;
        ResultadoLeituraT? rT = null;
        string erroT = "";
        try
        {
            cfgT = LeitorVigasT.CarregarConfig();
            rT = LeitorVigasT.Ler(uidoc, cfgT, modeloInteiro: true);
        }
        catch (Exception ex) { erroT = ex.Message; }

        ConfigI? cfgI = null;
        ResultadoLeituraI? rI = null;
        string erroI = "";
        try
        {
            cfgI = LeitorVigasI.CarregarConfig();
            rI = LeitorVigasI.Ler(uidoc, cfgI, modeloInteiro: true);
        }
        catch (Exception ex) { erroI = ex.Message; }

        int nT = rT?.NVigas ?? 0, nI = rI?.NVigas ?? 0;
        if (rL.NVigas == 0 && nT == 0 && nI == 0)
        {
            TaskDialog.Show(Titulo, $"Nenhuma viga VP-L, VP-T ou VP-I na {rL.Origem}." +
                                    (erroT.Length > 0 ? $"\n\nLeitura das vigas T falhou: {erroT}" : "") +
                                    (erroI.Length > 0 ? $"\n\nLeitura das vigas I falhou: {erroI}" : ""));
            return Result.Cancelled;
        }
        if (erroT.Length > 0)
            TaskDialog.Show(Titulo, $"As vigas T não puderam ser lidas e ficam de fora:\n{erroT}");
        if (erroI.Length > 0)
            TaskDialog.Show(Titulo, $"As vigas I não puderam ser lidas e ficam de fora:\n{erroI}");

        string origem = $"{rL.NVigas} viga(s) L + {nT} T + {nI} I ({rL.Origem}) · {doc.Title}";
        var vmL = rL.NVigas > 0 ? new VmEntradas(rL.Grupos, padroes, origem) : null;
        var vmT = nT > 0 ? new VmEntradasT(rT!.Grupos, cfgT!.Obra, origem, vmL?.Config.Limites) : null;
        var vmI = nI > 0 ? new VmEntradasI(rI!.Grupos, cfgI!.Obra, cfgI.Padroes, origem, vmL?.Config.Limites ?? vmT?.Config.Limites) : null;
        var vm = new VmTodas(vmL, vmT, origem, vmI);

        var dono = uiapp.MainWindowHandle;
        var jE = new JanelaEntradasTodas(vm);
        new WindowInteropHelper(jE).Owner = dono;
        if (jE.ShowDialog() != true) return Result.Cancelled;

        vm.CriarDimensionamento();
        vm.Gravador = (altL, altT, altI) =>
        {
            using var tg = new TransactionGroup(doc, NomeGrupo);
            tg.Start();
            ResultadoGravacao? gl = null, gt = null, gi = null;
            if (altL.Count > 0)
            {
                gl = GravadorResultados.Gravar(doc, mapaL, altL);
                if (!gl.Ok) { tg.RollBack(); return new ResultadoGravacaoTodas(false, gl, null, $"vigas L: {gl.Erro}"); }
            }
            if (altT.Count > 0)
            {
                gt = GravadorResultadosT.Gravar(doc, cfgT!.MapaT, altT);
                if (!gt.Ok)
                {
                    tg.RollBack();
                    return new ResultadoGravacaoTodas(false, gl, gt, $"vigas T: {gt.Erro}" +
                        (gl is not null ? "\n(a gravação das vigas L também foi desfeita; o log CSV da L pode ter linhas desta tentativa)" : ""));
                }
            }
            if (altI.Count > 0)
            {
                gi = GravadorResultadosI.Gravar(doc, cfgI!.MapaI, altI);
                if (!gi.Ok)
                {
                    tg.RollBack();
                    return new ResultadoGravacaoTodas(false, gl, gt, $"vigas I: {gi.Erro}" +
                        (gl is not null || gt is not null ? "\n(as gravações das vigas L/T também foram desfeitas; os logs CSV podem ter linhas desta tentativa)" : ""), gi);
                }
            }
            tg.Assimilate();
            return new ResultadoGravacaoTodas(true, gl, gt, "", gi);
        };
        var jD = new JanelaDimensionamentoTodas(vm);
        new WindowInteropHelper(jD).Owner = dono;
        jD.Loaded += async (_, _) => await vm.Dimensionar();
        // "Peças no modelo" (2026-12-03, opção B): seleciona, esconde a janela, enquadra a vista e espera Esc. Só seleção — não grava nada.
        PecasNoModelo.Mostrar = (ids, rotulo) =>
        {
            var lista = ids.Select(i => new ElementId(i)).Where(id => doc.GetElement(id) is not null).ToList();
            if (lista.Count == 0) { TaskDialog.Show(Titulo, $"Nenhuma peça de {rotulo} encontrada no modelo."); return; }
            jD.Visibility = System.Windows.Visibility.Hidden;
            try
            {
                uidoc.Selection.SetElementIds(lista);
                uidoc.ShowElements(lista);
                uidoc.RefreshActiveView();
                TaskDialog.Show(Titulo, $"{lista.Count} peça(s) selecionada(s): {rotulo}.\n\n" +
                                        "Esc (ou Fechar) volta ao dimensionamento. A seleção continua no Revit depois de fechar a janela.");
            }
            catch (Exception ex) { TaskDialog.Show(Titulo, $"Não foi possível mostrar as peças: {ex.Message}"); }
            finally { jD.Visibility = System.Windows.Visibility.Visible; jD.Activate(); }
        };
        try { jD.ShowDialog(); }
        finally { PecasNoModelo.Mostrar = null; }
        return Result.Succeeded;
    }
}
