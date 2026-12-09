"""Sanidade do golden do P-Calc (PI2a — docs/21). Não precisa de Java: confere o arquivo gerado por
tests/gerar_golden_pcalc.py contra os valores salvos no projeto real referencias/P1."""
import json
from pathlib import Path

import pytest

GOLDEN = Path(__file__).parent / "golden" / "pcalc_casos.json"


@pytest.fixture(scope="module")
def casos():
    return {c["id"]: c for c in json.loads(GOLDEN.read_text(encoding="utf-8"))["casos"]}


def test_p1_reproduz_o_projeto_salvo(casos):
    s = casos["P1-arquivo"]["saida"]
    assert s["fsMin"] == 1.29 and s["combFsMin"] == 0
    assert s["fs"] == [[2.27, 1.29, 8694.11], [2.19, 1.43, 8377.72]]
    mm = s["momentoMin"]
    assert [round(v, 3) for v in mm[0]] == [7.165, 7.165, 48.856, 48.856, 2.25]
    assert [round(v, 3) for v in mm[1]] == [5.887, 5.887, 40.145, 40.145, 2.65]


def test_p1_montado_do_zero_igual_ao_arquivo(casos):
    a, b = casos["P1-arquivo"], casos["P1-novo"]
    assert a["saida"] == b["saida"]
    assert a["entradas"]["barras"] == b["entradas"]["barras"]
    assert a["entradas"]["secao"] == b["entradas"]["secao"]


def test_cobertura_do_golden(casos):
    verif = [c for c in casos.values() if c["modo"] == "verificar"]
    dim = [c for c in casos.values() if c["modo"] == "dimensionar"]
    assert len(verif) >= 40 and len(dim) >= 6
    metodos = {c["entradas"]["config"]["metodoSegOrd"] for c in verif}
    assert metodos == {1, 2, 3, 4, 5}
    assert {c["entradas"]["secao"]["vinculacao"] for c in verif} == {0, 1, 2}
    fs = [c["saida"]["fsMin"] for c in verif]
    assert any(f < 1 for f in fs) and any(f >= 1 for f in fs) and 0 in fs  # passa, não passa, não resiste ao Nd
    assert any(c["saida"]["erros"][0][0] for c in verif)  # erro "não resiste ao Nd" registrado
