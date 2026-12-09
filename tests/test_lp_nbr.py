"""Etapa JC2: motor da calculadora NBR (engine/lp_nbr_engine.py) = planilhas PREENCHIM+CONT recalculadas no Excel.

Golden tests/golden/lp_nbr_casos.json (tests/validar_excel_lp_nbr.py --gravar-golden): 40 casos por LP (LP26,5 e LP20),
incluindo o caso real da LA01 com SC 2500 (planilha do Marcelo, referencias/teste/), 268 células cada.
"""
import json
import math
import os
import sys

import pytest

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
import lp_nbr_engine as m  # noqa: E402
from lp_nbr import FATOR_DECISAO, verificar  # noqa: E402
from lp_otimizador import dimensionar_marca  # noqa: E402

with open(os.path.join(AQUI, "golden", "lp_nbr_casos.json"), encoding="utf-8") as f:
    GOLDEN = json.load(f)


@pytest.mark.parametrize("caso", GOLDEN, ids=[f"{g['lp']}-{g['caso']}" for g in GOLDEN])
def test_motor_igual_ao_excel(caso):
    c = m.calcular_celulas(caso["lp"], caso["entrada"])
    for k, esperado in caso["saida"].items():
        v = c[k]
        if esperado == "#ERRO":
            assert isinstance(v, float) and math.isnan(v), k
        elif isinstance(esperado, str):
            assert v == esperado, k
        else:
            assert v == pytest.approx(esperado, rel=1e-12, abs=1e-12), k


def test_caso_marcelo_LA01_SC2500():
    """Planilha do Marcelo: LP26,5 10 × 12,7, L 7,80, capa 80 mm, q 20 + g3 5 kN/m², 2 alvéolos, sem continuidade."""
    g = next(g for g in GOLDEN if g["caso"].startswith("Marcelo LA01"))
    c = m.calcular_celulas("LP26,5", g["entrada"])
    assert c["C!D93"] == pytest.approx(21.447535802838154)          # cortante sem preenchimento
    assert c["C!D94"] == pytest.approx(30.965592171451323)          # com 2 alvéolos
    assert c["C!D32"] == pytest.approx(27.83017376574645)           # MRd
    assert c["C!D33"] == pytest.approx(27.947088712012963)          # fissuração
    assert c["C!E34"] == "Solução não atende"                         # SJ7: a planilha decide SEM o preenchimento


def test_so_LP20_e_LP26_5():
    with pytest.raises(KeyError):
        m.calcular_celulas("LP32")


# --- JC3: decisão do plugin e procura (engine/lp_nbr.py) ---

def test_LA01_SC2500_passa_com_2_alveolos_pela_calculadora():
    """Pedido do usuário (2026-12-08): a LA01 com SC 2500 passa como na planilha do Marcelo (2 alvéolos)."""
    r = dimensionar_marca("LA01", "LP26,5", 2500, 7, [7.9])
    assert not r.passou                                               # a tabela continua reprovando (momento e cortante)
    a = r.alveolos
    assert (a.escolha, a.n_alveolos, a.metodo) == ("10 x 12,7mm", 2, "calculadora NBR 14861 (PREENCHIM+CONT)")
    assert a.nbr.passou and a.nbr.critica >= FATOR_DECISAO * a.nbr.solicitante
    assert a.nbr.solicitante == pytest.approx(25.0)                  # 2500 kgf/m² → 25 kN/m² (q 23 + g3 2)


def test_decisao_usa_cortante_com_preenchimento_e_nao_a_caixa_E34():
    v = verificar("LP26,5", "10 x 12,7mm", 7.8, 8, 2500, 2, g3=500, fck_capa=35)   # entradas do Marcelo
    assert v.critica == pytest.approx(27.83017376574645)              # MIN(D94, D32, D33) — D32 governa
    assert v.passou
    v0 = verificar("LP26,5", "10 x 12,7mm", 7.8, 8, 2500, 0, g3=500, fck_capa=35)  # sem alvéolos: D93 = 21,4 < 24,5
    assert not v0.passou and v0.critica == pytest.approx(21.447535802838154)


def test_menos_alveolos_e_menor_configuracao_primeiro():
    r = dimensionar_marca("LA01", "LP26,5", 2000, 7, [7.9])
    a = r.alveolos
    assert a.escolha == "8 x 12,7mm" and a.n_alveolos == 2         # configuração menor da planilha já resolve
    assert not verificar("LP26,5", "8 x 12,7mm", 7.9, 7, 2000, 0).passou


def test_continuidade_ajuda_no_momento():
    sem = verificar("LP26,5", "10 x 12,7mm", 7.9, 7, 3500, 3)
    com = verificar("LP26,5", "10 x 12,7mm", 7.9, 7, 3500, 3, 0.5, 0.5)
    assert not sem.passou and com.passou and com.mrd > sem.mrd
    assert com.as_neg_a > 0 and com.as_neg_b > 0 and sem.as_neg_a == 0


def test_g3_e_fck_capa_informados_pelo_usuario_chegam_na_calculadora():
    """Usuário 2026-12-08: padrões g3 = 200 kgf/m² e fck capa = 40 MPa; se o usuário mudar, vale o valor informado."""
    pad = dimensionar_marca("LA01", "LP26,5", 2500, 8, [7.8]).alveolos.nbr
    assert pad.g3 == pytest.approx(2.0) and pad.q == pytest.approx(23.0)
    r = dimensionar_marca("LA01", "LP26,5", 2500, 8, [7.8], g3=500, fck_capa=35)
    a = r.alveolos
    assert (a.escolha, a.n_alveolos) == ("10 x 12,7mm", 2)        # = planilha do Marcelo
    assert a.nbr.g3 == pytest.approx(5.0) and a.nbr.q == pytest.approx(20.0)
    assert a.nbr.critica == pytest.approx(27.83017376574645)


def test_continuidade_automatica_acha_o_menor_gama():
    """Usuário 2026-12-08: o plugin acha o menor γM (= nos dois apoios) que passa; γM = 0 primeiro."""
    from lp_nbr import GAMAS_AUTO
    a = dimensionar_marca("LA01", "LP26,5", 2500, 7, [7.9], auto_continuidade=True).alveolos
    assert (a.escolha, a.n_alveolos, a.nbr.gama_a) == ("10 x 12,7mm", 2, 0.0)      # sem continuidade = Marcelo
    a = dimensionar_marca("LA01", "LP26,5", 3000, 7, [7.9], auto_continuidade=True).alveolos
    g = a.nbr.gama_a
    assert g > 0 and a.nbr.gama_b == g and a.nbr.passou and "continuidade" in a.texto
    menores = [x for x in GAMAS_AUTO if x < g]                                  # nenhum γ menor resolve
    assert all(dimensionar_marca("LA01", "LP26,5", 3000, 7, [7.9], x, x).alveolos is None for x in menores)
    assert dimensionar_marca("LA30", "LP26,5", 5000, 7, [7.9], auto_continuidade=True).alveolos is None
