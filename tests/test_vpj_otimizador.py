"""Otimizador da calha J (engine/vpj_otimizador.py, fase CL3 — regras RCL5–RCL7 de docs/18-plano-VPJ.md) + paridade com o
golden tests/golden/otimizador_vpj_casos.json (no pytest de rotina só os casos com < 10 s no golden)."""
import json, os, sys

import pytest

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
from vpj_engine import CORD_ZERO, CargaPontual, EntradaVPJ                                  # noqa: E402
from vpj_otimizador import (ConfigJ, MAX_CAMADA_J, SecaoJ, dimensionar_j, geometria_ok,      # noqa: E402
                            layouts_j, montar_j, sequencia_secoes_j)

GP = os.path.join(AQUI, "golden", "otimizador_vpj_casos.json")
GOLDEN = json.load(open(GP, encoding="utf-8")) if os.path.exists(GP) else []


def test_sequencia_rcl5_largura_depois_altura_canal_fixo():
    base = EntradaVPJ()                                  # canal 24/22/18, J60-40x60
    seq = sequencia_secoes_j(base)
    assert seq[0] == SecaoJ(40, 45, 45)                  # parede (40-24)/2 = 8; maciço 45-18 = 27 ≥ 25
    assert all(s.bw % 5 == 0 and s.h % 5 == 0 for s in seq)
    assert [(s.bw, s.h) for s in seq] == sorted((s.bw, s.h) for s in seq)
    assert all(geometria_ok(base, s.bw, s.h, ConfigJ()) for s in seq)
    assert not geometria_ok(base, 35, 60, ConfigJ())     # parede 5,5 < 8
    assert not geometria_ok(base, 40, 40, ConfigJ())     # maciço 22 < 25


def test_lado_maior_acompanha_a_altura_e_nome_do_tipo():
    seq = sequencia_secoes_j(EntradaVPJ(h=80, h_maior=90))
    assert all(s.h_maior == s.h + 10 for s in seq)
    assert SecaoJ(40, 45, 55).tipo_revit == "J55-40x45cm" and SecaoJ(40, 60, 60).tipo_revit == "J60-40x60cm"


@pytest.mark.parametrize("bw", [30, 40, 60])
def test_limites_por_camada_rcl6(bw):
    m = MAX_CAMADA_J[bw]
    for L in layouts_j(bw):
        assert all(L.cord[i] + L.barras[i] <= m[i] for i in range(3))
        assert L.barras[0] >= 2 and all(b % 2 == 0 for b in L.barras) and 1 not in L.cord


def test_montar_regras_da_l():
    c = ConfigJ()
    sem = next(L for L in layouts_j(40) if L.n_cord == 0)
    e = montar_j(EntradaVPJ(), SecaoJ(40, 50, 50), sem, c)
    assert e.cord[0].n == CORD_ZERO and e.cord_sup.n == 0 and (e.barra_sup.n, e.barra_sup.phi) == (2, 10)
    com = next(L for L in layouts_j(40) if L.n_cord > 0)
    e = montar_j(EntradaVPJ(), SecaoJ(40, 50, 50), com, c)
    assert (e.cord_sup.n, e.cord_sup.phi) == (2, 9.5) and [b.ys for b in e.barras] == [5, 12, 18]
    assert (e.canal_topo, e.canal_fundo, e.canal_prof) == (24, 22, 18)        # canal fixo


def test_aprovacao_rcl7():
    c = ConfigJ()
    r = dimensionar_j(EntradaVPJ())
    k = r.calc
    assert r.passou and all(k["checks"][x] for x in c.checks)
    assert k["MRU"] / k["Msd"] >= 1.10 and k["TX_passiva"] <= 200 and k["TX_prot"] <= 40
    assert k["H140"] - 10 <= k["C143"] <= k["H140"] + 10
    assert any("torção" in a for a in r.avisos)                              # RCL9 (1 lado)


RAPIDOS = [c for c in GOLDEN if c["segundos"] < 10]


@pytest.mark.parametrize("caso", RAPIDOS, ids=[c["rotulo"] for c in RAPIDOS])
def test_paridade_golden(caso):
    kw = dict(caso["entrada"])
    if "pontuais" in kw:
        kw["pontuais"] = [CargaPontual(**p) for p in kw["pontuais"]]
    r = dimensionar_j(EntradaVPJ(**kw), ConfigJ(**caso["config"]))
    assert r.passou == caso["passou"] and r.modo == caso["modo"]
    assert (r.secao.tipo_revit if r.secao else None) == caso["secao"] and r.secao_original == caso["secao_original"]
    assert r.mensagem == caso["mensagem"] and r.avisos == caso["avisos"] and r.secoes_testadas == caso["secoes_testadas"]
    if r.layout:
        assert [list(r.layout.cord), list(r.layout.barras), list(r.layout.phi_barras)] == \
               [caso["layout"]["cord"], caso["layout"]["barras"], caso["layout"]["phi_barras"]]
        for k, v in caso["calc"].items():
            assert r.calc[k] == pytest.approx(v, rel=1e-12), k
