using System.Globalization;
using System.Text.Json.Nodes;

namespace Cassol.Dimensionamento.Core.Pilares;

// Porte C# da planilha "PILARES - LEVANTAMENTO DE ESFORÇOS REV.09" (fase PI5; referência = engine/pilar_levantamento.py,
// idêntico ao Excel em 40 casos). Cada valor traz a célula de origem. Catálogo BASES = engine/pilar_bases.json (embutido).
// Unidades da planilha: tf, m, m², kgf/m² (÷ 1000 → tf/m²), concreto 2,5 tf/m³.
// Células de entrada são "soltas" como no Excel (número, texto ou vazio) → object? (double | string | null).

/// <summary>DADOS DA OBRA, tabela LAJES (A:D).</summary>
public sealed class LajeObra
{
    public object? Numero, Lp, Cp, Sobrecarga;
}

/// <summary>DADOS DA OBRA, tabela ARRIMO (J:L).</summary>
public sealed class ArrimoObra
{
    public object? Numero, Lp, SecaoPm;
}

/// <summary>DADOS DA OBRA.</summary>
public sealed class ObraPilares
{
    public double Utilidades = 80.0;          // P2 (kgf/m²)
    public double Acidental = 25.0;           // P8 (kgf/m²)
    public double VaoTercas = 24.45;          // P11 (m)
    public string TipoTelha = "TELHA FIB 8MM"; // P12
    public List<LajeObra> Lajes = new();
    public List<(object? Numero, object? Secao)> Vigas = new() { (1.0, 0.234), (2.0, 0.219) };
    public List<ArrimoObra> Arrimos = new();
}

/// <summary>Aba P1…P25.</summary>
public sealed class EntradaPilar
{
    public object? Numero = 1.0;              // C1
    public object? Secao;                     // B2 (catálogo SEÇÃO_PILAR)
    public double? AreaSecao;                 // plugin (RP14): área b·h (m²) no lugar do PROCV de B2 — seção fora da BASES
    public object? Altura;                    // D2 (m)
    public object? TipoCob;                   // B4
    public object? AreaCob;                   // D4 (m²)
    public object? Condutor150, Condutor200, Condutor250; // K3:K5 (quant.)
    public object? AlpendreArea = 0.0;        // B8 (m², METÁLICO)
    public object? AlpendreUtil = 20.0;       // C8 (kgf/m²)
    public List<(object? Laje, object? Area)> Lajes = new();                         // B/C 11–16
    public List<(object? A, object? B, object? C, object? D)> Vigas = new();          // A:D 19–28
    public List<(object? Arrimo, object? Comprimento)> Arrimos = new();              // B/C 31–35
    public object?[] Escada = new object?[4];      // A38 esp., B38 área, C38 alt., D38 comp.
    public object?[] Fechamento = new object?[4];  // A41 tipo, B41 área, C41 tipo, D41 área
    public object? AlturaTramo;               // H11 (m)
    public object? MomentoTopo;               // H12 (tf·m)
    public object? MomentoBase;               // H13 (tf·m)
    public object? Pcalc;                     // RESUMO coluna J (ρ = As/Ac do P-Calc)

    /// <summary>Cópia com outra seção em B2 (troca de seção — RP8).</summary>
    public EntradaPilar ComSecao(object? secao)
    {
        var c = (EntradaPilar)MemberwiseClone();
        c.Secao = secao;
        return c;
    }
}

/// <summary>Funções do Excel com a semântica conferida no próprio Excel (docs/02-planilha-pilares.md).</summary>
public static class FuncoesExcel
{
    /// <summary>#N/D, #DIV/0! — capturado pelos IFERROR da planilha.</summary>
    public sealed class ErroExcel : Exception
    {
        public ErroExcel(string codigo) : base(codigo) { }
    }

    private static double? Num(object? v) => v switch
    {
        double d => d,
        int i => i,
        long l => l,
        string s when s.Trim().Length > 0 && double.TryParse(s.Trim().Replace(",", "."), NumberStyles.Float,
            CultureInfo.InvariantCulture, out var x) => x,
        _ => null,
    };

    private static bool EhNumero(object? v) => v is double or int or long;

    private static bool Vazio(object? v) => v == null || (v is string s && s.Length == 0);

    /// <summary>Critério de igualdade do SUMIFS (maiúsculas ignoradas, espaço final conta, 1 = "1", vazio não soma).</summary>
    public static bool CritIgual(object? celula, object? crit)
    {
        if (Vazio(crit) || Vazio(celula)) return false;
        double? nc = Num(celula), nk = Num(crit);
        if (nk != null && nc != null && (EhNumero(crit) || EhNumero(celula))) return nc == nk;
        if (celula is string sc && crit is string sk) return string.Equals(sc.ToUpperInvariant(), sk.ToUpperInvariant(), StringComparison.Ordinal);
        return nc != null && nc == nk;
    }

