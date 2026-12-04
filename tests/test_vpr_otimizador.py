"""Otimizador da R (engine/vpr_otimizador.py, fase R2 — regras RR1–RR8 de docs/10-plano-VPR.md) + paridade com o golden
tests/golden/otimizador_vpr_casos.json (no pytest de rotina só os casos com < 10 s no golden)."""
import json, os, sys

import pytest

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
from vpr_engine import CargaPontual, EntradaVPR                        # noqa: E402
from vpr_otimizador import (ConfigR, MAX_CAMADA_R, SecaoR, config_so_barras, dimensionar_r, layouts_r,  # noqa: E402
                            montar_r, sequencia_secoes_r)

GP = os.path.join(AQUI, "golden", "otimizador_vpr_casos.json")
GOLDEN = json.load(open(GP, encoding="utf-8")) if os.path.exists(GP) else []


def test_sequencia_rr1():
    seq = sequencia_secoes_r(ConfigR())
    assert seq[0] == SecaoR(20, 30)   # bw mínimo 20 (2026-12-03)
    assert all(s.bw >= 20 and s.h >= 30 and s.bw % 5 == 0 and s.h % 5 == 0 for s in seq)
    areas = [(s.bw * s.h, s.bw) for s in seq]
    assert areas == sorted(areas)
    assert SecaoR(20, 50).nome == "R20x50" and SecaoR(20, 50).tipo_revit == "R50-20x50cm"


def test_protensao_so_com_bw_25_rr3():
    for bw in MAX_CAMADA_R:
        tem_cp = any(L.n_cord > 0 for L in layouts_r(bw))
        assert tem_cp == (bw >= 25), bw


@pytest.mark.parametrize("bw", sorted(MAX_CAMADA_R))
def test_limites_por_camada_rr8(bw):
    m = MAX_CAMADA_R[bw]
    for L in layouts_r(bw):
        assert all(L.cord[i] + L.barras[i] <= m[i] for i in range(3))
        assert L.barras[0] >= 2 and all(b % 2 == 0 for b in L.barras)


def test_sem_protensao_usa_001_na_camada_2_rr7():
    L = next(L for L in layouts_r(20))
    e = montar_r(EntradaVPR(), SecaoR(20, 50), L, ConfigR())
    assert [c.n for c in e.cord] == [0, 0.01, 0] and e.cord_sup.n == 0
    assert e.bf == e.bw == 20 and e.barra_sup.n == 2 and e.barra_sup.phi == 10


def test_so_barras_relaxa_so_montagem_inf_e_faixa_rr2():
    c = ConfigR(); r = config_so_barras(c)
    assert set(c.checks) - set(r.checks) == {"montagem_inf"} and r.tol_c143 == float("inf")


def test_v11_sem_e_com_altura_da_maior_l_rr5():
    r = dimensionar_r(EntradaVPR())
    assert r.passou and r.modo == "CA" and r.secao.nome == "R20x30"   # bw mínimo 20 (antes R15x35)
    r90 = dimensionar_r(EntradaVPR(), h_alvo=90)
    assert r90.passou and r90.secao == SecaoR(20, 90) and r90.secao_estrutural == SecaoR(20, 30)
    assert "altura igualada à maior L" in r90.mensagem


def test_r_mais_alta_que_a_maior_l_mantem_a_altura_da_r():
    r = dimensionar_r(EntradaVPR(vao=12.0, h_par=4.5), h_alvo=40)
    assert r.passou and r.secao.h > 40 and r.secao == r.secao_estrutural
    assert any("maior L" in a for a in r.avisos)


def test_aprovacao_rr4():
    c = ConfigR()
    r = dimensionar_r(EntradaVPR(vao=10.0, h_par=3.0), h_alvo=90)
    k = r.calc
    assert all(k["checks"][x] for x in c.checks if x != "montagem_inf")
    assert k["MRU"] / k["Msd"] >= 1.10
    assert k["TX_passiva"] <= (160 if r.modo == "CA" else 200)


RAPIDOS = [c for c in GOLDEN if c["segundos"] < 10]


@pytest.mark.parametrize("caso", RAPIDOS, ids=[c["rotulo"] for c in RAPIDOS])
def test_paridade_golden(caso):
    kw = dict(caso["entrada"])
    if "pontuais" in kw:
        kw["pontuais"] = [CargaPontual(**p) for p in kw["pontuais"]]
    r = dimensionar_r(EntradaVPR(**kw), h_alvo=caso["h_alvo"])
    assert r.passou == caso["passou"] and r.modo == caso["modo"]
    assert (r.secao.nome if r.secao else None) == caso["secao"]
    assert (r.secao_estrutural.nome if r.secao_estrutural else None) == caso["secao_estrutural"]
    assert r.mensagem == caso["mensagem"] and r.avisos == caso["avisos"] and r.secoes_testadas == caso["secoes_testadas"]
    if r.layout:
        assert [list(r.layout.cord), list(r.layout.barras), list(r.layout.phi_barras)] == \
               [caso["layout"]["cord"], caso["layout"]["barras"], caso["layout"]["phi_barras"]]
        for k, v in caso["calc"].items():
            assert r.calc[k] == pytest.approx(v, rel=1e-12), k
