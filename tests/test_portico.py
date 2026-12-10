"""PI4a (docs/21): engine/portico.py — solver de pórtico plano × soluções fechadas, e o PÓRTICO 0X.ftl do usuário."""
import math
import sys
from pathlib import Path

import pytest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "engine"))
import portico as po  # noqa: E402

E, A, I = 3.0e7, 0.25, 0.0052


def _viga(L=6.0, apoio_j=(True, True, True), rot_i=False, rot_j=False, q=-10.0, n=1):
    nos = [po.No(L * k / n, 0.0) for k in range(n + 1)]
    nos[0].apoio = (True, True, True)
    nos[-1].apoio = apoio_j
    barras = [po.Barra(k, k + 1, E, A, I, rotula_i=rot_i and k == 0, rotula_j=rot_j and k == n - 1) for k in range(n)]
    return po.resolver(nos, barras, [], [po.CargaBarra(k, qy=q) for k in range(n)])


def test_balanco_carga_uniforme():
    L, q = 15.18, 4.94424
    nos = [po.No(0, 0, (True, True, True)), po.No(0, L)]
    r = po.resolver(nos, [po.Barra(0, 1, E, A, I)], [], [po.CargaBarra(0, qx=q)])
    assert abs(r.extremidades[0][2]) == pytest.approx(q * L * L / 2, rel=1e-12)       # M base = qL²/2
    assert r.deslocamentos[1][0] == pytest.approx(q * L ** 4 / (8 * E * I), rel=1e-12)  # flecha = qL⁴/8EI
    assert r.extremidades[0][5] == pytest.approx(0.0, abs=1e-9)


def test_biengastada():
    L, q = 6.0, -10.0
    r = _viga(L, q=q, n=2)
    assert r.extremidades[0][2] == pytest.approx(-q * L * L / 12, rel=1e-12)   # anti-horário na barra
    assert r.deslocamentos[1][1] == pytest.approx(q * L ** 4 / (384 * E * I), rel=1e-12)


def test_engastada_apoiada_e_rotula_equivalente():
    L, q = 6.0, -10.0
    apoiada = _viga(L, apoio_j=(False, True, False), q=q)
    rotulada = _viga(L, rot_j=True, q=q)              # engaste + rótula na ponta j = mesmo esquema
    assert apoiada.extremidades[0][2] == pytest.approx(-q * L * L / 8, rel=1e-12)
    assert rotulada.extremidades[0][2] == pytest.approx(-q * L * L / 8, rel=1e-12)
    assert rotulada.extremidades[0][5] == 0.0


def test_biela_rotulada_nas_duas_pontas_so_transmite_normal():
    nos = [po.No(0, 0, (True, True, True)), po.No(5, 0, (True, True, True))]
    r = po.resolver(nos, [po.Barra(0, 1, E, A, I, True, True)], [], [po.CargaBarra(0, qy=-2.0)])
    Ni, Vi, Mi, Nj, Vj, Mj = r.extremidades[0]
    assert Mi == 0.0 and Mj == 0.0 and Vi == pytest.approx(5.0) and Vj == pytest.approx(5.0)


def test_portico_viga_rigida_m_igual_ph_4():
    H, L, P = 4.0, 6.0, 10.0
    nos = [po.No(0, 0, (True, True, True)), po.No(0, H), po.No(L, H), po.No(L, 0, (True, True, True))]
    barras = [po.Barra(0, 1, E, A * 1e6, I), po.Barra(1, 2, E * 1e6, A, I), po.Barra(3, 2, E, A * 1e6, I)]  # PH/4: sem encurtamento
    r = po.resolver(nos, barras, [po.CargaNo(1, fx=P)], [])
    for k in (0, 2):
        assert abs(r.extremidades[k][2]) == pytest.approx(P * H / 4, rel=1e-5)
        assert abs(r.extremidades[k][5]) == pytest.approx(P * H / 4, rel=1e-5)


def test_equilibrio_global():
    e = po.portico_0x()
    e.pilares[1].carga_topo = 50.0
    e.pilares[0].momento_topo = 3.0
    nos, barras, cn, cb, _ = po._modelo(e, +1)
    r = po.resolver(nos, barras, cn, cb)
    fx = sum(c.qx * 15.18 for c in cb) + sum(c.fx for c in cn)
    fy = sum(c.fy for c in cn)
    assert sum(rr[0] for rr in r.reacoes) == pytest.approx(-fx, rel=1e-10)
    assert sum(rr[1] for rr in r.reacoes) == pytest.approx(-fy, rel=1e-10)


