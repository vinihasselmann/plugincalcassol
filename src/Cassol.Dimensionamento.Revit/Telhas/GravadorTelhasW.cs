using System.Globalization;
using System.IO;
using System.Text;
using Autodesk.Revit.DB;
using Cassol.Dimensionamento.Core.Telhas;

namespace Cassol.Dimensionamento.Revit.Telhas;

public sealed record ResultadoGravacaoW(bool Ok, int Marcas, int Pecas, string Log, string Erro = "");

/// <summary>
/// W3 (RW2/RW3): troca o tipo das peças W das marcas marcadas para um tipo W já existente, numa TransactionGroup
/// "Cassol - Telhas W" (um Ctrl+Z desfaz tudo). Não grava parâmetros na W (DW2). Log "… Cassol telhas W.csv" ao lado do .rvt.
/// </summary>
public static class GravadorTelhasW
{
    public const string NomeGrupo = "Cassol - Telhas W";
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string CaminhoLog(Document doc)
    {
        string pasta = string.IsNullOrEmpty(doc.PathName) ? Path.GetTempPath() : Path.GetDirectoryName(doc.PathName)!;
        string nome = string.IsNullOrEmpty(doc.PathName) ? doc.Title : Path.GetFileNameWithoutExtension(doc.PathName);
        return Path.Combine(pasta, $"{nome} - Cassol telhas W.csv");
    }

    public static ResultadoGravacaoW Gravar(Document doc, IReadOnlyList<(AcaoW Acao, string Detalhe)> acoes)
    {
        int marcas = 0, pecas = 0;
        using var tg = new TransactionGroup(doc, NomeGrupo);
        tg.Start();
        try
        {
            using (var t = new Transaction(doc, "Cassol - Troca de tipo das telhas W"))
            {
                t.Start();
                foreach (var (a, _) in acoes.Where(x => x.Acao.Troca))
                {
                    var destino = new ElementId(a.TipoParaId!.Value);
                    if (doc.GetElement(destino) is not FamilySymbol s) throw new InvalidOperationException($"{a.Marca}: tipo {a.NomeTipoPara} não encontrado");
                    if (!s.IsActive) s.Activate();
                    foreach (var id in a.Instancias)
                    {
                        if (doc.GetElement(new ElementId(id)) is not FamilyInstance fi) continue;
                        if (fi.Symbol.Id != destino) { fi.ChangeTypeId(destino); pecas++; }
                    }
                    marcas++;
                }
                if (t.Commit() != TransactionStatus.Committed) throw new InvalidOperationException("o Revit não aceitou as alterações");
            }
            tg.Assimilate();
        }
        catch (Exception ex)
        {
            if (tg.HasStarted()) tg.RollBack();
            return new ResultadoGravacaoW(false, 0, 0, "", ex.Message);
        }

        string caminho = CaminhoLog(doc);
        try
        {
            bool novo = !File.Exists(caminho);
            var sb = new StringBuilder();
            if (novo) sb.AppendLine("data;marca;de;para;tipo_novo;pecas;detalhe;aviso");
            string agora = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", Inv);
            foreach (var (a, d) in acoes.Where(x => x.Acao.Troca))
                sb.AppendLine(string.Join(";", agora, Csv(a.Marca), a.TipoDe, a.TipoPara, Csv(a.NomeTipoPara), a.Instancias.Count, Csv(d), Csv(a.Aviso)));
            File.AppendAllText(caminho, sb.ToString(), new UTF8Encoding(novo));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { caminho = ""; }
        return new ResultadoGravacaoW(true, marcas, pecas, caminho);
    }

    private static string Csv(string s) => s.IndexOfAny(new[] { ';', '"', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
}
