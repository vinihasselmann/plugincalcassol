"""Regra "Testar viga sem protensão" (último recurso, L e T — 2026-12-03). Garantias pedidas pelo usuário:
  1. Todo caso que passa hoje continua IDÊNTICO com a opção ligada (seção, armadura, mensagens, valores).
  2. A rodada 1 é o otimizador de sempre: o golden novo bate com os goldens antigos do otimizador L e T.
  3. Opção desligada → resultado da rodada 1, sem nenhuma alteração.
  4. A rodada 2 só aceita CA puro e só relaxa montagem_inf e a faixa; o resto continua exigido.
  5. V08 (rampa) passa só com barras, como na planilha à mão.
Golden: tests/golden/sem_protensao.json (python tests/gerar_golden_sem_protensao.py)."""
import dataclasses, json, os, sys

import pytest

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
sys.path.insert(0, AQUI)
from vpt_engine import EntradaVPT                     # noqa: E402
import vpl_otimizador as OL                           # noqa: E402
import vpt_otimizador as OT                           # noqa: E402
import sem_protensao as SP                            # noqa: E402
from test_vpl import _entrada as entrada_l            # noqa: E402
from gerar_golden_sem_protensao import ser, V08       # noqa: E402

G = json.load(open(os.path.join(AQUI, "golden", "sem_protensao.json"), encoding="utf-8"))
G_L = json.load(open(os.path.join(AQUI, "golden", "otimizador_casos.json"), encoding="utf-8"))
G_T = json.load(open(os.path.join(AQUI, "golden", "otimizador_vpt_casos.json"), encoding="utf-8"))
TODOS = [("L", c) for c in G["L"]] + [("T", c) for c in G["T"]]


@pytest.mark.parametrize("tip,caso", TODOS, ids=[f"{t}-{c['rotulo']}" for t, c in TODOS])
def test_quem_passa_hoje_fica_identico(tip, caso):
    if caso["rodada1"]["passou"]:
        assert caso["com_opcao"] == caso["rodada1"]


@pytest.mark.parametrize("tip,caso", TODOS, ids=[f"{t}-{c['rotulo']}" for t, c in TODOS])
def test_quem_nao_passa_ou_continua_igual_ou_passa_so_com_barras(tip, caso):
    r1, r2 = caso["rodada1"], caso["com_opcao"]
    if r1["passou"] or r2 == r1:
        return
    assert r2["passou"] and r2["modo"] == "CA"
    assert sum(r2["layout"]["cord"]) == 0
    assert r2["mensagem"].startswith(SP.ROTULO)
    ck = r2["calc"]["checks"]
    cfg = OL.Config() if tip == "L" else OT.ConfigT()
    assert all(ck[k] for k in cfg.checks if k != "montagem_inf")        # o resto continua exigido
    assert r2["calc"]["MRU"] / r2["calc"]["Msd"] >= cfg.mru_msd_min
    assert r2["calc"]["TX_passiva"] <= cfg.taxa_passiva_max_sem_protensao
    assert any(a.startswith("Testar viga sem protensão") for a in r2["avisos"])


def test_rodada1_e_o_otimizador_de_sempre():
    """O golden novo foi gerado pela rodada 1 = mesmos resultados dos goldens antigos (L e T)."""
    for c, a in zip(G["L"], G_L):
        r1 = c["rodada1"]
        assert (r1["passou"], r1["modo"], r1["mensagem"], r1["avisos"], r1["secoes_testadas"]) == \
               (a["passou"], a["modo"], a["mensagem"], a["avisos"], a["secoes_testadas"])
        assert r1.get("layout") == ({k: list(v) for k, v in a["layout"].items()} if a["layout"] else None)
    for c, a in zip(G["T"], G_T):
        r1 = c["rodada1"]
        assert c["rotulo"] == a["rotulo"]
        assert (r1["passou"], r1["modo"], r1["secao"], r1["mensagem"], r1["avisos"], r1["secoes_testadas"], r1.get("layout")) == \
               (a["passou"], a["modo"], a["secao"], a["mensagem"], a["avisos"], a["secoes_testadas"], a.get("layout"))


def test_casos_que_mudam_sao_so_os_esperados():
    """Lista fechada (conferida com o usuário): só NÃO PASSA → PASSA só com barras. Mudou algo aqui = parar e avisar."""
    mudam = [(t, c["rotulo"]) for t, c in TODOS if c["com_opcao"] != c["rodada1"]]
    assert mudam == [("T", "bw25_vao6"), ("T", "V08_rampa")]


def test_v08_rampa_passa_so_com_barras():
    c = next(c for c in G["T"] if c["rotulo"] == "V08_rampa")
    assert not c["rodada1"]["passou"]
    r = c["com_opcao"]
    assert r["passou"] and r["modo"] == "CA" and r["secao"] == "T45/25x40"
    assert r["layout"]["cord"] == [0, 0, 0] and r["layout"]["barras"] == [2, 0, 0] and r["layout"]["phi_barras"][0] == 20.0


def test_python_reproduz_o_golden_nos_casos_que_mudam():
    for tip, c in TODOS:
        if c["com_opcao"] == c["rodada1"]:
            continue
        if tip == "L":
            res = SP.dimensionar_l(entrada_l(c["entrada"]))
        else:
            res = SP.dimensionar_t(EntradaVPT(**c["entrada"]))
        assert ser(res) == c["com_opcao"]


def test_opcao_desligada_e_a_rodada1():
    e = EntradaVPT(**V08)
    a = SP.dimensionar_t(e, testar_sem_protensao=False)
    b = OT.dimensionar_t(e)
    assert ser(a) == ser(b) and not a.passou


def test_rodada2_nao_roda_se_a_rodada1_parou_antes_das_secoes():
    e = EntradaVPT(capa=-1)        # capa negativa: a rodada 1 para antes das seções (capa 6 deixou de ser inválida)
    r1 = OT.dimensionar_t(e)
    assert SP.rodada2_t(e, r1) is None
    assert ser(SP.dimensionar_t(e)) == ser(r1)


def test_config_relaxada_so_tira_montagem_inf_e_a_faixa():
    cl, ct = OL.Config(), OT.ConfigT()
    rl, rt = SP.config_relaxada_l(cl), SP.config_relaxada_t(ct)
    assert set(cl.checks) - set(rl.checks) == {"montagem_inf"} and rl.tol_c143 == float("inf")
    assert set(ct.checks) - set(rt.checks) == {"montagem_inf"} and rt.tol_faixa == float("inf")
    assert dataclasses.replace(rl, checks=cl.checks, tol_c143=cl.tol_c143) == cl
    assert dataclasses.replace(rt, checks=ct.checks, tol_faixa=ct.tol_faixa) == ct
