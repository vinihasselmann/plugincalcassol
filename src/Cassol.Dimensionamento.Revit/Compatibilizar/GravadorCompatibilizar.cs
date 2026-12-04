using System.Globalization;
using System.IO;
using System.Text;
using Autodesk.Revit.DB;
using Cassol.Dimensionamento.Core.Compatibilizar;

namespace Cassol.Dimensionamento.Revit.Compatibilizar;

public sealed record ResultadoGravacaoCA(bool Ok, int Tipos, string Log, string Erro = "");

/// <summary>
/// Grava ASSENTO-Altura (L) / SOLIDARIZAÇÃO-Altura e -Largura (T/I, CA7) no PRÓPRIO tipo (CA3) numa TransactionGroup
/// "Cassol - Compatibilizar assento" (um Ctrl+Z desfaz tudo). O nome do tipo não muda — o Renumerar refaz (CA-b).
/// Log "… Cassol assento.csv" ao lado do .rvt.
/// </summary>
public static class GravadorCompatibilizar
{
    public const string NomeGrupo = "Cassol - Compatibilizar assento";
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string CaminhoLog(Document doc)
    {
        string pasta = string.IsNullOrEmpty(doc.PathName) ? Path.GetTempPath() : Path.GetDirectoryName(doc.PathName)!;
        string nome = string.IsNullOrEmpty(doc.PathName) ? doc.Title : Path.GetFileNameWithoutExtension(doc.PathName);
        return Path.Combine(pasta, $"{nome} - Cassol assento.csv");
    }

    public static ResultadoGravacaoCA Gravar(Document doc, IReadOnlyList<LinhaCA> linhas)
    {
        int n = 0;
        using var tg = new TransactionGroup(doc, NomeGrupo);
        tg.Start();
        try
        {
            using (var t = new Transaction(doc, "Cassol - Assento / solidarização"))
            {
                t.Start();
                foreach (var l in linhas.Where(l => l.Muda))
                {
                    var tipo = doc.GetElement(new ElementId(l.TipoId)) ?? throw new InvalidOperationException($"tipo {l.NomeTipo} não encontrado");
                    if (l.MudaAltura) DefinirCm(tipo, l.NomeTipo, l.Parametro, l.Novo!.Value);
                    if (l.MudaLargura) DefinirCm(tipo, l.NomeTipo, Compatibilizador.ParamLargura, l.LarguraNova!.Value);   // CA7
                    n++;
                }
                if (t.Commit() != TransactionStatus.Committed) throw new InvalidOperationException("o Revit não aceitou as alterações");
            }
            tg.Assimilate();
        }
        catch (Exception ex)
        {
            if (tg.HasStarted()) tg.RollBack();
            return new ResultadoGravacaoCA(false, 0, "", ex.Message);
        }

        string caminho = CaminhoLog(doc);
        try
        {
            bool novo = !File.Exists(caminho);
            var sb = new StringBuilder();
            if (novo) sb.AppendLine("data;tipologia;marca;tipo;parametro;antes_cm;depois_cm;hinf_novo_cm;solid_largura_antes_cm;solid_largura_depois_cm;pecas;lajes;avisos");
            string agora = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", Inv);
            foreach (var l in linhas.Where(l => l.Muda))
                sb.AppendLine(string.Join(";", agora, l.Tipologia, Csv(l.Marca), Csv(l.NomeTipo), l.Parametro,
                                          l.Atual?.ToString("0.##", Inv) ?? "", l.MudaAltura ? l.Novo?.ToString("0.##", Inv) ?? "" : "",
                                          l.MudaAltura ? l.HinfNovo?.ToString("0.##", Inv) ?? "" : "",
                                          l.LarguraAtual?.ToString("0.##", Inv) ?? "", l.MudaLargura ? l.LarguraNova?.ToString("0.##", Inv) ?? "" : "",
                                          l.Pecas.Count, Csv(l.Lajes), Csv(string.Join(" | ", l.Avisos))));
            File.AppendAllText(caminho, sb.ToString(), new UTF8Encoding(novo));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { caminho = ""; }
        return new ResultadoGravacaoCA(true, n, caminho);
    }

    private static void DefinirCm(Element tipo, string nome, string parametro, double cm)
    {
        var p = tipo.LookupParameter(parametro) ?? throw new InvalidOperationException($"{nome}: sem o parâmetro {parametro}");
        if (p.IsReadOnly) throw new InvalidOperationException($"{nome}: {parametro} é somente leitura (fórmula na família?)");
        if (p.StorageType != StorageType.Double) throw new InvalidOperationException($"{nome}: {parametro} não é numérico");
        p.Set(UnitUtils.ConvertToInternalUnits(cm, UnitTypeId.Centimeters));
    }

    private static string Csv(string s) => s.IndexOfAny(new[] { ';', '"', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
}
