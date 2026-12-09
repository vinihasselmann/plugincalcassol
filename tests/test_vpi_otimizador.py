"""Testes do otimizador VP-I (etapa I5): regras RI1–RI9 e paridade com o golden
(tests/golden/otimizador_vpi_casos.json). No pytest de rotina só os casos com < 6 s no golden; os lentos
(b 50/55, vãos grandes) são conferidos ao regenerar o golden e no porte C# (I6)."""
import json
import os
import sys

import pytest

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
from vpi_engine import EntradaVPI                                             # noqa: E402
from vpi_otimizador import (ConfigI, MAX_CAMADA_I, aprovado_i, dimensionar_i, distancia_faixa_i,  # noqa: E402
                            layout_valido, layouts_i, montar_i, secao_da_entrada, sequencia_secoes_i)

GOLDEN = json.load(open(os.path.join(AQUI, "golden", "otimizador_vpi_casos.json"), encoding="utf-8"))
RAPIDOS = [c for c in GOLDEN if c["segundos"] < 6]


def test_quantidade_de_layouts():
    assert sum(1 for _ in layouts_i(40)) == 18750          # mesmo espaço de busca da L/T para 8/9/8
    assert sum(1 for _ in layouts_i(50)) == sum(1 for _ in layouts_i(55)) == 50780
    for b in MAX_CAMADA_I:
        vistos = set()
        for L in layouts_i(b):
            chave = (L.cord, L.barras, tuple(L.phi_barras[i] if L.barras[i] else 0 for i in range(3)))
            assert chave not in vistos
            vistos.add(chave)


@pytest.mark.parametrize("b", sorted(MAX_CAMADA_I))
def test_regras_de_camada(b):
    m = MAX_CAMADA_I[b]
    for L in layouts_i(b):
        assert layout_valido(L.cord, L.barras)
        assert L.barras[0] >= 2
        for i in range(3):
            assert L.cord[i] + L.barras[i] <= m[i]               # limite compartilhado (RI3)
            assert L.cord[i] != 1 and L.barras[i] % 2 == 0       # paridade (RI4)
        if L.estagio >= 2:
            assert L.cord[0] + L.barras[0] == m[0]
        if L.estagio == 3:
            assert L.cord[1] + L.barras[1] == m[1]


def test_limite_b55_igual_b50():
    assert MAX_CAMADA_I[55] == MAX_CAMADA_I[50] == (10, 11, 10)
    assert MAX_CAMADA_I[40] == (8, 9, 8)


def test_montagem_superior_cordoalhas_e_bcapa():
    cfg = ConfigI()
    seq, _ = sequencia_secoes_i(EntradaVPI())
    com = next(L for L in layouts_i(50) if L.n_cord > 0)
    sem = next(L for L in layouts_i(50) if L.n_cord == 0)
    e = montar_i(EntradaVPI(), seq[0], com, cfg)
    assert (e.cord_sup.n, e.cord_sup.phi) == (2, 9.5)            # RI6: 2Ø9,5 com protensão
    assert (e.barra_sup.n, e.barra_sup.phi) == (2, 10)           # RI6: barra superior 2Ø10
    assert all(c.phi == 12.7 for c in e.cord)                    # RI5
    assert [b.ys for b in e.barras] == [5, 12, 18]               # RI6
    assert e.b_capa == EntradaVPI().b_capa                       # M1: b.capa vem da marca (não é mais forçado)
    assert montar_i(EntradaVPI(b_capa=120), seq[0], com, cfg).b_capa == 120
    assert (e.bs, e.bw, e.ba, e.h1, e.h2, e.h3, e.h4, e.h5) == (
        seq[0].bs, seq[0].bw, seq[0].ba, seq[0].h1, seq[0].h2, seq[0].h3, seq[0].h4, seq[0].h5)
    e0 = montar_i(EntradaVPI(), seq[0], sem, cfg)
    assert e0.cord_sup.n == 0 and e0.cord[0].n == 0.0001


def test_sequencia_mesmo_b_qualquer_forma():
    seq, avisos = sequencia_secoes_i(EntradaVPI())                # VIGA 01 = I3-90x50
    assert not avisos
    nomes = [s.nome for s in seq]
    assert all(s.bw == 50 for s in seq)
    assert {s.forma for s in seq} == {"FORMA 1", "FORMA 3", "FORMA 4", "FORMA 6"}   # RI1: 2, 5, 7 fora
    assert nomes[:6] == ["I1-65x50", "I1-70x50", "I1-75x50", "I1-80x50", "I3-90x50", "I3-95x50"]
    assert nomes.index("I4-100x50") < nomes.index("I3-100x50")    # mesmo h: menor área primeiro
    assert [s.h for s in seq] == sorted(s.h for s in seq)
    assert len(seq) == 19
    assert secao_da_entrada(EntradaVPI()).nome == "I3-90x50"


def test_modelada_fora_do_catalogo():
    seq, avisos = sequencia_secoes_i(EntradaVPI(ba=12, h5=15))
    mod = [s for s in seq if s.tipo == "modelada"]
    assert len(mod) == 1 and avisos and mod[0].h == 95


def test_faixa_ri2():
    cfg = ConfigI()
    assert (cfg.faixa_min, cfg.faixa_max) == (-10, 10)          # RI2 desde 2026-12-09 (era ±5)
    assert distancia_faixa_i({"C221": -10.0}, cfg) == 0
    assert distancia_faixa_i({"C221": 10.0}, cfg) == 0
    assert distancia_faixa_i({"C221": -6.59}, cfg) == 0           # VIGA 01 - VPI 40X105 (teste do usuário 2026-12-09)
    assert distancia_faixa_i({"C221": -18.65}, cfg) == pytest.approx(8.65)   # VIGA 01 à mão
    assert distancia_faixa_i({"C221": 10.75}, cfg) == pytest.approx(0.75)


def test_sem_limite_de_camada():
    res = dimensionar_i(EntradaVPI(bs=60, bw=60, ba=30))
    assert not res.passou and "sem limites de camada" in res.mensagem


@pytest.mark.parametrize("caso", RAPIDOS, ids=[c["rotulo"] for c in RAPIDOS])
def test_paridade_golden(caso):
    res = dimensionar_i(EntradaVPI(**caso["entrada"]))
    assert res.passou == caso["passou"]
    assert res.modo == caso["modo"]
    assert (res.secao.nome if res.secao else None) == caso["secao"]
    assert res.secoes_testadas == caso["secoes_testadas"]
    assert res.mensagem == caso["mensagem"]
    if "layout" in caso:
        L = res.layout
        assert [list(L.cord), list(L.barras), list(L.phi_barras)] == [
            caso["layout"]["cord"], caso["layout"]["barras"], caso["layout"]["phi_barras"]]
        for k, v in caso["calc"].items():
            val = res.calc["MRU"] / res.calc["Msd"] if k == "MRU_Msd" else res.calc[k]
            assert val == pytest.approx(v, rel=1e-9)
    if res.passou:
        assert aprovado_i(res.calc, res.layout, ConfigI())
        assert -10 <= res.calc["C221"] <= 10
