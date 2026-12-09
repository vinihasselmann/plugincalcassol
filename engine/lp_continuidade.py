"""
Continuidade simples da laje LP (etapa JK1, 2026-12-08) — réplica do bloco N:V da `Plan1` da planilha simples
`referencias/LAJE 01 - LP26,5 SC2000 LMÁX=07,80M.xlsx` (docs/17 §4), para TODAS as LP (JQ11).

Entradas da planilha: P1 = momento negativo no apoio ("1 CONTINUIDADE", kgf·m/m), L6 = fck da capa (MPa), mais as da J2
(L3 SC, L4 vão, L5 capa). Uma linha por LP (3 = LP15 … 8 = LP50):
  N = IFERROR((C+E)·G/2 + (0,5·D·G² + P1)/G, 0)        cortante máxima com continuidade (kgf/m) — aumenta
  O = N/F                                             posição do momento máximo (m)
  P = N·O − 0,5·F·O² − P1                             momento positivo máximo (kgf·m/m) — diminui
  T = B + capa − 3                                    d (cm)
  U = Σbw da LP / 1,25                                (cm/m, constante por linha)
  V = 1,25·T·(1 − √(1 − 1,4·P1·100/(0,425·fcd·U·T²))), fcd = 10·L6/1,4    linha neutra (cm)
  Q = 0,68·fcd·U·V/(10·500/1,15)                      As⁻ (cm²/m)
  R = IFERROR(Q·0,8·(G/4)/G, 0)                       taxa (kg/m²) → TAXA-CA
SJ14: momento acima da capacidade da capa → raiz de número negativo (#NUM!) em V/Q e a planilha mostra taxa 0 sem aviso —
aqui V/Q/R ficam None (erro) e a continuidade NÃO PASSA.

Decisão do plugin (JK2, não está na planilha, que só pinta de vermelho N > Vmáx e P > Mmáx): com P1, uma configuração de cabos
da planilha (as testadas pela fórmula J, menor → maior — nunca outras, J4) passa se P ≤ Mmáx, N ≤ Vmáx (tabela na capa real,
JQ10), vão ≤ vão máximo (não na LP15 — a planilha não confere, SJ2) e As⁻ calculável (SJ14).
Automático (como o γM da calculadora NBR, pedido do usuário 2026-12-08): o MENOR P1 (passos de 100 kgf·m/m) que passa;
P1 no laço de fora, então a 1ª solução é a de menor continuidade e, nela, a de menos cabos. Digitado → vale o digitado.
Arquivo próprio: nada das vigas; a réplica J3:J8 (lp_engine.py) não muda.
"""
from __future__ import annotations

from dataclasses import dataclass
from typing import Optional

from lp_engine import TABELAS, EntradaLP, cabos, mmax_vmax, normalizar_lp

FCK_CAPA_PADRAO = 40.0           # L6 da planilha
P1_PASSO = 100.0                 # kgf·m/m — busca automática
P1_MAX = 100_000.0               # teto da busca (antes disso a raiz de V fica negativa — SJ14)

# U{linha} = (Σ bw)/1,25 — expressões EXATAS da planilha (mesma ordem de operações)
SIGMA_BW = {
    "LP15": (2 * 3 + 24.4) / 1.25,
    "LP20": (2 * 5.4 + 5 * 3.4) / 1.25,
    "LP26,5": (2 * 6.3 + 4 * 3.9) / 1.25,
    "LP32": (2 * 6.15 + 3 * 5.4) / 1.25,
    "LP40": (2 * 7.9 + 3 * 5) / 1.25,
    "LP50": (2 * 10.2 + 3 * 6.8) / 1.25,
}


