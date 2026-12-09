"""Otimizador da laje LP (etapa J5) — regras RJ1–RJ7 (docs/03 §Laje LP) + golden tests/golden/otimizador_lp_casos.json
(gerado por tests/gerar_golden_otimizador_lp.py; referência do porte C#, J6)."""
import dataclasses
import json
import os
import sys

import pytest

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
sys.path.insert(0, AQUI)
from lp_otimizador import AVISO_CONTINUIDADE, assento, dimensionar_marca, espessura  # noqa: E402
from gerar_golden_otimizador_lp import CASOS  # noqa: E402

GOLDEN = json.load(open(os.path.join(AQUI, "golden", "otimizador_lp_casos.json"), encoding="utf-8"))


def test_golden_atualizado():
    assert [g["nome"] for g in GOLDEN] == [c[0] for c in CASOS]


@pytest.mark.parametrize("g", GOLDEN, ids=[g["nome"] for g in GOLDEN])
def test_igual_ao_golden(g):
    e = g["entrada"]
    r = dimensionar_marca(e["marca"], e["modelo"], e["sc"], e["capa"], e["vaos"], e.get("gama_a", 0.0), e.get("gama_b", 0.0),
                          fck_capa=e.get("fck_capa"), auto_continuidade=e.get("auto_continuidade", False), p1=e.get("p1"))
    saida = {**dataclasses.asdict(r), "mensagem": r.mensagem}
    if r.alveolos is not None:                         # JA3
        saida["alveolos"]["texto"] = r.alveolos.texto
    if r.continuidade is not None:                     # JK
        saida["continuidade"]["texto"] = r.continuidade.texto
    assert saida == g["saida"]


def test_maior_vao_da_marca():                         # RJ2
    r = dimensionar_marca("LA22", "LP20", 400, 5, [6.0, 9.6, 7.2])
    assert r.vao == 9.6 and r.vaos == [9.6, 7.2, 6.0]


def test_passa_grava_cabos():                          # RJ5
    r = dimensionar_marca("LA02", "LP20", 1000, 5, [7.8])
    assert r.passou and (r.n_cabos, r.diametro) == (7, 12.7) and r.sugestao_lp is None and not r.avisos


def test_nao_passa_sugere_lp_e_assento():              # RJ6
    r = dimensionar_marca("LA01", "LP26.5", 2000, 7, [7.8])
    assert not r.passou and r.n_cabos is None
    assert r.motivos == ["cortante 10023 > 8299 kgf/m (10 x 12,7mm)"]   # JQ10: Vmáx da capa real (7 cm); antes 7879 (capa 5)
    assert (r.sugestao_lp, r.sugestao_n_cabos, r.sugestao_diametro) == ("LP32", 11, 12.7)
    assert (r.assento_atual, r.assento_sugerido) == (33.5, 39.0)
    assert r.continuidade is None and AVISO_CONTINUIDADE in r.avisos   # JK: cortante — continuidade só piora (SJ15)
    assert r.alveolos.metodo.startswith("calculadora NBR") and r.alveolos.n_alveolos == 2


def test_nenhuma_lp_passa():
    r = dimensionar_marca("LA18", "LP40", 100, 5, [17.5])
    assert not r.passou and r.sugestao_lp is None and "nenhuma LP mais espessa passa" in r.mensagem


def test_espessura_e_assento():
    assert espessura("LP26.5") == 26.5 and espessura("LP20") == 20
    assert assento("LP20", 5) == 25 and assento("LP26,5", 7) == 33.5


def test_erros():
    with pytest.raises(KeyError):
        dimensionar_marca("X", "LP99", 0, 5, [5])
    with pytest.raises(ValueError):
        dimensionar_marca("X", "LP20", 0, 5, [])


def test_otimizador_lp_nao_importa_nada_das_vigas():
    src = open(os.path.join(AQUI, "..", "engine", "lp_otimizador.py"), encoding="utf-8").read()
    for proibido in ("vpl_", "vpt_", "vpi_", "vpr_", "sem_protensao"):
        assert f"import {proibido}" not in src and f"from {proibido}" not in src
