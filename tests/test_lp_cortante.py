"""Motor da cortante LP com alvéolos preenchidos (etapa JA2) — golden do Excel (tests/golden/lp_cortante_casos.json,
40 casos × 6 abas recalculados no Excel 16 por tests/validar_excel_lp_cortante.py) + regras da planilha
(docs/02-planilha-LP-cortante.md) + padrões da JQ12 + caso LA01."""
import json
import os
import re
import sys

import pytest

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
from lp_cortante_engine import (CELULAS, FPI_95, SECOES, EntradaCortanteLP, calcular, celulas,  # noqa: E402
                                com_alveolos, entrada_padrao, normalizar_lp)

GOLDEN = json.load(open(os.path.join(AQUI, "golden", "lp_cortante_casos.json"), encoding="utf-8"))
PARES = [(c, lp) for c in GOLDEN for lp in c["entradas"]]


@pytest.mark.parametrize("caso,lp", PARES, ids=[f"{c['nome']}-{lp}" for c, lp in PARES])
def test_igual_ao_excel(caso, lp):
    r = calcular(EntradaCortanteLP(**caso["entradas"][lp]))
    for var, xv in caso["excel"][lp].items():
        if xv is None or isinstance(xv, str):
            assert r[var] is None, var
        else:
            # bit a bit, exceto 1 ULP em fctm com fck 45 (pow do Excel ≠ pow do C; 1,7e-16)
            assert r[var] == pytest.approx(xv, rel=1e-15, abs=0), var


def test_golden_cobre_as_6_abas_e_todos_os_alveolos():
    assert len(GOLDEN) == 40
    for lp, s in SECOES.items():
        nalv = {c["entradas"][lp]["n_alv"] for c in GOLDEN}
        assert nalv >= set(range(0, s.n_alveolos + 1)), lp
        assert {c["entradas"][lp]["capa"] for c in GOLDEN} >= {0, 5, 7, 10}, lp


def test_sem_alveolos_fabrica_e_obra_iguais_a_sem_preenchimento():
    for lp in SECOES:
        r = calcular(entrada_padrao(lp, 5, n_127=8))
        assert r["vrk1_a1"] == r["vrk1_a2"] == r["vrk1"], lp


def test_alveolos_aumentam_a_cortante_e_fabrica_supera_obra():
    for lp, s in SECOES.items():
        e = entrada_padrao(lp, 5, n_127=8)
        ant = calcular(e)["vrk1"]
        for n in range(1, s.n_alveolos + 1):
            r = calcular(com_alveolos(e, n))
            assert r["vrk1_a1"] > ant and r["vrk1_a1"] > r["vrk1_a2"] > r["vrk1"], (lp, n)
            ant = r["vrk1_a1"]


def test_la01_passa_com_2_alveolos_na_fabrica():
    # LP26,5 10×12,7, capa 7, vão 7,90, q = 370 + 2000 + 8·25 = 2570 → V = 10 151,5 kgf/m (docs/17 §1)
    e = entrada_padrao("LP26.5", 7, n_127=10, q=2570, vao=7.9)
    r0 = calcular(e)
    assert r0["v"] == pytest.approx(10151.5)
    assert r0["vrk1"] < r0["v"]                                   # não passa sem preenchimento
    r2 = calcular(com_alveolos(e, 2))
    assert r2["vrk1_a1"] > r2["vrk1_a2"] >= r2["v"]               # fábrica (RA2) passa; obra também
    assert round(r2["vrk1"]) == 8658 and round(r2["vrk1_a1"]) == 11674 and round(r2["vrk1_a2"]) == 10910
    assert r2["lpreenc"] == pytest.approx(0.7313, abs=1e-4)       # 3,95·(1 − 8658/10151,5) + 0,15 — VRk1 SEM preenchimento (SJ12)


def test_padroes_jq12():
    assert entrada_padrao("LP20", 5, n_127=7).fpi == 10640
    assert entrada_padrao("LP32", 5, n_127=9).fpi == 11400
    assert entrada_padrao("LP20", 5, n_95=7).fpi == FPI_95 == 6327         # só 9,5 → 6 327
    assert entrada_padrao("LP15", 5, n_95=9).fpi == 6327
    assert [entrada_padrao(lp, 5).fck_alv for lp in SECOES] == [40, 30, 40, 40, 40, 30]


def test_lpreenc_sem_carga_e_none():
    r = calcular(entrada_padrao("LP20", 5, n_127=7))
    assert r["v"] is None and r["lpreenc"] is None


def test_lp15_tem_bloco_h_deslocado():
    c = celulas("LP15")
    assert (c["k"], c["ac2"], c["sbw2"], c["rho2"], c["scp2"]) == ("H19", "H23", "H24", "H26", "H28")
    assert celulas("LP20") == CELULAS


def test_normalizar_lp():
    assert normalizar_lp("lp26.5") == "LP26,5"
    with pytest.raises(KeyError):
        normalizar_lp("LP60")


def test_motor_nao_importa_vigas_nem_lp_engine():
    src = open(os.path.join(AQUI, "..", "engine", "lp_cortante_engine.py"), encoding="utf-8").read()
    assert not re.search(r"^\s*(from|import)\s+(vp\w*|lp_engine|lp_otimizador|sem_protensao)", src, re.M)
