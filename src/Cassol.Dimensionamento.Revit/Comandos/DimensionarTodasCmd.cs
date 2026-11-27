using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Cassol.Dimensionamento.Revit.Escrita;
using Cassol.Dimensionamento.Revit.Leitura;
using Cassol.Dimensionamento.Revit.UI;
using Cassol.Dimensionamento.Revit.UI.Unificada;
using Cassol.Dimensionamento.Revit.VPT;
using Cassol.Dimensionamento.Revit.VPT.UI;

namespace Cassol.Dimensionamento.Revit.Comandos;

/// <summary>
/// Botão "Dimensionar vigas" (decisão 2026-11-27): lê TODAS as vigas L e T — a seleção, ou o modelo inteiro se nada
/// está selecionado —, abre a janela de entradas com abas L | T e a de dimensionamento (dimensiona tudo); "Aplicar"
/// grava L e T numa TransactionGroup só. Cálculo: MotorVPL/OtimizadorVPL (L, inalterados) e MotorVPT/OtimizadorVPT (T).
/// </summary>
[Transaction(TransactionMode.Manual)]
public class DimensionarTodasCmd : IExternalCommand
{
    private const string Titulo = "Cassol — Dimensionar vigas";
    public const string NomeGrupo = "Cassol - Dimensionamento de vigas (L e T)";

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

        int nT = rT?.NVigas ?? 0;
        if (rL.NVigas == 0 && nT == 0)
        {
            TaskDialog.Show(Titulo, $"Nenhuma viga VP-L ou VP-T na {rL.Origem}." + (erroT.Length > 0 ? $"\n\nLeitura das vigas T falhou: {erroT}" : ""));
            return Result.Cancelled;
        }
        if (erroT.Length > 0)
            TaskDialog.Show(Titulo, $"As vigas T não puderam ser lidas e ficam de fora:\n{erroT}");

        string origem = $"{rL.NVigas} viga(s) L + {nT} viga(s) T ({rL.Origem}) · {doc.Title}";
        var vmL = rL.NVigas > 0 ? new VmEntradas(rL.Grupos, padroes, origem) : null;
        var vmT = nT > 0 ? new VmEntradasT(rT!.Grupos, cfgT!.Obra, origem, vmL?.Config.Limites) : null;
        var vm = new VmTodas(vmL, vmT, origem);

        var dono = uiapp.MainWindowHandle;
        var jE = new JanelaEntradasTodas(vm);
        new WindowInteropHelper(jE).Owner = dono;
        if (jE.ShowDialog() != true) return Result.Cancelled;

        vm.CriarDimensionamento();
        vm.Gravador = (altL, altT) =>
        {
            using var tg = new TransactionGroup(doc, NomeGrupo);
            tg.Start();
            ResultadoGravacao? gl = null, gt = null;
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
            tg.Assimilate();
            return new ResultadoGravacaoTodas(true, gl, gt);
        };
        var jD = new JanelaDimensionamentoTodas(vm);
        new WindowInteropHelper(jD).Owner = dono;
        jD.Loaded += async (_, _) => await vm.Dimensionar();
        jD.ShowDialog();
        return Result.Succeeded;
    }
}
