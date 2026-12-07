"""
Motor da cortante das lajes LP com alvéolos preenchidos — réplica da planilha
`referencias/LAJES DIMENSIONAMENTO A CORTANTE.xlsx`, abas LP15…LP50 (etapa JA2, 2026-12-07).
Mapeamento célula a célula em docs/02-planilha-LP-cortante.md; plano e regras em docs/17-plano-lajes-alveolos-continuidade.md.

Arquivo PRÓPRIO: nada é importado dos motores das vigas nem do lp_engine (a escolha dos cabos continua lá — RA1).

NBR 14861:2011 §7.3, por peça (b = 1,25 m) → por metro (/1,25) → característico (/1,4), em kgf/m:
  VRk1     (Q11)  sem preenchimento
  VRk1,a1  (Q20)  alvéolos preenchidos na FÁBRICA (antes da liberação da protensão) — o que o plugin usa (RA2)
  VRk1,a2  (Q29)  alvéolos preenchidos na OBRA (após a liberação)
  Lpreenc  (W7)   comprimento a preencher em cada apoio, m = L/2 − (L/2)·VRk1/V + 0,15 (SJ12: usa VRk1 SEM preenchimento)

As 6 abas têm as mesmas fórmulas; mudam as constantes da seção (SECOES). Na LP15 o bloco H18:H28 está 1 linha abaixo
(CELULAS_LP15). As operações seguem a ordem do Excel (esquerda → direita) para o resultado ser bit a bit.
"""
from __future__ import annotations

from dataclasses import dataclass, replace
from typing import Dict, Optional

# Área por fio/cordoalha (E34:E36), cm²
AREA_FIO7 = 0.385
AREA_95 = 0.548
AREA_127 = 0.987
FPI_95 = 6327.0          # tabela auxiliar H36:M36 (cordoalha 9,5 a 0,75) — padrão JQ12 para cabos de 9,5


@dataclass(frozen=True)
class SecaoCortante:
    """Constantes de uma aba (seção da LP). Valores e expressões exatamente como na planilha."""
    nome: str            # "LP26,5" (nome da aba)
    h: float             # D9, cm
    ac: float            # H9, cm²
    a_alv: float         # H10, cm² (área de 1 alvéolo)
    n_alveolos: int      # D12 — nº de alvéolos da peça (não usado em fórmula; máximo para RA2)
    b_alv: float         # D13, cm
    d_linha: float       # D14, cm
    fck: float           # D15, MPa (fck da laje)
    sbw_ext: float       # M14, cm (Σ nervuras externas)
    sbw_int: float       # M15, cm (Σ nervuras internas)
    fpi_127: float       # M12 salvo na aba — Fpi da cordoalha 12,7 (JQ12)
    fck_alv: float       # H12 salvo na aba — fck do preenchimento (JQ12)


# M14/M15 calculados como na planilha (ex.: "=6.35*2") para dar o mesmo float.
SECOES: Dict[str, SecaoCortante] = {s.nome: s for s in (
    SecaoCortante("LP15", 15, 1047.11, 95.03, 8, 11, 3.5, 50, 2 * 4.48, 24.4, 6327, 40),
    SecaoCortante("LP20", 20, 1289.93, 188.69, 6, 15.5, 3.5, 50, 2 * 5.4, 5 * 3.4, 10640, 30),
    SecaoCortante("LP26,5", 26.5, 1869.61, 268.8, 5, 18.5, 3.5, 50, 6.35 * 2, 3.9 * 4, 10640, 40),
    SecaoCortante("LP32", 32, 1948, 482.47, 4, 22.9, 3.5, 45, 6.5 * 2, 5.4 * 3, 11400, 40),
    SecaoCortante("LP40", 40, 2093, 696.12, 4, 23, 3.5, 50, 5.87 * 2, 5.3 * 3, 10640, 40),
    SecaoCortante("LP50", 50, 3296.86, 738.65, 4, 20.4, 3.5, 30, 23, 20.4, 11400, 30),
)}

