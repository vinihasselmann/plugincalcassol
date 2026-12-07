"""Gera tests/golden/otimizador_vpi_casos.json — saída de referência do otimizador VP-I (etapa I5),
base de paridade do porte C# (I6). Rodar só quando o motor/regras da I mudarem de propósito.

Uso: python tests/gerar_golden_otimizador_vpi.py
"""
import json, os, sys, time

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
from vpi_engine import EntradaVPI                                 # noqa: E402
from vpi_otimizador import dimensionar_i, carregar_catalogo       # noqa: E402

_CAT = {s["nome"]: s for s in carregar_catalogo()["I"]}
_GEOM = ("bs", "bw", "ba", "h1", "h2", "h3", "h4", "h5")


def sec(nome, **kw):
    """kwargs de EntradaVPI com a geometria da seção do catálogo + o resto."""
    s = _CAT[nome]
    d = {k: s[k] for k in _GEOM}
    d.update(kw)
    return d


LAJE = lambda m, v, acd=500, rev=150: dict(laje_e=m, laje_d=m, vao_laje_e=v, vao_laje_d=v,  # noqa: E731
                                           acd_e=acd, acd_d=acd, rev_e=rev, rev_d=rev)

# (rótulo, kwargs de EntradaVPI)
CASOS = [
    ("viga01_caso_real", dict()),
    ("b40_vao10_I1_65", sec("I1-65x40", vao=10.0, **LAJE("LP20", 6.0, 300))),
    ("b40_vao14_I3_90", sec("I3-90x40", vao=14.0, **LAJE("LP26,5", 8.0))),
    ("b40_vao16_I4_100", sec("I4-100x40", vao=16.0, **LAJE("LP26,5", 9.0))),
    ("b40_vao11_reduzir", sec("I4-125x40", vao=11.0, **LAJE("LP20", 6.0, 200, 100))),
    ("b40_vao14_CAA4", sec("I3-95x40", caa="IV", vao=14.0, **LAJE("LP32", 9.0))),
    ("b40_lajes_dif", sec("I3-90x40", vao=13.0, laje_e="LP15", laje_d="LP40", vao_laje_e=5.0, vao_laje_d=12.0,
                          acd_e=300, acd_d=500)),
    ("b40_engaste_esq", sec("I3-90x40", vao=15.0, eng_e=1, **LAJE("LP26,5", 8.0))),
    ("b40_parede", sec("I3-90x40", vao=12.0, h_par=3, **LAJE("LP20", 8.0))),
    ("b40_garagem_capa7", sec("I3-90x40", vao=13.0, capa=7, uso="garagem", **LAJE("LP26,5", 8.0, 300))),
    ("b40_cargas_extras", sec("I3-90x40", vao=12.0, sc_g1=0.5, sc_g2=0.3, sc_q=0.8, **LAJE("LP20", 7.0))),
    ("b50_vao15_I4_110", sec("I4-110x50", vao=15.0, **LAJE("LP32", 10.0))),
    ("b50_vao18_pesado", sec("I6-130x50", vao=18.0, **LAJE("LP40", 12.0, 800))),
    ("b50_residencial", sec("I3-90x50", vao=12.0, uso="residencial", **LAJE("LP20", 7.0, 200))),
    ("b55_vao16_I6_120", sec("I6-120x55", vao=16.0, **LAJE("LP32", 10.0))),
    ("b55_vao20_pesado", sec("I6-140x55", vao=20.0, **LAJE("LP50", 14.0, 1000))),
    ("b40_vao9_leve", sec("I1-75x40", vao=9.0, **LAJE("LP20", 6.0, 300, 100))),
    ("b50_vao12_CAA3", sec("I3-95x50", caa="III", vao=12.0, **LAJE("LP20", 7.0, 300))),
    ("b55_vao12", sec("I6-120x55", vao=12.0, **LAJE("LP26,5", 8.0, 300))),
    ("modelada_fora_catalogo", dict(bs=40, bw=40, ba=12, h1=10, h2=8, h3=54, h4=8, h5=15, vao=12.0,
                                    **LAJE("LP20", 7.0))),
    ("b40_vao22_nao_passa", sec("I4-125x40", vao=22.0, **LAJE("LP50", 14.0, 1000))),
    ("capa_6", dict(capa=6)),                 # 2026-12-07: capa livre (trava 5/7/10 removida)
    ("capa_negativa", dict(capa=-1)),
    ("b60_sem_limite", dict(bs=60, bw=60, ba=30)),
]


def serializar(rotulo, kw, res, seg):
    out = {"rotulo": rotulo, "entrada": kw, "passou": res.passou, "modo": res.modo,
           "secao": res.secao.nome if res.secao else None, "secao_original": res.secao_original,
           "mensagem": res.mensagem, "secoes_testadas": res.secoes_testadas, "avisos": res.avisos,
           "segundos": round(seg, 2)}
    if res.layout:
        L = res.layout
        out["layout"] = {"cord": list(L.cord), "barras": list(L.barras), "phi_barras": list(L.phi_barras)}
    if res.calc:
        r = res.calc
        out["calc"] = {k: r[k] for k in ("Msd", "MRU", "Vsd", "VRd2", "C221", "TX_passiva", "TX_prot")}
        out["calc"]["MRU_Msd"] = r["MRU"] / r["Msd"]
    return out


def main():
    saida = []
    for rotulo, kw in CASOS:
        t = time.perf_counter()
        kw = {"b_capa": 40, **kw}            # RI9: padrão 40 (antes forçado na montagem; M1 — digitável por marca)
        res = dimensionar_i(EntradaVPI(**kw))
        seg = time.perf_counter() - t
        saida.append(serializar(rotulo, kw, res, seg))
        print(f"{rotulo:24s} {'PASSA' if res.passou else 'NÃO PASSA':9s} {res.secao.nome if res.secao else '-':11s} "
              f"{res.mensagem[:55]:55s} {seg:5.1f}s", flush=True)
    gp = os.path.join(AQUI, "golden", "otimizador_vpi_casos.json")
    json.dump(saida, open(gp, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("golden salvo em", gp)


if __name__ == "__main__":
    main()
