"""Testes do motor VP-L contra os casos de referência recalculados no Excel (tests/golden/vpl_casos.json)
e das regras do otimizador.  Rodar:  python -m pytest tests -q
"""
import json
import os
import sys

import pytest

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))

from vpl_engine import (CORD_ZERO, CamadaBarra, CamadaCord, CargaPontual,  # noqa: E402
                        EntradaVPL, calcular)
from vpl_otimizador import (MAX_CAMADA, Config, dimensionar, layout_valido,  # noqa: E402
                            layouts, sequencia_secoes)

GOLDEN = json.load(open(os.path.join(AQUI, "golden", "vpl_casos.json"), encoding="utf-8"))
GOLDEN_OTIM = json.load(open(os.path.join(AQUI, "golden", "otimizador_casos.json"), encoding="utf-8"))


def _entrada(d):
    d = dict(d)
    d["pontuais"] = [CargaPontual(**p) for p in d["pontuais"]]
    d["cord"] = [CamadaCord(**c) for c in d["cord"]]
    d["cord_sup"] = CamadaCord(**d["cord_sup"])
    d["barras"] = [CamadaBarra(**b) for b in d["barras"]]
    d["barra_sup"] = CamadaBarra(**d["barra_sup"])
    return EntradaVPL(**d)


@pytest.mark.parametrize("caso", range(len(GOLDEN)))
def test_motor_igual_excel(caso):
    g = GOLDEN[caso]
    r = calcular(_entrada(g["entrada"]))
    for k, xv in g["excel"].items():
        if isinstance(xv, (int, float)):
            assert r[k] == pytest.approx(xv, rel=1e-9, abs=1e-9), f"{k} ({g['excel_celulas'][k]})"


def test_layouts_regras_do_app():
    """R3–R6 (regras do app, docs/03): limite compartilhado por camada, preenchimento sequencial,
    barras pares, nunca 1 cordoalha/barra, mín. 2 barras na cam 1, sem repetição."""
    for bw, lim in MAX_CAMADA.items():
        vistos = set()
        for L in layouts(bw):
            assert layout_valido(L.cord, L.barras)
            tot = [L.cord[i] + L.barras[i] for i in range(3)]
            assert all(tot[i] <= lim[i] for i in range(3))
            assert L.barras[0] >= 2 and all(b % 2 == 0 for b in L.barras)
            assert 1 not in L.cord
            if tot[1]:
                assert tot[0] == lim[0]
            if tot[2]:
                assert tot[1] == lim[1]
            chave = (L.cord, tuple(zip(L.barras, [p if b else 0 for b, p in zip(L.barras, L.phi_barras)])))
            assert chave not in vistos
            vistos.add(chave)
    assert len(list(layouts(40))) == 18750        # mesmo espaço de busca do app


def _checar_regras(res, cfg):
    e, r, L = res.entrada, res.calc, res.layout
    assert [b.ys for b in e.barras] == list(cfg.ys_barras)
    assert e.barra_sup.n == 2 and e.barra_sup.phi == 10
    assert r["TX_passiva"] <= cfg.taxa_passiva_max and r["TX_prot"] <= cfg.taxa_protendida_max
    assert r["MRU"] / r["Msd"] >= cfg.mru_msd_min
    assert abs(r["C143"] - r["H140"]) <= cfg.tol_c143
    for k in cfg.checks:
        assert r["checks"][k], k
    if res.modo == "CA":
        assert e.cord[0].n == CORD_ZERO and e.cord_sup.n == 0
        assert r["TX_passiva"] <= cfg.taxa_passiva_max_sem_protensao
    else:
        assert e.cord_sup.n == 2 and e.cord_sup.phi == 9.5
        assert all(c.phi == 12.7 for c in e.cord)


@pytest.mark.parametrize("vao,laje,h", [(9.61, "LP20", 65), (11, "LP20", 65), (8, "LP26,5", 72)])
def test_otimizador_respeita_regras(vao, laje, h):
    cfg = Config()
    res = dimensionar(EntradaVPL(vao=vao, laje=laje, bw=40, bf=20, h=h), cfg)
    assert res.passou, res.avisos
    _checar_regras(res, cfg)


