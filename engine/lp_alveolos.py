"""
Alvéolos preenchidos na laje LP (etapa JA3, 2026-12-07) — regras RA1–RA4 (docs/17-plano-lajes-alveolos-continuidade.md),
sobre o motor da cortante engine/lp_cortante_engine.py (réplica da planilha "LAJES DIMENSIONAMENTO A CORTANTE.xlsx").

Só entra quando a laje NÃO PASSA pela tabela (RA1 — a decisão continua sendo a da tabela de esforços, na capa real/JQ10):
  - percorre as configurações de cabos que a planilha testa (da menor para a maior — nunca outras: J4/RJ4) que passam no
    MOMENTO e no VÃO MÁXIMO (alvéolo não resolve esses dois);
  - para cada uma, procura o menor nº de alvéolos preenchidos NA FÁBRICA, de 2 até o nº de alvéolos da LP (RA2), com
    VRk1,a1 (Q20) ≥ V atuante (q·L/2 do motor);
  - comprimento a preencher em cada apoio = W7 da planilha: L/2 − (L/2)·VRk1/V + 0,15, com VRk1 SEM preenchimento (RA3,
    SJ12), no mínimo 0,15 m (SJ17: a NBR pode já passar sem preenchimento onde a tabela não passa).
A 1ª configuração que resolve vence (menos cabos). Nenhuma → None (continua NÃO PASSA; RA4).
Arquivo próprio: nada das vigas.
"""
from __future__ import annotations

from dataclasses import dataclass
from typing import Any, Optional

from lp_cortante_engine import SECOES, calcular as calcular_cortante, com_alveolos, entrada_padrao
from lp_engine import TABELAS, EntradaLP, cabos, mmax_vmax, normalizar_lp

TIPO_FABRICA = "Fábrica"          # RA2/RA5: preenchimento na fábrica (antes da liberação da protensão)
MIN_ALVEOLOS = 2                  # RA2: a partir de 2 alvéolos
COMPRIMENTO_MIN = 0.15            # m — o próprio "+ 0,15" da fórmula W7 (SJ17)


@dataclass
class SolucaoAlveolos:
    escolha: str                  # configuração de cabos da planilha ("10 x 12,7mm")
    n_cabos: int
    diametro: float
    n_alveolos: int               # alvéolos preenchidos (I11)
    n_alveolos_max: int           # alvéolos da LP (D12)
    comprimento: float            # m, em cada apoio (W7, mínimo 0,15)
    v: float                      # cortante atuante (kgf/m) = q·L/2
    vrk_sem: float                # VRk1 sem preenchimento (Q11)
    vrk_fabrica: float            # VRk1,a1 com os alvéolos (Q20)
    tipo: str = TIPO_FABRICA
    metodo: str = "planilha de cortante"   # JC3: ou a calculadora NBR (LP20/LP26,5 — lp_nbr.py)
    nbr: Any = None               # JC3: lp_nbr.VerificacaoNBR quando o método é a calculadora NBR

    @property
    def texto(self) -> str:
        if self.n_alveolos == 0:
            t = f"{self.escolha} pela {self.metodo}, sem preenchimento"
        else:
            t = (f"{self.escolha} + {self.n_alveolos} alvéolos preenchidos ({self.tipo.lower()}) "
                 f"em {self.comprimento:.2f} m em cada apoio".replace(".", ","))
        return t + self.texto_continuidade

    @property
    def texto_continuidade(self) -> str:
        """Continuidade da calculadora NBR (γM,A / γM,B), quando houver."""
        nbr = self.nbr
        if nbr is None or (nbr.gama_a <= 0 and nbr.gama_b <= 0):
            return ""
        return f" + continuidade γM,A {nbr.gama_a:g} / γM,B {nbr.gama_b:g}".replace(".", ",")


def resolver(lp: str, e: EntradaLP, det: dict) -> Optional[SolucaoAlveolos]:
    """det = resultado da LP no motor (lp_engine.calcular_lp) com a mesma entrada `e`."""
    lp = normalizar_lp(lp)
    t, sec = TABELAS[lp], SECOES[lp]
    for k in t.testadas:                                    # menor → maior (ordem da fórmula J)
        c = t.configs[k]
        m_max, _ = mmax_vmax(t, c, e)
        if det["msd"] > m_max:
            continue
        if lp != "LP15" and det["vao"] > t.vao_max:         # LP15: a planilha não confere o vão (SJ2)
            continue
        n, phi = cabos(c.texto)
        n95, n127 = (n, 0) if phi == 9.5 else (0, n)
        base = entrada_padrao(lp, e.capa, n95, n127, 0, q=det["q"], vao=det["vao"])
        vrk_sem = calcular_cortante(base)["vrk1"]
        for na in range(MIN_ALVEOLOS, sec.n_alveolos + 1):
            r = calcular_cortante(com_alveolos(base, na))
            if r["vrk1_a1"] >= det["vsd"]:
                return SolucaoAlveolos(c.texto, n, phi, na, sec.n_alveolos, max(r["lpreenc"], COMPRIMENTO_MIN),
                                       det["vsd"], vrk_sem, r["vrk1_a1"])
    return None
