"""Otimizador dos pilares — regras rápidas (RP2, RP14). O golden completo (lento) é conferido pelo C# (OtimizadorPilarTests)."""
import json
import os
import sys

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
import pilar_levantamento as pl  # noqa: E402
import pilar_otimizador as o  # noqa: E402


def test_esforcos_como_digitados():
    e = o.esforcos_pcalc(157.16404, 129.3314, 0.0, 37.47230514236717)
    assert e == [[-157.16, 0.0, 0.0, 37.47, 3.75], [-129.33, 0.0, 0.0, 37.47, 3.75]]


def test_candidatas_10_em_10_pela_area():
    # PQ25: de 10 em 10, seção mínima 30x40
    assert [s.nome for s in o.candidatas(o.RegraSecoes(50, 60))] == ["50x50", "50x60", "60x50", "60x60"]
    todas = o.candidatas(o.RegraSecoes(lambda_max=None, proporcao_max=None))
    assert len(todas) == 63 and todas[0].nome == "30x40" and "30x30" not in [s.nome for s in todas]
    assert len(o.candidatas()) == 51                       # RP16: proporção ≤ 2 (sem altura, λ não filtra)
    # a regra antiga (5 em 5, sem lado mínimo) continua disponível (golden)
    c = [s.nome for s in o.candidatas(o.RegraSecoes(50, 60, 5, lado_maior_min_cm=None))]
    assert c == ["50x50", "50x55", "55x50", "50x60", "60x50", "55x55", "55x60", "60x55", "60x60"]


def test_face_minima_pelo_bw_da_viga():
    assert [s.nome for s in o.candidatas(o.RegraSecoes(20, 45).com_bw(22))] == ["30x40", "40x30", "40x40"]
    c = o.candidatas(o.RegraSecoes(20, 45).com_bw(32))              # 32 → próximo múltiplo de 10
    assert c[0].nome == "40x40" and all(min(s.b, s.h) >= 0.4 - 1e-9 for s in c)
    assert o.candidatas(o.RegraSecoes().com_bw(40))[0].nome == "40x40"
    assert o.candidatas(o.RegraSecoes(15))[0].nome == "20x40"       # piso absoluto 20; lado maior ≥ 40


def test_minimo_so_cresce():
    c = o.candidatas(o.RegraSecoes(30, 60), o.secao(40, 50))
    assert c[0].nome == "40x50" and all(s.b >= 0.4 - 1e-9 and s.h >= 0.5 - 1e-9 for s in c)


def test_area_da_secao_fora_da_bases():
    g = json.load(open(os.path.join(AQUI, "golden", "pilar_levantamento_casos.json"), encoding="utf-8"))[0]
    from gerar_golden_pilar_otimizador import _entradas
    lev, ob = _entradas(g["pilar"], g["obra"])
    a = pl.calcular(o.com_secao(lev, o.secao(50, 60)), ob)
    b = pl.calcular(pl.EntradaPilar(**{**lev.__dict__, "secao": "50x60"}), ob)
    assert abs(a["H7"] - b["H7"]) < 1e-12
    c = pl.calcular(o.com_secao(lev, o.secao(45, 55)), ob)
    assert 0 < c["H7"] < a["H7"]


def test_teto_padrao_250():
    assert o.TETO_TAXA == 250.0 and o.RegraSecoes().teto_taxa == 250.0
    cfg = json.load(open(os.path.join(AQUI, "..", "config", "padroes_pilares.json"), encoding="utf-8"))
    assert cfg["taxa_ca_max"] == 250


def test_rp16_esbeltez_e_proporcao():
    assert abs(o.esbeltez(25, 12.0) - 166.27687752661222) < 1e-9
    c = o.candidatas(o.RegraSecoes(), None, 12.0)          # P03 da 30.360: 12 m livres
    assert c[0].nome == "30x40"                            # √12·1200/140 = 29,7 → 30; mínimo 30x40
    assert all(max(s.b, s.h) <= 2 * min(s.b, s.h) + 1e-9 for s in c)
    assert all(o.esbeltez(min(s.b, s.h) * 100, 12.0) <= 140 + 1e-9 for s in c)
    assert "25x90" not in [s.nome for s in c] and "30x60" in [s.nome for s in c] and "30x70" not in [s.nome for s in c]
    assert o.candidatas(o.RegraSecoes().com_bw(40), None, 6.75)[0].nome == "40x40"
