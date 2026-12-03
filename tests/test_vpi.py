"""Testes do motor VP-I (etapa I2).

- golden do Excel (tests/golden/vpi_casos.json, 40 casos recalculados no Excel 16): todas as células que o
  motor replica, tolerância relativa 1e-9;
- regressão do motor (vpi_motor_completo.json — base do porte C#);
- caso fixo = VIGA 01 (caso real salvo na planilha, I3-90x50), conferido contra os valores gravados pelo Excel;
- independência: vpi_engine não importa nada da VP-L nem da VP-T.
"""
import json
import os
import re
import sys
import warnings

import pytest

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
from vpi_engine import (EntradaVPI, CamadaCordI, CamadaBarraI, calcular, _sub_excel)  # noqa: E402

CELULA = re.compile(r"^[A-Z]{1,2}\d+$")
INFORMATIVAS = {"DT109", "H52", "H51"}
PLANILHA = os.path.join(AQUI, "..", "referencias", "VIGA 01 - VPI 50X90.xlsx")
GOLDEN = json.load(open(os.path.join(AQUI, "golden", "vpi_casos.json"), encoding="utf-8"))
COMPLETO = json.load(open(os.path.join(AQUI, "golden", "vpi_motor_completo.json"), encoding="utf-8"))


def _entrada(d):
    d = dict(d)
    d["cord"] = [CamadaCordI(**c) for c in d["cord"]]
    d["cord_sup"] = CamadaCordI(**d["cord_sup"])
    d["barras"] = [CamadaBarraI(**b) for b in d["barras"]]
    d["barra_sup"] = CamadaBarraI(**d["barra_sup"])
    return EntradaVPI(**d)


@pytest.mark.parametrize("i", range(len(GOLDEN)))
def test_golden_excel(i):
    caso = GOLDEN[i]
    e = _entrada(caso["entrada"])
    r = calcular(e)
    for k, xv in caso["excel"].items():
        mv = r[k]
        if k in INFORMATIVAS:
            assert abs(xv - mv) <= 20 * e.vao / 100 + 1 + 1e-9, (k, xv, mv)
        elif isinstance(xv, (int, float)) and not isinstance(xv, bool):
            assert mv == pytest.approx(xv, rel=1e-9, abs=1e-9), (k, xv, mv)
        else:
            assert mv == xv, (k, xv, mv)


@pytest.mark.parametrize("i", range(len(COMPLETO)))
def test_regressao_motor(i):
    caso = COMPLETO[i]
    r = calcular(_entrada(caso["entrada"]))
    for k, v in caso["motor"].items():
        if isinstance(v, float):
            assert r[k] == pytest.approx(v, rel=1e-12, abs=1e-12), k
        else:
            assert r[k] == v, k


def test_viga01_contra_valores_salvos_na_planilha():
    """O caso real VIGA 01 (planilha_mao = referencias): todas as células do motor = valores gravados pelo Excel."""
    openpyxl = pytest.importorskip("openpyxl")
    warnings.filterwarnings("ignore")
    ws = openpyxl.load_workbook(PLANILHA, data_only=True).worksheets[0]
    r = calcular(EntradaVPI())
    n = 0
    for k, mv in r.items():
        if not CELULA.match(k):
            continue
        xv = ws[k].value
        if isinstance(xv, (int, float)) and not isinstance(xv, bool):
            assert mv == pytest.approx(xv, rel=1e-12, abs=1e-12), (k, xv, mv)
        else:
            assert mv == xv, (k, xv, mv)
        n += 1
    assert n >= 240


def test_viga01_resultados():
    r = calcular(EntradaVPI())
    assert r["C49"] == 90 and r["C50"] == 120 and r["C37"] == 30 and r["C88"] == 2640   # h.v, h, bf, ac
    assert r["Msd"] == pytest.approx(208.2135, rel=1e-6)
    assert r["MRU_Msd"] == pytest.approx(1.1254963172183152, rel=1e-12)
    assert r["TX_passiva"] == pytest.approx(141.60094792378857, rel=1e-12)
    assert r["TX_prot"] == pytest.approx(35.54545454545455, rel=1e-12)
    assert r["C221"] == pytest.approx(-18.648568163888307, rel=1e-12)
    assert r["E221"] == "Excede" and r["J221"] == "Tensão ok"
    assert r["B295"].endswith("domínio II de ruptura")
    c = r["checks"]
    assert all(v for k, v in c.items() if k != "elsd_inf")


def test_regra_excel_subtracao():
    import struct
    def mais(x, k):
        return struct.unpack("<d", struct.pack("<q", struct.unpack("<q", struct.pack("<d", x))[0] + k))[0]
    a = 163.23639696000018
    assert _sub_excel(a, mais(a, 7)) == 0.0
    assert _sub_excel(a, mais(a, 8)) != 0.0


def test_independente_da_vpl_e_vpt():
    fonte = open(os.path.join(AQUI, "..", "engine", "vpi_engine.py"), encoding="utf-8").read()
    assert not re.search(r"^\s*(from|import)\s+(vpl_|vpt_)", fonte, flags=re.M)


def test_catalogo_vpi_alimenta_o_motor():
    """Toda seção do catálogo I roda no motor sem erro (com a armadura do caso real)."""
    cat = json.load(open(os.path.join(AQUI, "..", "engine", "catalogo_vpi.json"), encoding="utf-8"))["I"]
    for s in cat:
        e = EntradaVPI(bs=s["bs"], bw=s["bw"], ba=s["ba"], h1=s["h1"], h2=s["h2"], h3=s["h3"], h4=s["h4"],
                       h5=s["h5"], b_capa=40)
        r = calcular(e)
        assert r["C88"] / 1e4 == pytest.approx(s["area"], abs=1e-4)
        assert r["C49"] == s["h"]