def calcular_linha(lp: str, e: EntradaLP, p1: float, fck_capa: float = FCK_CAPA_PADRAO) -> dict:
    """N:V da linha da LP. Erros do Excel (#NUM!, #DIV/0!) → None; os IFERROR da planilha → 0."""
    t = TABELAS[normalizar_lp(lp)]
    b = float(t.nome[2:].replace(",", "."))      # B{linha}
    c = t.pp                                     # C
    d = e.sc                                     # D = $L$3
    ee = ((e.capa + 1) / 100) * 2500             # E
    f = c + d + ee                               # F
    g = e.vao                                    # G
    try:
        n = (c + ee) * g / 2 + (0.5 * d * g ** 2 + p1) / g
    except ZeroDivisionError:
        n = 0.0                                  # IFERROR(…, 0)
    try:
        o = n / f
        p = n * o - 0.5 * f * o ** 2 - p1
    except ZeroDivisionError:
        o = p = None
    tt = b + e.capa - 3                          # T
    u = SIGMA_BW[t.nome]                         # U
    fcd = 10 * fck_capa / 1.4
    try:
        raiz = 1 - (1.4 * p1 * 100) / (0.425 * fcd * u * tt ** 2)
        v = None if raiz < 0 else 1.25 * tt * (1 - raiz ** 0.5)     # #NUM! (SJ14)
    except ZeroDivisionError:
        v = None
    q = None if v is None else 0.68 * fcd * u * v / (10 * 500 / 1.15)
    try:
        r = 0.0 if q is None else q * 0.8 * (g / 4) / g              # IFERROR(…, 0)
    except ZeroDivisionError:
        r = 0.0
    return {"N": n, "O": o, "P": p, "Q": q, "R": r, "T": tt, "U": u, "V": v}


def calcular(e: EntradaLP, p1: float, fck_capa: float = FCK_CAPA_PADRAO) -> dict:
    """Todas as linhas (3–8): chaves 'N3'…'V8', como a planilha."""
    out = {}
    for nome, t in TABELAS.items():
        for k, v in calcular_linha(nome, e, p1, fck_capa).items():
            out[f"{k}{t.linha}"] = v
    return out


@dataclass
class SolucaoContinuidade:
    escolha: str                 # configuração da planilha ("10 x 12,7mm")
    n_cabos: int
    diametro: float
    p1: float                    # momento negativo no apoio (kgf·m/m)
    automatico: bool             # True = menor P1 que passa (busca); False = digitado
    v: float                     # N — cortante com continuidade (kgf/m)
    m: float                     # P — momento positivo com continuidade (kgf·m/m)
    m_max: float
    v_max: float
    as_neg: float                # Q — cm²/m
    taxa_ca: float               # R — kg/m² (TAXA-CA)
    fck_capa: float

    @property
    def texto(self) -> str:
        return (f"{self.escolha} + continuidade P1 = {self.p1:.0f} kgf·m/m (As⁻ {self.as_neg:.2f} cm²/m, "
                f"TAXA-CA {self.taxa_ca:.2f} kg/m²)").replace(".", ",")


def verificar(lp: str, e: EntradaLP, p1: float, fck_capa: float = FCK_CAPA_PADRAO,
              automatico: bool = False) -> Optional[SolucaoContinuidade]:
    """1ª configuração testada (menor → maior) que passa com este P1; None se nenhuma."""
    lp = normalizar_lp(lp)
    t = TABELAS[lp]
    x = calcular_linha(lp, e, p1, fck_capa)
    if x["P"] is None or x["Q"] is None:                 # SJ14 / vão 0
        return None
    if lp != "LP15" and e.vao > t.vao_max:
        return None
    for k in t.testadas:
        c = t.configs[k]
        m_max, v_max = mmax_vmax(t, c, e)
        if x["P"] <= m_max and x["N"] <= v_max:
            n, phi = cabos(c.texto)
            return SolucaoContinuidade(c.texto, n, phi, p1, automatico, x["N"], x["P"], m_max, v_max, x["Q"], x["R"],
                                       fck_capa)
    return None


def resolver(lp: str, e: EntradaLP, p1: Optional[float] = None,
             fck_capa: Optional[float] = None) -> Optional[SolucaoContinuidade]:
    """p1 = None → automático (menor P1 que passa, de P1_PASSO em P1_PASSO); senão só o P1 digitado (> 0)."""
    fck = FCK_CAPA_PADRAO if fck_capa is None else fck_capa
    if p1 is not None:
        return verificar(lp, e, p1, fck) if p1 > 0 else None
    k = 1
    while k * P1_PASSO <= P1_MAX:
        p = k * P1_PASSO
        x = calcular_linha(lp, e, p, fck)
        if x["V"] is None:                       # passou da capacidade da capa: P1 maior também não calcula (SJ14)
            return None
        s = verificar(lp, e, p, fck, automatico=True)
        if s is not None:
            return s
        k += 1
    return None


if __name__ == "__main__":
    e = EntradaLP(2000, 7.8, 5)
    for p1 in (0, 3000, 8000):
        x = calcular_linha("LP26,5", e, p1)
        print(p1, {k: (round(v, 4) if isinstance(v, float) else v) for k, v in x.items()})
