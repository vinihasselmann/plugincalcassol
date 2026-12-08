"""Gera engine/lp_nbr_engine.py (JC2) e o porte C# Core/LajeAlveolar/MotorNbrLP.cs (JC4) a partir das calculadoras
PREENCHIM+CONT (LP26,5 e LP20), docs/17 §2.

Cada célula viva vira uma linha do motor, na ordem de cálculo, com o endereço e o rótulo da planilha; as fórmulas são
traduzidas mecanicamente (tests/planilha_formulas.py). As duas planilhas são o mesmo modelo: as células cuja fórmula difere
(SJ8 C!D25, SJ9 G!D65, G!F64 diâmetro do alvéolo) viram um `if lp == "LP20"`; as constantes ficam por seção.

Uso (planilhas só no PC da empresa — fora do git):
  python tests/gerar_lp_nbr.py "referencias/LAJE - LP26,5 PREENCHIM+CONT.xlsx" "referencias/LAJE - LP20 PREENCHIM+CONT.xlsx"
"""
import os
import sys

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, AQUI)
from planilha_formulas import Planilha, Tradutor, chave  # noqa: E402

# Saídas usadas pelo plugin (fecho de dependências a partir delas)
SAIDAS = ("D25,D30,D31,D32,D33,D34,E34,D93,D94,F13,F14,F17,F18,E97,E103,E115,E124,D97,D103,D115,D124,"
          "D142,D143,D144,D145,D146,D147,D148,E142,E143,E144,E147,E149,E150,E151").split(",")
DESTINO = os.path.join(AQUI, "..", "engine", "lp_nbr_engine.py")
DESTINO_CS = os.path.join(AQUI, "..", "src", "Cassol.Dimensionamento.Core", "LajeAlveolar", "MotorNbrLP.cs")


def ler(arq):
    p = Planilha(arq)
    vis = p.fecho([(p.calc, a) for a in SAIDAS])
    ordem = p.ordem(vis)
    linhas = {}
    for s, a in ordem:
        linhas[chave(p, s, a)] = (Tradutor(p, s).traduz(p.formula(s, a)), f"{s}!{a} {p.rotulo(s, a)[:70]}".strip(),
                                  Tradutor(p, s, "cs").traduz(p.formula(s, a)))
    const = {}
    for s, a in sorted(vis):
        if not p.formula(s, a):
            const[chave(p, s, a)] = (p.wb[s][a].value, f"{s}!{a} {p.rotulo(s, a)[:70]}".strip())
    return [chave(p, s, a) for s, a in ordem], linhas, const


def main(arq26, arq20):
    o26, l26, c26 = ler(arq26)
    o20, l20, c20 = ler(arq20)
    so26, so20 = set(l26) - set(l20), set(l20) - set(l26)
    # célula que é fórmula numa e constante na outra (SJ9: G!D65)
    for k in so26:
        assert k in c20, k
    assert not so20, so20
    L = [CABECALHO]
    for nome, c, outra in (("LP26,5", c26, l20), ("LP20", c20, l26)):
        L.append(f"\nCONSTANTES[{nome!r}] = {{")
        for k, (v, rot) in sorted(c.items(), key=lambda kv: _ordem_chave(kv[0])):
            if k in outra:
                continue                                   # fórmula na outra seção: tratada na linha com if
            L.append(f"    {k!r}: {v!r},  # {rot}")
        L.append("}")
    L.append(FUNCAO)
    difs = []
    for k in o26:
        e26, rot, _ = l26[k]
        L.append(f"    # {rot}")
        if k in so26:
            e20 = repr(c20[k][0])
            difs.append(k)
        elif l20[k][0] != e26:
            e20 = l20[k][0]
            difs.append(k)
        else:
            e20 = None
        expr = e26 if e20 is None else f"({e20} if lp == 'LP20' else {e26})"
        L.append(f"    try:\n        c[{k!r}] = {expr}\n    except (ZeroDivisionError, ValueError, TypeError, OverflowError):\n"
                 f"        c[{k!r}] = ERRO")
    L.append("    return c\n")
    with open(DESTINO, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(L))
    print(f"{DESTINO}: {len(o26)} células; diferem por seção: {', '.join(difs)}")
    emitir_cs(o26, l26, c26, l20, c20, so26)


