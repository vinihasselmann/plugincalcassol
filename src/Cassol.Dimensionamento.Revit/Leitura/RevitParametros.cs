using System.Globalization;
using Autodesk.Revit.DB;

namespace Cassol.Dimensionamento.Revit.Leitura;

/// <summary>O que foi encontrado para um parâmetro numa instância (ou no tipo dela).</summary>
public sealed record InfoParametro(
    string Nome,
    string EncontradoEm,        // "instancia" | "tipo" | "ausente"
    string Storage,             // Double | Integer | String | ElementId | None
    string TipoDado,            // ForgeTypeId do spec (ex.: autodesk.spec.aec:length-2.0.0) ou ""
    bool SomenteLeitura,
    bool Compartilhado,
    string Texto,               // AsValueString() / AsString()
    double? Interno,            // valor interno da API (pés, kg/m³ interno…)
    double? Convertido,         // nas unidades da planilha (cm, kg/m³) quando o spec é conhecido
    string Unidade)             // unidade de Convertido
{
    public bool Existe => EncontradoEm != "ausente";
}

/// <summary>Leitura de parâmetros com conversão para as unidades da planilha (cm, kg/m³).</summary>
public static class RevitParametros
{
    public static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Pés (unidade interna da API) → cm.</summary>
    public static double PesParaCm(double pes) => UnitUtils.ConvertFromInternalUnits(pes, UnitTypeId.Centimeters);

    public static double CmParaPes(double cm) => UnitUtils.ConvertToInternalUnits(cm, UnitTypeId.Centimeters);

    /// <summary>
    /// Procura o parâmetro primeiro no nível esperado ("tipo" → tipo, senão instância) e depois no outro.
    /// Motivo (CSV do rvt-exemplo, 2026-11-26): o Revit expõe "Modelo" e "Nome do tipo" também na
    /// instância, vazios — procurar na instância primeiro devolvia o parâmetro errado.
    /// Um parâmetro vazio no primeiro nível só é aceito se o outro nível não tiver o parâmetro com valor.
    /// </summary>
    public static (Parameter? P, string Onde) Localizar(Element elemento, string nome, string? builtIn = null,
                                                        string nivelEsperado = "")
    {
        Parameter? Buscar(Element? el)
        {
            if (el is null) return null;
            if (builtIn is not null && Enum.TryParse<BuiltInParameter>(builtIn, out var bip))
            {
                var pb = el.get_Parameter(bip);
                if (pb is not null) return pb;
            }
            return el.LookupParameter(nome);
        }
        if (elemento is ElementType) return (Buscar(elemento), Buscar(elemento) is null ? "ausente" : "tipo");
        var tipo = elemento.Document.GetElement(elemento.GetTypeId());
        var ordem = nivelEsperado == "tipo"
            ? new (Element? E, string Onde)[] { (tipo, "tipo"), (elemento, "instancia") }
            : new (Element? E, string Onde)[] { (elemento, "instancia"), (tipo, "tipo") };
        (Parameter? P, string Onde)? vazio = null;
        foreach (var (el, onde) in ordem)
        {
            var p = Buscar(el);
            if (p is null) continue;
            if (p.HasValue && !(p.StorageType == StorageType.String && string.IsNullOrEmpty(p.AsString())))
                return (p, onde);
            vazio ??= (p, onde);
        }
        return vazio ?? (null, "ausente");
    }

    public static InfoParametro Ler(Element elemento, string nome, string? builtIn = null, string nivelEsperado = "")
    {
        var (p, onde) = Localizar(elemento, nome, builtIn, nivelEsperado);
        if (p is null)
            return new InfoParametro(nome, "ausente", "", "", false, false, "", null, null, "");

        string tipoDado = "";
        try { tipoDado = p.Definition.GetDataType()?.TypeId ?? ""; } catch { /* parâmetros sem spec */ }

        string texto = p.StorageType switch
        {
            StorageType.String => p.AsString() ?? "",
            _ => p.AsValueString() ?? "",
        };
        double? interno = p.StorageType switch
        {
            StorageType.Double => p.AsDouble(),
            StorageType.Integer => p.AsInteger(),
            StorageType.ElementId => p.AsElementId().Value,
            _ => null,
        };
        double? convertido = null;
        string unidade = "";
        if (p.StorageType == StorageType.Double)
        {
            var spec = SafeSpec(p);
            if (spec == SpecTypeId.Length)
            {
                convertido = PesParaCm(p.AsDouble());
                unidade = "cm";
            }
            else if (spec == SpecTypeId.MassDensity)
            {
                convertido = UnitUtils.ConvertFromInternalUnits(p.AsDouble(), UnitTypeId.KilogramsPerCubicMeter);
                unidade = "kg/m³";
            }
            else if (spec == SpecTypeId.AreaForce)          // LAJE-Sobrecarga
            {
                convertido = UnitUtils.ConvertFromInternalUnits(p.AsDouble(), UnitTypeId.KilogramsForcePerSquareMeter);
                unidade = "kgf/m²";
            }
            else if (spec == SpecTypeId.BarDiameter)        // LAJE-Diâmetro dos Cabos
            {
                convertido = UnitUtils.ConvertFromInternalUnits(p.AsDouble(), UnitTypeId.Millimeters);
                unidade = "mm";
            }
            else
            {
                convertido = p.AsDouble();
                unidade = "(interno)";
            }
        }
        else if (p.StorageType == StorageType.Integer)
        {
            convertido = p.AsInteger();
        }
        bool compartilhado = p.IsShared;
        return new InfoParametro(nome, onde, p.StorageType.ToString(), tipoDado, p.IsReadOnly, compartilhado,
                                 texto, interno, convertido, unidade);
    }

    /// <summary>Valor numérico em cm (comprimento) ou o número puro; null se ausente/não numérico.</summary>
    public static double? Numero(Element elemento, string nome, string? builtIn = null, string nivelEsperado = "")
    {
        var info = Ler(elemento, nome, builtIn, nivelEsperado);
        if (!info.Existe) return null;
        if (info.Convertido is double c) return c;
        return double.TryParse(info.Texto.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
    }

    public static string Texto(Element elemento, string nome, string? builtIn = null, string nivelEsperado = "") =>
        Ler(elemento, nome, builtIn, nivelEsperado).Texto;

    private static ForgeTypeId? SafeSpec(Parameter p)
    {
        try { return p.Definition.GetDataType(); } catch { return null; }
    }

    /// <summary>Formata número em pt-BR (vírgula decimal), vazio se null.</summary>
    public static string F(double? v, string formato = "0.###") => v is double d ? d.ToString(formato, PtBr) : "";
}
