"""
Verificação pela calculadora NBR 14861 (PREENCHIM+CONT) e solução com alvéolos preenchidos / continuidade — etapa JC3
(docs/17 §2), sobre o motor engine/lp_nbr_engine.py (réplica célula a célula da planilha). Só LP20 e LP26,5 (RC1).

Entra quando a laje NÃO PASSA pela tabela (motor J2), no lugar da planilha de cortante (lp_alveolos) para essas duas LP
— decisão do usuário 2026-12-08: a LA01 com SC 2500 passa na planilha do Marcelo (referencias/teste/) com 2 alvéolos.
  - entradas da calculadora: L (C!D23) = vão de cálculo; capa (C!D73, mm); q (C!D28) e g3 (C!D29) em kN/m²
    = (SC − g3) e g3 em kgf/m² ÷ 100 (2500 kgf/m² → 25 kN/m², como o Marcelo); γM,A/γM,B (C!D26/C!D27, continuidade);
    cabos da configuração (C!D37 9,5 / C!D40 12,7); nº de alvéolos preenchidos (C!D74). Demais = valores da planilha;
  - DECISÃO (difere da caixa E34 da planilha — SJ7): sobrecarga crítica = MIN(cortante COM preenchimento D94 se houver
    alvéolos, senão D93; MRd D32; fissuração D33) ≥ 0,98·(q + g3), e as verificações da planilha OK: fendilhamento E97,
    tração no topo E103, contraflechas E142–E144, flecha final E147 (vibração E149–E151 = só aviso);
  - procura: configurações da planilha da menor para a maior (processo fabril — nunca outras); em cada uma, sem alvéolos
    (só continuidade/NBR) e depois 2, 3, … até o nº de alvéolos da LP (RA2). A 1ª que passa vence;
  - comprimento a preencher em cada apoio: fórmula W7 da planilha de cortante (RA3), mínimo 0,15 m.
Arquivo próprio: nada das vigas.
"""
from __future__ import annotations

import math
from dataclasses import dataclass, field
from typing import List, Optional

import lp_nbr_engine as nbr
from lp_alveolos import COMPRIMENTO_MIN, MIN_ALVEOLOS, SolucaoAlveolos
from lp_cortante_engine import SECOES as SECOES_CORTANTE
from lp_cortante_engine import calcular as calcular_cortante, com_alveolos, entrada_padrao
from lp_engine import TABELAS, EntradaLP, cabos, normalizar_lp

SECOES = nbr.SECOES                     # ("LP20", "LP26,5")
KGF_KN = 0.01                           # kgf/m² → kN/m² (2500 → 25, planilha do Marcelo)
G3_PADRAO = 200.0                       # kgf/m² — sobrecarga permanente (revestimento), RC2; q = SC − g3
FATOR_DECISAO = 0.98                    # E34: crítica ≥ 0,98·(q + g3)
METODO = "calculadora NBR 14861 (PREENCHIM+CONT)"
# Continuidade automática (usuário 2026-12-08): o plugin procura o MENOR engaste que passa (γM,A = γM,B), de 0 a 0,80 em passos
# de 0,05 (planilha: engaste parcial < 0,85); o usuário pode editar e então vale o valor digitado.
GAMA_PASSO = 0.05
GAMA_MAX = 0.80
GAMAS_AUTO = tuple(round(GAMA_PASSO * i, 2) for i in range(int(round(GAMA_MAX / GAMA_PASSO)) + 1))
VERIFICACOES = (("C!E97", "fendilhamento"), ("C!E103", "tração no topo (ato da protensão)"),
                ("C!E142", "contraflecha inicial"), ("C!E143", "contraflecha 30 dias"),
                ("C!E144", "contraflecha 15 dias"), ("C!E147", "flecha final"))


@dataclass
class VerificacaoNBR:
    lp: str
    escolha: str
    n_alveolos: int
    gama_a: float
    gama_b: float
    q: float                            # kN/m² (C!D28)
    g3: float                           # kN/m² (C!D29)
    vrd_sem: float                      # C!D93 — sobrecarga crítica, cortante sem preenchimento
    vrd_com: Optional[float]            # C!D94 — com os alvéolos (None sem alvéolos)
    mrd: float                          # C!D32
    mr: float                           # C!D33 (fissuração)
    critica: float                      # MIN(cortante usada, MRd, Mr)
    as_neg_a: float                     # C!F14 (mm²/m) — armadura negativa da continuidade
    as_neg_b: float                     # C!F18
    passou: bool
    falhas: List[str] = field(default_factory=list)
    avisos: List[str] = field(default_factory=list)

    @property
    def solicitante(self) -> float:
        return self.q + self.g3


def _num(x) -> float:
    return x if isinstance(x, (int, float)) else float("nan")


