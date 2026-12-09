"""
Telha W (terça W) — reação nas vigas de apoio + escolha do tipo pelo vão máximo. Fase W1 (docs/20-plano-J-W-persistencia.md).

Réplica célula a célula de referencias/REAÇÃO - TERÇAS W.xlsx (aba Planilha1). A planilha NÃO dimensiona a W (sem armadura):
calcula a carga por metro que as terças W passam para a viga de apoio, para 1 ou 2 lados, e traz a tabela de vão máximo.

  RW1  C6 = C5 · 1,25 / 3 (fixo, como na planilha); demais cargas editáveis (C7, C8:C11, C13).
  RW2  Tipo: o modelado fica se vão ≤ vão máximo; senão o mais leve que atende (W37 → W53 → W53E); nenhum → não passa.
       Peso da W (C5) = tabela do tipo (I23:I25), editável.
"""
from __future__ import annotations

from dataclasses import dataclass, replace
from typing import Optional

# G23:M25 — tipo → (peso kgf/m², vão máximo m). Ordem = do mais leve para o mais pesado (RW2).
TIPOS_W = {
    "W37": (160, 20),
    "W53": (195, 21),
    "W53E": (210, 25),
}


@dataclass
class EntradaW:
    vao: float = 22.5            # C3 m (vão da terça W)
    tipo: str = "W53E"           # informativo (tabela G23:M25)
    peso_w: Optional[float] = None   # C5 kgf/m² (None = tabela do tipo)
    telha_met: float = 0.015     # C7 kgf/m² (como está na planilha)
    iluminacao: float = 8        # C8 kgf/m²
    dutos: float = 20            # C9 kgf/m²
    sprinkler: float = 10        # C10 kgf/m²
    forro: float = 20            # C11 kgf/m²
    acidental: float = 25        # C13 kgf/m²


def peso(e: EntradaW) -> float:
    return TIPOS_W[e.tipo][0] if e.peso_w is None else e.peso_w


def calcular(e: EntradaW) -> dict:
    """Células da planilha (tf/m por metro de viga de apoio)."""
    C3, C5 = e.vao, peso(e)
    C6 = C5 * 1.25 / 3
    C16 = (e.telha_met + C6) * C3 / 2000
    C17 = (e.iluminacao + e.dutos + e.sprinkler + e.forro) * C3 / 2000
    C18 = e.acidental * C3 / 2000
    C20 = C16 + C17 + C18
    C23, C24, C25 = C16 * 2, C17 * 2, C18 * 2
    C27 = C23 + C24 + C25
    vao_max = TIPOS_W[e.tipo][1] if e.tipo in TIPOS_W else None
    return dict(C3=C3, C5=C5, C6=C6, C16=C16, C17=C17, C18=C18, C20=C20, C23=C23, C24=C24, C25=C25, C27=C27,
                vao_max=vao_max, passa=vao_max is not None and C3 <= vao_max)


@dataclass
class ResultadoW:
    passou: bool
    tipo_original: str
    tipo: Optional[str]
    entrada: EntradaW
    calc: dict
    mensagem: str = ""


def dimensionar(e: EntradaW) -> ResultadoW:
    """RW2: mantém o tipo se atende; senão o mais leve que atende. O peso digitado (peso_w) só vale para o tipo original."""
    if e.tipo in TIPOS_W and e.vao <= TIPOS_W[e.tipo][1]:
        return ResultadoW(True, e.tipo, e.tipo, e, calcular(e))
    for t, (_, vmax) in TIPOS_W.items():
        if e.vao <= vmax:
            e2 = replace(e, tipo=t, peso_w=None)
            return ResultadoW(True, e.tipo, t, e2, calcular(e2),
                              f"vão {e.vao:g} m > máximo do {e.tipo} ({TIPOS_W[e.tipo][1]:g} m) → trocar para {t}"
                              if e.tipo in TIPOS_W else f"tipo {e.tipo!r} desconhecido → {t}")
    vmax_todos = max(v for _, v in TIPOS_W.values())
    return ResultadoW(False, e.tipo, None, e, calcular(e) if e.tipo in TIPOS_W else {},
                      f"vão {e.vao:g} m maior que o de todas as telhas W (máx. {vmax_todos:g} m)")
