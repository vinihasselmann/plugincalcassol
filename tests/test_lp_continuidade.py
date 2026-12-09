"""Continuidade simples da laje LP (JK1/JK2, engine/lp_continuidade.py): bloco N:V da planilha simples = golden do Excel
(tests/validar_excel_lp_continuidade.py, 40 casos × 48 células, 0 diferenças) e a busca do menor P1."""
import json
import os
import sys

import pytest

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
from lp_continuidade import P1_PASSO, SIGMA_BW, calcular, calcular_linha, resolver, verificar  # noqa: E402
from lp_engine import EntradaLP, TABELAS  # noqa: E402
from lp_otimizador import dimensionar_marca  # noqa: E402

GOLDEN = json.load(open(os.path.join(AQUI, "golden", "lp_continuidade_casos.json"), encoding="utf-8"))


@pytest.mark.parametrize("g", GOLDEN, ids=[g["nome"] for g in GOLDEN])
def test_igual_ao_excel(g):
    e = g["entrada"]
    r = calcular(EntradaLP(e["sc"], e["vao"], e["capa"]), e["p1"], e["fck_capa"])
    for k, xv in g["excel"].items():
        if xv is None:
            assert r[k] is None, k                     # #NUM! no Excel (SJ14)
        else:
            assert r[k] == pytest.approx(xv, rel=1e-12, abs=1e-12), k


def test_golden_tem_erros_e_p1():
    assert len(GOLDEN) == 40
    assert sum(1 for g in GOLDEN for v in g["excel"].values() if v is None) > 0
    assert set(SIGMA_BW) == set(TABELAS)


def test_exemplo_docs17():
    x = calcular_linha("LP26,5", EntradaLP(2000, 7.8, 5), 3000)
    assert round(x["N"]) == 10213 and round(x["P"]) == 17694
    assert round(x["Q"], 2) == 3.57 and round(x["R"], 2) == 0.71
    assert calcular_linha("LP15", EntradaLP(2000, 7.8, 5), 8000)["Q"] is None     # SJ14: #NUM! → não passa


def test_automatico_e_o_menor_p1():
    e = EntradaLP(800, 13.0, 5, tabela_capa=True)
    s = resolver("LP32", e)
    assert s is not None and s.automatico and s.p1 % P1_PASSO == 0
    assert verificar("LP32", e, s.p1 - P1_PASSO) is None                           # um passo abaixo não passa
    assert s.m <= s.m_max and s.v <= s.v_max and s.taxa_ca == pytest.approx(0.2 * s.as_neg)


def test_digitado_vale_o_digitado():
    e = EntradaLP(800, 13.0, 5, tabela_capa=True)
    assert resolver("LP32", e, 3000).p1 == 3000 and not resolver("LP32", e, 3000).automatico
    assert resolver("LP32", e, 500) is None            # pouco: momento ainda passa do Mmáx
    assert resolver("LP32", e, 0) is None


def test_cortante_nao_resolve():                       # SJ15: continuidade aumenta a cortante
    r = dimensionar_marca("LA01", "LP26.5", 2000, 7, [7.8])
    assert r.continuidade is None and r.alveolos is not None


def test_passa_sem_continuidade_nao_calcula():
    assert dimensionar_marca("LA02", "LP20", 1000, 5, [7.8]).continuidade is None
