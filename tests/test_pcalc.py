"""Réplica Python do P-Calc 1.4 (engine/pcalc_engine.py) × golden do próprio programa (tests/golden/pcalc_casos.json).

Tolerância relativa 1e-9 (CLAUDE.md); na prática o erro é ≤ 2e-15. Os dimensionamentos automáticos mais pesados
(1–3 min cada em Python) só rodam com PCALC_LENTO=1.
"""
import json
import os
import sys
from pathlib import Path

import pytest

RAIZ = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(RAIZ / "engine"))
import pcalc_engine as pe  # noqa: E402

CASOS = json.loads((RAIZ / "tests" / "golden" / "pcalc_casos.json").read_text(encoding="utf-8"))["casos"]
VERIF = [c for c in CASOS if c["modo"] == "verificar"]
DIM = [c for c in CASOS if c["modo"] == "dimensionar"]
DIM_RAPIDOS = {"Dim-30x30-L400", "Dim-40x40-L1000", "Dim-50x50-M3"}
TOL = 1e-9


def _iguais(a, b, caminho=""):
    if isinstance(b, list):
        assert isinstance(a, list) and len(a) == len(b), f"{caminho}: tamanho {a!r:.80} × {b!r:.80}"
        for i, (x, y) in enumerate(zip(a, b)):
            _iguais(x, y, f"{caminho}[{i}]")
    elif isinstance(b, float) and not isinstance(b, bool):
        assert a == pytest.approx(b, rel=TOL, abs=1e-12), f"{caminho}: {a} × {b}"
    else:
        assert a == b, f"{caminho}: {a!r} × {b!r}"


@pytest.mark.parametrize("caso", VERIF, ids=[c["id"] for c in VERIF])
def test_verificacao_igual_ao_pcalc(caso):
    d = pe.verificar(pe.dados_de_entradas(caso["entradas"]))
    r, e = d.resultados, d.resultados.esforcos
    meu = {
        "nsd": e[0], "msxd": e[1], "msyd": e[2], "msxd2": e[3], "msyd2": e[4], "fs": e[5], "teta": e[6],
        "momentoMin": r.momentoMin, "fsMin": r.fsMin, "combFsMin": r.combFsMin,
        "eiSecX1": r.eiSecX1, "eiSecX2": r.eiSecX2, "eiSecY1": r.eiSecY1, "eiSecY2": r.eiSecY2,
        "curvasMr": r.curvasMr,
        "erros": [[d.erros.nrd[i], d.erros.ord2[i], d.erros.ord2_mmin[i]] for i in range(len(d.esforcos))],
    }
    for chave, esperado in caso["saida"].items():
        _iguais(meu[chave], esperado, chave)


@pytest.mark.parametrize("caso", DIM, ids=[c["id"] for c in DIM])
def test_dimensionamento_igual_ao_pcalc(caso):
    if caso["id"] not in DIM_RAPIDOS and not os.environ.get("PCALC_LENTO"):
        pytest.skip("dimensionamento pesado em Python — rodar com PCALC_LENTO=1")
    d = pe.dimensionar(pe.dados_de_entradas(caso["entradas"]))
    assert d.resultados.iCustoMin == caso["saida"]["iCustoMin"]
    for meu, ouro in zip(d.resultados.resultadoAs, caso["saida"]["opcoes"]):
        m = dict(zip(("barras", "fi", "nLadoX", "nLadoY", "dl", "obs"), meu))
        for chave, esperado in ouro.items():
            if isinstance(esperado, float):
                assert m[chave] == pytest.approx(esperado, rel=TOL)
            elif chave == "barras" and esperado is not None:
                _iguais(m[chave], [[float(v) for v in b] for b in esperado], chave)
            else:
                assert m[chave] == esperado, chave


@pytest.mark.parametrize("caso", [c for c in VERIF if c["id"] != "P1-arquivo"],
                         ids=[c["id"] for c in VERIF if c["id"] != "P1-arquivo"])
def test_secao_igual_a_tela_geometria(caso):
    s = caso["entradas"]["secao"]
    minha = pe.secao_retangular(s["hx"], s["hy"], s["vinculacao"], s["l"])
    for k, campo in (("xm", "xm"), ("ym", "ym"), ("ix", "ix"), ("iy", "iy"), ("l", "l"), ("areaAc", "areaAc"),
                     ("lambdaX", "lambdaX"), ("lambdaY", "lambdaY"), ("lambdaMax", "lambdaMax")):
        assert getattr(minha, campo) == s[k], k


def test_armacao_da_tela_igual_ao_p1():
    c = next(c for c in CASOS if c["id"] == "P1-arquivo")
    sec = pe.secao_retangular(60, 60, 1, 1518)
    assert pe.armacao_tela(sec, 5, 5, 5.0, 2.5) == c["entradas"]["barras"]


def test_formatar_como_o_java():
    assert pe.formatar(3045.25, 1) == "3045.3"   # HALF_UP (Python arredondaria para 3045.2)
    assert pe.formatar(5600.0, 1) == "5600"
    assert pe.formatar(-0.01, 1) == "0"
