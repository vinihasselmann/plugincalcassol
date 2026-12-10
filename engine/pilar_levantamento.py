"""Réplica da planilha "PILARES - LEVANTAMENTO DE ESFORÇOS REV.09" (fase PI3 — docs/21, docs/02-planilha-pilares.md).

Cada valor traz a célula de origem. Abas usadas: a aba do pilar (P1…P25, todas com as mesmas fórmulas), DADOS DA OBRA
(tabelas LAJES, VIGAS, ARRIMO e os dados da cobertura), BASES (catálogo — engine/pilar_bases.json) e RESUMO (TAXA).
Itens adicionais (condutor, SPDA, emendas, canecos) e a aba FUNDAÇÃO ficam fora (PQ9) — só o peso do condutor entra
no peso próprio (E2), como na planilha.

Unidades da planilha: tf, m, m², kgf/m² (÷ 1000 → tf/m²), concreto 2,5 tf/m³.

Semântica do Excel conferida no próprio Excel (2026-12-09): SUMIFS compara texto sem diferenciar maiúsculas, mas o
espaço final conta ("LP 20 " ≠ "LP 20"); número 1 e texto "1" se equivalem; critério vazio não soma nada. VLOOKUP exato
também ignora maiúsculas (mas não converte número ↔ texto). MROUND arredonda o meio para longe do zero.
"""
from __future__ import annotations

import json
import os
from dataclasses import dataclass, field
from decimal import ROUND_HALF_UP, Decimal
from typing import List, Optional, Sequence, Tuple

_AQUI = os.path.dirname(os.path.abspath(__file__))
with open(os.path.join(_AQUI, "pilar_bases.json"), encoding="utf-8") as _f:
    BASES = json.load(_f)

CONDUTOR_AREA = {250: 0.0490873852123405, 200: 0.0314159265358979, 150: 0.0176714586764426}  # π·Ø²/4 (E2)


# ----------------------------------------------------------------------------------------------------------------
# funções do Excel
# ----------------------------------------------------------------------------------------------------------------
class _ErroExcel(Exception):
    """#N/D, #DIV/0! — capturado pelos IFERROR da planilha."""


def _num(v):
    if isinstance(v, bool):
        return None
    if isinstance(v, (int, float)):
        return float(v)
    if isinstance(v, str):
        try:
            return float(v.strip().replace(",", ".")) if v.strip() else None
        except ValueError:
            return None
    return None


def _crit_igual(celula, crit) -> bool:
    """Critério de igualdade do SUMIFS."""
    if crit is None or crit == "" or celula is None or celula == "":
        return False
    nc, nk = _num(celula), _num(crit)
    if nk is not None and nc is not None and (isinstance(crit, (int, float)) or isinstance(celula, (int, float))):
        return nc == nk
    if isinstance(celula, str) and isinstance(crit, str):
        return celula.upper() == crit.upper()
    return nc is not None and nc == nk


def sumifs(valores: Sequence, criterios: Sequence, crit) -> float:
    s = 0.0
    for v, c in zip(valores, criterios):
        if _crit_igual(c, crit) and isinstance(v, (int, float)) and not isinstance(v, bool):
            s += v
    return s


def vlookup(chave, tabela: Sequence[Sequence], coluna: int):
    """VLOOKUP(chave; tabela; coluna; 0) — 1º igual; sem achar → #N/D."""
    for linha in tabela:
        c = linha[0]
        if isinstance(chave, str) and isinstance(c, str):
            if c.upper() == chave.upper():
                v = linha[coluna - 1]
                break
        elif _num(chave) is not None and isinstance(c, (int, float)) and not isinstance(chave, str):
            if float(c) == float(chave):
                v = linha[coluna - 1]
                break
    else:
        raise _ErroExcel("#N/D")
    if isinstance(v, _ErroExcel):
        raise v
    return 0.0 if v is None else v


def mround(x: float, m: float) -> float:
    """MROUND do Excel (meio para longe do zero, sobre o valor com 15 algarismos)."""
    if m == 0:
        return 0.0
    q = Decimal(repr(x / m))
    q = Decimal(format(q, ".15g"))
    return float(q.quantize(Decimal(1), rounding=ROUND_HALF_UP)) * m


def _z(v) -> float:
    """Célula vazia = 0 nas contas."""
    return 0.0 if v is None or v == "" else float(v)


# ----------------------------------------------------------------------------------------------------------------
# entradas
# ----------------------------------------------------------------------------------------------------------------
@dataclass
class LajeObra:          # DADOS DA OBRA, tabela LAJES (A:D)
    numero: object = None
    lp: Optional[str] = None
    cp: object = None    # espessura da capa (cm) → PESO CAP
    sobrecarga: object = None  # kgf/m²


@dataclass
class ArrimoObra:        # DADOS DA OBRA, tabela ARRIMO (J:L)
    numero: object = None
    lp: object = None
    secao_pm: object = None