def verificar(lp: str, escolha: str, vao: float, capa: float, sc: float, n_alveolos: int,
              gama_a: float = 0.0, gama_b: float = 0.0, g3: float = G3_PADRAO,
              fck_capa: Optional[float] = None) -> VerificacaoNBR:
    """vao (m), capa (cm), sc e g3 (kgf/m²); fck_capa (MPa, C!D57) — None = valor da planilha (40)."""
    lp = normalizar_lp(lp)
    n, phi = cabos(escolha)
    n95, n127 = (n, 0) if phi == 9.5 else (0, n)
    q_kn, g3_kn = (sc - g3) * KGF_KN, g3 * KGF_KN
    c = nbr.calcular_celulas(lp, {"C!D23": vao, "C!D73": capa * 10, "C!D28": q_kn, "C!D29": g3_kn,
                                  "C!D26": gama_a, "C!D27": gama_b, "C!D37": n95, "C!D40": n127, "C!D74": n_alveolos,
                                  **({} if fck_capa is None else {"C!D57": fck_capa})})
    vrd_sem = _num(c["C!D93"])
    vrd_com = _num(c["C!D94"]) if n_alveolos > 0 else None
    parcelas = (vrd_com if vrd_com is not None else vrd_sem, _num(c["C!D32"]), _num(c["C!D33"]))
    crit = float("nan") if any(math.isnan(x) for x in parcelas) else min(parcelas)      # erro em qualquer uma → erro
    falhas = []
    if not crit >= FATOR_DECISAO * (q_kn + g3_kn):                    # NaN (erro na planilha) também falha
        falhas.append(f"sobrecarga crítica {crit:.2f} < {FATOR_DECISAO:g}·{q_kn + g3_kn:.2f} kN/m²")
    for k, nome in VERIFICACOES:
        if c[k] != "OK":
            falhas.append(f"{nome}: {c[k]}")
    avisos = [c[k] for k in ("C!E149", "C!E150", "C!E151") if isinstance(c[k], str) and not c[k].startswith("Sem")]
    return VerificacaoNBR(lp, escolha, n_alveolos, gama_a, gama_b, q_kn, g3_kn, vrd_sem, vrd_com, _num(c["C!D32"]),
                          _num(c["C!D33"]), crit, _num(c["C!F14"]), _num(c["C!F18"]), not falhas, falhas, avisos)


def resolver(lp: str, e: EntradaLP, det: dict, gama_a: float = 0.0, gama_b: float = 0.0,
             g3: float = G3_PADRAO, fck_capa: Optional[float] = None,
             auto_continuidade: bool = False) -> Optional[SolucaoAlveolos]:
    """g3 (kgf/m²) e fck_capa (MPa; None = 40 da planilha) — padrões editáveis por marca (usuário 2026-12-08).
    det = resultado da LP no motor J2 com a mesma entrada `e`. Devolve a 1ª configuração (menor → maior) / nº de alvéolos
    (0, 2, …) que passa com gama_a/gama_b.
    auto_continuidade (usuário 2026-12-08: "encontrar o valor mínimo de continuidade pra passar"): ignora gama_a/gama_b; para
    cada γM de GAMAS_AUTO (= nos dois apoios, do menor para o maior) faz a busca acima — γM = 0 primeiro, então sem continuidade
    o resultado é o mesmo de antes (LA01 SC 2500 = planilha do Marcelo)."""
    lp = normalizar_lp(lp)
    if lp not in SECOES:
        return None
    t, sec = TABELAS[lp], SECOES_CORTANTE[lp]
    gamas = [(g, g) for g in GAMAS_AUTO] if auto_continuidade else [(gama_a, gama_b)]
    for ga, gb in gamas:
        for k in t.testadas:                                             # menor → maior
            cfg = t.configs[k]
            n, phi = cabos(cfg.texto)
            for na in [0] + list(range(MIN_ALVEOLOS, sec.n_alveolos + 1)):
                ver = verificar(lp, cfg.texto, e.vao, e.capa, e.sc, na, ga, gb, g3, fck_capa)
                if not ver.passou:
                    continue
                n95, n127 = (n, 0) if phi == 9.5 else (0, n)
                base = entrada_padrao(lp, e.capa, n95, n127, 0, q=det["q"], vao=det["vao"])
                rc = calcular_cortante(base)
                if na == 0:
                    comp, vrk = 0.0, rc["vrk1"]
                else:
                    ra = calcular_cortante(com_alveolos(base, na))
                    comp, vrk = max(ra["lpreenc"], COMPRIMENTO_MIN), ra["vrk1_a1"]
                return SolucaoAlveolos(cfg.texto, n, phi, na, sec.n_alveolos, comp, det["vsd"], rc["vrk1"], vrk,
                                       metodo=METODO, nbr=ver)
    return None
