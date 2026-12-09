"""Alvéolos preenchidos na laje LP (etapa JA3) — regras RA1–RA4 (docs/17), sobre o motor da cortante (JA2)."""
import os
import sys

import pytest

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
from lp_alveolos import COMPRIMENTO_MIN, MIN_ALVEOLOS, TIPO_FABRICA, resolver  # noqa: E402
from lp_cortante_engine import SECOES, calcular as calcular_cortante, com_alveolos, entrada_padrao  # noqa: E402
from lp_engine import TABELAS, EntradaLP, calcular, mmax_vmax  # noqa: E402
from lp_otimizador import AVISO_CONTINUIDADE, dimensionar_marca  # noqa: E402


def test_la01_resolve_com_2_alveolos_na_fabrica():
    # planilha de cortante (lp_alveolos) — na LP26,5 o otimizador usa a calculadora NBR (JC3); aqui a função direta
    e = EntradaLP(2000, 7.8, 7, tabela_capa=True)
    det = calcular(e)["lps"]["LP26,5"]
    r = dimensionar_marca("LA01", "LP26.5", 2000, 7, [7.8])
    assert not r.passou and r.sugestao_lp == "LP32"            # RA1: a decisão continua a da tabela; a sugestão de LP fica
    a = resolver("LP26,5", e, det)
    assert (a.escolha, a.n_cabos, a.diametro, a.n_alveolos, a.n_alveolos_max, a.tipo) == ("10 x 12,7mm", 10, 12.7, 2, 5, TIPO_FABRICA)
    assert a.v == pytest.approx(10023.0) and a.vrk_sem < a.v <= a.vrk_fabrica
    # W7 = L/2 − (L/2)·VRk1/V + 0,15 (VRk1 SEM preenchimento — SJ12)
    assert a.comprimento == pytest.approx(3.9 - 3.9 * a.vrk_sem / a.v + 0.15)
    assert a.texto == "10 x 12,7mm + 2 alvéolos preenchidos (fábrica) em 0,68 m em cada apoio"
    r40 = dimensionar_marca("X", "LP40", 2000, 5, [10.0])                    # cortante: a continuidade (JK) não resolve
    assert r40.continuidade is None and AVISO_CONTINUIDADE in r40.avisos and r40.alveolos is not None


def test_passa_sem_alveolos_nao_calcula():
    assert dimensionar_marca("LA02", "LP20", 1000, 5, [7.8]).alveolos is None


@pytest.mark.parametrize("modelo,sc,capa,vao", [
    ("LP20", 50, 5, 12.5),        # vão máximo
    ("LP50", 1000, 5, 16.0),      # momento
    ("LP32", 3000, 5, 9.0),       # momento e cortante
])
def test_momento_ou_vao_alveolo_nao_resolve(modelo, sc, capa, vao):
    assert dimensionar_marca("X", modelo, sc, capa, [vao]).alveolos is None


def test_menor_configuracao_que_resolve_vence():
    # LP40 SC 2000 vão 10: a tabela reprova por cortante com 14×12,7; com alvéolos, 11×12,7 já basta (passa no momento)
    r = dimensionar_marca("X", "LP40", 2000, 5, [10.0])
    assert r.alveolos.escolha == "11 x 12,7mm"
    e = EntradaLP(2000, 10.0, 5, tabela_capa=True)
    assert r.msd <= mmax_vmax(TABELAS["LP40"], TABELAS["LP40"].configs[2], e)[0]


def test_varredura_regras_ra2_ra3_ra4():
    vistos = 0
    for lp in TABELAS:
        for sc in (500, 1000, 1500, 2000, 3000, 4000):
            for capa in (5, 7):
                for vao in (4.0, 6.0, 7.8, 9.0, 11.0):
                    e = EntradaLP(sc, vao, capa, tabela_capa=True)
                    det = calcular(e)["lps"][lp]
                    if det["passou"]:
                        continue
                    a = resolver(lp, e, det)
                    if a is None:
                        # RA4: nenhuma configuração com momento/vão ok chega a V nem com todos os alvéolos
                        t = TABELAS[lp]
                        for k in t.testadas:
                            c = t.configs[k]
                            if det["msd"] <= mmax_vmax(t, c, e)[0] and (lp == "LP15" or vao <= t.vao_max):
                                n = int(c.texto.split()[0])
                                b = entrada_padrao(lp, capa, *((n, 0) if "9,5" in c.texto else (0, n)), q=det["q"], vao=vao)
                                assert calcular_cortante(com_alveolos(b, SECOES[lp].n_alveolos))["vrk1_a1"] < det["vsd"]
                        continue
                    vistos += 1
                    assert MIN_ALVEOLOS <= a.n_alveolos <= SECOES[lp].n_alveolos == a.n_alveolos_max      # RA2
                    assert a.vrk_fabrica >= a.v == det["vsd"]
                    assert COMPRIMENTO_MIN <= a.comprimento <= vao / 2 + COMPRIMENTO_MIN                  # RA3
                    if a.n_alveolos > MIN_ALVEOLOS:                                                      # o menor n
                        b = entrada_padrao(lp, capa, *((a.n_cabos, 0) if a.diametro == 9.5 else (0, a.n_cabos)),
                                           q=det["q"], vao=vao)
                        assert calcular_cortante(com_alveolos(b, a.n_alveolos - 1))["vrk1_a1"] < a.v
    assert vistos >= 10
