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
using Cassol.Dimensionamento.Revit.VPJ;
using Cassol.Dimensionamento.Revit.VPJ.UI;
using Cassol.Dimensionamento.Revit.VPR;
using Cassol.Dimensionamento.Revit.VPR.UI;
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
    public const string NomeGrupo = "Cassol - Dimensionamento de vigas (L, T, I, R e J)";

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

        ConfigR? cfgR = null;
        ResultadoLeituraR? rR = null;
        string erroR = "";
        IReadOnlyDictionary<string, double> alturasL = new Dictionary<string, double>();
        try
        {
            cfgR = LeitorVigasR.CarregarConfig();
            rR = LeitorVigasR.Ler(uidoc, cfgR, modeloInteiro: true);
            if (rR.NVigas > 0) alturasL = LeitorVigasR.AlturasLDoModelo(doc, mapaL);   // RR5: todas as L do modelo
        }
        catch (Exception ex) { erroR = ex.Message; }

        ConfigJ? cfgJ = null;
        ResultadoLeituraJ? rJ = null;
        string erroJ = "";
        try
        {
            cfgJ = LeitorVigasJ.CarregarConfig();
            rJ = LeitorVigasJ.Ler(uidoc, cfgJ, modeloInteiro: true);
        }
        catch (Exception ex) { erroJ = ex.Message; }

        int nT = rT?.NVigas ?? 0, nI = rI?.NVigas ?? 0, nR = rR?.NVigas ?? 0, nJ = rJ?.NVigas ?? 0;
        if (rL.NVigas == 0 && nT == 0 && nI == 0 && nR == 0 && nJ == 0)
        {
            TaskDialog.Show(Titulo, $"Nenhuma viga VP-L, VP-T, VP-I, VP-R ou calha J na {rL.Origem}." +
                                    (erroJ.Length > 0 ? $"\n\nLeitura das calhas J falhou: {erroJ}" : "") +
                                    (erroT.Length > 0 ? $"\n\nLeitura das vigas T falhou: {erroT}" : "") +
                                    (erroI.Length > 0 ? $"\n\nLeitura das vigas I falhou: {erroI}" : "") +
                                    (erroR.Length > 0 ? $"\n\nLeitura das vigas R falhou: {erroR}" : ""));
            return Result.Cancelled;
        }
        if (erroT.Length > 0)
            TaskDialog.Show(Titulo, $"As vigas T não puderam ser lidas e ficam de fora:\n{erroT}");
        if (erroI.Length > 0)
            TaskDialog.Show(Titulo, $"As vigas I não puderam ser lidas e ficam de fora:\n{erroI}");
        if (erroR.Length > 0)
            TaskDialog.Show(Titulo, $"As vigas R não puderam ser lidas e ficam de fora:\n{erroR}");
        if (erroJ.Length > 0)
            TaskDialog.Show(Titulo, $"As calhas J não puderam ser lidas e ficam de fora:\n{erroJ}");

        string origem = $"{rL.NVigas} viga(s) L + {nT} T + {nI} I + {nR} R + {nJ} J ({rL.Origem}) · {doc.Title}";
        var vmL = rL.NVigas > 0 ? new VmEntradas(rL.Grupos, padroes, origem) : null;
        var vmT = nT > 0 ? new VmEntradasT(rT!.Grupos, cfgT!.Obra, origem, vmL?.Config.Limites) : null;
        var vmI = nI > 0 ? new VmEntradasI(rI!.Grupos, cfgI!.Obra, cfgI.Padroes, origem, vmL?.Config.Limites ?? vmT?.Config.Limites) : null;
        var vmR = nR > 0 ? new VmEntradasR(rR!.Grupos, cfgR!.Obra, origem, vmL?.Config.Limites ?? vmT?.Config.Limites ?? vmI?.Config.Limites) : null;
        var vmJ = nJ > 0 ? new VmEntradasJ(rJ!.Grupos, cfgJ!.Obra, origem,
                                           vmL?.Config.Limites ?? vmT?.Config.Limites ?? vmI?.Config.Limites ?? vmR?.Config.Limites) : null;
        var vm = new VmTodas(vmL, vmT, origem, vmI, vmR, vmJ) { AlturasLModelo = alturasL };
        // vigas apoiadas em vigas (2026-12-07, só informativo; falha → sem o texto)
        vm.Apoios = Apoios.LeitorApoios.Ler(uidoc, mapaL, padroes, cfgT, cfgI, cfgR, rL, rT, rI, rR);
        Apoios.ApoiosJanela.Atual = vm.Apoios;
        vm.Salvas = SessaoVigas(doc, vm);   // P1: entradas salvas no projeto reaplicadas
        vm.AvisoCoberturaLR = CoberturaLR(doc, rL, rR);   // P2: W apoiadas em L/R — a planilha não tem a carga
        try { return Executar(uiapp, uidoc, doc, vm, mapaL, cfgT, cfgI, cfgR, cfgJ); }
        finally { Apoios.ApoiosJanela.Atual = null; }
    }

    private static Result Executar(UIApplication uiapp, UIDocument uidoc, Document doc, VmTodas vm, Core.Mapeamento.MapeamentoParametros mapaL,
                                   ConfigT? cfgT, ConfigI? cfgI, ConfigR? cfgR, ConfigJ? cfgJ)
    {
        var dono = uiapp.MainWindowHandle;
        var jE = new JanelaEntradasTodas(vm);
        new WindowInteropHelper(jE).Owner = dono;
        if (jE.ShowDialog() != true) return Result.Cancelled;
        GravarSalvas(vm);   // P1: ao Dimensionar

        vm.CriarDimensionamento();
        vm.Salvas?.AdicionarERestaurar(Persistencia.RastreadorManual.DasLinhas(vm));   // AM4: soluções manuais salvas no projeto
        vm.Gravador = (altL, altT, altI, altR, altJ) =>
        {
            using var tg = new TransactionGroup(doc, NomeGrupo);
            tg.Start();
            ResultadoGravacao? gl = null, gt = null, gi = null, gr = null, gj = null;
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
            if (altR.Count > 0)
            {
                gr = GravadorResultadosR.Gravar(doc, cfgR!.MapaR, altR);
                if (!gr.Ok)
                {
                    tg.RollBack();
                    return new ResultadoGravacaoTodas(false, gl, gt, $"vigas R: {gr.Erro}" +
                        (gl is not null || gt is not null || gi is not null ? "\n(as gravações das outras vigas também foram desfeitas; os logs CSV podem ter linhas desta tentativa)" : ""), gi, gr);
                }
            }
            if (altJ.Count > 0)
            {
                gj = GravadorResultadosJ.Gravar(doc, cfgJ!.MapaJ, altJ, cfgJ.MapaU);
                if (!gj.Ok)
                {
                    tg.RollBack();
                    return new ResultadoGravacaoTodas(false, gl, gt, $"calhas J: {gj.Erro}" +
                        (gl is not null || gt is not null || gi is not null || gr is not null ? "\n(as gravações das outras vigas também foram desfeitas; os logs CSV podem ter linhas desta tentativa)" : ""), gi, gr, gj);
                }
            }
            tg.Assimilate();
            return new ResultadoGravacaoTodas(true, gl, gt, "", gi, gr, gj);
        };
        var jD = new JanelaDimensionamentoTodas(vm) { Obra = doc.Title, CaminhoModelo = doc.PathName };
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
        GravarSalvas(vm);   // P1: de novo ao fechar (configuração do otimizador mexida no dimensionamento)
        return Result.Succeeded;
    }

    /// <summary>P1 (2026-12-09): rastreia obra, configurações das abas e as marcas (com marca) de cada aba; reaplica o salvo.</summary>
    private static Persistencia.SessaoEntradas SessaoVigas(Document doc, VmTodas vm)
    {
        try { return Persistencia.SessoesJanelas.Vigas(doc, vm); }
        catch (Exception ex)
        {
            TaskDialog.Show(Titulo, $"As entradas salvas no projeto não puderam ser reaplicadas:\n{ex.Message}");
            return new Persistencia.SessaoEntradas(doc);
        }
    }

    /// <summary>P2 (2026-12-09): a planilha da L (e a R, cópia do motor da L) não tem carga distribuída extra — o motor da L não
    /// pode mudar. W apoiada em L/R → aviso com a reação (para o projetista conferir/levar em conta), sem entrar no cálculo.</summary>
    private static string CoberturaLR(Document doc, ResultadoLeitura rL, ResultadoLeituraR? rR)
    {
        if (rL.NVigas == 0 && (rR?.NVigas ?? 0) == 0) return "";
        var av = new List<string>();
        var porViga = Telhas.LeitorTelhasW.CargasPorViga(doc, av);
        if (porViga.Count == 0) return string.Join("; ", av);
        var linhas = new List<string>();
        foreach (var g in rL.Grupos)
            if (Core.Telhas.CargasW.PorMarca(g.Instancias.Select(v => v.Id), porViga) is { } c)
                linhas.Add($"L {g.Rotulo}: G1/G2/Q = {c.G1:0.###} / {c.G2:0.###} / {c.Q:0.###} tf/m");
        foreach (var g in rR?.Grupos ?? Enumerable.Empty<Core.Vigas.VPR.Leitura.GrupoVigaR>())
            if (Core.Telhas.CargasW.PorMarca(g.Instancias.Select(v => v.Id), porViga) is { } c)
                linhas.Add($"R {g.Rotulo}: G1/G2/Q = {c.G1:0.###} / {c.G2:0.###} / {c.Q:0.###} tf/m");
        if (linhas.Count == 0) return "";
        return "ATENÇÃO — terças W apoiadas em vigas L/R: a planilha da L (e da R) não tem carga distribuída extra, então a reação das W " +
               "NÃO entra no cálculo dessas marcas. Reação (planilha REAÇÃO, cargas padrão): " + string.Join("; ", linhas) + ".";
    }

    private static void GravarSalvas(VmTodas vm)
    {
        if (vm.Salvas?.Gravar() is { Length: > 0 } erro)
            TaskDialog.Show(Titulo, $"As entradas não puderam ser gravadas no projeto (continuam valendo só nesta sessão):\n{erro}");
    }
}