@dataclass
class Obra:              # DADOS DA OBRA
    utilidades: float = 80.0          # P2 (kgf/m², soma dos itens O3:O7 feita à mão)
    acidental: float = 25.0           # P8 (kgf/m²)
    vao_tercas: float = 24.45         # P11 (m)
    tipo_telha: str = "TELHA FIB 8MM"  # P12
    lajes: List[LajeObra] = field(default_factory=list)                     # até 26 linhas
    vigas: List[Tuple[object, object]] = field(default_factory=lambda: [(1, 0.234), (2, 0.219)])  # (nº, seção m²)
    arrimos: List[ArrimoObra] = field(default_factory=list)


@dataclass
class EntradaPilar:      # aba P1…P25
    numero: object = 1                       # C1
    secao: Optional[str] = None              # B2 (catálogo SEÇÃO_PILAR)
    area_secao: Optional[float] = None       # plugin (RP14): área b·h (m²) no lugar do PROCV de B2 — seção fora da BASES
    altura: object = None                    # D2 (m)
    tipo_cob: Optional[str] = None           # B4
    area_cob: object = None                  # D4 (m²)
    condutor150: object = None               # K3 (quant.)
    condutor200: object = None               # K4
    condutor250: object = None               # K5
    alpendre_area: object = 0                # B8 (m², METÁLICO)
    alpendre_util: object = 20               # C8 (kgf/m²)
    lajes: List[Tuple[object, object]] = field(default_factory=list)          # (B, C) linhas 11–16: (nº laje, área)
    vigas: List[Tuple[object, object, object, object]] = field(default_factory=list)  # (A, B, C, D) 19–28
    arrimos: List[Tuple[object, object]] = field(default_factory=list)        # (B, C) 31–35: (nº arrimo, comprimento)
    escada: Tuple[object, object, object, object] = (None, None, None, None)  # A38 esp., B38 área, C38 alt., D38 comp.
    fechamento: Tuple[object, object, object, object] = (None, None, None, None)  # A41 tipo, B41 área, C41, D41
    altura_tramo: object = None              # H11 (m)
    momento_topo: object = None              # H12 (tf·m)
    momento_base: object = None              # H13 (tf·m)
    pcalc: object = None                     # RESUMO coluna J (ρ = As/Ac do P-Calc)


# ----------------------------------------------------------------------------------------------------------------
# cálculo
# ----------------------------------------------------------------------------------------------------------------
def _tipo_cob(obra: Obra):
    """TIPO_COB com as terças W calculadas (BASES!B19:B20)."""
    tab = [list(l) for l in BASES["TIPO_COB"]]
    telhas = BASES["TIPO_TELHAS"]
    for linha in tab:
        if linha[0] in BASES["TERCA_W_PESO_W"]:
            peso_w = BASES["TERCA_W_PESO_W"][linha[0]]
            extra = sumifs([t[1] for t in telhas], [t[0] for t in telhas], obra.tipo_telha)
            if _z(obra.vao_tercas) == 0.0:
                linha[1] = _ErroExcel("#DIV/0!")
            else:
                linha[1] = (peso_w * 1.25 / _z(obra.vao_tercas)) + extra
    return tab


def _lajes_obra(obra: Obra):
    """DADOS DA OBRA!E2:E27 — TOTAL (tf/m²) de cada laje."""
    dl = BASES["DADOS_LAJE"]
    tot = []
    for l in obra.lajes:
        tot.append((sumifs([r[1] for r in dl], [r[0] for r in dl], l.lp) +
                    sumifs([r[5] for r in dl], [r[4] for r in dl], l.cp)) / 1000)
    return tot


def _arrimos_obra(obra: Obra):
    """DADOS DA OBRA!M2:M27 — TOTAL de cada arrimo."""
    dl = BASES["DADOS_LAJE"]
    tot = []
    for a in obra.arrimos:
        lp0 = a.lp is None or a.lp == "" or (isinstance(a.lp, (int, float)) and a.lp == 0)
        if lp0:
            tot.append(_z(a.secao_pm) * 2.5)
        else:
            tot.append(sumifs([r[2] for r in dl], [r[0] for r in dl], a.lp) * 2.5)
    return tot


