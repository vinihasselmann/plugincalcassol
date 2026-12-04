// Instalador .exe do add-in Cassol Dimensionamento (etapa 10, docs/16-instalador.md).
// Compilado pelo gerar-instalador.ps1 com o csc do .NET Framework 4.8 (presente em todo Windows 10/11) — C# 5, sem
// dependências. Os arquivos do add-in vão embutidos como recurso "payload.zip" (+ "versao.txt").
// Instala por usuário em %AppData%\Autodesk\Revit\Addins\2025 (sem administrador).
// Linha de comando: /desinstalar  ·  /s (silencioso: sem perguntas; falha se o Revit estiver aberto)
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

[assembly: AssemblyTitle("Instalador Cassol Dimensionamento")]
[assembly: AssemblyProduct("Cassol Dimensionamento")]
[assembly: AssemblyCompany("Cassol Pré-Fabricados")]

static class Programa
{
    const string Titulo = "Cassol Dimensionamento - Instalador";
    const string VersaoRevit = "2025";

    [STAThread]
    static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        bool silencioso = args.Any(a => a.Equals("/s", StringComparison.OrdinalIgnoreCase));
        bool desinstalar = args.Any(a => a.Equals("/desinstalar", StringComparison.OrdinalIgnoreCase));

        string addins = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                     "Autodesk", "Revit", "Addins", VersaoRevit);
        string destino = Path.Combine(addins, "Cassol.Dimensionamento");
        string manifesto = Path.Combine(addins, "Cassol.Dimensionamento.addin");
        string versao = LerVersao();
        bool instalado = File.Exists(manifesto) || Directory.Exists(destino);

        if (!silencioso && !desinstalar)
        {
            if (instalado)
            {
                var r = Pergunta("O add-in Cassol Dimensionamento já está instalado neste usuário.\n\n" + versao +
                                 "\n\nSim = atualizar / reinstalar esta versão\nNão = desinstalar\nCancelar = sair",
                                 MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (r == DialogResult.Cancel) return 0;
                if (r == DialogResult.No) desinstalar = true;
            }
            else
            {
                var r = Pergunta("Instalar o add-in Cassol Dimensionamento no Revit " + VersaoRevit + "?\n\n" + versao +
                                 "\n\nInstala só para o usuário atual do Windows (não precisa de administrador).",
                                 MessageBoxButtons.OKCancel, MessageBoxIcon.Question);
                if (r != DialogResult.OK) return 0;
            }
        }

        while (Process.GetProcessesByName("Revit").Length > 0)
        {
            if (silencioso) return 2;
            var r = Pergunta("O Revit está aberto.\n\nFeche todas as janelas do Revit e clique em Repetir.",
                             MessageBoxButtons.RetryCancel, MessageBoxIcon.Warning);
            if (r != DialogResult.Retry) return 1;
        }

        try
        {
            if (desinstalar)
            {
                if (File.Exists(manifesto)) File.Delete(manifesto);
                if (Directory.Exists(destino)) Directory.Delete(destino, true);
                Aviso("Add-in removido do Revit " + VersaoRevit + ".\n\n(As configurações pessoais em %AppData%\\Cassol foram mantidas.)",
                      MessageBoxIcon.Information, silencioso);
                return 0;
            }

            // versão anterior sai inteira; configurações do usuário (%AppData%\Cassol) não são tocadas
            if (Directory.Exists(destino)) Directory.Delete(destino, true);
            Directory.CreateDirectory(destino);

            int n = 0;
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
            using (var zip = new ZipArchive(s, ZipArchiveMode.Read))
            {
                foreach (var e in zip.Entries)
                {
                    if (string.IsNullOrEmpty(e.Name)) continue;
                    string alvo = e.Name.EndsWith(".addin", StringComparison.OrdinalIgnoreCase)
                        ? Path.Combine(addins, e.Name)
                        : Path.Combine(destino, e.Name);
                    using (var origem = e.Open())
                    using (var arq = File.Create(alvo))
                        origem.CopyTo(arq);
                    n++;
                }
            }
            if (!File.Exists(manifesto)) throw new Exception("o manifesto Cassol.Dimensionamento.addin não foi gravado.");

            Aviso("Instalado com sucesso (" + n + " arquivos).\n\n" + versao +
                  "\n\nAbra o Revit " + VersaoRevit + ": aba \"Cassol\".\nNa primeira vez o Revit pergunta se carrega o add-in: escolha \"Sempre carregar\".",
                  MessageBoxIcon.Information, silencioso);
            return 0;
        }
        catch (Exception ex)
        {
            Aviso("Falha: " + ex.Message + "\n\nConfira se o Revit está fechado e tente de novo.", MessageBoxIcon.Error, silencioso);
            return 1;
        }
    }

    static string LerVersao()
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("versao.txt"))
        {
            if (s == null) return "";
            using (var r = new StreamReader(s))
                return string.Join("\n", r.ReadToEnd().Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
                                          .Skip(1).Where(l => !l.StartsWith("Commit")).ToArray());
        }
    }

    static DialogResult Pergunta(string texto, MessageBoxButtons botoes, MessageBoxIcon icone)
    {
        return MessageBox.Show(texto, Titulo, botoes, icone);
    }

    static void Aviso(string texto, MessageBoxIcon icone, bool silencioso)
    {
        if (!silencioso) MessageBox.Show(texto, Titulo, MessageBoxButtons.OK, icone);
    }
}
