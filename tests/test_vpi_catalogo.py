"""Etapa I0 — catálogo da viga I (engine/catalogo_vpi.json)."""
import json
import os

import pytest

RAIZ = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
with open(os.path.join(RAIZ, "engine", "catalogo_vpi.json"), encoding="utf-8") as f:
    CAT = json.load(f)
SECOES = CAT["I"]


def test_so_formas_validas():
    # Formas 2 e 5 fora; 7 fora do automático (usuário 2026-12-03, docs/09 I2).
    assert {s["forma"] for s in SECOES} == {"FORMA 1", "FORMA 3", "FORMA 4", "FORMA 6"}
    assert len(SECOES) == 8 + 8 + 12 + 10


def test_arquivo_igual_ao_gerador():
    import importlib.util
    spec = importlib.util.spec_from_file_location("g", os.path.join(RAIZ, "tests", "gerar_catalogo_vpi.py"))
    g = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(g)
    assert g.gerar() == CAT


@pytest.mark.parametrize("s", SECOES, ids=lambda s: s["nome"])
def test_geometria(s):
    assert s["h1"] + s["h2"] + s["h3"] + s["h4"] + s["h5"] == s["h"]
    assert s["bw"] == s["b"] == s["bs"]          # topo = base nas formas usadas
    assert 0 < s["ba"] < s["bw"]
    assert min(s["h1"], s["h2"], s["h3"], s["h4"], s["h5"]) > 0
    if s["nome"] == "I1-80x50":
        assert s["area"] == pytest.approx(0.277, abs=5e-4) and s["area_prancha"] == 0.273
    else:
        assert s["area"] == pytest.approx(s["area_prancha"], abs=1e-3)


def test_caso_real_viga01_e_I3_90x50():
    # planilha VP-I (VIGA 01): bs 50, bw 50, ba 20, h 10/8/54/8/10, ac 2640 cm².
    s = next(s for s in SECOES if s["nome"] == "I3-90x50")
    assert (s["bs"], s["bw"], s["ba"], s["h1"], s["h2"], s["h3"], s["h4"], s["h5"]) == (50, 50, 20, 10, 8, 54, 8, 10)
    assert s["area"] == pytest.approx(0.264)


def test_tipo_revit_da_familia():
    # varredura dos 69 tipos da família CASSOL-PREO-Viga-I (modelo 30.352-01, 2026-12-03): 38/38 com a mesma geometria
    nomes = {s["nome"]: s["tipo_revit"] for s in SECOES}
    assert len(set(nomes.values())) == 38
    assert nomes["I3-90x50"] == "I90-50x90cm"
    assert nomes["I4-100x50"] == "I100-50x100cm" and nomes["I3-100x50"] == "I100-50x100cm_MS20cm"
    assert nomes["I6-120x50"] == "I120-50x120cm" and nomes["I4-120x50"] == "I120-50x120cm_MS30cm"
    assert nomes["I4-125x40"] == "I125-40x125cm_MS35cm"