def _num_cs(v):
    return repr(float(v))


def emitir_cs(o26, l26, c26, l20, c20, so26):
    L = [CABECALHO_CS]
    for nome, c, outra in (("LP26,5", c26, l20), ("LP20", c20, l26)):
        L.append(f'        [{_cs_str(nome)}] = new Dictionary<string, double>')
        L.append("        {")
        for k, (v, rot) in sorted(c.items(), key=lambda kv: _ordem_chave(kv[0])):
            if k in outra or v is None:
                continue
            L.append(f'            [{_cs_str(k)}] = {_num_cs(v)},   // {rot}')
        L.append("        },")
    L.append(FUNCAO_CS)
    for k in o26:
        _, rot, e26 = l26[k]
        if k in so26:
            e20 = _num_cs(c20[k][0])
        elif l20[k][2] != e26:
            e20 = l20[k][2]
        else:
            e20 = None
        expr = e26 if e20 is None else f'(lp == "LP20" ? (V)({e20}) : (V)({e26}))'
        L.append(f"        // {rot}")
        L.append(f"        try {{ c[{_cs_str(k)}] = {expr}; }} catch (ErroPlanilha) {{ c[{_cs_str(k)}] = V.Erro; }}")
    L.append("        return c;\n    }\n}\n")
    with open(DESTINO_CS, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(L))
    print(f"{DESTINO_CS}: {len(o26)} células")


def _cs_str(s):
    import json
    return json.dumps(s, ensure_ascii=False)


def _ordem_chave(k):
    import re
    aba, a = k.split("!")
    m = re.match(r"([A-Z]+)(\d+)", a)
    return (aba, len(m[1]), m[1], int(m[2]))


CABECALHO = '''"""Motor da calculadora NBR 14861 de laje alveolar com preenchimento de alvéolos e continuidade (etapa JC2, docs/17 §2).

Réplica CÉLULA A CÉLULA das planilhas `referencias/LAJE - LP26,5 PREENCHIM+CONT.xlsx` e `LAJE - LP20 PREENCHIM+CONT.xlsx`
(abas "Calculadora …" = C, "Geral" = G, "Calculo de Flechas" = F). Cada linha é uma célula (endereço + rótulo), na ordem de
cálculo; as fórmulas foram traduzidas mecanicamente do Excel (tests/planilha_formulas.py: mesma ordem das operações, `^` →
_pot, negação antes da potência, nomes definidos resolvidos pelo escopo da aba). As duas planilhas são o mesmo modelo:
diferem nas constantes da seção (CONSTANTES[lp]) e em C!D25 (SJ8), G!D65 (SJ9) e G!F64 — `if lp == "LP20"`.
Reproduz as suspeitas como estão (JQ8): decisão C!E34 sem o preenchimento (SJ7), 2 alvéolos fixos no desconto de peso (SJ11).
Unidades da planilha: kN, m, mm, MPa (conversão de kgf/m² na borda — lp_nbr.py).

GERADO por tests/gerar_lp_nbr.py — não editar à mão (validação: tests/validar_excel_lp_nbr.py).
"""
import math

ERRO = float("nan")   # #DIV/0!, #NUM!, #VALUE! (o Excel propaga o erro; aqui NaN)
SECOES = ("LP20", "LP26,5")


def _pot(a, b):
    a, b = float(a), float(b)
    if a < 0 and b != int(b):
        return ERRO
    try:
        return a ** b
    except (ZeroDivisionError, OverflowError):
        return ERRO


def _cat(a, b):
    return f"{a}{b}"


def _erro(x):
    return isinstance(x, float) and math.isnan(x)


def _comparar(a, b, f):
    if _erro(a) or _erro(b):
        return ERRO
    return f(a, b)


def _ig(a, b):
    return _comparar(a, b, lambda x, y: x == y)


def _df(a, b):
    return _comparar(a, b, lambda x, y: x != y)


def _lt(a, b):
    return _comparar(a, b, lambda x, y: x < y)


def _gt(a, b):
    return _comparar(a, b, lambda x, y: x > y)


def _le(a, b):
    return _comparar(a, b, lambda x, y: x <= y)


def _ge(a, b):
    return _comparar(a, b, lambda x, y: x >= y)


def _vf(x):
    """Condição do IF: erro ou texto → #VALUE! (a célula fica em erro)."""
    if isinstance(x, str) or _erro(x):
        raise TypeError("#VALUE!")
    return bool(x)


def _lista(args):
    """Argumentos de MIN/MAX/SUM: intervalos ignoram texto e vazio; erro em qualquer um → erro."""
    for a in args:
        if isinstance(a, list):
            for x in a:
                if _erro(x):
                    raise ValueError("#erro")
                if isinstance(x, (int, float)) and not isinstance(x, bool):
                    yield x
        else:
            if _erro(a):
                raise ValueError("#erro")
            yield a


def _min(*a):
    return min(_lista(a), default=0.0)


def _max(*a):
    return max(_lista(a), default=0.0)


def _sum(*a):
    return sum(_lista(a))


# Constantes / entradas de cada planilha (valores salvos no arquivo); chave "aba!célula"
CONSTANTES = {}'''

