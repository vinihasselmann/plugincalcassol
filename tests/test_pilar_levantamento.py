"""PI3 (docs/21): engine/pilar_levantamento.py × planilha REV.09 recalculada no Excel (golden de
tests/validar_excel_pilares.py --gravar-golden; 40 casos, 0 diferenças)."""
import json
import sys
from pathlib import Path

import pytest

RAIZ = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(RAIZ / "engine"))
import pilar_levantamento as pl  # noqa: E402

GOLDEN = json.loads((RAIZ / "tests" / "golden" / "pilar_levantamento_casos.json").read_text(encoding="utf-8"))


def _entradas(c):
    o = dict(c["obra"])
    o["lajes"] = [pl.LajeObra(**l) for l in o["lajes"]]
    o["arrimos"] = [pl.ArrimoObra(**a) for a in o["arrimos"]]
    o["vigas"] = [tuple(v) for v in o["vigas"]]
    p = dict(c["pilar"])
    for k in ("lajes", "vigas", "arrimos"):
        p[k] = [tuple(x) for x in p[k]]
    p["escada"], p["fechamento"] = tuple(p["escada"]), tuple(p["fechamento"])
    return pl.EntradaPilar(**p), pl.Obra(**o)


@pytest.mark.parametrize("i", range(len(GOLDEN)))
def test_igual_ao_excel(i):
    c = GOLDEN[i]
    p, obra = _entradas(c)
    m = pl.calcular(p, obra)
    m["RESUMO!E"], m["RESUMO!F"] = m["H8"], m["H7"]
    for k, xv in c["excel"].items():
        if xv is None and isinstance(m[k], Exception):      # #DIV/0! no Excel e no motor
            continue
        assert m[k] == pytest.approx(0.0 if xv is None else xv, rel=1e-12, abs=1e-12), k


def test_p1_da_obra_de_referencia():
    p, obra = _entradas(GOLDEN[0])
    m = pl.calcular(p, obra)
    assert m["H7"] == pytest.approx(157.16404) and m["H8"] == pytest.approx(129.3314)   # Fz máx / Fz mín
    assert m["RESUMO!D"] == 230                                                          # TAXA


@pytest.mark.parametrize("rho,taxa", [(0.0262, 230), (0.0224, 200), (0.000625, 30), (0.0275, 240), (0.0056, 60)])
def test_taxa_ca(rho, taxa):
    assert pl.taxa_ca(rho) == taxa


def test_sumifs_como_o_excel():
    assert pl.sumifs([10, 20, 40, 80, 160], [1, "1", None, "LP 20 ", "lp 20"], 1) == 30
    assert pl.sumifs([10, 20, 40, 80, 160], [1, "1", None, "LP 20 ", "lp 20"], "LP 20") == 160
    assert pl.sumifs([10, 20, 40, 80, 160], [1, "1", None, "LP 20 ", "lp 20"], None) == 0
