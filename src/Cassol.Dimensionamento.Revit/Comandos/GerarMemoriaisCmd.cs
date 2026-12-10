using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Cassol.Dimensionamento.Revit.LajeAlveolar;
using Cassol.Dimensionamento.Revit.Leitura;
using Cassol.Dimensionamento.Revit.Memorial;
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
/// Botão "Gerar memoriais" (docs/15-memoriais.md, ME2b/ME4): lê as vigas L/T/I/R/J e as lajes LP (seleção ou modelo inteiro),
/// dimensiona com as ENTRADAS PADRÃO (mesma leitura do "Dimensionar vigas"/"Dimensionar lajes", sem as janelas) e grava os
/// memoriais + resumo. Não grava nada no modelo. Edições de entrada só valem pelo botão "Exportar memorial" das janelas.
/// </summary>
[Transaction(TransactionMode.ReadOnly)]
public class GerarMemoriaisCmd : IExternalCommand
{
    private const string Titulo = "Cassol — Gerar memoriais";

    public Result Execute(ExternalCommandData dados, ref string mensagem, ElementSet elementos)
    {
        var uiapp = dados.Application;
        var uidoc = uiapp.ActiveUIDocument;
        if (uidoc is null) { TaskDialog.Show(Titulo, "Abra um modelo antes."); return Result.Cancelled; }
        var doc = uidoc.Document;
        var sel = uidoc.Selection.GetElementIds();

        // ---- leitura (mesma do DimensionarTodasCmd, que não foi alterado)
        VmTodas? vm = null;
        var avisosLeitura = new List<string>();
        try
        {
            var (mapaL, padroes) = LeitorVigas.CarregarConfig();
            var rL = LeitorVigas.Ler(uidoc, mapaL, padroes, modeloInteiro: true);
            ConfigT? cfgT = null; ResultadoLeituraT? rT = null;
            try { cfgT = LeitorVigasT.CarregarConfig(); rT = LeitorVigasT.Ler(uidoc, cfgT, modeloInteiro: true); }
            catch (Exception ex) { avisosLeitura.Add($"vigas T não lidas: {ex.Message}"); }
            ConfigI? cfgI = null; ResultadoLeituraI? rI = null;
            try { cfgI = LeitorVigasI.CarregarConfig(); rI = LeitorVigasI.Ler(uidoc, cfgI, modeloInteiro: true); }
            catch (Exception ex) { avisosLeitura.Add($"vigas I não lidas: {ex.Message}"); }
            ConfigR? cfgR = null; ResultadoLeituraR? rR = null;
            IReadOnlyDictionary<string, double> alturasL = new Dictionary<string, double>();
            try
            {
                cfgR = LeitorVigasR.CarregarConfig(); rR = LeitorVigasR.Ler(uidoc, cfgR, modeloInteiro: true);
                if (rR.NVigas > 0) alturasL = LeitorVigasR.AlturasLDoModelo(doc, mapaL);
            }
            catch (Exception ex) { avisosLeitura.Add($"vigas R não lidas: {ex.Message}"); }

            ConfigJ? cfgJ = null; ResultadoLeituraJ? rJ = null;
            try { cfgJ = LeitorVigasJ.CarregarConfig(); rJ = LeitorVigasJ.Ler(uidoc, cfgJ, modeloInteiro: true); }
            catch (Exception ex) { avisosLeitura.Add($"calhas J não lidas: {ex.Message}"); }

            int nT = rT?.NVigas ?? 0, nI = rI?.NVigas ?? 0, nR = rR?.NVigas ?? 0, nJ = rJ?.NVigas ?? 0;
            if (rL.NVigas + nT + nI + nR + nJ > 0)
            {
                string origem = $"{rL.NVigas} viga(s) L + {nT} T + {nI} I + {nR} R + {nJ} J ({rL.Origem}) · {doc.Title}";
                var vmL = rL.NVigas > 0 ? new VmEntradas(rL.Grupos, padroes, origem) : null;
                var vmT = nT > 0 ? new VmEntradasT(rT!.Grupos, cfgT!.Obra, origem, vmL?.Config.Limites) : null;
                var vmI = nI > 0 ? new VmEntradasI(rI!.Grupos, cfgI!.Obra, cfgI.Padroes, origem, vmL?.Config.Limites ?? vmT?.Config.Limites) : null;
                var vmR = nR > 0 ? new VmEntradasR(rR!.Grupos, cfgR!.Obra, origem, vmL?.Config.Limites ?? vmT?.Config.Limites ?? vmI?.Config.Limites) : null;
                var vmJ = nJ > 0 ? new VmEntradasJ(rJ!.Grupos, cfgJ!.Obra, origem,
                                                   vmL?.Config.Limites ?? vmT?.Config.Limites ?? vmI?.Config.Limites ?? vmR?.Config.Limites) : null;
                vm = new VmTodas(vmL, vmT, origem, vmI, vmR, vmJ) { AlturasLModelo = alturasL };
                vm.Apoios = Apoios.LeitorApoios.Ler(uidoc, mapaL, padroes, cfgT, cfgI, cfgR, rL, rT, rI, rR, avisosLeitura);   // 2026-12-07
                Persistencia.SessaoEntradas? salvas = null;
                try { salvas = Persistencia.SessoesJanelas.Vigas(doc, vm); }   // W4/P1: memoriais com as entradas salvas no projeto
                catch (Exception ex) { avisosLeitura.Add($"entradas salvas das vigas não reaplicadas: {ex.Message}"); }
                vm.CriarDimensionamento();
                // AM4 (docs/22): marcas com solução manual salva saem no memorial com ela
                try { salvas?.AdicionarERestaurar(Persistencia.RastreadorManual.DasLinhas(vm)); }
                catch (Exception ex) { avisosLeitura.Add($"soluções manuais salvas não reaplicadas: {ex.Message}"); }
            }
        }
        catch (Exception ex) { TaskDialog.Show(Titulo, $"Falha na leitura das vigas:\n{ex.Message}"); return Result.Failed; }

        VmLajes? vmLajes = null;
        try
        {
            var marcas = LeitorLajes.Ler(doc, sel.Count > 0 ? sel : null);
            if (marcas.Count > 0)
            {
                vmLajes = new VmLajes(marcas, doc.Title);
                try { Persistencia.SessoesJanelas.Lajes(doc, vmLajes); }
                catch (Exception ex) { avisosLeitura.Add($"entradas salvas das lajes não reaplicadas: {ex.Message}"); }
            }
        }
        catch (Exception ex) { avisosLeitura.Add($"lajes não lidas: {ex.Message}"); }

        // W4 (2026-12-09): terças W (seleção ou modelo inteiro), com as entradas salvas no projeto
        Telhas.VmTelhasW? vmW = null;
        try
        {
            var lw = Telhas.LeitorTelhasW.Ler(uidoc);
            if (lw.Grupos.Count > 0)
            {
                vmW = new Telhas.VmTelhasW(lw, doc.Title);
                try { Persistencia.SessoesJanelas.Telhas(doc, vmW); }
                catch (Exception ex) { avisosLeitura.Add($"entradas salvas das telhas W não reaplicadas: {ex.Message}"); }
            }
        }
        catch (Exception ex) { avisosLeitura.Add($"telhas W não lidas: {ex.Message}"); }

        if (vm is null && vmLajes is null && vmW is null)
        {
            TaskDialog.Show(Titulo, "Nenhuma viga L/T/I/R/J, laje LP nem telha W " + (sel.Count > 0 ? "na seleção." : "no modelo.") +
                                    (avisosLeitura.Count > 0 ? "\n\n" + string.Join("\n", avisosLeitura) : ""));
            return Result.Cancelled;
        }

        // ---- pasta
        string padrao = MontadorMemoriais.PastaPadrao(doc.PathName);
        var dlg = new Microsoft.Win32.OpenFolderDialog
        {
            Title = $"Pasta onde criar \"{Path.GetFileName(padrao)}\" (memoriais com as entradas salvas no projeto, ou as padrão)",
            InitialDirectory = Path.GetDirectoryName(padrao),
        };
        if (dlg.ShowDialog() != true) return Result.Cancelled;
        string pasta = Path.Combine(dlg.FolderName, Path.GetFileName(padrao));

        // ---- dimensiona + grava numa janela de progresso (o dimensionamento é assíncrono)
        ResultadoMemoriais? res = null;
        string? erro = null;
        var texto = new TextBlock { Text = "Dimensionando…", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
        var barra = new ProgressBar { Height = 16, Minimum = 0, Maximum = 100 };
        var janela = new Window
        {
            Title = Titulo, Width = 560, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel { Margin = new Thickness(16), Children = { texto, barra } },
        };
        new WindowInteropHelper(janela).Owner = uiapp.MainWindowHandle;
        janela.Loaded += async (_, _) =>
        {
            try
            {
                if (vm is not null)
                {
                    vm.PropertyChanged += (_, e) =>
                    {
                        if (e.PropertyName is nameof(VmTodas.Progresso) or nameof(VmTodas.ProgressoTexto))
                            janela.Dispatcher.Invoke(() => { barra.Value = vm.Progresso; texto.Text = "Dimensionando vigas — " + vm.ProgressoTexto; });
                    };
                    await vm.Dimensionar();
                }
                texto.Text = "Gravando os memoriais…";
                barra.Value = 0;
                var ignoradas = new List<string>();
                var itens = new List<ItemMemorial>();
                if (vm is not null) itens.AddRange(MontadorMemoriais.DeVigas(vm, doc.Title, ignoradas));
                if (vmLajes is not null) itens.AddRange(MontadorMemoriais.DeLajes(vmLajes, doc.Title, ignoradas));
                if (vmW is not null) itens.AddRange(MontadorMemoriais.DeTelhasW(vmW, doc.Title, ignoradas));
                var prog = new Progress<(int Feitos, int Total)>(p => { barra.Value = 100.0 * p.Feitos / Math.Max(1, p.Total); texto.Text = $"Gravando os memoriais… {p.Feitos}/{p.Total}"; });
                res = await Task.Run(() => MontadorMemoriais.Gravar(itens, pasta, doc.Title, ignoradas, prog));
            }
            catch (Exception ex) { erro = ex.Message; }
            finally { janela.Close(); }
        };
        janela.ShowDialog();

        if (erro is not null) { TaskDialog.Show(Titulo, $"Falha:\n{erro}"); return Result.Failed; }
        if (res is null) return Result.Cancelled;
        if (avisosLeitura.Count > 0) res = res with { Ignoradas = res.Ignoradas.Concat(avisosLeitura).ToList() };
        ExportadorMemoriais.Concluir(null, res);
        return Result.Succeeded;
    }
}
