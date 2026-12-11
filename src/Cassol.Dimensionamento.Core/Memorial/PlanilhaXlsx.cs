using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Cassol.Dimensionamento.Core.Memorial;

/// <summary>
/// Edição mínima de .xlsx sem biblioteca externa (ZIP + XML) — docs/15-memoriais.md, ME1. Troca só o valor das células
/// pedidas (mantém estilo, fórmulas, gráficos e validações), acrescenta abas novas e marca <c>fullCalcOnLoad</c> para o
/// Excel recalcular ao abrir. Também cria uma planilha do zero (resumo). Sem dependência do Revit nem de DLL de terceiros.
/// </summary>
public sealed class PlanilhaXlsx : IDisposable
{
    private static readonly XNamespace Ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace NsR = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace NsPkg = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace NsCt = "http://schemas.openxmlformats.org/package/2006/content-types";
    private const string TipoWorksheet = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet";
    private const string CtWorksheet = "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml";
    private static readonly Regex RxCelula = new(@"^([A-Z]{1,3})(\d+)$", RegexOptions.Compiled);

    private readonly MemoryStream _ms;
    private readonly ZipArchive _zip;
    private readonly Dictionary<string, XDocument> _partes = new(StringComparer.Ordinal);   // caminho → XML alterado
    /// <summary>Abas editadas como TEXTO (caminho rápido: a planilha T/I tem 18 MB de XML — parsear custa ~1 s).</summary>
    private readonly Dictionary<string, string> _texto = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _abas;                                       // nome da aba → caminho

    private PlanilhaXlsx(byte[] bytes)
    {
        _ms = new MemoryStream();
        _ms.Write(bytes, 0, bytes.Length);
        _ms.Position = 0;
        _zip = new ZipArchive(_ms, ZipArchiveMode.Update, leaveOpen: true);
        _abas = LerAbas();
    }

    public static PlanilhaXlsx Abrir(byte[] modelo) => new(modelo);
    public static PlanilhaXlsx Abrir(string caminho) => new(File.ReadAllBytes(caminho));

    public IReadOnlyCollection<string> Abas => _abas.Keys;

    // ---------- leitura de partes ----------
    private XDocument Parte(string caminho)
    {
        if (_partes.TryGetValue(caminho, out var d)) return d;
        if (_texto.Remove(caminho, out var txt))
        {
            d = XDocument.Parse(txt, LoadOptions.PreserveWhitespace);
            _partes[caminho] = d;
            return d;
        }
        var e = _zip.GetEntry(caminho) ?? throw new InvalidOperationException($"xlsx sem a parte {caminho}");
        using var s = e.Open();
        d = XDocument.Load(s, LoadOptions.PreserveWhitespace);
        _partes[caminho] = d;
        return d;
    }

