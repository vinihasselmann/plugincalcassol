"""Motor da calculadora NBR 14861 de laje alveolar com preenchimento de alvéolos e continuidade (etapa JC2, docs/17 §2).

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
CONSTANTES = {}

CONSTANTES['LP26,5'] = {
    'C!D23': 7.3,  # Calculadora LAP-H26,5_10x12,7mm!D23 Llaje (m)
    'C!D24': 0.15,  # Calculadora LAP-H26,5_10x12,7mm!D24 Lapoio (m)
    'C!D26': 0.05,  # Calculadora LAP-H26,5_10x12,7mm!D26 gM,A
    'C!D27': 0,  # Calculadora LAP-H26,5_10x12,7mm!D27 gM,B
    'C!D28': 25,  # Calculadora LAP-H26,5_10x12,7mm!D28 q (kN/m2)
    'C!D29': 10,  # Calculadora LAP-H26,5_10x12,7mm!D29 g3 (kN/m2)
    'C!D37': 0,  # Calculadora LAP-H26,5_10x12,7mm!D37 n = número de cordoalhas (9,5 mm)
    'C!D38': 80,  # Calculadora LAP-H26,5_10x12,7mm!D38 Pi (kN/cabo)
    'C!D39': 55,  # Calculadora LAP-H26,5_10x12,7mm!D39 As,nom (mm²) - Cordoalha 9,5 mm
    'C!D40': 10,  # Calculadora LAP-H26,5_10x12,7mm!D40 n = número de cordoalhas (12,7 mm)
    'C!D41': 106,  # Calculadora LAP-H26,5_10x12,7mm!D41 Pi (kN/cabo)
    'C!D42': 101,  # Calculadora LAP-H26,5_10x12,7mm!D42 As,nom (mm²) - Cordoalha 12,7 mm
    'C!D44': 5,  # Calculadora LAP-H26,5_10x12,7mm!D44 Perdas Iniciais %
    'C!D45': 20,  # Calculadora LAP-H26,5_10x12,7mm!D45 Perdas Totais %
    'C!D46': 200,  # Calculadora LAP-H26,5_10x12,7mm!D46 Ep,(s) (kN/mm2)
    'C!D55': 50,  # Calculadora LAP-H26,5_10x12,7mm!D55 fck (MPa)
    'C!D56': 35,  # Calculadora LAP-H26,5_10x12,7mm!D56 fcj (1 dia) (MPa)
    'C!D57': 40,  # Calculadora LAP-H26,5_10x12,7mm!D57 fck (capa) (Mpa)
    'C!D67': 1.3,  # Calculadora LAP-H26,5_10x12,7mm!D67 gc (laje)
    'C!D70': 265,  # Calculadora LAP-H26,5_10x12,7mm!D70 hlaje (mm)
    'C!D71': 1245,  # Calculadora LAP-H26,5_10x12,7mm!D71 blaje (mm)
    'C!D72': 35,  # Calculadora LAP-H26,5_10x12,7mm!D72 d` (mm)
    'C!D73': 100,  # Calculadora LAP-H26,5_10x12,7mm!D73 hcapa (mm)
    'C!D74': 2,  # Calculadora LAP-H26,5_10x12,7mm!D74
    'C!D75': 44,  # Calculadora LAP-H26,5_10x12,7mm!D75 bw,int (mm)
    'C!D76': 4,  # Calculadora LAP-H26,5_10x12,7mm!D76 número de nervuras internas
    'C!D77': 66,  # Calculadora LAP-H26,5_10x12,7mm!D77 bw,ext (mm)
    'C!D80': 186900,  # Calculadora LAP-H26,5_10x12,7mm!D80 Ac (mm²)
    'C!D82': 1611094546,  # Calculadora LAP-H26,5_10x12,7mm!D82 Ic (mm4)
    'C!D83': 133.15,  # Calculadora LAP-H26,5_10x12,7mm!D83 ycg (mm)
    'C!D84': 180,  # Calculadora LAP-H26,5_10x12,7mm!D84 balv (mm)
    'C!D100': 12.7,  # Calculadora LAP-H26,5_10x12,7mm!D100 f (mm) - Cord. Inferiores
    'C!D101': 2,  # Calculadora LAP-H26,5_10x12,7mm!D101 número de cordoalhas inferiores / nervura
    'C!D105': 50,  # Calculadora LAP-H26,5_10x12,7mm!D105 Cordoalhas Superiores com 9,5 mm
    'C!D106': 0,  # Calculadora LAP-H26,5_10x12,7mm!D106 Número de cordoalhas superiores
    'C!D113': 0.6,  # Calculadora LAP-H26,5_10x12,7mm!D113 fator de combinação ELS-F y1,fiss NBR6118
    'C!D131': 1.8,  # Calculadora LAP-H26,5_10x12,7mm!D131 Coeficiente jp
    'C!D132': 2.5,  # Calculadora LAP-H26,5_10x12,7mm!D132 Coeficiente jg1
    'C!D133': 2.5,  # Calculadora LAP-H26,5_10x12,7mm!D133 Coeficiente jg2
    'C!D134': 2,  # Calculadora LAP-H26,5_10x12,7mm!D134 Coeficiente  j(g3 + q)
    'C!D135': 0.4,  # Calculadora LAP-H26,5_10x12,7mm!D135 fator de combinação y1,def
    'C!D150': None,  # Calculadora LAP-H26,5_10x12,7mm!D150
    'G!D25': 50,  # Geral!D25 fck (alveolo) (MPa)
    'G!D66': 0,  # Geral!D66 n (As,alv)
    'G!D151': 30,  # Geral!D151 d''sup (mm)
    'G!D225': 1.2,  # Geral!D225 a
    'G!D300': 1,  # Geral!D300 es (%)
    'G!O303': 1.5,  # Geral!O303 e(%)
}

CONSTANTES['LP20'] = {
    'C!D23': 7.3,  # Calculadora LAP-H20 Verificação!D23 Llaje (m)
    'C!D24': 0.15,  # Calculadora LAP-H20 Verificação!D24 Lapoio (m)
    'C!D26': 0.35,  # Calculadora LAP-H20 Verificação!D26 gM,A
    'C!D27': 0,  # Calculadora LAP-H20 Verificação!D27 gM,B
    'C!D28': 13,  # Calculadora LAP-H20 Verificação!D28 q (kN/m2)
    'C!D29': 5,  # Calculadora LAP-H20 Verificação!D29 g3 (kN/m2)
    'C!D37': 0,  # Calculadora LAP-H20 Verificação!D37 n = número de cordoalhas (9,5 mm)
    'C!D38': 80,  # Calculadora LAP-H20 Verificação!D38 Pi (kN/cabo)
    'C!D39': 55,  # Calculadora LAP-H20 Verificação!D39 As,nom (mm²) - Cordoalha 9,5 mm
    'C!D40': 7,  # Calculadora LAP-H20 Verificação!D40 n = número de cordoalhas (12,7 mm)
    'C!D41': 106.4,  # Calculadora LAP-H20 Verificação!D41 Pi (kN/cabo)
    'C!D42': 101,  # Calculadora LAP-H20 Verificação!D42 As,nom (mm²) - Cordoalha 12,7 mm
    'C!D44': 5,  # Calculadora LAP-H20 Verificação!D44 Perdas Iniciais %
    'C!D45': 20,  # Calculadora LAP-H20 Verificação!D45 Perdas Totais %
    'C!D46': 200,  # Calculadora LAP-H20 Verificação!D46 Ep,(s) (kN/mm2)
    'C!D55': 50,  # Calculadora LAP-H20 Verificação!D55 fck (MPa)
    'C!D56': 35,  # Calculadora LAP-H20 Verificação!D56 fcj (1 dia) (MPa)
    'C!D57': 40,  # Calculadora LAP-H20 Verificação!D57 fck (capa) (Mpa)
    'C!D67': 1.3,  # Calculadora LAP-H20 Verificação!D67 gc (laje)
    'C!D70': 200,  # Calculadora LAP-H20 Verificação!D70 hlaje (mm)
    'C!D71': 1245,  # Calculadora LAP-H20 Verificação!D71 blaje (mm)
    'C!D72': 35,  # Calculadora LAP-H20 Verificação!D72 d` (mm)
    'C!D73': 50,  # Calculadora LAP-H20 Verificação!D73 hcapa (mm)
    'C!D74': 2,  # Calculadora LAP-H20 Verificação!D74
    'C!D75': 38,  # Calculadora LAP-H20 Verificação!D75 bw,int (mm)
    'C!D76': 5,  # Calculadora LAP-H20 Verificação!D76 número de nervuras internas
    'C!D77': 59,  # Calculadora LAP-H20 Verificação!D77 bw,ext (mm)
    'C!D80': 137795,  # Calculadora LAP-H20 Verificação!D80 Ac (mm²)
    'C!D82': 671000000,  # Calculadora LAP-H20 Verificação!D82 Ic (mm4)
    'C!D83': 101.5,  # Calculadora LAP-H20 Verificação!D83 ycg (mm)
    'C!D84': 150,  # Calculadora LAP-H20 Verificação!D84 balv (mm)
    'C!D100': 12.7,  # Calculadora LAP-H20 Verificação!D100 f (mm) - Cord. Inferiores
    'C!D101': 1,  # Calculadora LAP-H20 Verificação!D101 número de cordoalhas inferiores / nervura
    'C!D105': 50,  # Calculadora LAP-H20 Verificação!D105 Cordoalhas Superiores com 9,5 mm
    'C!D106': 0,  # Calculadora LAP-H20 Verificação!D106 Número de cordoalhas superiores
    'C!D113': 0.6,  # Calculadora LAP-H20 Verificação!D113 fator de combinação ELS-F y1,fiss NBR6118
    'C!D131': 1.8,  # Calculadora LAP-H20 Verificação!D131 Coeficiente jp
    'C!D132': 2.5,  # Calculadora LAP-H20 Verificação!D132 Coeficiente jg1
    'C!D133': 2.5,  # Calculadora LAP-H20 Verificação!D133 Coeficiente jg2
    'C!D134': 2,  # Calculadora LAP-H20 Verificação!D134 Coeficiente  j(g3 + q)
    'C!D135': 0.4,  # Calculadora LAP-H20 Verificação!D135 fator de combinação y1,def
    'C!D150': None,  # Calculadora LAP-H20 Verificação!D150
    'G!D25': 50,  # Geral!D25 fck (alveolo) (MPa)
    'G!D66': 0,  # Geral!D66 n (As,alv)
    'G!D151': 30,  # Geral!D151 d''sup (mm)
    'G!D225': 1.2,  # Geral!D225 a
    'G!D300': 1,  # Geral!D300 es (%)
    'G!O303': 1.5,  # Geral!O303 e(%)
}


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

    # Geral!D48 Pi (kN/cabo) - (12,7 mm)
    try:
        c['G!D48'] = v("C!D41")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D48'] = ERRO
    # Geral!D47 n = número de cordoalhas (12,7 mm)
    try:
        c['G!D47'] = v("C!D40")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D47'] = ERRO
    # Geral!D46 Pi (kN/cabo) - (9,5 mm)
    try:
        c['G!D46'] = v("C!D38")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D46'] = ERRO
    # Geral!D45 n = número de cordoalhas (9,5 mm)
    try:
        c['G!D45'] = v("C!D37")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D45'] = ERRO
    # Geral!D141 Perdas Iniciais % (1/100)
    try:
        c['G!D141'] = v("C!D44")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D141'] = ERRO
    # Geral!D192 Perdas Iniciais (transitório) %
    try:
        c['G!D192'] = v("G!D141")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D192'] = ERRO
    # Geral!D193 Np,0_inf (kN)
    try:
        c['G!D193'] = ((((v("G!D48") * v("G!D47")) + (v("G!D46") * v("G!D45")))) * ((1.0 - (v("G!D192") / 100.0))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D193'] = ERRO
    # Geral!D59 Ac (mm²)
    try:
        c['G!D59'] = v("C!D80")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D59'] = ERRO
    # Geral!D184 Ac (m²)
    try:
        c['G!D184'] = (v("G!D59") * 1e-06)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D184'] = ERRO
    # Geral!D62 ycg (mm)
    try:
        c['G!D62'] = v("C!D83")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D62'] = ERRO
    # Geral!D36 d` (mm)
    try:
        c['G!D36'] = v("C!D72")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D36'] = ERRO
    # Geral!D143 ep,inf (mm)
    try:
        c['G!D143'] = (v("G!D62") - v("G!D36"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D143'] = ERRO
    # Geral!D190 ep,inf (mm)
    try:
        c['G!D190'] = v("G!D143")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D190'] = ERRO
    # Geral!D158 ycg (mm)
    try:
        c['G!D158'] = v("G!D62")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D158'] = ERRO
    # Geral!D188 ycg,inf (mm)
    try:
        c['G!D188'] = v("G!D158")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D188'] = ERRO
    # Geral!D61 Ic (mm4)
    try:
        c['G!D61'] = v("C!D82")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D61'] = ERRO
    # Geral!D187 Ic (mm4)
    try:
        c['G!D187'] = v("G!D61")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D187'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D25 Lef (m)
    try:
        c['C!D25'] = ((v("C!D23") - (v("C!D24") * 2.0)) if lp == 'LP20' else (v("C!D23") - v("C!D24")))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D25'] = ERRO
    # Geral!D173 L (m) - vão laje bi-apoiada
    try:
        c['G!D173'] = v("C!D25")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D173'] = ERRO
    # Geral!D145 f (mm) - Cord. Inferiores
    try:
        c['G!D145'] = v("C!D100")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D145'] = ERRO
    # Geral!D183 L(x) = 1,2.Lpt1 = 1,2.70f (m)
    try:
        c['G!D183'] = (((1.2 * 70.0) * v("G!D145")) / 1000.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D183'] = ERRO
    # Geral!D185 Mpp,x (kN.m)
    try:
        c['G!D185'] = (((((v("G!D184") * 25.0) * v("G!D173")) / 2.0) * v("G!D183")) - (((25.0 * v("G!D184")) * _pot(v("G!D183"), 2.0)) / 2.0))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D185'] = ERRO
    # Geral!D176 sx,sup (kN/m²)
    try:
        c['G!D176'] = (((v("G!D193") / v("G!D184")) - (((((v("G!D193") * v("G!D190")) / 1000.0) * v("G!D188")) / 1000.0) / ((v("G!D187") * 1e-12)))) + (((v("G!D185") * v("G!D188")) / 1000.0) / ((v("G!D187") * 1e-12))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D176'] = ERRO
    # Geral!D175 sx,sup (MPa)
    try:
        c['G!D175'] = (v("G!D176") / 1000.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D175'] = ERRO
    # Geral!D149 Pi,sup (kN/cabo)
    try:
        c['G!D149'] = v("C!D105")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D149'] = ERRO
    # Geral!D177 n. cordoalhas superiores (totais)
    try:
        c['G!D177'] = v("C!D106")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D177'] = ERRO
    # Geral!D197 Np,0_sup (kN)
    try:
        c['G!D197'] = ((v("G!D149") * v("G!D177")) * ((1.0 - (v("G!D141") / 100.0))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D197'] = ERRO
    # Geral!D34 hlaje (mm)
    try:
        c['G!D34'] = v("C!D70")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D34'] = ERRO
    # Geral!D152 ep,sup (mm)
    try:
        c['G!D152'] = (-(((v("G!D34") - v("G!D158")) - v("G!D151"))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D152'] = ERRO
    # Geral!D191 ep,sup(mm)
    try:
        c['G!D191'] = v("G!D152")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D191'] = ERRO
    # Geral!D159 h (mm)
    try:
        c['G!D159'] = v("G!D34")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D159'] = ERRO
    # Geral!D189 ycg,sup (mm)
    try:
        c['G!D189'] = (v("G!D159") - v("G!D188"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D189'] = ERRO
    # Geral!D178 sp0,sup (kN/m²)
    try:
        c['G!D178'] = ((v("G!D197") / v("G!D184")) + (((((v("G!D197") * (-v("G!D191"))) / 1000.0) * ((v("G!D189") / 1000.0))) / ((v("G!D187") * 1e-13))) / 1000.0))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D178'] = ERRO
    # Geral!D179 sx,sup_resut (MPa)
    try:
        c['G!D179'] = (v("G!D175") + (v("G!D178") / 1000.0))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D179'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D103 sx,sup (MPa)
    try:
        c['C!D103'] = v("G!D179")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D103'] = ERRO
    # Geral!D23 fcj (1 dia) (MPa)
    try:
        c['G!D23'] = v("C!D56")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D23'] = ERRO
    # Geral!D172 fctm,j (1 dia)
    try:
        c['G!D172'] = (-((0.3 * _pot((v("G!D23")), ((2.0 / 3.0))))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D172'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D104 fctm,j (1 dia)  (MPa)
    try:
        c['C!D104'] = v("G!D172")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D104'] = ERRO
    # Geral!D198 Np,0,Res (kN)
    try:
        c['G!D198'] = (v("G!D197") + v("G!D193"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D198'] = ERRO
    # Geral!D51 Perdas Totais %
    try:
        c['G!D51'] = v("C!D45")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D51'] = ERRO
    # Geral!D207 Perdas (transitório) %
    try:
        c['G!D207'] = v("G!D51")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D207'] = ERRO
    # Geral!D208 Np,Res (final) (kN)
    try:
        c['G!D208'] = (v("G!D198") * ((1.0 - (((v("G!D207") - v("G!D141"))) / 100.0))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D208'] = ERRO
    # Geral!D227 Np,Res (final) (kN)
    try:
        c['G!D227'] = v("G!D208")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D227'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D43 As,total (mm²)
    try:
        c['C!D43'] = ((v("C!D42") * v("C!D40")) + (v("C!D37") * v("C!D39")))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D43'] = ERRO
    # Geral!D49 As (mm²)
    try:
        c['G!D49'] = v("C!D43")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D49'] = ERRO
    # Geral!D58 Ep,(s) (kN/mm2)
    try:
        c['G!D58'] = v("C!D46")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D58'] = ERRO
    # Geral!D22 fck (MPa)
    try:
        c['G!D22'] = v("C!D55")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D22'] = ERRO
    # Geral!D31 Ec,laje (kN/mm2)
    try:
        c['G!D31'] = ((5600.0 * (_pot(v("G!D22"), ((1.0 / 2.0))))) / 1000.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D31'] = ERRO
    # Geral!D212 ap = Ep(s) / Ec
    try:
        c['G!D212'] = (v("G!D58") / v("G!D31"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D212'] = ERRO
    # Geral!D232 Ac,hom (mm²)
    try:
        c['G!D232'] = (v("G!D59") + (v("G!D49") * ((v("G!D212") - 1.0))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D232'] = ERRO
    # Geral!D199 ep,Result. (mm)
    try:
        c['G!D199'] = ((((v("G!D197") * v("G!D191")) + (v("G!D193") * v("G!D190")))) / v("G!D198"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D199'] = ERRO
    # Geral!D246 ep,res,final (mm)
    try:
        c['G!D246'] = v("G!D199")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D246'] = ERRO
    # Geral!D35 blaje (mm)
    try:
        c['G!D35'] = v("C!D71")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D35'] = ERRO
    # Geral!D37 hcapa (mm)
    try:
        c['G!D37'] = v("C!D73")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D37'] = ERRO
    # Geral!D24 fck (capa) (Mpa)
    try:
        c['G!D24'] = v("C!D57")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D24'] = ERRO
    # Geral!D32 Ec,capa (kN/mm2)
    try:
        c['G!D32'] = ((5600.0 * (_pot(v("G!D24"), ((1.0 / 2.0))))) / 1000.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D32'] = ERRO
    # Geral!D238 Icapa (mm4)
    try:
        c['G!D238'] = (((v("G!D35") * _pot(v("G!D37"), 3.0)) / 12.0) * ((v("G!D32") / v("G!D31"))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D238'] = ERRO
    # Geral!D237 Acapa (mm²)
    try:
        c['G!D237'] = (((v("G!D35") * v("G!D37")) * v("G!D32")) / v("G!D31"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D237'] = ERRO
    # Geral!D239 ycg,capa (mm)
    try:
        c['G!D239'] = (v("G!D37") / 2.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D239'] = ERRO
    # Geral!D230 Ac (mm²)
    try:
        c['G!D230'] = v("G!D59")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D230'] = ERRO
    # Geral!D210 ycg (mm)
    try:
        c['G!D210'] = v("G!D188")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D210'] = ERRO
    # Geral!D229 ycg (mm)
    try:
        c['G!D229'] = v("G!D210")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D229'] = ERRO
    # Geral!D231 ap = Ep(s) / Ec
    try:
        c['G!D231'] = (v("G!D58") / v("G!D31"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D231'] = ERRO
    # Geral!D41 d (mm)
    try:
        c['G!D41'] = (v("G!D34") - v("G!D36"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D41'] = ERRO
    # Geral!D42 dtot = d + hcapa (mm)
    try:
        c['G!D42'] = (v("G!D41") + v("G!D37"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D42'] = ERRO
    # Geral!D240 ycc,hom (mm)
    try:
        c['G!D240'] = (((((v("G!D237") * v("G!D239")) + (v("G!D230") * v("G!D229"))) + ((v("G!D49") * ((v("G!D231") - 1.0))) * v("G!D42")))) / v("G!D232"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D240'] = ERRO
    # Geral!D228 Ic (mm4)
    try:
        c['G!D228'] = v("G!D61")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D228'] = ERRO
    # Geral!D243 Ihom,final,cc (mm4)
    try:
        c['G!D243'] = ((((v("G!D238") + (v("G!D237") * _pot(((v("G!D240") - v("G!D239"))), 2.0))) + v("G!D228")) + (v("G!D230") * _pot(((v("G!D240") - v("G!D229"))), 2.0))) + ((v("G!D49") * ((v("G!D231") - 1.0))) * _pot(((v("G!D240") - v("G!D42"))), 2.0)))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D243'] = ERRO
    # Geral!D242 yt,hom,final (mm)
    try:
        c['G!D242'] = (v("G!D42") - v("G!D240"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D242'] = ERRO
    # Geral!D244 Wt,hom,final,cc (mm3)
    try:
        c['G!D244'] = (v("G!D243") / v("G!D242"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D244'] = ERRO
    # Geral!D27 fctk,inf (MPa) - 28 dias
    try:
        c['G!D27'] = (((0.3 * _pot((v("G!D22")), ((2.0 / 3.0))))) * 0.7)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D27'] = ERRO
    # Geral!D245 fctm (MPa)
    try:
        c['G!D245'] = v("G!D27")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D245'] = ERRO
    # Geral!D224 Mcr,s.capa (kN.m) / peça
    try:
        c['G!D224'] = ((((((v("G!D227") / v("G!D232")) + ((v("G!D227") * v("G!D246")) / v("G!D244"))) + (v("G!D225") * ((v("G!D245") / 1000.0))))) * v("G!D244")) / 1000.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D224'] = ERRO
    # Geral!D265 Mcr,s.capa (kN.m) / peça
    try:
        c['G!D265'] = v("G!D224")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D265'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D109 Mr,c.capa (kN.m) / peça
    try:
        c['C!D109'] = v("G!D265")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D109'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D112 Vão entre apoios (m)
    try:
        c['C!D112'] = v("C!D25")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D112'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D30 [q + g3]Sk (kN/m2)
    try:
        c['C!D30'] = (v("C!D28") + v("C!D29"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D30'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D114 fator de combinação efetivo ELS-F y1,fiss,ef
    try:
        c['C!D114'] = ((((v("C!D28") + (v("C!D29") / v("C!D113")))) / (v("C!D30"))) * v("C!D113"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D114'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!G27 Coef. Engast. Parcial Direito (g < 85%)
    try:
        c['C!G27'] = v("C!D26")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!G27'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!G28 Sobrecarga Variável
    try:
        c['C!G28'] = ((v("C!G27") * 2.0) / ((3.0 - v("C!G27"))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!G28'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!G29 Sobrecarga Permanente
    try:
        c['C!G29'] = v("C!D27")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!G29'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!G30 Sobrecarga Máxima de Serviço (Combinação Rara)
    try:
        c['C!G30'] = ((v("C!G29") * 2.0) / ((3.0 - v("C!G29"))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!G30'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!G32 Sobrecarga Crítica no ELU - MRd
    try:
        c['C!G32'] = (((((((3.0 * v("C!G28")) * ((2.0 - v("C!G30")))) / ((4.0 - (v("C!G28") * v("C!G30"))))) * 1.0) / 12.0) * v("C!D30")) * _pot(v("C!D25"), 2.0))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!G32'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!G33 Sobrecarga Crítica no ELS-F - Mr
    try:
        c['C!G33'] = (((((((3.0 * v("C!G30")) * ((2.0 - v("C!G28")))) / ((4.0 - (v("C!G28") * v("C!G30"))))) * 1.0) / 12.0) * v("C!D30")) * _pot(v("C!D25"), 2.0))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!G33'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!G35
    try:
        c['C!G35'] = ((((1.0 / 8.0) * v("C!D30")) * _pot(v("C!D25"), 2.0)) - (((v("C!G32") + v("C!G33"))) / 2.0))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!G35'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!G36 Características da Armadura Ativa
    try:
        c['C!G36'] = ((v("C!G35") / (((((1.0 / 8.0)) * _pot(v("C!D25"), 2.0)) * v("C!D30")))) * 100.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!G36'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!G40 n = número de cordoalhas (12,7 mm)
    try:
        c['C!G40'] = (100.0 / v("C!G36"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!G40'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D115 q + g3 (kN/m2)
    try:
        c['C!D115'] = (((((v("C!D109") - ((((((((((v("C!D73") * v("C!D71")) / 1000000.0)) * 7.0) / 5.0) + (v("C!D80") / 1000000.0))) * 25.0) * _pot(v("C!D112"), 2.0)) / 8.0))) * (((8.0 / v("C!D114")) / _pot(v("C!D112"), 2.0)))) / ((v("C!D71") / 1000.0))) * v("C!G40"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D115'] = ERRO
    # Geral!D55 σpi (MPa)
    try:
        c['G!D55'] = (((((v("G!D48") * v("G!D47")) + (v("G!D46") * v("G!D45")))) / (v("G!D49"))) * 1000.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D55'] = ERRO
    # Geral!D292 spi (MPa)
    try:
        c['G!D292'] = v("G!D55")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D292'] = ERRO
    # Geral!D226 Perdas (transitório) %
    try:
        c['G!D226'] = v("G!D51")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D226'] = ERRO
    # Geral!D288 Perdas Totais (%)
    try:
        c['G!D288'] = v("G!D226")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D288'] = ERRO
    # Geral!D294 sp,final (MPa)
    try:
        c['G!D294'] = (v("G!D292") * ((1.0 - (v("G!D288") / 100.0))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D294'] = ERRO
    # Geral!D298 epn (%)
    try:
        c['G!D298'] = ((v("G!D294") / ((v("G!D58") * 1000.0))) * 100.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D298'] = ERRO
    # Geral!D52 Npi (kN)
    try:
        c['G!D52'] = (((v("G!D48") * v("G!D47")) + (v("G!D46") * v("G!D45"))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D52'] = ERRO
    # Geral!D289 Np,0 (kN)
    try:
        c['G!D289'] = v("G!D52")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D289'] = ERRO
    # Geral!D287 Perdas Iniciais (%)
    try:
        c['G!D287'] = v("G!D141")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D287'] = ERRO
    # Geral!D290 Np,i (kN)
    try:
        c['G!D290'] = (v("G!D289") * ((1.0 - (v("G!D287") / 100.0))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D290'] = ERRO
    # Geral!D305 Ac,hom (mm²)
    try:
        c['G!D305'] = v("G!D232")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D305'] = ERRO
    # Geral!D308 ep,res,final (mm)
    try:
        c['G!D308'] = (v("G!D246") / 1000.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D308'] = ERRO
    # Geral!D209 Ic (mm4)
    try:
        c['G!D209'] = v("G!D61")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D209'] = ERRO
    # Geral!D213 Ac,hom (mm²)
    try:
        c['G!D213'] = (v("G!D59") + (v("G!D49") * ((v("G!D212") - 1.0))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D213'] = ERRO
    # Geral!D215 ysc,hom (mm)
    try:
        c['G!D215'] = ((((v("G!D210") * v("G!D59")) + ((v("G!D49") * ((v("G!D212") - 1.0))) * v("G!D41")))) / v("G!D213"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D215'] = ERRO
    # Geral!D233 Ic,hom,inic,sc (mm4)
    try:
        c['G!D233'] = ((v("G!D209") + (v("G!D59") * _pot(((v("G!D210") - v("G!D215"))), 2.0))) + ((v("G!D49") * ((v("G!D212") - 1.0))) * _pot(((v("G!D41") - v("G!D215"))), 2.0)))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D233'] = ERRO
    # Geral!D306 Ic,hom,inic,sc (mm4)
    try:
        c['G!D306'] = v("G!D233")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D306'] = ERRO
    # Geral!D89 Ac (m²)
    try:
        c['G!D89'] = (v("G!D59") * 1e-06)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D89'] = ERRO
    # Geral!D104 Ac (m²)
    try:
        c['G!D104'] = v("G!D89")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D104'] = ERRO
    # Geral!D118 Ac (m²)
    try:
        c['G!D118'] = v("G!D104")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D118'] = ERRO
    # Geral!B130
    try:
        c['G!B130'] = v("C!D25")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!B130'] = ERRO
    # Geral!B267
    try:
        c['G!B267'] = v("G!B130")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!B267'] = ERRO
    # Geral!D295 L (m) - vão laje bi-apoiada
    try:
        c['G!D295'] = v("G!B267")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D295'] = ERRO
    # Geral!D297 Mg1 (kN.m)
    try:
        c['G!D297'] = (((v("G!D118") * 25.0) * _pot(v("G!D295"), 2.0)) / 8.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D297'] = ERRO
    # Geral!D296 scg,cabos (kN/m2)
    try:
        c['G!D296'] = ((((((v("G!D290") / (v("G!D305"))) + ((v("G!D290") * _pot(((v("G!D308") * 1000.0)), 2.0)) / (v("G!D306"))))) - ((((v("G!D297") * 1000.0) * v("G!D308")) * 1000.0) / v("G!D306")))) * 1000000.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D296'] = ERRO
    # Geral!D299 ecp (%) - CG Concreto
    try:
        c['G!D299'] = ((v("G!D296") / ((v("G!D31") * 1000000.0))) * 100.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D299'] = ERRO
    # Geral!D301 etotal (%)
    try:
        c['G!D301'] = ((v("G!D298") + v("G!D299")) + v("G!D300"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D301'] = ERRO
    # Geral!N306 Ic,hom,inic,sc (mm4)
    try:
        c['G!N306'] = ((((((1507.0 - 1496.0)) * ((v("G!D301") - 1.25))) / ((1.5 - 1.25))) + 1496.0))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!N306'] = ERRO
    # Geral!O306 Ic,hom,inic,sc (mm4)
    try:
        c['G!O306'] = ((((((1517.0 - 1507.0)) * ((v("G!D301") - 1.5))) / ((1.75 - 1.5))) + 1507.0))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!O306'] = ERRO
    # Geral!D302 spd (MPa)
    try:
        c['G!D302'] = (v("G!N306") if _vf(_lt(v("G!D301"), v("G!O303"))) else v("G!O306"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D302'] = ERRO
    # Geral!D304 Ap (m²)
    try:
        c['G!D304'] = (v("G!D49") / 1000000.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D304'] = ERRO
    # Geral!D303 Ft (kN)
    try:
        c['G!D303'] = ((v("G!D302") * v("G!D304")) * 1000.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D303'] = ERRO
    # Geral!D309 x (m)
    try:
        c['G!D309'] = (v("G!D303") / ((((((((0.8 * (v("G!D35"))) * v("G!D32")) / v("G!D31")) / 1000.0) * v("G!D24")) / v("C!D67")) * 1000.0)))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D309'] = ERRO
    # Geral!D310 z (m)
    try:
        c['G!D310'] = (((v("G!D42") / 1000.0) - (0.4 * v("G!D309"))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D310'] = ERRO
    # Geral!D286 MRd (kN.m) / peça
    try:
        c['G!D286'] = (v("G!D303") * v("G!D310"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D286'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D118 MRd (kN.m) / peça
    try:
        c['C!D118'] = v("G!D286")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D118'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D85 g1 (kN/m2)
    try:
        c['C!D85'] = (((v("C!D80") * 25.0) / 1.245) / 1000000.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D85'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D86 g2 (kN/m2)
    try:
        c['C!D86'] = (((((v("C!D73") * v("C!D71"))) * 25.0) / 1.245) / 1000000.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D86'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D124 q + g3 (kN/m2)
    try:
        c['C!D124'] = (((((((v("C!D118") - ((((((1.3 * v("C!D85")) + (((1.4 * v("C!D86")) * 6.0) / 5.0))) * _pot(v("C!D25"), 2.0)) / 8.0) * 1.245))) * 8.0) / _pot(v("C!D25"), 2.0)) / 1.245) * v("C!G40")) / 1.4)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D124'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D141 Vão entre apoios (m)
    try:
        c['C!D141'] = v("C!D25")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D141'] = ERRO
    # Calculo de Flechas!D30 Np,0,Res (transit) (kN)
    try:
        c['F!D30'] = v("G!D198")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!D30'] = ERRO
    # Calculo de Flechas!D32 ep,Result. (mm)
    try:
        c['F!D32'] = v("G!D199")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!D32'] = ERRO
    # Calculo de Flechas!C19 L (m)
    try:
        c['F!C19'] = v("C!D25")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!C19'] = ERRO
    # Calculo de Flechas!B24
    try:
        c['F!B24'] = v("F!C19")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!B24'] = ERRO
    # Geral!D214 Ic,hom (mm4)
    try:
        c['G!D214'] = ((v("G!D209") + (v("G!D59") * _pot(((v("G!D210") - v("G!D215"))), 2.0))) + ((v("G!D49") * ((v("G!D212") - 1.0))) * _pot(((v("G!D41") - v("G!D215"))), 2.0)))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D214'] = ERRO
    # Calculo de Flechas!D34 Ic,hom (m4)
    try:
        c['F!D34'] = (v("G!D214") / 1000000000000.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!D34'] = ERRO
    # Geral!D30 Ec,laje (1 dia) (kN/mm2)
    try:
        c['G!D30'] = ((5600.0 * (_pot(v("G!D23"), ((1.0 / 2.0))))) / 1000.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D30'] = ERRO
    # Calculo de Flechas!D33 Ec,laje (1 dia) (kN/m2)
    try:
        c['F!D33'] = (v("G!D30") * 1000000.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!D33'] = ERRO
    # Calculo de Flechas!D35 EI_Laje (1dia) (kN.m2)
    try:
        c['F!D35'] = (v("F!D34") * v("F!D33"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!D35'] = ERRO
    # Calculo de Flechas!D36 g1 (kN/m2)
    try:
        c['F!D36'] = ((v("G!D89") / ((v("G!D35") / 1000.0))) * 25.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!D36'] = ERRO
    # Calculo de Flechas!G24
    try:
        c['F!G24'] = (((((((-v("F!D30")) * ((v("F!D32") / 1000.0))) * _pot((v("F!B24")), 2.0)) / 8.0) / v("F!D35")) * 1000.0) + (((((5.0 * v("F!D36")) * _pot(v("F!B24"), 4.0)) / 384.0) / v("F!D35")) * 1000.0))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!G24'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!N159 Variação na contraflecha antes do transporte - Comission 6.1 Hollow Co
    try:
        c['C!N159'] = v("F!G24")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!N159'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D142 Contra-Flecha Inicial (mm) no tempo t0
    try:
        c['C!D142'] = v("C!N159")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D142'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D143 Contra-Flecha com Estocagem de 30 dias (mm)
    try:
        c['C!D143'] = (v("C!D142") * v("C!D131"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D143'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D144 Contra-Flecha com Estocagem de 15 dias (mm)
    try:
        c['C!D144'] = (v("C!D142") * 1.5)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D144'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D145 Limite para Contra-Flecha Final (mm)
    try:
        c['C!D145'] = (((-v("C!D141")) * 1000.0) / 250.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D145'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D32 [q + g3]MRd (kN/m2)
    try:
        c['C!D32'] = v("C!D124")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D32'] = ERRO
    # Calculo de Flechas!C24
    try:
        c['F!C24'] = v("C!D32")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!C24'] = ERRO
    # Geral!D60 Ac + Acapa (mm²)
    try:
        c['G!D60'] = (v("G!D59") + (((v("G!D37") * v("G!D35")) * v("G!D32")) / v("G!D31")))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D60'] = ERRO
    # Geral!D253 Ac + Acapa (m²)
    try:
        c['G!D253'] = (v("G!D60") * 1e-06)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D253'] = ERRO
    # Geral!D252 Ac (m²)
    try:
        c['G!D252'] = (v("G!D59") * 1e-06)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D252'] = ERRO
    # Geral!D313 Ac (m²)
    try:
        c['G!D313'] = v("G!D252")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D313'] = ERRO
    # Geral!D314 Acapa (m²)
    try:
        c['G!D314'] = (v("G!D253") - v("G!D313"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D314'] = ERRO
    # Geral!D257 y1
    try:
        c['G!D257'] = v("C!D114")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D257'] = ERRO
    # Geral!D267
    try:
        c['G!D267'] = ((((v("G!D265") - (((((((v("G!D314") * 6.0) / 5.0) + v("G!D252"))) * 25.0) * _pot(v("G!B267"), 2.0)) / 8.0))) * (((8.0 / v("G!D257")) / _pot(v("G!B267"), 2.0)))) / ((v("G!D35") / 1000.0)))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D267'] = ERRO
    # Calculo de Flechas!D24
    try:
        c['F!D24'] = v("G!D267")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!D24'] = ERRO
    # Geral!D74 gc (laje)
    try:
        c['G!D74'] = v("C!D67")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D74'] = ERRO
    # Geral!D75 fctk,d  (kN/m²)
    try:
        c['G!D75'] = ((v("G!D27") / v("G!D74")) * 1000.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D75'] = ERRO
    # Geral!D76 tRd (kN/m²)
    try:
        c['G!D76'] = ((0.25 * v("G!D75")))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D76'] = ERRO
    # Geral!D80 kcc' = (1,6 - d')
    try:
        c['G!D80'] = (1.6 - (v("G!D42") / 1000.0))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D80'] = ERRO
    # Geral!D38 bw,int (mm)
    try:
        c['G!D38'] = v("C!D75")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D38'] = ERRO
    # Geral!D39 número de nervuras internas
    try:
        c['G!D39'] = v("C!D76")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D39'] = ERRO
    # Geral!D40 bw,ext (mm)
    try:
        c['G!D40'] = v("C!D77")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D40'] = ERRO
    # Geral!D43 Sbw (mm)
    try:
        c['G!D43'] = ((v("G!D38") * v("G!D39")) + (v("G!D40") * 2.0))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D43'] = ERRO
    # Geral!D71 r (com capa)
    try:
        c['G!D71'] = ((v("G!D49")) / ((v("G!D42") * v("G!D43"))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D71'] = ERRO
    # Geral!D54 Np,00 (kN)
    try:
        c['G!D54'] = ((((v("G!D48") * v("G!D47")) + (v("G!D46") * v("G!D45")))) * ((1.0 - (v("G!D51") / 100.0))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D54'] = ERRO
    # Geral!D77 scp (kN/m²)
    try:
        c['G!D77'] = (((v("G!D54")) / (v("G!D59"))) * 1000000.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D77'] = ERRO
    # Geral!D82 VRd,cc (kN / peça)
    try:
        c['G!D82'] = (((((((v("G!D76") * v("G!D80")) * ((1.2 + (40.0 * v("G!D71"))))) * v("G!D43")) / 1000.0) * v("G!D42")) / 1000.0) + (((((0.15 * v("G!D77")) * v("G!D43")) / 1000.0) * v("G!D42")) / 1000.0))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D82'] = ERRO
    # Geral!D67 As,alv (mm²)
    try:
        c['G!D67'] = (((v("G!D66") * _pot(12.7, 2.0)) * 3.1415) / 4.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D67'] = ERRO
    # Geral!D63 falv (mm)
    try:
        c['G!D63'] = v("C!D84")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D63'] = ERRO
    # Geral!D68 Alvéolos Preenchidos
    try:
        c['G!D68'] = v("C!D74")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D68'] = ERRO
    # Geral!D33 Ec,alv (kN/mm2)
    try:
        c['G!D33'] = ((5600.0 * (_pot(v("G!D25"), ((1.0 / 2.0))))) / 1000.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D33'] = ERRO
    # Geral!D44 Sb´w = (Sbw + 0,5*n*balv*Ec/Ep) (mm)
    try:
        c['G!D44'] = (v("G!D43") + (((0.5 * v("G!D63")) * v("G!D68")) * ((v("G!D33") / v("G!D31")))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D44'] = ERRO
    # Geral!D73 r´ (2 Alvéolos - Obra)
    try:
        c['G!D73'] = ((((v("G!D49")) + v("G!D67"))) / ((v("G!D44") * v("G!D42"))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D73'] = ERRO
    # Geral!D84 VRd,cc,2AO (kN / peça)
    try:
        c['G!D84'] = (((((((v("G!D76") * v("G!D80")) * ((1.2 + (40.0 * v("G!D73"))))) * v("G!D44")) / 1000.0) * v("G!D42")) / 1000.0) + (((((0.12 * v("G!D77")) * v("G!D43")) / 1000.0) * v("G!D42")) / 1000.0))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D84'] = ERRO
    # Geral!D128 VRd,sc (kN) / peça
    try:
        c['G!D128'] = _max(v("G!D82"), v("G!D84"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D128'] = ERRO
    # Geral!D105 Acapa (m²)
    try:
        c['G!D105'] = (((v("G!D35") * v("G!D37"))) / 1000000.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D105'] = ERRO
    # Geral!D119 Acapa (m²)
    try:
        c['G!D119'] = v("G!D105")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D119'] = ERRO
    # Geral!D130
    try:
        c['G!D130'] = (((((v("G!D128")) - ((((((v("G!D119") * 1.4) + (v("G!D118") * 1.3))) * 25.0) * v("G!B130")) / 2.0))) * (((2.0 / v("G!B130")) / 1.4))) / ((v("G!D35") / 1000.0)))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D130'] = ERRO
    # Calculo de Flechas!E24
    try:
        c['F!E24'] = v("G!D130")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!E24'] = ERRO
    # Calculo de Flechas!F24
    try:
        c['F!F24'] = _min(v("F!C24"), v("F!D24"), v("F!E24"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!F24'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D146 Sobrecarga Crítica - q + g3 (kN/m2)
    try:
        c['C!D146'] = v("F!F24")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D146'] = ERRO
    # Calculo de Flechas!B25
    try:
        c['F!B25'] = v("F!B24")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!B25'] = ERRO
    # Calculo de Flechas!G25
    try:
        c['F!G25'] = (((((((-v("F!D30")) * ((v("F!D32") / 1000.0))) * _pot((v("F!B25")), 2.0)) / 8.0) / v("F!D35")) * 1000.0) + (((((5.0 * v("F!D36")) * _pot(v("F!B25"), 4.0)) / 384.0) / v("F!D35")) * 1000.0))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!G25'] = ERRO
    # Calculo de Flechas!D42 jp
    try:
        c['F!D42'] = v("C!D131")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!D42'] = ERRO
    # Calculo de Flechas!D29 Np,i,Res (transit) (kN)
    try:
        c['F!D29'] = (v("F!D30") * 1.05)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!D29'] = ERRO
    # Calculo de Flechas!D31 Np,final,Res (transit) (kN)
    try:
        c['F!D31'] = (v("F!D29") * ((1.0 - (v("G!D51") / 100.0))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!D31'] = ERRO
    # Calculo de Flechas!D37 Ec,laje (28 dias) (kN/m2)
    try:
        c['F!D37'] = (v("G!D31") * 1000000.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!D37'] = ERRO
    # Calculo de Flechas!D38 EI_Laje (28 dias) (kN.m2)
    try:
        c['F!D38'] = (v("F!D37") * v("F!D34"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!D38'] = ERRO
    # Calculo de Flechas!D43 jg1
    try:
        c['F!D43'] = v("C!D132")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!D43'] = ERRO
    # Calculo de Flechas!D44 jg2
    try:
        c['F!D44'] = v("C!D133")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!D44'] = ERRO
    # Calculo de Flechas!D41 g2 (kN/m2)
    try:
        c['F!D41'] = (0.07 * 25.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!D41'] = ERRO
    # Calculo de Flechas!D39 Ic,hom (m4)
    try:
        c['F!D39'] = (v("G!D243") / 1000000000000.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!D39'] = ERRO
    # Calculo de Flechas!D40 EI scomp (kN.m2)
    try:
        c['F!D40'] = (v("F!D39") * v("F!D37"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!D40'] = ERRO
    # Calculo de Flechas!D45 j(g3 + q)
    try:
        c['F!D45'] = v("C!D134")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!D45'] = ERRO
    # Calculo de Flechas!C25
    try:
        c['F!C25'] = v("C!D32")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!C25'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D33 [q + g3]Mr (kN/m2)
    try:
        c['C!D33'] = v("C!D115")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D33'] = ERRO
    # Calculo de Flechas!D25
    try:
        c['F!D25'] = v("C!D33")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!D25'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D60 fctk,inf (MPa) - 28 dias
    try:
        c['C!D60'] = (((0.3 * _pot((v("C!D55")), ((2.0 / 3.0))))) * 0.7)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D60'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D79 dtot = d + hcapa (mm)
    try:
        c['C!D79'] = ((v("C!D70") - v("C!D72")) + v("C!D73"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D79'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D78 Sbw (mm)
    try:
        c['C!D78'] = ((v("C!D75") * v("C!D76")) + (v("C!D77") * 2.0))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D78'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D89 Vc,1 (kN / peça)
    try:
        c['C!D89'] = (((((((((1000.0 * v("C!D60")) * 0.25) / v("C!D67")) * ((1.6 - ((v("C!D79") / 1000.0))))) * ((1.2 + (40.0 * ((v("C!D43") / ((v("C!D79") * v("C!D78"))))))))) * v("C!D78")) / 1000.0) * v("C!D79")) / 1000.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D89'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D47 Npi (kN)
    try:
        c['C!D47'] = (((v("C!D41") * v("C!D40")) + (v("C!D37") * v("C!D38"))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D47'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D49 Np,00 (kN)
    try:
        c['C!D49'] = (v("C!D47") * ((1.0 - 0.2)))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D49'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D90 Vp,1 (kN / peça)
    try:
        c['C!D90'] = (((0.15 * ((v("C!D49") / v("C!D80")))) * v("C!D78")) * v("C!D79"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D90'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D91 VRd (kN / peça)
    try:
        c['C!D91'] = (v("C!D89") + v("C!D90"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D91'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!G34 [q + g3]crít (kN/m2)
    try:
        c['C!G34'] = ((((v("C!G32") - v("C!G33"))) / v("C!D25")) * ((v("C!D71") / 1000.0)))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!G34'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D93 Sem Preenchimento [q + g3]VRd (kN/m2)
    try:
        c['C!D93'] = (((((v("C!D91") + v("C!G34")) - (((((((v("C!D85") * 1.3) + (1.25 * 1.4))) * v("C!D71")) / 1000.0) * v("C!D25")) / 2.0))) * (((2.0 / v("C!D25")) / 1.4))) / ((v("C!D71") / 1000.0)))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D93'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D31 [q + g3]VRd (kN/m2)
    try:
        c['C!D31'] = v("C!D93")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D31'] = ERRO
    # Calculo de Flechas!E25
    try:
        c['F!E25'] = v("C!D31")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!E25'] = ERRO
    # Calculo de Flechas!F25
    try:
        c['F!F25'] = _min(v("F!C25"), v("F!D25"), v("F!E25"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!F25'] = ERRO
    # Calculo de Flechas!D46 y1
    try:
        c['F!D46'] = ((v("C!D135") * ((v("C!D28") + (v("C!D29") / 0.4)))) / (v("C!D30")))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!D46'] = ERRO
    # Calculo de Flechas!C5 aM,A
    try:
        c['F!C5'] = v("C!D26")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!C5'] = ERRO
    # Calculo de Flechas!C7 aM,B
    try:
        c['F!C7'] = v("C!D27")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!C7'] = ERRO
    # Calculo de Flechas!C9 aR,med
    try:
        c['F!C9'] = ((((v("F!C5") + v("F!C7"))) / 2.0) * 0.85)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!C9'] = ERRO
    # Calculo de Flechas!C16 Beta,R (flecha)
    try:
        c['F!C16'] = (((2.0 - (1.4 * v("F!C9")))) / ((2.0 + v("F!C9"))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!C16'] = ERRO
    # Calculo de Flechas!H25
    try:
        c['F!H25'] = (v("F!G25") + ((((((((((((v("F!D42")) * ((-v("F!D31")))) * ((v("F!D32") / 1000.0))) * _pot((v("F!B25")), 2.0)) / 8.0) / v("F!D38")) * 1000.0) + (((((((v("F!D43")) * 5.0) * v("F!D36")) * _pot(v("F!B25"), 4.0)) / 384.0) / v("F!D38")) * 1000.0)) + (((((((v("F!D44")) * 5.0) * v("F!D41")) * _pot(v("F!B25"), 4.0)) / 384.0) / v("F!D40")) * 1000.0)) + ((((((((v("F!D45")) * 5.0) * v("F!F25")) * v("F!D46")) * _pot(v("F!B25"), 4.0)) / 384.0) / v("F!D40")) * 1000.0))) * v("F!C16")))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['F!H25'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D147 Flecha Final (mm)
    try:
        c['C!D147'] = v("F!H25")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D147'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D148 Limite para Flecha Final (mm)
    try:
        c['C!D148'] = ((v("C!D25") / 300.0) * 1000.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D148'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D149 Esbeltez da Laje llaje = L /(hlaje + hcapa)
    try:
        c['C!D149'] = ((v("C!D141") * 1000.0) / ((v("C!D70") + v("C!D73"))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D149'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D34 [q + g3]crít (kN/m2)
    try:
        c['C!D34'] = _min(v("C!D31"), v("C!D32"), v("C!D33"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D34'] = ERRO
    # Geral!D72 r´ (2 alvéolos - Fábrica)
    try:
        c['G!D72'] = ((((v("G!D49")) + v("G!D67"))) / ((v("G!D44") * v("G!D42"))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D72'] = ERRO
    # Geral!D78 s´cp (kN/m²)
    try:
        c['G!D78'] = (((v("G!D54")) / (v("G!D59"))) * 1000000.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D78'] = ERRO
    # Geral!F64 Aalv (mm²)
    try:
        c['G!F64'] = (((_pot(150.0, 2.0) * math.pi) / 4.0) if lp == 'LP20' else ((_pot(180.0, 2.0) * math.pi) / 4.0))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!F64'] = ERRO
    # Geral!D64 Aalv (mm²)
    try:
        c['G!D64'] = v("G!F64")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D64'] = ERRO
    # Geral!D83 VRd,cc,2AF (kN / peça)
    try:
        c['G!D83'] = ((((((((v("G!D76") * v("G!D80")) * ((1.2 + (40.0 * v("G!D72"))))) * v("G!D44")) / 1000.0) * v("G!D42")) / 1000.0) + (((((0.12 * v("G!D78")) * v("G!D44")) / 1000.0) * v("G!D42")) / 1000.0)) - (((v("G!D64") / 1000000.0) * 25.0) * 2.0))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D83'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D92 VRd (kN / peça)
    try:
        c['C!D92'] = v("G!D83")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D92'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D94 Com preenchimento de alvéolos [q + g3]VRd (kN/m2)
    try:
        c['C!D94'] = ('' if _vf(_ig(v("C!D74"), 0.0)) else (((((v("C!D92") + v("C!G34")) - (((((((v("C!D85") * 1.3) + (1.25 * 1.4))) * v("C!D71")) / 1000.0) * v("C!D25")) / 2.0))) * (((2.0 / v("C!D25")) / 1.4))) / ((v("C!D71") / 1000.0))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D94'] = ERRO
    # Geral!D144 Pi (kN/cabo)
    try:
        c['G!D144'] = v("G!D48")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D144'] = ERRO
    # Geral!D146 cordoalhas inferiores / nervura
    try:
        c['G!D146'] = v("C!D101")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D146'] = ERRO
    # Geral!D153 P0,Result. (kN/nervura)
    try:
        c['G!D153'] = (v("G!D144") * v("G!D146"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D153'] = ERRO
    # Geral!D142 bw,int (mm)
    try:
        c['G!D142'] = v("C!D75")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D142'] = ERRO
    # Geral!D154 ep,Result. (mm)
    try:
        c['G!D154'] = v("G!D143")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D154'] = ERRO
    # Geral!D65 Ialv (mm4)
    try:
        c['G!D65'] = (82785714.28571428 if lp == 'LP20' else (v("G!D61") / 6.0))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D65'] = ERRO
    # Geral!D162 Ialv (mm4)
    try:
        c['G!D162'] = v("G!D65")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D162'] = ERRO
    # Geral!D163 Inerv,int (mm4)
    try:
        c['G!D163'] = v("G!D162")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D163'] = ERRO
    # Geral!D165 Wnerv (mm3)
    try:
        c['G!D165'] = (v("G!D163") / ((v("G!D159") - v("G!D158"))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D165'] = ERRO
    # Geral!D160 bnerv (mm)
    try:
        c['G!D160'] = (v("G!D38") + v("G!D63"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D160'] = ERRO
    # Geral!D161 Aalv (mm)
    try:
        c['G!D161'] = v("G!D64")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D161'] = ERRO
    # Geral!D164 Ac,nerv (mm²)
    try:
        c['G!D164'] = (((v("G!D160")) * v("G!D159")) - v("G!D161"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D164'] = ERRO
    # Geral!D166 K = Wnerv/Ac
    try:
        c['G!D166'] = (v("G!D165") / v("G!D164"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D166'] = ERRO
    # Geral!D167 ae
    try:
        c['G!D167'] = (((v("G!D143") - v("G!D166"))) / v("G!D159"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D167'] = ERRO
    # Geral!D155 Lpt1
    try:
        c['G!D155'] = (60.0 * v("G!D145"))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D155'] = ERRO
    # Geral!D138 ssp (kN/mm2)
    try:
        c['G!D138'] = (((v("G!D153") / ((v("G!D142") * v("G!D154")))) * (((15.0 * _pot(v("G!D167"), 2.3)) + 0.07))) / ((1.0 + ((_pot(((v("G!D155") / v("G!D154"))), 1.5)) * (((1.3 * v("G!D167")) + 0.1))))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D138'] = ERRO
    # Geral!D137 ssp (MPa)
    try:
        c['G!D137'] = (v("G!D138") * 1000.0)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D137'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!D97 ssp (MPa)
    try:
        c['C!D97'] = v("G!D137")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!D97'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!E103 sx,sup (MPa)
    try:
        c['C!E103'] = ('OK' if _vf(_gt(v("C!D103"), v("C!D104"))) else 'Coordoalhas Superiores')
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!E103'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!E115 q + g3 (kN/m2)
    try:
        c['C!E115'] = ('OK' if _vf(_gt(v("C!D115"), v("C!D30"))) else 'Não Passou')
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!E115'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!E124 q + g3 (kN/m2)
    try:
        c['C!E124'] = ('OK' if _vf(_gt(v("C!D124"), (v("C!D30") * 0.98))) else 'Não Passou')
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!E124'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!E142 Contra-Flecha Inicial (mm) no tempo t0
    try:
        c['C!E142'] = ('OK' if _vf(_gt(v("C!D142"), v("C!D145"))) else 'Não Passou')
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!E142'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!E143 Contra-Flecha com Estocagem de 30 dias (mm)
    try:
        c['C!E143'] = ('OK' if _vf(_gt(v("C!D143"), v("C!D145"))) else 'Não Atende - Reduzir Tempo Estoque')
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!E143'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!E144 Contra-Flecha com Estocagem de 15 dias (mm)
    try:
        c['C!E144'] = ('OK' if _vf(_gt(v("C!D144"), v("C!D145"))) else 'Não Atende - Ver Cordoalha Superior')
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!E144'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!E147 Flecha Final (mm)
    try:
        c['C!E147'] = ('OK' if _vf(_lt(v("C!D147"), v("C!D148"))) else 'Não Atende')
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!E147'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!E149 Esbeltez da Laje llaje = L /(hlaje + hcapa)
    try:
        c['C!E149'] = ('Vibração para Laje Biapoiada' if _vf(_gt(v("C!D149"), (1.05 * 35.0))) else 'Sem problema de vibração para laje biapoiada')
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!E149'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!E150
    try:
        c['C!E150'] = ('Vibração com 1 Continuidade' if _vf(_gt(v("C!D150"), 40.0)) else 'Sem vibração para laje com 1 continuidade')
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!E150'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!E151
    try:
        c['C!E151'] = ('Vibração com 2 Continuidade' if _vf(_gt(v("C!D150"), 45.0)) else 'Sem vibração para laje com 2 continuidades')
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!E151'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!E34 [q + g3]crít (kN/m2)
    try:
        c['C!E34'] = ('Solução não atende' if _vf(_lt(v("C!D34"), (v("C!D30") * 0.98))) else 'Solução Atende ao Projeto')
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!E34'] = ERRO
    # Geral!D28 fctm,j (1 dia) (MPa)
    try:
        c['G!D28'] = ((0.3 * _pot((v("G!D23")), ((2.0 / 3.0)))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D28'] = ERRO
    # Geral!D136
    try:
        c['G!D136'] = ('OK' if _vf(_lt(v("G!D137"), v("G!D28"))) else 'Cord. Sup.')
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['G!D136'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!E97 ssp (MPa)
    try:
        c['C!E97'] = v("G!D136")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!E97'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!H27 Coef. Engast. Parcial Direito (g < 85%)
    try:
        c['C!H27'] = v("C!G27")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!H27'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!H28 Sobrecarga Variável
    try:
        c['C!H28'] = ((v("C!H27") * 2.0) / ((3.0 - v("C!H27"))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!H28'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!H29 Sobrecarga Permanente
    try:
        c['C!H29'] = v("C!G29")
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!H29'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!H30 Sobrecarga Máxima de Serviço (Combinação Rara)
    try:
        c['C!H30'] = ((v("C!H29") * 2.0) / ((3.0 - v("C!H29"))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!H30'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!H32 Sobrecarga Crítica no ELU - MRd
    try:
        c['C!H32'] = (((((((3.0 * v("C!H28")) * ((2.0 - v("C!H30")))) / ((4.0 - (v("C!H28") * v("C!H30"))))) * 1.0) / 12.0) * v("C!D30")) * _pot(v("C!D25"), 2.0))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!H32'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!F13 MSd,A (EP-%) (kN.m) =
    try:
        c['C!F13'] = (v("C!H32") * 1.4)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!F13'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!F14 As,neg,A  (mm2/m) =
    try:
        c['C!F14'] = ((v("C!F13") * 1000.0) / (((0.95 * 0.435) * (((v("C!D70") + v("C!D73")) - 30.0)))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!F14'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!H33 Sobrecarga Crítica no ELS-F - Mr
    try:
        c['C!H33'] = (((((((3.0 * v("C!H30")) * ((2.0 - v("C!H28")))) / ((4.0 - (v("C!H28") * v("C!H30"))))) * 1.0) / 12.0) * v("C!D30")) * _pot(v("C!D25"), 2.0))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!H33'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!F17 MSd,B (EP-%) (kN.m) =
    try:
        c['C!F17'] = (v("C!H33") * 1.4)
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!F17'] = ERRO
    # Calculadora LAP-H26,5_10x12,7mm!F18 As,neg,B  (mm2/m) =
    try:
        c['C!F18'] = ((v("C!F17") * 1000.0) / (((0.95 * 0.435) * (((v("C!D70") + v("C!D73")) - 30.0)))))
    except (ZeroDivisionError, ValueError, TypeError, OverflowError):
        c['C!F18'] = ERRO
    return c