    public static double SumIfs(IReadOnlyList<object?> valores, IReadOnlyList<object?> criterios, object? crit)
    {
        double s = 0.0;
        int n = Math.Min(valores.Count, criterios.Count);
        for (int i = 0; i < n; i++)
            if (CritIgual(criterios[i], crit) && EhNumero(valores[i])) s += Convert.ToDouble(valores[i], CultureInfo.InvariantCulture);
        return s;
    }

    /// <summary>VLOOKUP(chave; tabela; coluna; 0) — 1º igual; sem achar → #N/D.</summary>
    public static object VLookup(object? chave, IReadOnlyList<object?[]> tabela, int coluna)
    {
        foreach (var linha in tabela)
        {
            var c = linha[0];
            bool achou = false;
            if (chave is string sk && c is string sc) achou = string.Equals(sc.ToUpperInvariant(), sk.ToUpperInvariant(), StringComparison.Ordinal);
            else if (Num(chave) != null && EhNumero(c) && chave is not string) achou = Convert.ToDouble(c) == Num(chave);
            if (!achou) continue;
            var v = linha[coluna - 1];
            if (v is ErroExcel e) throw e;
            return v ?? 0.0;
        }
        throw new ErroExcel("#N/D");
    }

    /// <summary>MROUND do Excel (meio para longe do zero, sobre o valor com 15 algarismos).</summary>
    public static double MRound(double x, double m)
    {
        if (m == 0) return 0.0;
        var q = decimal.Parse((x / m).ToString("G15", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);
        return (double)Math.Round(q, 0, MidpointRounding.AwayFromZero) * m;
    }

    /// <summary>Célula vazia = 0 nas contas.</summary>
    public static double Z(object? v) => v switch
    {
        null => 0.0,
        string s when s.Length == 0 => 0.0,
        string s => double.Parse(s.Trim().Replace(",", "."), NumberStyles.Float, CultureInfo.InvariantCulture),
        _ => Convert.ToDouble(v, CultureInfo.InvariantCulture),
    };
}

/// <summary>Catálogo BASES da REV.09 (engine/pilar_bases.json, embutido).</summary>
public sealed class BasesPilares
{
    public const string Recurso = "Cassol.Dimensionamento.Core.pilar_bases.json";

    public List<object?[]> DadosLaje = new(), SecaoPilar = new(), FechamentoLateral = new(), TipoCob = new(), TipoTelhas = new();
    public Dictionary<string, double> TercaWPesoW = new();

    private static readonly Lazy<BasesPilares> _padrao = new(() =>
    {
        using var s = typeof(BasesPilares).Assembly.GetManifestResourceStream(Recurso)
                      ?? throw new InvalidOperationException("Recurso " + Recurso + " não embutido.");
        using var r = new StreamReader(s);
        return Ler(r.ReadToEnd());
    });

    public static BasesPilares Padrao => _padrao.Value;

    public static object? Valor(JsonNode? n)
    {
        if (n == null) return null;
        var v = n.AsValue();
        if (v.TryGetValue<string>(out var s)) return s;
        if (v.TryGetValue<bool>(out var b)) return b;
        return v.GetValue<double>();
    }

    public static BasesPilares Ler(string json)
    {
        var raiz = JsonNode.Parse(json)!;
        List<object?[]> Tab(string k) => raiz[k]!.AsArray().Select(l => l!.AsArray().Select(Valor).ToArray()).ToList();
        return new BasesPilares
        {
            DadosLaje = Tab("DADOS_LAJE"), SecaoPilar = Tab("SECAO_PILAR"), FechamentoLateral = Tab("FECHAMENTO_LATERAL"),
            TipoCob = Tab("TIPO_COB"), TipoTelhas = Tab("TIPO_TELHAS"),
            TercaWPesoW = raiz["TERCA_W_PESO_W"]!.AsObject().ToDictionary(p => p.Key, p => p.Value!.GetValue<double>()),
        };
    }
}

/// <summary>Resultado: valores das células (aba do pilar + OBRA!…, BASES!…, RESUMO!…). Erro do Excel = NaN.</summary>
public sealed class ResultadoLevantamento
{
    public Dictionary<string, double> Celulas = new();
    public double this[string celula] => Celulas[celula];
    /// <summary>H7 = total × 1,1.</summary>
    public double FzMax => Celulas["H7"];
    /// <summary>H8 = permanente + sucção.</summary>
    public double FzMin => Celulas["H8"];
    /// <summary>RESUMO!D = TAXA (kg/m³) → TAXA-CA.</summary>
    public double Taxa => Celulas["RESUMO!D"];
}

public static class LevantamentoPilar
{
    private const double AreaCondutor250 = 0.0490873852123405, AreaCondutor200 = 0.0314159265358979,
        AreaCondutor150 = 0.0176714586764426; // π·Ø²/4 (E2)

