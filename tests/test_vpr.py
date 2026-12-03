"""Motor da R (engine/vpr_engine.py — cópia independente do motor da L, fase R1, 2026-12-03).
  • 40 casos R recalculados no Excel na própria planilha da L (tests/golden/vpr_casos.json) — tolerância 1e-9;
  • V11 da planilha à mão (planilha_mao/VIGA 11 - VAR 20X50, capa 5) — valores do Excel copiados aqui;
  • a cópia só difere do motor da L em dados (linha "0" das lajes e padrões): nenhuma fórmula diferente."""
import dataclasses, json, os, re, sys

import pytest

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
from vpr_engine import EntradaVPR, CamadaCord, CamadaBarra, CargaPontual, LAJES, calcular   # noqa: E402

GOLDEN = json.load(open(os.path.join(AQUI, "golden", "vpr_casos.json"), encoding="utf-8"))


def entrada(d):
    d = dict(d)
    d["cord"] = [CamadaCord(**c) for c in d["cord"]]
    d["cord_sup"] = CamadaCord(**d["cord_sup"])
    d["barras"] = [CamadaBarra(**b) for b in d["barras"]]
    d["barra_sup"] = CamadaBarra(**d["barra_sup"])
    d["pontuais"] = [CargaPontual(**p) for p in d["pontuais"]]
    return EntradaVPR(**d)


@pytest.mark.parametrize("caso", GOLDEN, ids=[f"caso{i:02d}" for i in range(len(GOLDEN))])
def test_motor_r_igual_excel(caso):
    r = calcular(entrada(caso["entrada"]))
    for k, v in caso["excel"].items():
        assert r[k] == pytest.approx(v, rel=1e-9, abs=1e-9), k


def test_golden_cobre_sem_protensao_com_protensao_parede_e_laje():
    es = [c["entrada"] for c in GOLDEN]
    assert any(e["cord"][1]["n"] == 0.01 for e in es) and any(e["cord"][0]["n"] >= 2 for e in es)
    assert any(e["h_par"] > 0 for e in es) and any(e["laje"] != "0" for e in es)
    assert all(e["bf"] == e["bw"] for e in es)
    assert all(e["bw"] >= 25 for e in es if e["cord"][0]["n"] >= 2)        # RR3


def test_v11_planilha_a_mao():
    """planilha_mao/VIGA 11 - VAR 20X50.xlsx (planilha da L, bf 20, laje 0, capa 5 — valores salvos pelo Excel)."""
    r = calcular(EntradaVPR(capa=5))
    esperado = {"Msd": 1.1368540625, "C143": -9.908088098562718, "H140": -42.752077461369765, "MRU": 2.8920117152329574,
                "Vsd": 0.8596250000000001, "VRd2": 69.5603076923077, "TX_passiva": 116.1292969046394, "TX_prot": 0.077418,
                "C131": 10.108899954933925, "C132": -9.822987954933925, "C142": 10.136817698562718,
                "ix": 213324.89913787553, "cg_f": 25, "custo": 223.8588053}
    for k, v in esperado.items():
        assert r[k] == pytest.approx(v, rel=1e-12, abs=1e-12), k


def test_padroes_da_r():
    e = EntradaVPR()
    assert (e.bw, e.bf, e.h, e.capa, e.laje, e.vao_laje, e.h_par) == (20, 20, 50, 0, "0", 0, 0)
    assert LAJES["0"] == (0, 0)
    assert sum(c.n for c in e.cord) > 0       # nunca todas as camadas de protensão zeradas (quebra a planilha)


def test_copia_so_difere_da_l_em_dados():
    """Fórmulas idênticas às do motor da L (que continua intocado — tests/test_vpl_intocavel.py)."""
    def corpo(arq):
        s = open(os.path.join(AQUI, "..", "engine", arq), encoding="utf-8").read()
        s = s.split("# Cálculo", 1)[1]                  # a partir do bloco de cálculo
        return re.sub(r"\bEntradaVP[LR]\b", "Entrada", s)
    assert corpo("vpr_engine.py") == corpo("vpl_engine.py")


def test_copia_csharp_so_difere_da_l_em_nomes_e_dados():
    """Core/Vigas/VPR (fase R3) = cópia de Core/Vigas/VPL: MotorVPR.cs e ResultadoVPR.cs idênticos após trocar os nomes."""
    base = os.path.join(AQUI, "..", "src", "Cassol.Dimensionamento.Core", "Vigas")
    ren = [(r"\bVigas\.VPL\b", "Vigas.VPR"), (r"\bTabelasVPL\b", "TabelasVPR"), (r"\bEntradaVPL\b", "EntradaVPR"),
           (r"\bResultadoVPL\b", "ResultadoVPR"), (r"\bMotorVPL\b", "MotorVPR"), (r"\bCargaPontual\b", "CargaPontualR"),
           (r"\bCamadaCord\b", "CamadaCordR"), (r"\bCamadaBarra\b", "CamadaBarraR")]
    for l, r in (("MotorVPL.cs", "MotorVPR.cs"), ("ResultadoVPL.cs", "ResultadoVPR.cs")):
        sl = open(os.path.join(base, "VPL", l), encoding="utf-8-sig").read()
        for a, b in ren:
            sl = re.sub(a, b, sl)
        sr = open(os.path.join(base, "VPR", r), encoding="utf-8-sig").read().split("\n", 2)[2]   # sem o cabeçalho "CÓPIA"
        assert sr.replace("\r\n", "\n") == sl.replace("\r\n", "\n"), r
