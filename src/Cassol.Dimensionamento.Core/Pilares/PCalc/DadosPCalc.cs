using System.Globalization;

namespace Cassol.Dimensionamento.Core.Pilares.PCalc;

// Porte C# do P-Calc 1.4 (fase PI5, docs/21 e docs/02-pcalc.md). Referência = engine/pcalc_engine.py (idêntico ao
// próprio P-Calc no golden tests/golden/pcalc_casos.json). Mesma ordem de operações; nada "corrigido" (PC1–PC8).
// Unidades do programa: tf, cm, tf/cm², tf·m; N de compressão negativo; deformações em ‰.
// Esforços por combinação: [N, Mx topo, My topo, Mx base, My base] (característicos).

/// <summary>Aritmética no estilo Java (o P-Calc depende de NaN/Infinity em testes de convergência).</summary>
internal static class J
{
    /// <summary>Math.round(double) do Java 8.</summary>
    public static long Round(double x)
    {
        if (double.IsNaN(x)) return 0;
        if (x == 0.49999999999999994) return 0;
        return (long)Math.Floor(x + 0.5);
    }

    /// <summary>Math.max do Java (NaN propaga — igual ao Math.Max do .NET).</summary>
    public static double Max(double a, double b) => Math.Max(a, b);
    public static double Min(double a, double b) => Math.Min(a, b);
}

/// <summary>DadosConfig (configuração padrão = projeto P1 — RP1).</summary>
public sealed class ConfigPCalc
{
    public int TipoCurvaC = 0;
    public double Fck = 0.2;
    public double Fyk = 5.0;
    public double ModEs = 2100.0;
    public double GamaF = 1.4;
    public double GamaF3 = 1.1;
    public double GamaC = 1.4;
    public double GamaS = 1.15;
    public double CoefF = 1.0;
    public double[] TaxaAs = { 0.004, 0.04 };
    public int TolIt = 1000;
    public double TolSomaN = 0.001;
    public double TolVarLn = 0.001;
    public int NSecao = 400;
    public int ConsiderarFluencia = 2;
    public int NGraficoMr = 100;
    public int NGraficoMomCruv = 30;
    public bool LimMb = true;
    public bool LimMomentoMin = true;
    public int Calcular2ord = 1;
    public int MetodoSegOrd = 1;
    public int CAA = 1;
    public double Cobrimento = 2.5;
    public bool ControleCob = false;
    public bool[] FiDim = { true, true, true, true, true, false, false };
    public double EspMin = 3.0;
    public double FiEst = 0.5;
    public bool LimFiEst = true;
    public double CustoAs = 4.0;
    public double CustoArm = 1.0;

    /// <summary>Configuração do projeto P1 (fck 50 MPa — RP1).</summary>
    public static ConfigPCalc PadraoCassol() => new() { Fck = 0.5 };

    public ConfigPCalc Clonar()
    {
        var c = (ConfigPCalc)MemberwiseClone();
        c.TaxaAs = (double[])TaxaAs.Clone();
        c.FiDim = (bool[])FiDim.Clone();
        return c;
    }
}

/// <summary>DadosSecao (só Retangular). Vinculação: 0 única seção · 1 biapoiado · 2 balanço.</summary>
public sealed class SecaoPCalc
{
    public int TipoVinculacao = 1;
    public string TipoSecao = "Retangular";
    public double Hx, Hy, Xm, Ym, Ix, Iy, L, AreaAc;
    public long LambdaMax, LambdaX, LambdaY;

    /// <summary>Mesma conta da tela "Geometria" (JFrameSecao).</summary>
    public static SecaoPCalc Retangular(double hx, double hy, int vinculacao, double l)
    {
        double area = hx * hy;
        double iy = hy * hx * hx * hx / 12.0;
        double ix = hx * hy * hy * hy / 12.0;
        double l_ = 0.0, lfl = 0.0;
        if (vinculacao != 0)
        {
            lfl = l_ = l;
            if (vinculacao == 2) lfl = 2.0 * l_;
        }
        long lx = J.Round(lfl / Math.Sqrt(ix / area));
        long ly = J.Round(lfl / Math.Sqrt(iy / area));
        return new SecaoPCalc
        {
            TipoVinculacao = vinculacao, Hx = hx, Hy = hy, Xm = hx / 2.0, Ym = hy / 2.0, Ix = ix, Iy = iy, L = l_,
            AreaAc = area, LambdaMax = Math.Max(lx, ly), LambdaX = lx, LambdaY = ly,
        };
    }