FUNCAO = '''

def calcular_celulas(lp, entrada=None):
    """Recalcula todas as células vivas da calculadora da `lp` ("LP20" ou "LP26,5"). `entrada` = {"C!D23": 7.8, ...}
    sobrescreve as constantes. Devolve o dicionário de todas as células (entradas + fórmulas)."""
    if lp not in CONSTANTES:
        raise KeyError(f"calculadora NBR só para LP20 e LP26,5 (RC1), não {lp}")
    c = dict(CONSTANTES[lp])
    c.update(entrada or {})

    def v(k):
        x = c.get(k)
        return 0.0 if x is None else x
'''

CABECALHO_CS = """// GERADO por tests/gerar_lp_nbr.py — não editar à mão. Porte C# (etapa JC4) de engine/lp_nbr_engine.py.
using static Cassol.Dimensionamento.Core.LajeAlveolar.FuncoesPlanilha;

namespace Cassol.Dimensionamento.Core.LajeAlveolar;

/// <summary>
/// Calculadora NBR 14861 de laje alveolar com preenchimento de alvéolos e continuidade (planilhas PREENCHIM+CONT, LP20 e
/// LP26,5) — réplica célula a célula, gerada da mesma tradução das fórmulas que o motor Python (paridade com o golden
/// tests/golden/lp_nbr_casos.json, validado no Excel). Cada linha = uma célula (aba!endereço + rótulo). Chaves: C = Calculadora,
/// G = Geral, F = Calculo de Flechas. Unidades da planilha (kN, m, mm, MPa).
/// </summary>
public static class MotorNbrLP
{
    public static readonly IReadOnlyList<string> Secoes = new[] { "LP20", "LP26,5" };

    /// <summary>Constantes / entradas de cada planilha (valores salvos no arquivo).</summary>
    public static readonly IReadOnlyDictionary<string, Dictionary<string, double>> Constantes = new Dictionary<string, Dictionary<string, double>>
    {"""

FUNCAO_CS = """    };

    /// <summary>Recalcula todas as células vivas da calculadora da <paramref name="lp"/> ("LP20" ou "LP26,5");
    /// <paramref name="entrada"/> ({"C!D23": 7.8, …}) sobrescreve as constantes.</summary>
    public static Dictionary<string, V> CalcularCelulas(string lp, IReadOnlyDictionary<string, double>? entrada = null)
    {
        if (!Constantes.TryGetValue(lp, out var k0))
            throw new KeyNotFoundException($"calculadora NBR só para LP20 e LP26,5 (RC1), não {lp}");
        var c = new Dictionary<string, V>(400);
        foreach (var (k, x) in k0) c[k] = x;
        if (entrada is not null) foreach (var (k, x) in entrada) c[k] = x;
        V v(string k) => c.TryGetValue(k, out var x) ? x : 0.0;
"""


if __name__ == "__main__":
    main(*sys.argv[1:3])
