"""Testes do motor VP-T (etapa T2).

- golden do Excel (tests/golden/vpt_casos.json, 40 casos recalculados no Excel 16): todas as células que o
  motor replica, tolerância relativa 1e-9 (DT118/H47 informativas: ±1 ponto do diagrama);
- regressão do motor (vpt_motor_completo.json — base do porte C#);
- caso fixo = o exemplo salvo na planilha;
- independência: vpt_engine não importa nada da VP-L.
"""
import json
import os
import re
import sys

import pytest

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
from vpt_engine import (EntradaVPT, CamadaCordT, CamadaBarraT, calcular, _sub_excel)  # noqa: E402

CELULA = re.compile(r"^[A-Z]{1,2}\d+$")
INFORMATIVAS = {"DT118", "H47"}
GOLDEN = json.load(open(os.path.join(AQUI, "golden", "vpt_casos.json"), encoding="utf-8"))
COMPLETO = json.load(open(os.path.join(AQUI, "golden", "vpt_motor_completo.json"), encoding="utf-8"))


def _entrada(d):
    d = dict(d)
    d["cord"] = [CamadaCordT(**c) for c in d["cord"]]
    d["cord_sup"] = CamadaCordT(**d["cord_sup"])
    d["barras"] = [CamadaBarraT(**b) for b in d["barras"]]
    d["barra_sup"] = CamadaBarraT(**d["barra_sup"])
    return EntradaVPT(**d)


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


def test_exemplo_da_planilha():
    r = calcular(EntradaVPT())
    assert r["C45"] == 82 and r["C44"] == 50 and r["C34"] == 52           # h, h.p, bf
    assert r["Msd"] == pytest.approx(135.844629375, rel=1e-12)            # N123
    assert r["MRU"] == pytest.approx(135.75979568826094, rel=1e-12)       # C307
    assert r["Vsd"] == pytest.approx(59.711925, rel=1e-12)                # Q125
    assert r["TX_passiva"] == pytest.approx(114.9832891896596, rel=1e-12)  # C344
    assert r["TX_prot"] == pytest.approx(24.88435714285714, rel=1e-12)    # C346
    assert r["H47"] == 235
    assert r["B310"] == "Redimensionar"                                    # MRU/Msd 0,999
    assert r["E208"] == "Excede" and r["E228"] == "Excede" and r["J228"] == "Excede"
    assert r["checks"]["dominio"] and not r["checks"]["elu_flexao"]


def test_regra_excel_subtracao():
    # medida no Excel 16: até 7 ULPs → 0; 8 ULPs → diferença normal
    import struct
    def mais(x, k):
        return struct.unpack("<d", struct.pack("<q", struct.unpack("<q", struct.pack("<d", x))[0] + k))[0]
    a = 163.23639696000018
    assert _sub_excel(a, mais(a, 7)) == 0.0
    assert _sub_excel(a, mais(a, 8)) != 0.0
    assert _sub_excel(5.0, 3.0) == 2.0


def test_independente_da_vpl():
    fonte = open(os.path.join(AQUI, "..", "engine", "vpt_engine.py"), encoding="utf-8").read()
    assert not re.search(r"^\s*(from|import)\s+vpl_", fonte, flags=re.M)


def test_laje_lp265_t_usa_370():
    # T18: a VP-T segue a planilha T (370); a VP-L continua com 340 no vpl_engine (intocado)
    from vpt_engine import LAJES_T
    assert LAJES_T["LP26,5"] == (370, 27, 14)
