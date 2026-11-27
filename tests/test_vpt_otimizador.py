"""Testes do otimizador VP-T (etapa T5): regras RT1–RT8 e paridade com o golden
(tests/golden/otimizador_vpt_casos.json). No pytest de rotina só os casos com < 6 s no golden; os lentos
(bw 50, vãos grandes) são conferidos ao regenerar o golden e no porte C# (T6)."""
import json
import os
import sys

import pytest

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
from vpt_engine import EntradaVPT, calcular                                  # noqa: E402
from vpt_otimizador import (ConfigT, MAX_CAMADA_T, aprovado_t, dimensionar_t, distancia_faixa_t,  # noqa: E402
                            layout_valido, layouts_t, montar_t, sequencia_secoes_t)

GOLDEN = json.load(open(os.path.join(AQUI, "golden", "otimizador_vpt_casos.json"), encoding="utf-8"))
RAPIDOS = [c for c in GOLDEN if c["segundos"] < 6]


def test_quantidade_de_layouts():
    assert sum(1 for _ in layouts_t(40)) == 18750          # mesmo espaço de busca da VP-L para bw 40
    for bw in MAX_CAMADA_T:
        vistos = set()
        for L in layouts_t(bw):
            chave = (L.cord, L.barras, tuple(L.phi_barras[i] if L.barras[i] else 0 for i in range(3)))
            assert chave not in vistos
            vistos.add(chave)


@pytest.mark.parametrize("bw", sorted(MAX_CAMADA_T))
def test_regras_de_camada(bw):
    m = MAX_CAMADA_T[bw]
    for L in layouts_t(bw):
        assert layout_valido(L.cord, L.barras)
        assert L.barras[0] >= 2                                  # cam 1 com ≥ 2 barras
        for i in range(3):
            assert L.cord[i] + L.barras[i] <= m[i]               # limite compartilhado
            assert L.cord[i] != 1 and L.barras[i] % 2 == 0       # paridade
        if L.estagio >= 2:
            assert L.cord[0] + L.barras[0] == m[0]               # cam 2 só com a 1 completa
        if L.estagio == 3:
            assert L.cord[1] + L.barras[1] == m[1]


def test_montagem_superior_e_cordoalhas():
    cfg = ConfigT()
    seq, _ = sequencia_secoes_t(EntradaVPT())
    com = next(L for L in layouts_t(40) if L.n_cord > 0)
    sem = next(L for L in layouts_t(40) if L.n_cord == 0)
    e = montar_t(EntradaVPT(), seq[0], com, cfg)
    assert (e.cord_sup.n, e.cord_sup.phi) == (2, 9.5)            # T7b: 2Ø9,5 com protensão
    assert (e.barra_sup.n, e.barra_sup.phi) == (2, 12.5)         # RT6: planilha T
    assert all(c.phi == 12.7 for c in e.cord)                    # RT5: só Ø12,7, inclusive cam 3
    assert [b.ys for b in e.barras] == [5, 12, 18]
    e0 = montar_t(EntradaVPT(), seq[0], sem, cfg)
    assert e0.cord_sup.n == 0 and e0.cord[0].n == 0.0001          # sem protensão: CORD_ZERO


def test_sequencia_mesmo_bw_menor_para_maior():
    seq, avisos = sequencia_secoes_t(EntradaVPT(bw=40, h1=25, h3=15))
    assert not avisos
    assert all(s.bw == 40 for s in seq)
    assert [s.nome for s in seq][:5] == ["T45/25x40", "T50/25x40", "T55/35x40", "T55/25x40", "T60/35x40"]
    assert len(seq) == 15
    seq, avisos = sequencia_secoes_t(EntradaVPT(bw=40, h1=40, h3=12))
    assert any(s.tipo == "modelada" for s in seq) and avisos


def test_faixa_rt2():
    cfg = ConfigT()
    r = {"H223": -42.75, "C228": -50.0}
    assert distancia_faixa_t(r, cfg) == 0
    r["C228"] = -27.7
    assert distancia_faixa_t(r, cfg) == pytest.approx(5.05)


@pytest.mark.parametrize("caso", RAPIDOS, ids=[c["rotulo"] for c in RAPIDOS])
def test_paridade_golden(caso):
    res = dimensionar_t(EntradaVPT(**caso["entrada"]))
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
        assert aprovado_t(res.calc, res.layout, ConfigT())
