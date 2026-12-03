using System.Globalization;
using System.IO;
using System.Text;
using Autodesk.Revit.DB;
using Cassol.Dimensionamento.Core.Renumerar;

namespace Cassol.Dimensionamento.Revit.Renumerar;

public sealed record ResultadoRenumerar(bool Ok, int Marcas, int Nomes, string Log, string Erro = "");

/// <summary>
/// N3 — grava Marca de tipo e nome dos tipos numa TransactionGroup ("Cassol - Renumerar elementos": um Ctrl+Z desfaz tudo).
/// Nomes em duas passadas (temporário → definitivo) para permitir trocas A↔B. Log CSV ao lado do .rvt.
/// </summary>
public static class GravadorRenumerar
{
    public const string NomeGrupo = "Cassol - Renumerar elementos";

    public static string CaminhoLog(Document doc)
    {
        string pasta = string.IsNullOrEmpty(doc.PathName) ? Path.GetTempPath() : Path.GetDirectoryName(doc.PathName)!;
        string nome = string.IsNullOrEmpty(doc.PathName) ? doc.Title : Path.GetFileNameWithoutExtension(doc.PathName);
        return Path.Combine(pasta, $"{nome} - Cassol renumerar.csv");
    }

    /// <summary>Linhas aprovadas (sem erro) com marca e/ou nome mudando.</summary>
    public static ResultadoRenumerar Gravar(Document doc, IReadOnlyList<LinhaRenumerar> linhas)
    {
        int marcas = 0, nomes = 0;
        var log = new List<string>();
        var agora = DateTime.Now;
        using var tg = new TransactionGroup(doc, NomeGrupo);
        tg.Start();
        try
        {
            using (var t = new Transaction(doc, "Cassol - Renumerar (marcas e nomes)"))
            {
                t.Start();
                var tipos = linhas.ToDictionary(l => l.Tipo.Id, l => doc.GetElement(new ElementId(l.Tipo.Id))
                                                   ?? throw new InvalidOperationException($"tipo {l.Tipo.NomeAtual} não encontrado no modelo"));
                foreach (var l in linhas.Where(l => l.Marca != l.Tipo.Marca))
                {
                    var p = tipos[l.Tipo.Id].get_Parameter(BuiltInParameter.ALL_MODEL_TYPE_MARK)
                            ?? throw new InvalidOperationException($"{l.Tipo.NomeAtual}: sem o parâmetro Marca de tipo");
                    p.Set(l.Marca);
                    marcas++;
                }
                var renomear = linhas.Where(l => l.Muda && l.NomeNovo is not null).ToList();
                // nome temporário SEM caracteres proibidos pelo Revit ( \ : { } [ ] | ; < > ? ` ~ )
                foreach (var l in renomear) tipos[l.Tipo.Id].Name = $"cassol-tmp-{l.Tipo.Id}-{Guid.NewGuid():N}";
                foreach (var l in renomear)
                {
                    try { tipos[l.Tipo.Id].Name = l.NomeNovo!; nomes++; }
                    catch (Autodesk.Revit.Exceptions.ArgumentException ex)
                    { throw new InvalidOperationException($"{l.Tipo.NomeAtual} → {l.NomeNovo}: {ex.Message}"); }
                }
                if (t.Commit() != TransactionStatus.Committed) throw new InvalidOperationException("o Revit não aceitou as alterações");
            }
            tg.Assimilate();
            foreach (var l in linhas)
                log.Add(string.Join(";", agora.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), l.Tipo.Categoria, l.Tipo.Modelo,
                                    Csv(l.Tipo.NomeAtual), Csv(l.NomeNovo ?? l.Tipo.NomeAtual), Csv(l.Tipo.Marca), Csv(l.Marca), l.Tipo.NPecas));
        }
        catch (Exception ex)
        {
            if (tg.HasStarted()) tg.RollBack();
            return new ResultadoRenumerar(false, 0, 0, "", ex.Message);
        }

        string caminho = CaminhoLog(doc);
        try
        {
            bool novo = !File.Exists(caminho);
            var sb = new StringBuilder();
            if (novo) sb.AppendLine("data;elemento;modelo;nome_antes;nome_depois;marca_antes;marca_depois;pecas");
            foreach (var l in log) sb.AppendLine(l);
            File.AppendAllText(caminho, sb.ToString(), new UTF8Encoding(novo));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { caminho = ""; }
        return new ResultadoRenumerar(true, marcas, nomes, caminho);
    }

    private static string Csv(string s) => s.IndexOfAny(new[] { ';', '"', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
}
