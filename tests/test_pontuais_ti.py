"""M2 (2026-12-03) — cargas pontuais nas vigas T e I: EXTENSÃO nossa (as planilhas T/I não calculam pontuais).
Convenção da VP-L: ELU 1,3·G1 + 1,4·(G2 + Q); serviço G1 + G2 + ψ·Q; viga biapoiada; não entram na montagem.
Conferência contra fórmulas fechadas (carga no meio do vão: ΔM = P·L/4 no ponto 50 do diagrama, ΔV = P/2) e
garantia de que, sem pontuais, nada muda (os goldens T/I seguem idênticos — test_vpt.py / test_vpi.py)."""
import dataclasses
import os
import sys

import pytest

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
import vpi_engine as I   # noqa: E402
import vpt_engine as T   # noqa: E402

# (módulo, entrada padrão, célula Msd ELU, Vsd, M CQP, M montagem, ψ2 do uso padrão)
CASOS = {
    "T": (T, T.EntradaVPT(), "N123", "Q125", "N134", "C200"),
    "I": (I, I.EntradaVPI(), "N114", "Q116", "N127", "C193"),
}


def _com(mod, e, cargas):
    cls = mod.CargaPontualT if mod is T else mod.CargaPontualI
    lst = [cls(*c) for c in cargas] + [cls()] * (2 - len(cargas))
    return dataclasses.replace(e, pontuais=lst)


@pytest.mark.parametrize("tip", ["T", "I"])
def test_sem_pontuais_igual_ao_padrao(tip):
    mod, e, *_ = CASOS[tip]
    r0, r1 = mod.calcular(e), mod.calcular(_com(mod, e, []))
    assert {k: v for k, v in r0.items() if k != "checks"} == {k: v for k, v in r1.items() if k != "checks"}


@pytest.mark.parametrize("tip", ["T", "I"])
def test_carga_no_meio_do_vao(tip):
    mod, e, cMsd, cVsd, cCqp, cMont = CASOS[tip]
    L = e.vao
    g1, g2, q = 2.0, 1.0, 3.0
    r0 = mod.calcular(e)
    r = mod.calcular(_com(mod, e, [(L / 2, g1, g2, q)]))
    Pd = 1.3 * g1 + 1.4 * (g2 + q)
    psi2 = (T.PSI_T if mod is T else I.PSI_I)[e.uso][1]
    # os dois diagramas (distribuída simétrica e pontual central) têm o máximo no meio do vão (ponto 50)
    assert r[cMsd] - r0[cMsd] == pytest.approx(Pd * L / 4, rel=1e-9)
    assert r[cVsd] - r0[cVsd] == pytest.approx(Pd / 2, rel=1e-9)
    assert r[cCqp] - r0[cCqp] == pytest.approx((g1 + g2 + psi2 * q) * L / 4, rel=1e-9)
    assert r[cMont] == r0[cMont]                    # não entram na montagem
    assert r["PONT_RE"] == pytest.approx(Pd / 2) and r["PONT_RD"] == pytest.approx(Pd / 2)


@pytest.mark.parametrize("tip", ["T", "I"])
def test_carga_excentrica_reacoes_e_momento(tip):
    mod, e, cMsd, cVsd, *_ = CASOS[tip]
    L = e.vao
    a, P = L / 4, 5.0                               # só G2 → Pd = 1,4·P
    r0 = mod.calcular(e)
    r = mod.calcular(_com(mod, e, [(a, 0, P, 0)]))
    Pd = 1.4 * P
    assert r["PONT_RE"] == pytest.approx(Pd * (L - a) / L) and r["PONT_RD"] == pytest.approx(Pd * a / L)
    assert r[cMsd] > r0[cMsd]
    # o Msd com a pontual nunca passa da soma dos máximos (distribuída + Pd·a·(L−a)/L)
    assert r[cMsd] <= r0[cMsd] + Pd * a * (L - a) / L + 1e-9


@pytest.mark.parametrize("tip", ["T", "I"])
def test_engaste_pontuais_continuam_biapoiadas(tip):
    mod, e, cMsd, *_ = CASOS[tip]
    e = dataclasses.replace(e, eng_e=1, eng_d=1)
    L = e.vao
    r0 = mod.calcular(e)
    r = mod.calcular(_com(mod, e, [(L / 2, 0, 0, 2.0)]))
    assert r["PONT_RE"] == pytest.approx(1.4 * 2.0 / 2)
    assert r[cMsd] > r0[cMsd]