# variável → célula (endereços das abas LP20…LP50); LP15 tem H18:H27 uma linha abaixo
CELULAS: Dict[str, str] = {
    "sbw_ext": "M14", "sbw_int": "M15",
    "fctm": "D18", "fctk_inf": "D19", "fctd_mpa": "D20", "fctd": "D21",
    "as_": "D22", "sbw1": "D23", "d": "D24", "rho1": "D25", "np": "D26", "scp1": "D27",
    "ec_alv": "H14", "ep": "H15", "k": "H18", "ac2": "H22", "sbw2": "H23", "rho2": "H25", "scp2": "H27",
    "vc1": "Q7", "vp1": "Q8", "vrd1_peca": "Q9", "vrd1": "Q10", "vrk1": "Q11",
    "vc2": "Q16", "vp2": "Q17", "vrd1_a1_peca": "Q18", "vrd1_a1": "Q19", "vrk1_a1": "Q20",
    "vc2_obra": "Q25", "vp1_obra": "Q26", "vrd1_a2_peca": "Q27", "vrd1_a2": "Q28", "vrk1_a2": "Q29",
    "v": "W5", "lpreenc": "W7",
}
_DESLOC_LP15 = {"k": "H19", "ac2": "H23", "sbw2": "H24", "rho2": "H26", "scp2": "H28"}


def celulas(lp: str) -> Dict[str, str]:
    """Mapa variável → célula da aba `lp`."""
    c = dict(CELULAS)
    if normalizar_lp(lp) == "LP15":
        c.update(_DESLOC_LP15)
    return c


def normalizar_lp(lp: str) -> str:
    """'LP26.5' / 'lp26,5' → 'LP26,5'."""
    s = str(lp).strip().upper().replace(".", ",")
    if s not in SECOES:
        raise KeyError(f"LP sem aba na planilha de cortante: {lp!r}")
    return s


@dataclass(frozen=True)
class EntradaCortanteLP:
    """Entradas por caso (células da aba). `q` e `vao` só para o comprimento a preencher (W2/W4)."""
    lp: str
    capa: float              # D11, cm
    n_fio7: int = 0          # M9
    n_95: int = 0            # M10
    n_127: int = 0           # M11
    fpi: float = 0.0         # M12, kgf por cabo
    n_alv: int = 0           # I11, nº de alvéolos concretados
    fck_alv: float = 0.0     # H12, MPa
    q: Optional[float] = None    # W2, carga total kgf/m² (= q do motor J2)
    vao: Optional[float] = None  # W4, m


def entrada_padrao(lp: str, capa: float, n_95: int = 0, n_127: int = 0, n_alv: int = 0,
                   q: Optional[float] = None, vao: Optional[float] = None) -> EntradaCortanteLP:
    """Entrada com os padrões da JQ12 (2026-12-07): Fpi = valor da aba para 12,7 e 6 327 só com cordoalhas 9,5;
    fck do preenchimento = valor salvo na aba."""
    s = SECOES[normalizar_lp(lp)]
    fpi = FPI_95 if (n_95 and not n_127) else s.fpi_127
    return EntradaCortanteLP(s.nome, capa, 0, n_95, n_127, fpi, n_alv, s.fck_alv, q, vao)