def test_ligacao_axialmente_rigida_formula_fechada():
    """Pilares iguais em balanço ligados por bielas rígidas: F_i = 3L/8·(q̄ − q_i) no topo."""
    e = po.portico_0x()
    e.a_viga = 1e6
    r = po.portico_cassol(e)
    L = 15.18
    q = [r.q_vento[0], 0.0, r.q_vento[1]]
    qm = sum(q) / 3
    for k in range(3):
        m = q[k] * L * L / 2 + 3 * L / 8 * (qm - q[k]) * L
        assert r.casos["vento →"][k].M_base * po.G == pytest.approx(m, rel=1e-6)


def test_portico_0x_igual_a_planilha():
    """Momentos do Ftool que o usuário levou para a REV.09: P1 37,47 e P2 22,73 tf·m (base); topo rotulado."""
    r = po.portico_cassol(po.portico_0x())
    assert r.q_vento == pytest.approx((4.94424, 2.82528), rel=1e-12)       # cargas do .ftl
    p1, p2, p3 = r.pior
    assert round(abs(p1.M_base), 2) == 37.47 and p1.caso == "vento →"
    assert round(abs(p2.M_base), 2) == 22.73
    assert round(abs(p3.M_base), 2) == 37.47 and p3.caso == "vento ←"      # simetria: o vento ao contrário
    assert all(abs(p.M_topo) < 1e-9 for p in r.pior)


def test_dois_sentidos_espelhados():
    r = po.portico_cassol(po.portico_0x())
    ida, volta = r.casos["vento →"], r.casos["vento ←"]
    for k in range(3):
        assert ida[k].M_base == pytest.approx(-volta[2 - k].M_base, rel=1e-9)


def test_excentricidade_gera_momento_no_topo():
    e = po.portico_0x()
    e.pilares[0].momento_topo = 2.0       # tf·m (RP6)
    e.pressao_vento = 0.0
    r = po.portico_cassol(e)
    p1 = r.casos["vento →"][0]
    assert p1.M_topo == pytest.approx(2.0, rel=1e-6) or p1.M_topo == pytest.approx(-2.0, rel=1e-6)
    assert math.isfinite(p1.M_base)


def test_golden_portico_reproduz():
    import json
    g = json.loads((Path(__file__).parent / "golden" / "portico_casos.json").read_text(encoding="utf-8"))
    for c in g:
        ent = dict(c["entrada"])
        ent["pilares"] = [po.PilarPortico(**p) for p in ent["pilares"]]
        r = po.portico_cassol(po.EntradaPortico(**ent))
        for k, p in enumerate(c["pior"]):
            assert r.pior[k].M_base == pytest.approx(p["M_base"], rel=1e-12, abs=1e-12), c["id"]
            assert r.pior[k].N == pytest.approx(p["N"], rel=1e-12, abs=1e-12), c["id"]


def test_vento_so_no_pilar_de_fachada_com_faixa_propria():
    """RP3 (2026-12-10): pilar interno (sem fachada) não recebe vento; o de fachada usa a faixa dele."""
    pil = [po.PilarPortico("P03", 0.0, 12.0, 0.5, 0.5), po.PilarPortico("P02", 22.5, 13.3, 0.4, 0.6, faixa_vento=11.25)]
    e = po.EntradaPortico(pil, faixa_vento=22.5, vento_inicio=False, vento_fim=True)
    nos, barras, cn, cb, _ = po._modelo(e, +1)
    assert [c.barra for c in cb] == [1]                                   # → : só o sotavento (P02)
    assert abs(cb[0].qx - 80 * po.G / 1000 * 11.25 * 0.4) < 1e-12
    nos, barras, cn, cb, _ = po._modelo(e, -1)
    assert [c.barra for c in cb] == [1]                                   # ← : P02 é barlavento
    assert abs(cb[0].qx + 80 * po.G / 1000 * 11.25 * 0.7) < 1e-12
    # padrão (os dois de fachada, sem faixa própria) = comportamento antigo
    e2 = po.EntradaPortico([po.PilarPortico("A", 0, 10, .5, .5), po.PilarPortico("B", 20, 10, .5, .5)], faixa_vento=9.0)
    _, _, _, cb2, q = po._modelo(e2, +1)
    assert [c.barra for c in cb2] == [0, 1] and cb2[0].qx == q[0] and cb2[1].qx == q[1]
