using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Cassol.Dimensionamento.Core.Pilares;
using Cassol.Dimensionamento.Core.Pilares.Cargas;
using Cassol.Dimensionamento.Core.Pilares.Leitura;
using Cassol.Dimensionamento.Revit.Persistencia;
using Cassol.Dimensionamento.Revit.Pilares;

namespace Cassol.Dimensionamento.Revit.Comandos;

/// <summary>
/// PI6b (docs/21) + AM-P1/AM-P2 (docs/22) — "Dimensionar pilares": lê o pórtico (vista de corte ativa ou 2+ pilares
/// selecionados, como o Diagnóstico), as cargas das vigas (fonte "plugin") e abre a janela do pórtico: resultado por pilar,
/// seção manual (pórtico recalculado), "Abrir no P-Calc…" (janela no estilo do P-Calc). As escolhas manuais são gravadas
/// no projeto ao fechar (Extensible Storage do P1). "Aplicar no modelo…" grava TAXA-CA/seção (PI6c — GravadorPilares).
/// </summary>
[Transaction(TransactionMode.Manual)]
public class DimensionarPilaresCmd : IExternalCommand
{
    private const string Titulo = "Cassol — Dimensionar pilares";

    public Result Execute(ExternalCommandData dados, ref string mensagem, ElementSet elementos)
    {
        var uiapp = dados.Application;
        var uidoc = uiapp.ActiveUIDocument;
        if (uidoc is null) { TaskDialog.Show(Titulo, "Abra um modelo antes."); return Result.Cancelled; }
        var doc = uidoc.Document;

        List<PilarModelo> pilares;
        List<VigaModelo> vigas;
        try { pilares = LeitorPilares.Pilares(doc); vigas = LeitorPilares.Vigas(doc); }
        catch (Exception ex) { TaskDialog.Show(Titulo, $"Falha na leitura:\n{ex.Message}"); return Result.Failed; }
        if (pilares.Count == 0)
        {
            TaskDialog.Show(Titulo, "Nenhum pilar Cassol (família CASSOL-PREO-Pilar*, com SEÇÃO-Largura/SEÇÃO-Altura) no modelo.");
            return Result.Cancelled;
        }
        var (origem, msg) = LeitorPilares.Plano(uidoc, pilares);
        if (origem is null) { TaskDialog.Show(Titulo, msg); return Result.Cancelled; }
        var r = LeitorPortico.Ler(origem.Plano, pilares, vigas, somente: origem.Somente);
        if (r.Pilares.Count == 0) { TaskDialog.Show(Titulo, $"{origem.Descricao}: nenhum pilar Cassol cortado pelo plano."); return Result.Cancelled; }

        var avisos = new List<string>();
        var cargas = CargasPorticoModelo.Ler(uidoc, r, pilares, vigas, avisos);     // PI4c: REV.09 montada do modelo
        var limites = ConfigPilares.Carregar(avisos);
        var portico = new PorticoPilares(r, cargas, r.FaixaVentoM ?? new EntradaPortico().FaixaVento, origem.Descricao, avisos);
        try { uidoc.Selection.SetElementIds(r.Pilares.Select(p => new ElementId(p.Pilar.Id)).ToList()); } catch { /* conveniência */ }

        var salvas = ArmazenamentoEntradas.Ler(doc);
        var avRest = new List<string>();
        var j = new JanelaPilares(portico, limites, salvas, avRest)
        {
            TiposModelo = () => GravadorPilares.TiposModelo(doc),          // PI6c
            Gravador = plano => GravadorPilares.Gravar(doc, plano, origem.Descricao),
            Obra = doc.Title, CaminhoModelo = doc.PathName,                 // PI6d (memorial)
        };
        new WindowInteropHelper(j).Owner = uiapp.MainWindowHandle;
        j.ShowDialog();

        // AM-P2: escolhas manuais no projeto
        j.Coletar(salvas);
        if (ArmazenamentoEntradas.Gravar(doc, salvas) is { Length: > 0 } erro)
            TaskDialog.Show(Titulo, $"As escolhas manuais não puderam ser gravadas no projeto (valem só nesta sessão):\n{erro}");
        return Result.Succeeded;
    }
}