def calcular(p: EntradaPilar, obra: Obra) -> dict:
    """Valores das células da aba do pilar + RESUMO. Chaves = endereço na aba do pilar; 'OBRA!…', 'BASES!…',
    'RESUMO!D' (TAXA)."""
    r = {}
    tipo_cob = _tipo_cob(obra)
    for linha in tipo_cob:
        if linha[0] == "TERÇA W 37":
            r["BASES!B19"] = linha[1]
        if linha[0] == "TERÇA W 53":
            r["BASES!B20"] = linha[1]
    lajes_tot = _lajes_obra(obra)
    arr_tot = _arrimos_obra(obra)
    for i, v in enumerate(lajes_tot):
        r[f"OBRA!E{i + 2}"] = v
    for i, v in enumerate(arr_tot):
        r[f"OBRA!M{i + 2}"] = v

    d2 = _z(p.altura)
    # E2 — peso próprio do pilar (− furo do condutor pluvial)
    try:
        vol = p.area_secao if p.area_secao is not None else vlookup(p.secao, BASES["SECAO_PILAR"], 4)
        k5, k4, k3 = _z(p.condutor250), _z(p.condutor200), _z(p.condutor150)
        furo = CONDUTOR_AREA[250] if k5 > 0 else (CONDUTOR_AREA[200] if k4 > 0 else (CONDUTOR_AREA[150] if k3 > 0 else 0.0))
        r["E2"] = ((_z(vol) * d2) - (furo * (d2 - 0.7))) * 2.5
    except _ErroExcel:
        r["E2"] = 0.0
    # E4/E5 — cobertura
    d4 = _z(p.area_cob)
    b5 = _z(obra.utilidades)
    d5 = _z(obra.acidental)
    try:
        r["E4"] = ((_z(vlookup(p.tipo_cob, tipo_cob, 2)) / 1000) * d4) + ((b5 / 1000) * d4)
    except _ErroExcel:
        r["E4"] = 0.0
    r["E5"] = (d5 / 1000) * d4
    # D8/E8 — alpendre metálico
    b8, c8 = _z(p.alpendre_area), _z(p.alpendre_util)
    r["D8"] = (b8 * 0.06) + (b8 * (c8 / 1000))
    r["E8"] = (b8 * d5) / 1000
    # D11:E16 — lajes
    nums = [l.numero for l in obra.lajes]
    sob = [l.sobrecarga for l in obra.lajes]
    lajes = list(p.lajes) + [(None, None)] * (6 - len(p.lajes))
    for k, (b, c) in enumerate(lajes[:6]):
        lin = 11 + k
        r[f"D{lin}"] = sumifs(lajes_tot, nums, b) * _z(c)
        r[f"E{lin}"] = (sumifs(sob, nums, b) / 1000) * _z(c)
    # E19:E28 — vigas
    vn = [v[0] for v in obra.vigas]
    vs = [v[1] for v in obra.vigas]
    vigas = list(p.vigas) + [(None, None, None, None)] * (10 - len(p.vigas))
    for k, (a, b, c, dd) in enumerate(vigas[:10]):
        r[f"E{19 + k}"] = (((sumifs(vs, vn, a) * _z(b)) * 2.5) * _z(c)) + _z(dd)
    # E31:E35 — arrimos
    an = [a.numero for a in obra.arrimos]
    arrimos = list(p.arrimos) + [(None, None)] * (5 - len(p.arrimos))
    for k, (b, c) in enumerate(arrimos[:5]):
        r[f"E{31 + k}"] = (sumifs(arr_tot, an, b)) * _z(c)
    # E37/E38 — escada
    a38, b38, c38, d38 = (_z(v) for v in p.escada)
    r["E37"] = ((a38 * b38 * 2.5) + (c38 * d38 * 0.2 * 1.5))
    r["E38"] = b38 * 0.3
    # E41 — fechamento lateral
    fl = BASES["FECHAMENTO_LATERAL"]
    fp, ft = [x[1] for x in fl], [x[0] for x in fl]
    a41, b41, c41, d41 = p.fechamento
    r["E41"] = ((sumifs(fp, ft, a41)) * _z(b41)) + ((sumifs(fp, ft, c41)) * _z(d41))

    def soma(*chaves):
        s = 0.0
        for ch in chaves:
            s += r[ch]
        return s

    d11_16 = [f"D{i}" for i in range(11, 17)]
    e11_16 = [f"E{i}" for i in range(11, 17)]
    e19_28 = [f"E{i}" for i in range(19, 29)]
    e31_35 = [f"E{i}" for i in range(31, 36)]
    # H2 permanente, H3 acidental, H4 total (sem a acidental da escada E38 — como na planilha), H5 sucção
    r["H2"] = soma("E2", "E4", *d11_16, *e19_28, *e31_35, "E37", "E41", "D8")
    r["H3"] = soma("E5", "E8", *e11_16, "E38")
    r["H4"] = soma("E2", "E4", "E5", *d11_16, *e11_16, *e19_28, *e31_35, "E37", "E41", "D8", "E8")
    r["H5"] = -(d4 + b8) * 0.08
    r["H7"] = r["H4"] * 1.1          # Fz máx
    r["H8"] = r["H2"] + r["H5"]      # Fz mín
    r["H11"] = _z(p.altura_tramo)
    r["H12"] = _z(p.momento_topo)
    r["H13"] = _z(p.momento_base)
    # RESUMO
    j = _z(p.pcalc)
    r["RESUMO!J"] = j
    r["RESUMO!D"] = mround(((j * 100) * 80 + 20), 10)   # TAXA (kg/m³) → TAXA-CA
    return r


def taxa_ca(rho: float) -> float:
    """RESUMO!D = MROUND(ρ·100·80 + 20; 10) — taxa de armadura (kg/m³) gravada em TAXA-CA (RP7)."""
    return mround(((rho * 100) * 80 + 20), 10)
