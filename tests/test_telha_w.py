"""W1 (docs/20): motor da telha W (reação + escolha do tipo pelo vão máximo) × golden do Excel (tests/validar_excel_w.py)."""
import json
import os
import sys

import pytest

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
from telha_w import TIPOS_W, EntradaW, calcular, dimensionar  # noqa: E402

GOLDEN = json.load(open(os.path.join(AQUI, "golden", "telha_w_casos.json"), encoding="utf-8"))


@pytest.mark.parametrize("caso", GOLDEN)
def test_igual_ao_excel(caso):
    r = calcular(EntradaW(**caso["entrada"]))
    for k, v in caso["excel"].items():
        assert r[k] == pytest.approx(v, rel=1e-12, abs=1e-15), k


def test_tabela_igual_a_da_planilha():
    """(Até o J1 a J tinha a mesma tabela; desde 2026-12-09 só a W a tem.)"""
    assert TIPOS_W == {"W37": (160, 20), "W53": (195, 21), "W53E": (210, 25)}


def test_tipo_que_atende_fica():
    r = dimensionar(EntradaW(vao=18, tipo="W53E"))
    assert r.passou and r.tipo == "W53E" and r.mensagem == ""


def test_vao_acima_do_maximo_troca_pelo_mais_leve_que_atende():
    r = dimensionar(EntradaW(vao=20.5, tipo="W37", peso_w=170))
    assert r.passou and r.tipo == "W53" and r.entrada.peso_w is None and r.calc["C5"] == 195
    assert "trocar para W53" in r.mensagem
    assert dimensionar(EntradaW(vao=24, tipo="W37")).tipo == "W53E"


def test_vao_acima_de_todos_nao_passa():
    r = dimensionar(EntradaW(vao=26, tipo="W53E"))
    assert not r.passou and r.tipo is None and "25" in r.mensagem


def test_reacao_igual_a_carga_da_cobertura_na_J():
    """A J (até a fase J1) calcula a mesma coisa: D39 = telha + peso·1,25/3 (por m²) × vão/2 → C16 (1 lado)."""
    e = EntradaW(vao=17.3, tipo="W53")
    r = calcular(e)
    pp_cob = 0.015 + 195 * 1.25 / 3
    assert r["C16"] == pytest.approx(pp_cob * 17.3 / 2000, rel=1e-15)
    assert r["C17"] == pytest.approx(58 * 17.3 / 2000, rel=1e-15)
    assert r["C27"] == pytest.approx(2 * r["C20"], rel=1e-15)
