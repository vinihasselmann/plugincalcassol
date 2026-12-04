using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;

namespace Cassol.Dimensionamento.Revit.Memorial;

/// <summary>Botão "Exportar memorial" das janelas (docs/15, ME3): escolhe a pasta, gera em segundo plano e mostra o resultado.</summary>
public static class ExportadorMemoriais
{
    /// <param name="montar">Monta os itens a partir do view-model (recebe a lista de marcas ignoradas para preencher).</param>
    public static async void Exportar(Window dono, Func<List<string>, List<ItemMemorial>> montar, string obra, string caminhoModelo)
    {
        var ignoradas = new List<string>();
        List<ItemMemorial> itens;
        try { itens = montar(ignoradas); }
        catch (Exception ex) { MessageBox.Show(dono, $"Falha ao montar os memoriais:\n{ex.Message}", dono.Title, MessageBoxButton.OK, MessageBoxImage.Error); return; }
        if (itens.Count == 0)
        {
            MessageBox.Show(dono, "Nenhuma marca dimensionada para gerar memorial. Clique em \"Dimensionar tudo\" antes." +
                                  (ignoradas.Count > 0 ? "\n\n• " + string.Join("\n• ", ignoradas.Take(10)) : ""), dono.Title);
            return;
        }
        string padrao = MontadorMemoriais.PastaPadrao(caminhoModelo);
        var dlg = new Microsoft.Win32.OpenFolderDialog
        {
            Title = $"Pasta onde criar \"{Path.GetFileName(padrao)}\" ({itens.Count} memorial(is) + resumo)",
            InitialDirectory = Path.GetDirectoryName(padrao),
        };
        if (dlg.ShowDialog(dono) != true) return;
        string pasta = Path.Combine(dlg.FolderName, Path.GetFileName(padrao));

        dono.Cursor = Cursors.Wait;
        dono.IsEnabled = false;
        ResultadoMemoriais r;
        try { r = await Task.Run(() => MontadorMemoriais.Gravar(itens, pasta, obra, ignoradas)); }
        catch (Exception ex)
        {
            MessageBox.Show(dono, $"Falha ao gravar os memoriais:\n{ex.Message}", dono.Title, MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        finally { dono.IsEnabled = true; dono.Cursor = null; }
        Concluir(dono, r);
    }

    /// <summary>Mostra o resultado e oferece abrir a pasta.</summary>
    public static void Concluir(Window? dono, ResultadoMemoriais r)
    {
        string titulo = dono?.Title ?? "Cassol — Memoriais";
        var msg = MontadorMemoriais.Mensagem(r) + "\n\nAbrir a pasta agora?";
        var res = dono is null ? MessageBox.Show(msg, titulo, MessageBoxButton.YesNo, r.Erros.Count > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information)
                               : MessageBox.Show(dono, msg, titulo, MessageBoxButton.YesNo, r.Erros.Count > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);
        if (res == MessageBoxResult.Yes)
            try { Process.Start(new ProcessStartInfo("explorer.exe", $"\"{r.Pasta}\"") { UseShellExecute = true }); } catch { /* sem explorer */ }
    }
}
