using System.Globalization;

namespace Cassol.Dimensionamento.Core.LajeAlveolar;

/// <summary>Erro de célula (#DIV/0!, #VALUE!…): a célula inteira fica em erro (como o ERRO = NaN do motor Python).</summary>
public sealed class ErroPlanilha : Exception
{
    public ErroPlanilha(string m = "#erro") : base(m) { }
}

/// <summary>
/// Valor de uma célula da calculadora NBR (etapa JC4) — número, texto, booleano ou erro, com as regras do motor Python
/// gerado (engine/lp_nbr_engine.py): erro em qualquer operando → erro; divisão por zero → erro; texto em conta → erro.
/// Os números são double com as mesmas operações IEEE (resultado bit a bit igual ao Python).
/// </summary>
public readonly struct V : IEquatable<V>
{
    private enum Tipo : byte { Numero, Texto, Logico, Erro }
    private readonly Tipo _t;
    private readonly double _n;
    private readonly string? _s;

    private V(Tipo t, double n, string? s) { _t = t; _n = n; _s = s; }

    public static readonly V Erro = new(Tipo.Erro, double.NaN, null);
    public static readonly V Verdadeiro = new(Tipo.Logico, 1, null);
    public static readonly V Falso = new(Tipo.Logico, 0, null);

    public static implicit operator V(double d) => double.IsNaN(d) ? Erro : new V(Tipo.Numero, d, null);
    public static implicit operator V(string s) => new(Tipo.Texto, 0, s);
    public static V Logico(bool b) => b ? Verdadeiro : Falso;

    public bool EhErro => _t == Tipo.Erro;
    public bool EhTexto => _t == Tipo.Texto;
    public bool EhNumero => _t == Tipo.Numero;
    /// <summary>Número (booleano = 1/0, como no Python/Excel); erro ou texto → ErroPlanilha.</summary>
    public double N => _t switch
    {
        Tipo.Numero or Tipo.Logico => _n,
        _ => throw new ErroPlanilha(_t == Tipo.Texto ? "#VALUE!" : "#erro"),
    };
    /// <summary>Número ou NaN (erro/texto) — para a borda (otimizador).</summary>
    public double NumeroOuNaN => _t is Tipo.Numero or Tipo.Logico ? _n : double.NaN;
    public string? Texto => _s;

    private static V Op(V a, V b, Func<double, double, double> f)
    {
        if (a.EhErro || b.EhErro) return Erro;
        if (a.EhTexto || b.EhTexto) throw new ErroPlanilha("#VALUE!");
        return f(a._n, b._n);
    }

    public static V operator +(V a, V b) => Op(a, b, (x, y) => x + y);
    public static V operator -(V a, V b) => Op(a, b, (x, y) => x - y);
    public static V operator *(V a, V b) => Op(a, b, (x, y) => x * y);
    public static V operator /(V a, V b) => Op(a, b, (x, y) => y == 0 ? throw new ErroPlanilha("#DIV/0!") : x / y);
    public static V operator -(V a) => a.EhErro ? Erro : a.EhTexto ? throw new ErroPlanilha("#VALUE!") : new V(Tipo.Numero, -a._n, null);

    public bool Equals(V o) => _t == o._t && (_t == Tipo.Texto ? _s == o._s : _n.Equals(o._n));
    public override bool Equals(object? o) => o is V v && Equals(v);
    public override int GetHashCode() => HashCode.Combine(_t, _n, _s);
    public override string ToString() => _t switch
    {
        Tipo.Texto => _s!,
        Tipo.Erro => "#ERRO",
        Tipo.Logico => _n != 0 ? "TRUE" : "FALSE",
        _ => _n.ToString("R", CultureInfo.InvariantCulture),
    };
}

/// <summary>Funções do motor gerado (mesmos nomes do Python: _pot, _ig, _vf, _min…).</summary>
public static class FuncoesPlanilha
{
    /// <summary>Potência: base negativa com expoente não inteiro, 0^negativo ou estouro → erro (Python: ERRO).</summary>
    public static V _pot(V a, V b)
    {
        if (a.EhErro || b.EhErro) return V.Erro;
        double x = a.N, y = b.N;
        if (x < 0 && y != Math.Truncate(y)) return V.Erro;
        if (x == 0 && y < 0) return V.Erro;
        double r = Math.Pow(x, y);
        return double.IsInfinity(r) ? V.Erro : r;
    }

    private static V Comparar(V a, V b, Func<double, double, bool> f)
    {
        if (a.EhErro || b.EhErro) return V.Erro;
        return V.Logico(f(a.N, b.N));
    }

    public static V _ig(V a, V b) => a.EhErro || b.EhErro ? V.Erro : V.Logico(a.Equals(b) || (!a.EhTexto && !b.EhTexto && a.N == b.N));
    public static V _df(V a, V b) { var r = _ig(a, b); return r.EhErro ? r : V.Logico(r.N == 0); }
    public static V _lt(V a, V b) => Comparar(a, b, (x, y) => x < y);
    public static V _gt(V a, V b) => Comparar(a, b, (x, y) => x > y);
    public static V _le(V a, V b) => Comparar(a, b, (x, y) => x <= y);
    public static V _ge(V a, V b) => Comparar(a, b, (x, y) => x >= y);

    /// <summary>Condição do IF: erro ou texto → a célula fica em erro.</summary>
    public static bool _vf(V x)
    {
        if (x.EhErro || x.EhTexto) throw new ErroPlanilha("#VALUE!");
        return x.N != 0;
    }

    private static IEnumerable<double> Lista(V[] args)
    {
        foreach (var a in args)
        {
            if (a.EhErro) throw new ErroPlanilha();
            yield return a.N;
        }
    }

    public static V _min(params V[] a) { var l = Lista(a).ToList(); return l.Count == 0 ? 0.0 : l.Min(); }
    public static V _max(params V[] a) { var l = Lista(a).ToList(); return l.Count == 0 ? 0.0 : l.Max(); }
    public static V _sum(params V[] a) { double s = 0; foreach (var x in Lista(a)) s += x; return s; }
}