    private static List<object?> Col(IEnumerable<object?[]> t, int c) => t.Select(l => l[c]).ToList();

    /// <summary>RESUMO!D = MROUND(ρ·100·80 + 20; 10) — taxa de armadura (kg/m³) gravada em TAXA-CA (RP7).</summary>
    public static double TaxaCA(double rho) => FuncoesExcel.MRound(((rho * 100) * 80 + 20), 10);

    /// <summary>TIPO_COB com as terças W calculadas (BASES!B19:B20).</summary>
    private static List<object?[]> TipoCob(ObraPilares obra, BasesPilares b)
    {
        var tab = b.TipoCob.Select(l => (object?[])l.Clone()).ToList();
        foreach (var linha in tab)
        {
            if (linha[0] is not string nome || !b.TercaWPesoW.TryGetValue(nome, out var pesoW)) continue;
            double extra = FuncoesExcel.SumIfs(Col(b.TipoTelhas, 1), Col(b.TipoTelhas, 0), obra.TipoTelha);
            linha[1] = obra.VaoTercas == 0.0
                ? new FuncoesExcel.ErroExcel("#DIV/0!")
                : (pesoW * 1.25 / obra.VaoTercas) + extra;
        }
        return tab;
    }

    /// <summary>Valores das células. Chaves = endereço na aba do pilar; "OBRA!…", "BASES!…", "RESUMO!D" (TAXA).</summary>
    public static ResultadoLevantamento Calcular(EntradaPilar p, ObraPilares obra, BasesPilares? bases = null)
    {
        var b = bases ?? BasesPilares.Padrao;
        var r = new Dictionary<string, double>();
        Func<object?, double> z = FuncoesExcel.Z;
        var tipoCob = TipoCob(obra, b);
        foreach (var linha in tipoCob)
        {
            double v = linha[1] is FuncoesExcel.ErroExcel ? double.NaN : z(linha[1]);
            if (Equals(linha[0], "TERÇA W 37")) r["BASES!B19"] = v;
            if (Equals(linha[0], "TERÇA W 53")) r["BASES!B20"] = v;
        }
        // DADOS DA OBRA!E2:E27 — TOTAL (tf/m²) de cada laje; M2:M27 — TOTAL de cada arrimo
        var dl = b.DadosLaje;
        var lajesTot = obra.Lajes.Select(l => (object?)((FuncoesExcel.SumIfs(Col(dl, 1), Col(dl, 0), l.Lp) +
                                                          FuncoesExcel.SumIfs(Col(dl, 5), Col(dl, 4), l.Cp)) / 1000)).ToList();
        var arrTot = obra.Arrimos.Select(a =>
        {
            bool lp0 = a.Lp == null || (a.Lp is string s && s.Length == 0) || (a.Lp is double d && d == 0);
            return (object?)(lp0 ? z(a.SecaoPm) * 2.5 : FuncoesExcel.SumIfs(Col(dl, 2), Col(dl, 0), a.Lp) * 2.5);
        }).ToList();
        for (int i = 0; i < lajesTot.Count; i++) r[$"OBRA!E{i + 2}"] = (double)lajesTot[i]!;
        for (int i = 0; i < arrTot.Count; i++) r[$"OBRA!M{i + 2}"] = (double)arrTot[i]!;

        double d2 = z(p.Altura);
        // E2 — peso próprio do pilar (− furo do condutor pluvial)
        try
        {
            var vol = p.AreaSecao.HasValue ? (object)p.AreaSecao.Value : FuncoesExcel.VLookup(p.Secao, b.SecaoPilar, 4);
            double k5 = z(p.Condutor250), k4 = z(p.Condutor200), k3 = z(p.Condutor150);
            double furo = k5 > 0 ? AreaCondutor250 : (k4 > 0 ? AreaCondutor200 : (k3 > 0 ? AreaCondutor150 : 0.0));
            r["E2"] = ((z(vol) * d2) - (furo * (d2 - 0.7))) * 2.5;
        }
        catch (FuncoesExcel.ErroExcel) { r["E2"] = 0.0; }
        // E4/E5 — cobertura
        double d4 = z(p.AreaCob), b5 = obra.Utilidades, d5 = obra.Acidental;
        try { r["E4"] = ((z(FuncoesExcel.VLookup(p.TipoCob, tipoCob, 2)) / 1000) * d4) + ((b5 / 1000) * d4); }
        catch (FuncoesExcel.ErroExcel) { r["E4"] = 0.0; }
        r["E5"] = (d5 / 1000) * d4;
        // D8/E8 — alpendre metálico
        double b8 = z(p.AlpendreArea), c8 = z(p.AlpendreUtil);
        r["D8"] = (b8 * 0.06) + (b8 * (c8 / 1000));
        r["E8"] = (b8 * d5) / 1000;
        // D11:E16 — lajes
        var nums = obra.Lajes.Select(l => l.Numero).ToList();
        var sob = obra.Lajes.Select(l => l.Sobrecarga).ToList();
        for (int k = 0; k < 6; k++)
        {
            var (lb, lc) = k < p.Lajes.Count ? p.Lajes[k] : (null, null);
            int lin = 11 + k;
            r[$"D{lin}"] = FuncoesExcel.SumIfs(lajesTot, nums, lb) * z(lc);
            r[$"E{lin}"] = (FuncoesExcel.SumIfs(sob, nums, lb) / 1000) * z(lc);
        }
        // E19:E28 — vigas
        var vn = obra.Vigas.Select(v => v.Numero).ToList();
        var vs = obra.Vigas.Select(v => v.Secao).ToList();
        for (int k = 0; k < 10; k++)
        {
            var (va, vb, vc, vd) = k < p.Vigas.Count ? p.Vigas[k] : (null, null, null, null);
            r[$"E{19 + k}"] = (((FuncoesExcel.SumIfs(vs, vn, va) * z(vb)) * 2.5) * z(vc)) + z(vd);
        }
        // E31:E35 — arrimos
        var an = obra.Arrimos.Select(a => a.Numero).ToList();
        for (int k = 0; k < 5; k++)
        {
            var (ab, ac) = k < p.Arrimos.Count ? p.Arrimos[k] : (null, null);
            r[$"E{31 + k}"] = (FuncoesExcel.SumIfs(arrTot, an, ab)) * z(ac);
        }
        // E37/E38 — escada
        double a38 = z(p.Escada[0]), b38 = z(p.Escada[1]), c38 = z(p.Escada[2]), d38 = z(p.Escada[3]);
        r["E37"] = ((a38 * b38 * 2.5) + (c38 * d38 * 0.2 * 1.5));
        r["E38"] = b38 * 0.3;
        // E41 — fechamento lateral
        var fp = Col(b.FechamentoLateral, 1);
        var ft = Col(b.FechamentoLateral, 0);
        r["E41"] = ((FuncoesExcel.SumIfs(fp, ft, p.Fechamento[0])) * z(p.Fechamento[1])) +
                   ((FuncoesExcel.SumIfs(fp, ft, p.Fechamento[2])) * z(p.Fechamento[3]));

        double Soma(params string[] chaves)
        {
            double s = 0.0;
            foreach (var ch in chaves) s += r[ch];
            return s;
        }

        string[] Faixa(string col, int de, int ate) => Enumerable.Range(de, ate - de + 1).Select(i => col + i).ToArray();
        var d1116 = Faixa("D", 11, 16);
        var e1116 = Faixa("E", 11, 16);
        var e1928 = Faixa("E", 19, 28);
        var e3135 = Faixa("E", 31, 35);
        // H2 permanente, H3 acidental, H4 total (sem a acidental da escada E38 — como na planilha), H5 sucção
        r["H2"] = Soma(new[] { "E2", "E4" }.Concat(d1116).Concat(e1928).Concat(e3135).Concat(new[] { "E37", "E41", "D8" }).ToArray());
        r["H3"] = Soma(new[] { "E5", "E8" }.Concat(e1116).Concat(new[] { "E38" }).ToArray());
        r["H4"] = Soma(new[] { "E2", "E4", "E5" }.Concat(d1116).Concat(e1116).Concat(e1928).Concat(e3135)
            .Concat(new[] { "E37", "E41", "D8", "E8" }).ToArray());
        r["H5"] = -(d4 + b8) * 0.08;
        r["H7"] = r["H4"] * 1.1;     // Fz máx
        r["H8"] = r["H2"] + r["H5"]; // Fz mín
        r["H11"] = z(p.AlturaTramo);
        r["H12"] = z(p.MomentoTopo);
        r["H13"] = z(p.MomentoBase);
        // RESUMO
        double j = z(p.Pcalc);
        r["RESUMO!J"] = j;
        r["RESUMO!D"] = TaxaCA(j);
        r["RESUMO!E"] = r["H8"];
        r["RESUMO!F"] = r["H7"];
        return new ResultadoLevantamento { Celulas = r };
    }
}