def calcular(e: EntradaCortanteLP) -> Dict[str, Optional[float]]:
    """Todas as variáveis da aba (chaves de CELULAS). `lpreenc`/`v` = None sem q/vao (W7 dá #DIV/0! na planilha)."""
    s = SECOES[normalizar_lp(e.lp)]
    r: Dict[str, Optional[float]] = {}
    r["sbw_ext"] = m14 = s.sbw_ext
    r["sbw_int"] = m15 = s.sbw_int
    # concreto da laje
    r["fctm"] = d18 = 0.3 * (s.fck ** (2 / 3))                     # D18
    r["fctk_inf"] = d19 = 0.7 * d18                                 # D19
    r["fctd_mpa"] = d20 = d19 / 1.4                                 # D20
    r["fctd"] = d21 = d20 * 10                                      # D21 kgf/cm²
    # armadura e seção
    r["as_"] = d22 = (e.n_fio7 * AREA_FIO7) + (e.n_95 * AREA_95) + (e.n_127 * AREA_127)   # D22
    r["sbw1"] = d23 = m14 + m15                                     # D23
    r["d"] = d24 = (s.h + e.capa) - s.d_linha                       # D24
    r["k"] = h18 = 1.6 - (d24 / 100)                                # H18 (LP15: H19)
    r["rho1"] = d25 = d22 / (d23 * d24)                             # D25
    r["np"] = d26 = (0.8 * e.fpi) * (e.n_fio7 + e.n_95 + e.n_127)   # D26
    r["scp1"] = d27 = d26 / s.ac                                    # D27
    # alvéolos preenchidos
    r["ec_alv"] = h14 = 0.85 * 5600 * (e.fck_alv ** (1 / 2))        # H14
    r["ep"] = h15 = 0.85 * 5600 * (s.fck ** (1 / 2))                # H15
    r["ac2"] = h22 = s.ac + (e.n_alv * s.a_alv)                     # H22
    r["sbw2"] = h23 = m14 + m15 + (0.5 * e.n_alv * s.b_alv * (h14 / h15))   # H23
    r["rho2"] = h25 = d22 / (h23 * d24)                             # H25
    r["scp2"] = h27 = d26 / h22                                     # H27
    # sem preenchimento
    r["vc1"] = q7 = 0.25 * d21 * h18 * (1.2 + (40 * d25)) * d23 * d24   # Q7
    r["vp1"] = q8 = 0.15 * d27 * d23 * d24                          # Q8
    r["vrd1_peca"] = q9 = q7 + q8                                   # Q9
    r["vrd1"] = q10 = q9 / 1.25                                     # Q10
    r["vrk1"] = q11 = q10 / 1.4                                     # Q11
    # fábrica (preenchido antes da liberação)
    r["vc2"] = q16 = 0.25 * d21 * h18 * (1.2 + (40 * h25)) * h23 * d24  # Q16
    r["vp2"] = q17 = 0.15 * h27 * h23 * d24                         # Q17
    r["vrd1_a1_peca"] = q18 = q16 + q17                             # Q18
    r["vrd1_a1"] = q19 = q18 / 1.25                                 # Q19
    r["vrk1_a1"] = q19 / 1.4                                        # Q20
    # obra (preenchido após a liberação)
    r["vc2_obra"] = q25 = 0.25 * d21 * h18 * (1.2 + (40 * h25)) * h23 * d24   # Q25
    r["vp1_obra"] = q26 = 0.15 * d27 * d23 * d24                    # Q26
    r["vrd1_a2_peca"] = q27 = q25 + q26                             # Q27
    r["vrd1_a2"] = q28 = q27 / 1.25                                 # Q28
    r["vrk1_a2"] = q28 / 1.4                                        # Q29
    # comprimento a preencher (W5, W7)
    if e.q is None or e.vao is None or e.q * e.vao == 0:
        r["v"] = None if e.q is None or e.vao is None else (e.vao * e.q) / 2
        r["lpreenc"] = None
    else:
        r["v"] = w5 = (e.vao * e.q) / 2                             # W5
        r["lpreenc"] = ((e.vao / 2) - (((e.vao / 2) * q11) / w5)) + 0.15   # W7
    return r


def com_alveolos(e: EntradaCortanteLP, n_alv: int) -> EntradaCortanteLP:
    """Mesma entrada com outro nº de alvéolos concretados."""
    return replace(e, n_alv=n_alv)
