"""Motor da calha J (engine/vpj_engine.py — cópia independente do motor da L, fase CL2, 2026-12-08).
  • 40 casos J/U recalculados no Excel na planilha nova VP-J (tests/golden/vpj_casos.json) — tolerância 1e-9;
  • J60-40x60 padrão da planilha (valores salvos pelo Excel na planilha VP-J gerada — docs/02-planilha-VPJ.md);
  • a cópia só difere do motor da L nas linhas marcadas "J:" (canal, lajes dos dois lados, SC, água, bf.eq).
J1 (2026-12-09, docs/20): a cobertura W saiu da J — lajes nos dois lados (só carga) + SC-G1/SC-G2/SC-Q; Excel revalidado."""
import difflib, os, sys

import json
import pytest

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
from vpj_engine import EntradaVPJ, CamadaCord, CamadaBarra, CargaPontual, LAJES, calcular   # noqa: E402

GOLDEN = json.load(open(os.path.join(AQUI, "golden", "vpj_casos.json"), encoding="utf-8"))


def entrada(d):
    d = dict(d)
    d["cord"] = [CamadaCord(**c) for c in d["cord"]]
    d["cord_sup"] = CamadaCord(**d["cord_sup"])
    d["barras"] = [CamadaBarra(**b) for b in d["barras"]]
    d["barra_sup"] = CamadaBarra(**d["barra_sup"])
    d["pontuais"] = [CargaPontual(**p) for p in d["pontuais"]]
    return EntradaVPJ(**d)


@pytest.mark.parametrize("caso", GOLDEN, ids=[f"caso{i:02d}" for i in range(len(GOLDEN))])
def test_motor_j_igual_excel(caso):
    r = calcular(entrada(caso["entrada"]))
    for k, v in caso["excel"].items():
        assert r[k] == pytest.approx(v, rel=1e-9, abs=1e-9), k


def test_golden_cobre_lajes_sc_lado_maior_e_capa():
    es = [c["entrada"] for c in GOLDEN]
    assert {e["laje_e"] for e in es} | {e["laje_d"] for e in es} == set(LAJES)
    assert any(e["laje_e"] == "0" and e["laje_d"] == "0" for e in es)          # calha sem laje
    assert any(e["laje_e"] != "0" and e["laje_d"] != "0" for e in es)          # U central
    assert any(e["laje_e"] == "0" and e["vao_laje_e"] > 0 for e in es)         # "0" com vão: a capa ainda carrega
    assert any(e["sc_g1"] > 0 and e["sc_g2"] > 0 and e["sc_q"] > 0 for e in es)
    assert {e["capa_laje"] for e in es} >= {0, 5}
    assert any(e["h_maior"] > e["h"] for e in es) and any(e["capa"] > 0 for e in es)
    assert any(all(c["motor"]["checks"].values()) for c in GOLDEN)


def test_j60_40x60_padrao_da_planilha():
    """Planilha VP-J gerada (padrões, valores salvos pelo Excel): J60-40x60, vão 10,99, LP20 vão 7,5 só à esquerda
    (rev 200, acd 300, capa das lajes 5), 6 Ø12,7 — não passa na flexão (é só o modelo da planilha)."""
    r = calcular(EntradaVPJ())
    esperado = {"bf": 17, "lp": 18, "ac": 1986, "pp_viga": 0.4965, "pp_e": 290, "pp_d": 0, "cap": 150,
                "g1": 1.584, "g2": 1.3125, "q": 1.1664, "cg": 25.622356495468278, "ix": 495245.4278227628,
                "Msd": 83.48411097075, "MRU": 63.74989197188995, "C143": -151.8531662941481,
                "TX_passiva": 115.74973481082058, "TX_prot": 23.389123867069486, "custo": 483.93607799999995,
                "Vsd": 30.385481699999996, "VRd2": 151.2498461538462}
    for k, v in esperado.items():
        assert r[k] == pytest.approx(v, rel=1e-12, abs=1e-12), k
    assert not r["checks"]["elu_flexao"]


def test_lajes_dos_dois_lados_somam_e_sc_entram_como_na_i():
    """Laje igual dos dois lados = o dobro da parcela da laje; SC-G1 → g1, SC-G2 → g2 (fora de E78), SC-Q → q."""
    um = calcular(EntradaVPJ())
    dois = calcular(EntradaVPJ(laje_d="LP20", vao_laje_d=7.5, rev_d=200, acd_d=300))
    for k, sem in (("g1", um["pp_viga"]), ("q", um["a_canal"] / 1e4)):
        assert dois[k] - sem == pytest.approx(2 * (um[k] - sem))
    sc = calcular(EntradaVPJ(sc_g1=0.3, sc_g2=0.2, sc_q=0.1))
    assert (sc["g1"] - um["g1"], sc["g2"] - um["g2"], sc["q"] - um["q"]) == pytest.approx((0.3, 0.2, 0.1))
    sem = calcular(EntradaVPJ(laje_e="0", vao_laje_e=0, rev_e=0, acd_e=0))
    assert sem["g1"] == pytest.approx(sem["pp_viga"]) and sem["q"] == pytest.approx(sem["a_canal"] / 1e4)


def test_copia_so_difere_da_l_nas_linhas_j():
    """Fora da entrada, cada linha diferente do motor da L (que continua intocado — test_vpl_intocavel.py) é marcada "J:"
    ou é a lista de saídas novas; nenhuma fórmula de protensão/ELS/ELU/cisalhamento muda."""
    def corpo(arq):
        s = open(os.path.join(AQUI, "..", "engine", arq), encoding="utf-8").read()
        return s.split("def calcular(", 1)[1].replace("EntradaVPL", "Entrada").replace("EntradaVPJ", "Entrada").splitlines()
    novas = [l for l in difflib.ndiff(corpo("vpl_engine.py"), corpo("vpj_engine.py")) if l.startswith("+ ")]
    fora = [l for l in novas if "# J:" not in l and "J: " not in l
            and not l.strip("+ ").startswith(("bf=bf", "bw, bc, h", "# J"))]
    assert fora == [], fora
    removidas = [l[2:].strip() for l in difflib.ndiff(corpo("vpl_engine.py"), corpo("vpj_engine.py")) if l.startswith("- ")]
    assert len(removidas) == 9, removidas          # bw/bf, laje, bf.eq, C75, C77, E39, C78, E78, C79
