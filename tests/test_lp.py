"""Motor da laje LP (etapa J2) — golden do Excel (tests/golden/lp_casos.json, 40 casos recalculados no Excel 16 por
tests/validar_excel_lp.py) + regras da planilha (docs/02-planilha-LP.md) + casos do modelo 30.352-01."""
import json
import os
import sys

import pytest

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
from lp_engine import NAO_PASSA, TABELAS, EntradaLP, cabos, calcular, normalizar_lp, verificar  # noqa: E402

GOLDEN = json.load(open(os.path.join(AQUI, "golden", "lp_casos.json"), encoding="utf-8"))


@pytest.mark.parametrize("caso", GOLDEN, ids=[c["nome"] for c in GOLDEN])
def test_igual_ao_excel(caso):
    r = calcular(EntradaLP(**caso["entrada"]))
    for k, xv in caso["excel"].items():
        if isinstance(xv, str):
            assert r[k] == xv, k
        else:
            assert r[k] == xv, k          # bit a bit (erro 0 no Excel 16)


def test_golden_tem_40_casos_e_cobre_todas_as_saidas():
    assert len(GOLDEN) == 40
    for lp, t in TABELAS.items():
        textos = {c["excel"][t.saida] for c in GOLDEN}
        assert NAO_PASSA in textos and len(textos) >= 3, lp      # cada LP passa e não passa em algum caso


@pytest.mark.parametrize("sc,capa,lp,esperado", [
    (500, 5, "LP20", (5, 12.7)),        # LA03 — modelo grava 5 cabos 12,7
    (1000, 5, "LP20", (7, 12.7)),       # LA02 (mercado) — modelo grava 7
])
def test_pisos_do_modelo(sc, capa, lp, esperado):
    v = verificar(lp, EntradaLP(sc, 7.8, capa))
    assert v["resultado"]["passou"] and (v["resultado"]["n_cabos"], v["resultado"]["diametro"]) == esperado
    assert v["sugestao"] is None


def test_la01_nao_passa_na_cortante_e_sugere_lp32():
    v = verificar("LP26.5", EntradaLP(2000, 7.8, 7))      # Modelo pode vir com ponto
    assert v["lp"] == "LP26,5" and not v["resultado"]["passou"]
    assert v["resultado"]["msd"] < 21850 and v["resultado"]["vsd"] > 7879      # M ok com 10×12,7; V não
    assert v["sugestao"]["lp"] == "LP32" and v["sugestao"]["escolha"] == "11 x 12,7mm"


def test_so_tres_configuracoes_testadas():
    # LP32 com M entre 7×12,7 (19680) e 8×12,7 (22410): a 8×12,7 não é testada (SJ1/J2) → vai para 9×12,7
    e = EntradaLP(sc=21000 / 32 - 410 - 150, vao=16.0, capa=5)       # M = 21000, V = 5250
    assert calcular(e)["J6"] == "9 x 12,7mm"


def test_lp15_como_na_planilha():
    def lp15(m=None, v=None):
        # vão 4 → M = 2q; vão 2 → V = q
        if m is not None:
            return calcular(EntradaLP(m / 2 - 245 - 150, 4.0, 5))["J3"]
        return calcular(EntradaLP(v - 245 - 150, 2.0, 5))["J3"]
    assert lp15(m=5179.98) == "7 x 9,5mm"
    assert lp15(m=5180) == "9 x 9,5mm"         # estrita
    assert lp15(m=6490) == "9 x 9,5mm"
    assert lp15(m=6490.02) == NAO_PASSA
    assert lp15(v=7000) == "9 x 9,5mm"         # V > 6000 e não confere (SJ2)
    assert calcular(EntradaLP(100, 10.0, 0))["J3"] == "7 x 9,5mm"    # vão 10 > 9,5 e não confere


def test_vao_maximo():
    assert calcular(EntradaLP(50, 12.0, 5))["J4"] == "5 x 12,7mm"
    assert calcular(EntradaLP(50, 12.01, 5))["J4"] == NAO_PASSA


def test_capa_mais_um_cm():
    assert calcular(EntradaLP(0, 5, 5))["lps"]["LP20"]["g_capa"] == 150.0
    assert calcular(EntradaLP(0, 5, 0))["lps"]["LP20"]["g_capa"] == 25.0


@pytest.mark.parametrize("txt,esp", [("11 x 12,7mm", (11, 12.7)), ("7 x 9,5mm", (7, 9.5)), (NAO_PASSA, None)])
def test_cabos(txt, esp):
    assert cabos(txt) == esp


def test_normalizar_lp():
    assert normalizar_lp("LP26.5") == "LP26,5" and normalizar_lp(" lp20 ") == "LP20"
    with pytest.raises(KeyError):
        verificar("LP99", EntradaLP())


def test_motor_lp_nao_importa_nada_das_vigas():
    src = open(os.path.join(AQUI, "..", "engine", "lp_engine.py"), encoding="utf-8").read()
    for proibido in ("vpl_", "vpt_", "vpi_", "vpr_", "sem_protensao"):
        assert f"import {proibido}" not in src and f"from {proibido}" not in src
