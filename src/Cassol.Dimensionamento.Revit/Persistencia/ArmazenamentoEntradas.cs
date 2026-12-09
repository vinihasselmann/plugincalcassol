using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;
using Cassol.Dimensionamento.Core.Persistencia;

namespace Cassol.Dimensionamento.Revit.Persistencia;

/// <summary>
/// P1 (2026-12-09, docs/20 §P1): as entradas digitadas ficam DENTRO do .rvt — Extensible Storage num DataStorage próprio
/// ("Cassol - entradas do dimensionamento"), um campo texto com o JSON de <see cref="DocEntradasSalvas"/>. Vai junto com o modelo
/// (dois PCs, modelo central) sem arquivo para carregar à mão (DW4).
/// </summary>
public static class ArmazenamentoEntradas
{
    private static readonly Guid IdSchema = new("6F3C2A1E-8B4D-4E7A-9C51-2D7E0B9A4C13");
    private const string NomeSchema = "CassolEntradasDimensionamento";
    private const string Campo = "Json";
    public const string NomeTransacao = "Cassol - entradas do dimensionamento";

    private static Schema ObterSchema()
    {
        var s = Schema.Lookup(IdSchema);
        if (s is not null) return s;
        var b = new SchemaBuilder(IdSchema);
        b.SetSchemaName(NomeSchema);
        b.SetVendorId("CASSOL");
        b.SetReadAccessLevel(AccessLevel.Public);
        b.SetWriteAccessLevel(AccessLevel.Public);
        b.SetDocumentation("Entradas digitadas nas janelas do plugin Cassol (JSON).");
        b.AddSimpleField(Campo, typeof(string));
        return b.Finish();
    }

    private static DataStorage? Elemento(Document doc)
    {
        var s = Schema.Lookup(IdSchema);
        if (s is null) return null;
        return new FilteredElementCollector(doc).OfClass(typeof(DataStorage)).Cast<DataStorage>()
                                               .FirstOrDefault(d => d.GetEntity(s) is { } en && en.IsValid());
    }

    /// <summary>JSON gravado no projeto ("" se ainda não há).</summary>
    public static string LerJson(Document doc)
    {
        try
        {
            var s = Schema.Lookup(IdSchema);
            var e = s is null ? null : Elemento(doc)?.GetEntity(s);
            return e is not null && e.IsValid() ? e.Get<string>(Campo) ?? "" : "";
        }
        catch (Exception) { return ""; }
    }

    public static DocEntradasSalvas Ler(Document doc) => DocEntradasSalvas.DeJson(LerJson(doc));

    /// <summary>Grava (transação própria) se o JSON mudou. Retorna "" se ok/sem mudança, ou a mensagem de erro.</summary>
    public static string Gravar(Document doc, DocEntradasSalvas d)
    {
        string json = d.ParaJson();
        if (json == LerJson(doc) || (d.NMarcas == 0 && d.Config.Count == 0 && LerJson(doc).Length == 0)) return "";
        if (doc.IsReadOnly) return "modelo somente leitura";
        try
        {
            using var t = new Transaction(doc, NomeTransacao);
            t.Start();
            var s = ObterSchema();
            var ds = Elemento(doc) ?? DataStorage.Create(doc);
            var e = new Entity(s);
            e.Set(Campo, json);
            ds.SetEntity(e);
            t.Commit();
            return "";
        }
        catch (Exception ex) { return ex.Message; }
    }
}