    private Dictionary<string, string> LerAbas()
    {
        var wb = Parte("xl/workbook.xml");
        var rels = Parte("xl/_rels/workbook.xml.rels");
        var alvo = rels.Root!.Elements(NsPkg + "Relationship")
                       .ToDictionary(r => (string)r.Attribute("Id")!, r => (string)r.Attribute("Target")!);
        var saida = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var s in wb.Root!.Element(Ns + "sheets")!.Elements(Ns + "sheet"))
        {
            string t = alvo[(string)s.Attribute(NsR + "id")!];
            saida[(string)s.Attribute("name")!] = t.StartsWith('/') ? t.TrimStart('/') : "xl/" + t;
        }
        return saida;
    }

    private string CaminhoAba(string aba) =>
        _abas.TryGetValue(aba, out var c) ? c : throw new InvalidOperationException($"xlsx sem a aba \"{aba}\"");

    /// <summary>Texto da aba, se ela ainda não foi carregada como XML.</summary>
    private string? Texto(string caminho)
    {
        if (_partes.ContainsKey(caminho)) return null;
        if (_texto.TryGetValue(caminho, out var t)) return t;
        var e = _zip.GetEntry(caminho) ?? throw new InvalidOperationException($"xlsx sem a parte {caminho}");
        using var r = new StreamReader(e.Open(), System.Text.Encoding.UTF8);
        t = r.ReadToEnd();
        _texto[caminho] = t;
        return t;
    }

    /// <summary>Posição do elemento &lt;c r="X"…&gt; no texto (início, fim exclusivo); null se não achou no formato padrão do Excel.</summary>
    private static (int Ini, int Fim)? Achar(string t, string celula)
    {
        string alvo = $"<c r=\"{celula}\"";
        int i = t.IndexOf(alvo, StringComparison.Ordinal);
        if (i < 0) return null;
        char prox = t[i + alvo.Length];
        if (prox != ' ' && prox != '>' && prox != '/') return null;
        int gt = t.IndexOf('>', i);
        if (t[gt - 1] == '/') return (i, gt + 1);
        int fim = t.IndexOf("</c>", gt, StringComparison.Ordinal);
        return fim < 0 ? null : (i, fim + 4);
    }

    private static readonly Regex RxEstilo = new(@"\ss=""(\d+)""", RegexOptions.Compiled);

    /// <summary>Caminho rápido: troca o elemento da célula no texto. false → usar o caminho XML.</summary>
    private bool TrocarTexto(string aba, string celula, string conteudo, string? tipo)
    {
        string caminho = CaminhoAba(aba);
        var t = Texto(caminho);
        if (t is null || Achar(t, celula) is not var (ini, fim)) return false;
        string abertura = t.Substring(ini, t.IndexOf('>', ini) - ini);
        var m = RxEstilo.Match(abertura);
        string novo = $"<c r=\"{celula}\"" + (m.Success ? $" s=\"{m.Groups[1].Value}\"" : "") + (tipo is null ? "" : $" t=\"{tipo}\"") + $">{conteudo}</c>";
        _texto[caminho] = string.Concat(t.AsSpan(0, ini), novo, t.AsSpan(fim));
        return true;
    }

    private static string Esc(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    private XElement SheetData(string aba)
    {
        if (!_abas.TryGetValue(aba, out var caminho)) throw new InvalidOperationException($"xlsx sem a aba \"{aba}\"");
        return Parte(caminho).Root!.Element(Ns + "sheetData") ?? throw new InvalidOperationException($"aba {aba} sem sheetData");
    }

    private static (int Col, int Lin) Ref(string celula)
    {
        var m = RxCelula.Match(celula);
        if (!m.Success) throw new ArgumentException($"célula inválida: {celula}");
        int col = 0;
        foreach (char ch in m.Groups[1].Value) col = col * 26 + (ch - 'A' + 1);
        return (col, int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture));
    }

    public static string Coluna(int col)
    {
        string s = "";
        for (; col > 0; col = (col - 1) / 26) s = (char)('A' + (col - 1) % 26) + s;
        return s;
    }

    private static XElement Celula(XElement sheetData, string celula, bool criar)
    {
        var (col, lin) = Ref(celula);
        XElement? linha = null;
        foreach (var r in sheetData.Elements(Ns + "row"))
        {
            int n = (int?)r.Attribute("r") ?? throw new InvalidOperationException("linha sem atributo r");
            if (n == lin) { linha = r; break; }
            if (n > lin)
            {
                if (!criar) return null!;
                linha = new XElement(Ns + "row", new XAttribute("r", lin));
                r.AddBeforeSelf(linha);
                break;
            }
        }
        if (linha is null)
        {
            if (!criar) return null!;
            linha = new XElement(Ns + "row", new XAttribute("r", lin));
            sheetData.Add(linha);
        }
        foreach (var c in linha.Elements(Ns + "c"))
        {
            var rc = (string?)c.Attribute("r") ?? throw new InvalidOperationException("célula sem atributo r");
            int cc = Ref(rc).Col;
            if (cc == col) return c;
            if (cc > col)
            {
                if (!criar) return null!;
                var nova = new XElement(Ns + "c", new XAttribute("r", celula));
                c.AddBeforeSelf(nova);
                return nova;
            }
        }
        if (!criar) return null!;
        var fim = new XElement(Ns + "c", new XAttribute("r", celula));
        linha.Add(fim);
        return fim;
    }

    private static void Limpar(XElement c)
    {
        c.Elements().Where(e => e.Name == Ns + "f" || e.Name == Ns + "v" || e.Name == Ns + "is").Remove();
        c.Attribute("t")?.Remove();
    }

    // ---------- escrita ----------
    public void Definir(string aba, string celula, double valor)
    {
        if (!double.IsFinite(valor)) throw new ArgumentException($"{aba}!{celula}: valor não finito");
        if (TrocarTexto(aba, celula, $"<v>{valor.ToString("R", CultureInfo.InvariantCulture)}</v>", null)) return;
        var c = Celula(SheetData(aba), celula, criar: true);
        Limpar(c);
        c.Add(new XElement(Ns + "v", valor.ToString("R", CultureInfo.InvariantCulture)));
    }

    public void Definir(string aba, string celula, string valor)
    {
        if (TrocarTexto(aba, celula, $"<is><t xml:space=\"preserve\">{Esc(valor)}</t></is>", "inlineStr")) return;
        var c = Celula(SheetData(aba), celula, criar: true);
        Limpar(c);
        c.SetAttributeValue("t", "inlineStr");
        c.Add(new XElement(Ns + "is", new XElement(Ns + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), valor)));
    }

    /// <summary>Esvazia a célula (valor ou fórmula), mantendo o estilo. Célula inexistente → nada.</summary>
    public void Apagar(string aba, string celula)
    {
        if (TrocarTexto(aba, celula, "", null)) return;
        if (Celula(SheetData(aba), celula, criar: false) is { } c) Limpar(c);
    }

    /// <summary>PI6d: muda o intervalo de uma tabela do Excel (ListObject) pelo nome — ex. "SEÇÃO_PILAR" → "H1:K60" — para as
    /// linhas acrescentadas entrarem nas referências estruturadas (PROCV(…; SEÇÃO_PILAR[]; …)).</summary>
    public void RedimensionarTabela(string nome, string novoRef)
    {
        foreach (var e in _zip.Entries.Where(e => e.FullName.StartsWith("xl/tables/", StringComparison.Ordinal) &&
                                                   e.FullName.EndsWith(".xml", StringComparison.Ordinal)).ToList())
        {
            var d = Parte(e.FullName);
            if ((string?)d.Root!.Attribute("name") != nome) continue;
            d.Root.SetAttributeValue("ref", novoRef);
            d.Root.Element(Ns + "autoFilter")?.SetAttributeValue("ref", novoRef);
            return;
        }
        throw new InvalidOperationException($"xlsx sem a tabela \"{nome}\"");
    }

    /// <summary>Valor guardado na célula (número como texto invariante; texto inline ou compartilhado); null se vazia.</summary>
    public string? Ler(string aba, string celula)
    {
        XElement? c = null;
        var txt = Texto(CaminhoAba(aba));
        if (txt is not null && Achar(txt, celula) is var (ini, fim))
            c = XElement.Parse($"<x xmlns=\"{Ns}\">{txt[ini..fim]}</x>").Elements().First();
        c ??= Celula(SheetData(aba), celula, criar: false);
        if (c is null) return null;
        string? t = (string?)c.Attribute("t");
        if (t == "inlineStr") return string.Concat(c.Element(Ns + "is")!.Descendants(Ns + "t").Select(x => x.Value));
        var v = c.Element(Ns + "v")?.Value;
        if (v is null) return null;
        if (t == "s")
        {
            var ss = Parte("xl/sharedStrings.xml").Root!.Elements(Ns + "si").ElementAt(int.Parse(v, CultureInfo.InvariantCulture));
            return string.Concat(ss.Descendants(Ns + "t").Select(x => x.Value));
        }
        return v;
    }

    /// <summary>A célula tem fórmula?</summary>
    public bool TemFormula(string aba, string celula)
    {
        var t = Texto(CaminhoAba(aba));
        if (t is not null && Achar(t, celula) is var (ini, fim))
            return t.IndexOf("<f", ini, fim - ini, StringComparison.Ordinal) >= 0;
        return Celula(SheetData(aba), celula, criar: false)?.Element(Ns + "f") is not null;
    }

    /// <summary>Apaga a cadeia de cálculo (xl/calcChain.xml + relação + content type). Necessário quando uma fórmula da
    /// planilha-modelo é trocada por valor: o Excel recusa abrir um calcChain que aponta para célula sem fórmula; sem ele, o
    /// Excel refaz a cadeia ao abrir.</summary>
    public void RemoverCadeiaDeCalculo()
    {
        const string cc = "xl/calcChain.xml";
        if (_zip.GetEntry(cc) is null) return;
        _zip.GetEntry(cc)!.Delete();
        _partes.Remove(cc);
        var rels = Parte("xl/_rels/workbook.xml.rels").Root!;
        rels.Elements().Where(e => ((string?)e.Attribute("Target") ?? "").EndsWith("calcChain.xml", StringComparison.Ordinal)).Remove();
        var tipos = Parte("[Content_Types].xml").Root!;
        tipos.Elements().Where(e => (string?)e.Attribute("PartName") == "/" + cc).Remove();
    }

    /// <summary>Excel recalcula tudo ao abrir (os valores em cache da cópia ficam velhos até lá).</summary>
    public void RecalcularAoAbrir()
    {
        var root = Parte("xl/workbook.xml").Root!;
        var calc = root.Element(Ns + "calcPr");
        if (calc is null)
        {
            calc = new XElement(Ns + "calcPr");
            var antes = new[] { "definedNames", "externalReferences", "functionGroups", "sheets" }
                .Select(n => root.Element(Ns + n)).First(e => e is not null)!;
            antes.AddAfterSelf(calc);
        }
        calc.SetAttributeValue("fullCalcOnLoad", "1");
    }

    /// <summary>Acrescenta uma aba com valores (string → texto, número → número, null → vazio). Linha 1 em negrito não é
    /// garantida (estilos do modelo são preservados; a aba nova usa o estilo padrão).</summary>
    public void AdicionarAba(string nome, IEnumerable<IReadOnlyList<object?>> linhas, IReadOnlyList<double>? larguras = null)
    {
        if (_abas.ContainsKey(nome)) throw new InvalidOperationException($"aba \"{nome}\" já existe");
        int n = 1;
        while (_zip.GetEntry($"xl/worksheets/sheet{n}.xml") is not null || _partes.ContainsKey($"xl/worksheets/sheet{n}.xml")) n++;
        string caminho = $"xl/worksheets/sheet{n}.xml";
        _partes[caminho] = new XDocument(Planilha(linhas, larguras, estilo: null));

        var rels = Parte("xl/_rels/workbook.xml.rels").Root!;
        var ids = rels.Elements(NsPkg + "Relationship").Select(r => (string)r.Attribute("Id")!).ToHashSet();
        int k = 1;
        while (ids.Contains($"rIdPlugin{k}")) k++;
        string rid = $"rIdPlugin{k}";
        rels.Add(new XElement(NsPkg + "Relationship", new XAttribute("Id", rid), new XAttribute("Type", TipoWorksheet),
                              new XAttribute("Target", $"worksheets/sheet{n}.xml")));

        var sheets = Parte("xl/workbook.xml").Root!.Element(Ns + "sheets")!;
        uint maxId = sheets.Elements(Ns + "sheet").Select(s => (uint)s.Attribute("sheetId")!).DefaultIfEmpty(0u).Max();
        sheets.Add(new XElement(Ns + "sheet", new XAttribute("name", nome), new XAttribute("sheetId", maxId + 1), new XAttribute(NsR + "id", rid)));

        var ct = Parte("[Content_Types].xml").Root!;
        ct.Add(new XElement(NsCt + "Override", new XAttribute("PartName", "/" + caminho), new XAttribute("ContentType", CtWorksheet)));
        _abas[nome] = caminho;
    }

    private static XElement Planilha(IEnumerable<IReadOnlyList<object?>> linhas, IReadOnlyList<double>? larguras, int? estilo)
    {
        var dados = new XElement(Ns + "sheetData");
        int l = 0;
        foreach (var linha in linhas)
        {
            l++;
            var row = new XElement(Ns + "row", new XAttribute("r", l));
            for (int i = 0; i < linha.Count; i++)
            {
                var v = linha[i];
                if (v is null) continue;
                var c = new XElement(Ns + "c", new XAttribute("r", Coluna(i + 1) + l));
                if (estilo is int s && l == 1) c.SetAttributeValue("s", s);
                switch (v)
                {
                    case double d when double.IsFinite(d): c.Add(new XElement(Ns + "v", d.ToString("R", CultureInfo.InvariantCulture))); break;
                    case int ii: c.Add(new XElement(Ns + "v", ii.ToString(CultureInfo.InvariantCulture))); break;
                    default:
                        c.SetAttributeValue("t", "inlineStr");
                        c.Add(new XElement(Ns + "is", new XElement(Ns + "t", new XAttribute(XNamespace.Xml + "space", "preserve"),
                                                                    Convert.ToString(v, CultureInfo.InvariantCulture))));
                        break;
                }
                row.Add(c);
            }
            dados.Add(row);
        }
        var ws = new XElement(Ns + "worksheet", new XAttribute(XNamespace.Xmlns + "r", NsR));
        if (larguras is { Count: > 0 })
            ws.Add(new XElement(Ns + "cols", larguras.Select((w, i) => new XElement(Ns + "col", new XAttribute("min", i + 1),
                new XAttribute("max", i + 1), new XAttribute("width", w.ToString(CultureInfo.InvariantCulture)), new XAttribute("customWidth", 1)))));
        ws.Add(dados);
        return ws;
    }

    public byte[] Bytes()
    {
        foreach (var (caminho, doc) in _partes)
        {
            _zip.GetEntry(caminho)?.Delete();
            var e = _zip.CreateEntry(caminho, CompressionLevel.Optimal);
            using var s = e.Open();
            doc.Save(s, SaveOptions.DisableFormatting);
        }
        foreach (var (caminho, txt) in _texto)
        {
            _zip.GetEntry(caminho)?.Delete();
            var e = _zip.CreateEntry(caminho, txt.Length > 1_000_000 ? CompressionLevel.Fastest : CompressionLevel.Optimal);
            using var w = new StreamWriter(e.Open(), new System.Text.UTF8Encoding(false));
            w.Write(txt);
        }
        _partes.Clear();
        _texto.Clear();
        _zip.Dispose();
        return _ms.ToArray();
    }

    public void Salvar(string caminho) => File.WriteAllBytes(caminho, Bytes());

    public void Dispose() { _zip.Dispose(); _ms.Dispose(); }

    /// <summary>Planilha nova (uma aba), com a linha 1 em negrito e larguras de coluna.</summary>
    public static byte[] Nova(string aba, IEnumerable<IReadOnlyList<object?>> linhas, IReadOnlyList<double>? larguras = null)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Escrever(string caminho, XDocument d)
            {
                using var s = zip.CreateEntry(caminho, CompressionLevel.Optimal).Open();
                d.Save(s, SaveOptions.DisableFormatting);
            }
            Escrever("[Content_Types].xml", new XDocument(new XElement(NsCt + "Types",
                new XElement(NsCt + "Default", new XAttribute("Extension", "rels"), new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                new XElement(NsCt + "Default", new XAttribute("Extension", "xml"), new XAttribute("ContentType", "application/xml")),
                new XElement(NsCt + "Override", new XAttribute("PartName", "/xl/workbook.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml")),
                new XElement(NsCt + "Override", new XAttribute("PartName", "/xl/worksheets/sheet1.xml"), new XAttribute("ContentType", CtWorksheet)),
                new XElement(NsCt + "Override", new XAttribute("PartName", "/xl/styles.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml")))));
            Escrever("_rels/.rels", new XDocument(new XElement(NsPkg + "Relationships",
                new XElement(NsPkg + "Relationship", new XAttribute("Id", "rId1"),
                    new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"), new XAttribute("Target", "xl/workbook.xml")))));
            Escrever("xl/workbook.xml", new XDocument(new XElement(Ns + "workbook", new XAttribute(XNamespace.Xmlns + "r", NsR),
                new XElement(Ns + "sheets", new XElement(Ns + "sheet", new XAttribute("name", aba), new XAttribute("sheetId", 1), new XAttribute(NsR + "id", "rId1"))))));
            Escrever("xl/_rels/workbook.xml.rels", new XDocument(new XElement(NsPkg + "Relationships",
                new XElement(NsPkg + "Relationship", new XAttribute("Id", "rId1"), new XAttribute("Type", TipoWorksheet), new XAttribute("Target", "worksheets/sheet1.xml")),
                new XElement(NsPkg + "Relationship", new XAttribute("Id", "rId2"),
                    new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles"), new XAttribute("Target", "styles.xml")))));
            Escrever("xl/styles.xml", new XDocument(new XElement(Ns + "styleSheet",
                new XElement(Ns + "fonts", new XAttribute("count", 2),
                    new XElement(Ns + "font", new XElement(Ns + "sz", new XAttribute("val", 11)), new XElement(Ns + "name", new XAttribute("val", "Calibri"))),
                    new XElement(Ns + "font", new XElement(Ns + "b"), new XElement(Ns + "sz", new XAttribute("val", 11)), new XElement(Ns + "name", new XAttribute("val", "Calibri")))),
                new XElement(Ns + "fills", new XAttribute("count", 2),
                    new XElement(Ns + "fill", new XElement(Ns + "patternFill", new XAttribute("patternType", "none"))),
                    new XElement(Ns + "fill", new XElement(Ns + "patternFill", new XAttribute("patternType", "gray125")))),
                new XElement(Ns + "borders", new XAttribute("count", 1),
                    new XElement(Ns + "border", new XElement(Ns + "left"), new XElement(Ns + "right"), new XElement(Ns + "top"), new XElement(Ns + "bottom"), new XElement(Ns + "diagonal"))),
                new XElement(Ns + "cellStyleXfs", new XAttribute("count", 1),
                    new XElement(Ns + "xf", new XAttribute("numFmtId", 0), new XAttribute("fontId", 0), new XAttribute("fillId", 0), new XAttribute("borderId", 0))),
                new XElement(Ns + "cellXfs", new XAttribute("count", 2),
                    new XElement(Ns + "xf", new XAttribute("numFmtId", 0), new XAttribute("fontId", 0), new XAttribute("fillId", 0), new XAttribute("borderId", 0), new XAttribute("xfId", 0)),
                    new XElement(Ns + "xf", new XAttribute("numFmtId", 0), new XAttribute("fontId", 1), new XAttribute("fillId", 0), new XAttribute("borderId", 0), new XAttribute("xfId", 0), new XAttribute("applyFont", 1))))));
            Escrever("xl/worksheets/sheet1.xml", new XDocument(Planilha(linhas, larguras, estilo: 1)));
        }
        return ms.ToArray();
    }
}