def test_sequencia_da_menor_para_maior():
    e = EntradaVPL(vao=14, laje="LP26,5", bw=40, bf=20, h=72)
    seq, avisos = sequencia_secoes(e)
    assert [s.nome for s in seq if s.tipo != "estendida"] == ["L72/40x40", "L82/50x40"]   # P17: até L85
    assert [s.nome for s in seq][2:4] == ["L87/55x40", "L92/60x40"] and seq[3].tipo == "estendida"


def test_secao_modelada_fora_do_catalogo_entra_na_sequencia():
    e = EntradaVPL(vao=9.61, laje="LP20", bw=40, bf=20, h=70)
    seq, avisos = sequencia_secoes(e)
    assert [s.nome for s in seq if s.tipo != "estendida"] == ["L65/40x40", "L70/45x40", "L75/50x40", "L85/60x40"] and avisos
    assert seq[1].tipo == "modelada"


def test_capa_do_modelo_define_a_altura():
    """Decisão 2026-11-26: formas do catálogo (bw, bf, hinf) + laje + capa do modelo."""
    seq, avisos = sequencia_secoes(EntradaVPL(laje="LP26,5", capa=7, bw=40, bf=20, h=74))
    assert [s.nome for s in seq][:4] == ["L74/40x40", "L84/50x40", "L89/55x40", "L94/60x40"] and not avisos
    seq, _ = sequencia_secoes(EntradaVPL(laje="LP26,5", capa=5, bw=40, bf=20, h=72))
    assert [s.nome for s in seq if s.tipo != "estendida"] == ["L72/40x40", "L82/50x40"]


def test_l_estendida_acima_do_catalogo():
    """P13 (2026-11-26): só VP-L — acima da maior L do catálogo, hinf +5 em 5 até l_h_max."""
    cfg = Config()
    seq, _ = sequencia_secoes(EntradaVPL(laje="LP20", bw=40, bf=20, h=65), cfg=cfg)
    assert [s.nome for s in seq][:4] == ["L65/40x40", "L75/50x40", "L85/60x40", "L90/65x40"]
    assert seq[3].tipo == "estendida" and seq[-1].h <= cfg.l_h_max
    assert all(b.h - a.h == 5 for a, b in zip(seq[2:], seq[3:]))
    seq, _ = sequencia_secoes(EntradaVPL(laje="LP20", bw=40, bf=20, h=65), cfg=Config(l_passo_extra=0))
    assert [s.nome for s in seq] == ["L65/40x40", "L75/50x40", "L85/60x40"]


def test_pode_reduzir_secao():
    res = dimensionar(EntradaVPL(vao=5.12, laje="LP20", bw=40, bf=20, h=85, acd=300, vao_laje=5.3))
    assert res.passou and res.mensagem.startswith("reduzir seção para")


@pytest.mark.parametrize("capa", [0, 4, 6, 7.5, 8, 12, 15])
def test_capa_livre(capa):
    """2026-12-07: trava de capa 5/7/10 removida (L, T e I) — qualquer capa ≥ 0 é dimensionada."""
    from vpi_engine import EntradaVPI
    from vpi_otimizador import dimensionar_i
    from vpt_engine import EntradaVPT
    from vpt_otimizador import dimensionar_t
    assert dimensionar(EntradaVPL(capa=capa, bw=40, bf=20, h=65, laje="LP20")).passou
    assert dimensionar_t(EntradaVPT(capa=capa)).passou
    assert dimensionar_i(EntradaVPI(capa=capa)).passou


def test_capa_negativa_invalida():
    res = dimensionar(EntradaVPL(capa=-1, bw=40, bf=20, h=65, laje="LP20"))
    assert not res.passou and "Capa" in res.mensagem


@pytest.mark.parametrize("caso", [0, 3, 15, 17, 18])
def test_otimizador_igual_golden(caso):
    """Amostra rápida do golden (o porte C# confere os 19)."""
    g = GOLDEN_OTIM[caso]
    res = dimensionar(_entrada(g["entrada"]))
    assert res.passou == g["passou"] and res.modo == g["modo"]
    assert res.secoes_testadas == g["secoes_testadas"] and res.mensagem == g["mensagem"]
    if g["passou"]:
        assert res.secao.nome == g["secao"]["nome"]
        assert [list(res.layout.cord), list(res.layout.barras), list(res.layout.phi_barras)] ==                [g["layout"]["cord"], g["layout"]["barras"], g["layout"]["phi_barras"]]
        assert res.calc["C143"] == pytest.approx(g["C143"], rel=1e-12)