    /// <summary>Tela "Armação" (JFrameArmacao1.atualizaSecao), retangular: barras [x, y, As, Ø] na ordem do programa.</summary>
    public List<double[]> ArmacaoTela(int nx, int ny, double dL, double fi)
    {
        double asfi = Math.PI * Math.Pow(fi, 2.0) / 4.0;
        var b = new List<double[]>();
        for (int i = 0; i < nx; i++) b.Add(new[] { dL + (Hx - 2.0 * dL) / (nx - 1) * i, dL, asfi, fi });
        for (int i = 1; i < ny - 1; i++)
        {
            b.Add(new[] { dL, dL + (Hy - 2.0 * dL) / (ny - 1) * i, asfi, fi });
            b.Add(new[] { Hx - dL, dL + (Hy - 2.0 * dL) / (ny - 1) * i, asfi, fi });
        }
        for (int i = 0; i < nx; i++) b.Add(new[] { dL + (Hx - 2.0 * dL) / (nx - 1) * i, Hy - dL, asfi, fi });
        return b;
    }
}

/// <summary>DadosErros: iniciarErros insere nulos no início (PC8); setListaErro2Ord só grava em posição vazia.</summary>
public sealed class ErrosPCalc
{
    public List<string?> Nrd = new();
    public List<string?> Ord2 = new();
    public List<string?> Ord2MMin = new();

    public void Iniciar(int n)
    {
        Nrd.InsertRange(0, new string?[n]);
        Ord2.InsertRange(0, new string?[n]);
        Ord2MMin.InsertRange(0, new string?[n]);
    }

    public void Set2Ord(int comb, string? s) { if (Ord2[comb] == null) Ord2[comb] = s; }
    public void Set2OrdMMin(int comb, string? s) { if (Ord2MMin[comb] == null) Ord2MMin[comb] = s; }
}

/// <summary>Uma opção do dimensionamento automático (uma por Ø; JFrameDimensiona).</summary>
public sealed class OpcaoArmacao
{
    public List<double[]>? Barras;
    public double? Fi;
    public int? NLadoX;
    public int? NLadoY;
    public double? Dl;
    public string? Obs;

    public double AreaAs => Barras?.Sum(b => b[2]) ?? 0.0;
}

public sealed class ResultadosPCalc
{
    public List<double[]> SecaoC = new();
    public List<double[]> SecaoS = new();
    /// <summary>Por combinação: [Nd, θ, Mrd,x, Mrd,y, —] × (nGraficoMr+1) pontos (5 linhas).</summary>
    public List<double[][]> CurvasMr = new();
    public List<double[]> CurvasNrdMrdx = new();
    public List<double[]> CurvasNrdMrdy = new();
    /// <summary>8 curvas (4 sem e 4 com γf3) × combinação → pontos [M, εcg, 1/r, εc, εs, ε3/7].</summary>
    public List<List<double[]>?>[] MomCurv = new List<List<double[]>?>[8];
    public List<double[]?> EiSecX1 = new(), EiSecX2 = new(), EiSecY1 = new(), EiSecY2 = new();
    public List<double> Nsd = new();
    public List<double[]?> Msxd = new(), Msyd = new(), Msxd2 = new(), Msyd2 = new();
    public List<double[]> Fs = new(), Teta = new();
    public List<double[]> MomentoMin = new();
    public int CombFsMin;
    public double FsMin;
    public OpcaoArmacao[]? ResultadoAs;
    public int ICustoMin = -1;

    public double GetEiSec(int comb, double md, char eixo)
    {
        double ei = 1.0;
        if (eixo == 'x')
        {
            if (md > 0.0) ei = EiSecX1[comb]![0] * 1000.0;
            if (md < 0.0) ei = EiSecX2[comb]![0] * 1000.0;
        }
        if (eixo == 'y')
        {
            if (md > 0.0) ei = EiSecY1[comb]![0] * 1000.0;
            if (md < 0.0) ei = EiSecY2[comb]![0] * 1000.0;
        }
        return ei;
    }
}

public sealed class DadosPCalc
{
    public ConfigPCalc Config;
    public SecaoPCalc Secao;
    public List<double[]> Barras;
    public List<double[]> Esforcos;
    public ResultadosPCalc Resultados = new();
    public ErrosPCalc Erros = new();

    public DadosPCalc(ConfigPCalc config, SecaoPCalc secao, IEnumerable<double[]> barras, IEnumerable<double[]> esforcos)
    {
        Config = config;
        Secao = secao;
        Barras = barras.Select(b => (double[])b.Clone()).ToList();
        Esforcos = esforcos.Select(e => (double[])e.Clone()).ToList();
    }

    public void LimpaResultados()
    {
        Resultados = new ResultadosPCalc();
        Erros = new ErrosPCalc();
    }
}

/// <summary>DadosUnidades.formatar: "%.nf" HALF_UP sem zeros finais.</summary>
public static class FormatoPCalc
{
    public static string Formatar(double valor, int nCasas)
    {
        var dec = decimal.Parse(valor.ToString("R", CultureInfo.InvariantCulture), NumberStyles.Float,
            CultureInfo.InvariantCulture);
        var s = Math.Round(dec, nCasas, MidpointRounding.AwayFromZero).ToString("F" + nCasas, CultureInfo.InvariantCulture);
        if (s.Contains('.')) s = s.TrimEnd('0').TrimEnd('.');
        return s == "-0" ? "0" : s;
    }
}
