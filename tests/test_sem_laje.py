"""SL1 (docs/19-plano-sem-laje.md): laje "0" (sem laje) nos motores T e I = linha 0 da tabela de lajes da planilha
(VP-T N66:Q66, VP-I N62:Q62). Acrescentar a linha não muda nenhum caso com LP (goldens intactos — test_vpt*/test_vpi*)."""
import dataclasses
import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "engine"))

import vpi_engine as I  # noqa: E402
import vpt_engine as T  # noqa: E402

SEM_E = dict(laje_e="0", vao_laje_e=0, rev_e=0, acd_e=0)
SEM_D = dict(laje_d="0", vao_laje_d=0, rev_d=0, acd_d=0)


def _finito(r):
    ruins = [k for k, v in r.items() if isinstance(v, float) and not math.isfinite(v)]
    assert not ruins, ruins


def test_linha_zero_igual_a_planilha():
    assert T.LAJES_T["0"] == (0, 0, 0)
    assert I.LAJES_I["0"] == (0, 0, 0)
    assert list(T.LAJES_T)[0] == "0" and list(I.LAJES_I)[0] == "0"   # mesma ordem da planilha


def test_T_sem_laje_nos_dois_lados_so_peso_proprio():
    e = dataclasses.replace(T.EntradaVPT(), **SEM_E, **SEM_D)
    r = T.calcular(e)
    _finito(r)
    assert r["C121"] == r["C119"]                  # g1 = só o peso próprio da viga
    assert r["C125"] == 0                          # q = 0 (sem acidental de laje)
    assert r["C84"] == 0                           # hs = menor laje − hc = 0 (hc = 0)


def test_T_sem_laje_de_um_lado():
    r = T.calcular(dataclasses.replace(T.EntradaVPT(), **SEM_D))
    _finito(r)
    assert r["C84"] == -T.EntradaVPT().hc          # como a planilha: menor laje (0) − hc (pendência SL-d se hc > 0)


def test_I_sem_laje_nos_dois_lados_so_peso_proprio_e_cargas_digitadas():
    e = dataclasses.replace(I.EntradaVPI(), **SEM_E, **SEM_D, sc_g1=0.5, sc_g2=0.2, sc_q=0.3)
    r = I.calcular(e)
    _finito(r)
    assert math.isclose(r["C112"], r["C110"] + 0.5)   # g1 = pp + carga distribuída digitada
    assert math.isclose(r["C116"], 0.3)               # q = só a digitada


def test_I_sem_laje_de_um_lado_mantem_a_maior_laje():
    r = I.calcular(dataclasses.replace(I.EntradaVPI(), **SEM_D))
    _finito(r)
    assert r["C79"] == I.LAJES_I[I.EntradaVPI().laje_e][1]   # C79 = MAIOR(L63:L64)


# ---------------- SL2: goldens do Excel 16 (40 casos T + 40 casos I sem laje, 0 diferenças) ----------------
import json  # noqa: E402

import pytest  # noqa: E402

AQUI = os.path.dirname(os.path.abspath(__file__))


def _carregar(nome):
    return json.load(open(os.path.join(AQUI, "golden", nome), encoding="utf-8"))


def _entrada(mod, sufixo, d):
    d = dict(d)
    cord, barra, pont = (getattr(mod, f"CamadaCord{sufixo}"), getattr(mod, f"CamadaBarra{sufixo}"),
                         getattr(mod, f"CargaPontual{sufixo}"))
    d["cord"] = [cord(**c) for c in d["cord"]]
    d["cord_sup"] = cord(**d["cord_sup"])
    d["barras"] = [barra(**b) for b in d["barras"]]
    d["barra_sup"] = barra(**d["barra_sup"])
    d["pontuais"] = [pont(**p) for p in d.get("pontuais", [])] or [pont(), pont()]
    return getattr(mod, f"EntradaVP{sufixo}")(**d)


GOLDENS = [(T, "T", {"DT118", "H47"}, c) for c in _carregar("vpt_sem_laje_casos.json")] + \
          [(I, "I", {"DT109", "H52", "H51"}, c) for c in _carregar("vpi_sem_laje_casos.json")]
COMPLETOS = [(T, "T", c) for c in _carregar("vpt_sem_laje_motor_completo.json")] + \
            [(I, "I", c) for c in _carregar("vpi_sem_laje_motor_completo.json")]


def test_goldens_cobrem_as_variantes():
    for suf in ("T", "I"):
        ent = [c["entrada"] for m, s, _, c in GOLDENS if s == suf]
        assert len(ent) == 40
        assert sum(e["laje_e"] == "0" and e["laje_d"] == "0" for e in ent) == 20
        assert sum((e["laje_e"] == "0") != (e["laje_d"] == "0") for e in ent) == 20


@pytest.mark.parametrize("i", range(len(GOLDENS)))
def test_sem_laje_golden_excel(i):
    mod, suf, informativas, caso = GOLDENS[i]
    e = _entrada(mod, suf, caso["entrada"])
    r = mod.calcular(e)
    for k, xv in caso["excel"].items():
        mv = r[k]
        if k in informativas:
            assert abs(xv - mv) <= 20 * e.vao / 100 + 1 + 1e-9, (k, xv, mv)
        elif isinstance(xv, (int, float)) and not isinstance(xv, bool):
            assert mv == pytest.approx(xv, rel=1e-9, abs=1e-9), (k, xv, mv)
        else:
            assert mv == xv, (k, xv, mv)


@pytest.mark.parametrize("i", range(len(COMPLETOS)))
def test_sem_laje_regressao_motor(i):
    mod, suf, caso = COMPLETOS[i]
    r = mod.calcular(_entrada(mod, suf, caso["entrada"]))
    for k, v in caso["motor"].items():
        if isinstance(v, float):
            assert r[k] == pytest.approx(v, rel=1e-12, abs=1e-12), k
        else:
            assert r[k] == v, k


def test_regra_excel_na_subtracao_do_servico():
    """C217 (T) / C210 (I) = momento de serviço − momento da fase pré-moldada: sem laje os dois são quase iguais e o Excel
    devolve 0 exato (regra _sub_excel, ≤ 7 ULPs) — antes da SL2 o motor dava ±1e-15."""
    e = _entrada(T, "T", GOLDENS[0][3]["entrada"])
    r = T.calcular(e)
    assert r["C217"] == 0 or abs(r["C217"]) > 1e-12


# ----------------------------------------------------------------------------------------------------------------
# SL3 — otimizadores T/I com laje "0" (golden próprio: tests/gerar_golden_otimizador_sem_laje.py) + SL-c (cargas
# distribuídas digitadas na T, extensão nossa como na I) + SL-e (capa simbólica 0,001 na T sem laje dos dois lados)
# ----------------------------------------------------------------------------------------------------------------
import json  # noqa: E402

import pytest  # noqa: E402
import vpi_otimizador as OI  # noqa: E402
import vpt_otimizador as OT  # noqa: E402

_GD = os.path.join(os.path.dirname(os.path.abspath(__file__)), "golden")
OTIM = ([("T", c) for c in json.load(open(os.path.join(_GD, "otimizador_vpt_sem_laje.json"), encoding="utf-8"))]
        + [("I", c) for c in json.load(open(os.path.join(_GD, "otimizador_vpi_sem_laje.json"), encoding="utf-8"))])


@pytest.mark.parametrize("tip,caso", OTIM, ids=[c["rotulo"] for _, c in OTIM])
def test_otimizador_sem_laje_paridade_golden(tip, caso):
    if tip == "T":
        res, cfg, ok = OT.dimensionar_t(T.EntradaVPT(**caso["entrada"])), OT.ConfigT(), OT.aprovado_t
    else:
        res, cfg, ok = OI.dimensionar_i(I.EntradaVPI(**{"b_capa": 40, **caso["entrada"]})), OI.ConfigI(), OI.aprovado_i
    assert res.passou == caso["passou"]
    assert res.modo == caso["modo"]
    assert (res.secao.nome if res.secao else None) == caso["secao"]
    assert res.secoes_testadas == caso["secoes_testadas"]
    assert res.mensagem == caso["mensagem"]
    assert res.avisos == caso["avisos"]
    assert res.entrada.capa == caso["capa_calculo"]
    L = res.layout
    assert [list(L.cord), list(L.barras), list(L.phi_barras)] == [
        caso["layout"]["cord"], caso["layout"]["barras"], caso["layout"]["phi_barras"]]
    for k, v in caso["calc"].items():
        val = res.calc["MRU"] / res.calc["Msd"] if k == "MRU_Msd" else res.calc[k]
        assert val == pytest.approx(v, rel=1e-9)
    if res.passou:
        assert ok(res.calc, res.layout, cfg)


def test_T_capa_simbolica_so_sem_laje_dos_dois_lados_e_capa_zero():
    assert T.CAPA_ZERO_T == 0.001
    with pytest.raises(ZeroDivisionError):           # a planilha também quebra (#DIV/0!) — SL-e
        T.calcular(dataclasses.replace(T.EntradaVPT(), capa=0, **SEM_E, **SEM_D))
    _finito(T.calcular(dataclasses.replace(T.EntradaVPT(), capa=T.CAPA_ZERO_T, **SEM_E, **SEM_D)))
    # um lado só sem laje com capa 0: o otimizador não troca a capa
    res = OT.dimensionar_t(T.EntradaVPT(vao=6.0, bw=40, h1=25, h3=10, capa=0, laje_e="LP20", vao_laje_e=6.0, **SEM_D))
    assert res.entrada.capa == 0 and OT.AVISO_CAPA_ZERO_T not in res.avisos


def test_T_cargas_distribuidas_sl_c_mesma_convencao_da_I():
    base = dataclasses.replace(T.EntradaVPT(), **SEM_E, **SEM_D)
    r0 = T.calcular(base)
    r = T.calcular(dataclasses.replace(base, sc_g1=1.0, sc_g2=0.5, sc_q=1.5))
    assert r["C121"] == pytest.approx(r0["C121"] + 1.0, rel=1e-15)    # g1 (pré-moldada, como C112 da I)
    assert r["C122"] == r0["C122"]
    assert r["C123"] == pytest.approx(r0["C123"] + 0.5, rel=1e-15)    # g3 (revestimento, como C114 da I)
    assert r["C125"] == pytest.approx(r0["C125"] + 1.5, rel=1e-15)    # q (como C116 da I)
    assert r["Msd"] > r0["Msd"]


def test_T_cargas_distribuidas_zero_nao_mudam_nada():
    a = T.calcular(T.EntradaVPT())
    b = T.calcular(T.EntradaVPT(sc_g1=0, sc_g2=0, sc_q=0))
    assert {k: v for k, v in a.items() if k != "checks"} == {k: v for k, v in b.items() if k != "checks"}
