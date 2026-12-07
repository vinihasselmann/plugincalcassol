"""Gera tests/golden/otimizador_vpt_casos.json — saída de referência do otimizador VP-T (etapa T5),
base de paridade do porte C# (T6). Rodar só quando o motor/regras da T mudarem de propósito.

Uso: python tests/gerar_golden_otimizador_vpt.py
"""
import json, os, sys, time

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
from vpt_engine import EntradaVPT, CORD_ZERO_T                  # noqa: E402
from vpt_otimizador import dimensionar_t                         # noqa: E402

# (rótulo, kwargs de EntradaVPT) — seção modelada, vão, lajes, cargas, CAA, engaste…
CASOS = [
    ("modelo_revit_V02_T45", dict(vao=6.22, bw=40, h1=25, h3=10, laje_e="LP20", laje_d="LP20", vao_laje_e=7.5, vao_laje_d=7.5, uso="comercial")),
    ("exemplo_planilha", dict()),
    ("bw25_vao6", dict(vao=6.0, bw=25, h1=25, h3=10, laje_e="LP15", laje_d="LP15", vao_laje_e=5.0, vao_laje_d=5.0, rev_e=100, rev_d=100, acd_e=200, acd_d=200)),
    ("bw25_vao12_nao_passa", dict(vao=12.0, bw=25, h1=25, h3=20, laje_e="LP50", laje_d="LP50", vao_laje_e=12.0, vao_laje_d=12.0, acd_e=1000, acd_d=1000)),
    ("bw30_vao8", dict(vao=8.0, bw=30, h1=35, h3=10, laje_e="LP20", laje_d="LP26,5", vao_laje_e=7.0, vao_laje_d=9.0)),
    ("bw30_vao10_capa7", dict(vao=10.0, bw=30, h1=45, h3=10, capa=7, laje_e="LP26,5", laje_d="LP26,5", vao_laje_e=9.0, vao_laje_d=9.0)),
    ("bw40_vao7_reduzir", dict(vao=7.0, bw=40, h1=55, h3=20, laje_e="LP20", laje_d="LP20", vao_laje_e=6.0, vao_laje_d=6.0, acd_e=200, acd_d=200)),
    ("bw40_vao11", dict(vao=11.0, bw=40, h1=45, h3=15, laje_e="LP32", laje_d="LP32", vao_laje_e=10.0, vao_laje_d=10.0)),
    ("bw40_vao12_CAA4", dict(caa="IV", vao=12.0, bw=40, h1=55, h3=15, laje_e="LP32", laje_d="LP26,5", vao_laje_e=10.0, vao_laje_d=8.0)),
    ("bw40_lajes_dif", dict(vao=9.0, bw=40, h1=35, h3=15, laje_e="LP15", laje_d="LP40", vao_laje_e=5.0, vao_laje_d=12.0)),
    ("bw40_uma_laje_curta", dict(vao=8.5, bw=40, h1=35, h3=10, laje_e="LP26,5", laje_d="LP26,5", vao_laje_e=10.0, vao_laje_d=3.0)),
    ("bw40_engaste_esq", dict(vao=10.0, bw=40, h1=45, h3=15, eng_e=1, laje_e="LP26,5", laje_d="LP26,5", vao_laje_e=9.0, vao_laje_d=9.0)),
    ("bw40_engaste_dois", dict(vao=11.0, bw=40, h1=45, h3=15, eng_e=1, eng_d=1, laje_e="LP32", laje_d="LP32", vao_laje_e=9.0, vao_laje_d=9.0)),
    ("bw40_parede", dict(vao=8.0, bw=40, h1=35, h3=15, h_par=3, laje_e="LP20", laje_d="LP20", vao_laje_e=8.0, vao_laje_d=8.0)),
    ("bw40_garagem_capa10", dict(vao=9.6, bw=40, h1=45, h3=10, capa=10, uso="garagem", laje_e="LP26,5", laje_d="LP26,5", vao_laje_e=8.0, vao_laje_d=8.0, acd_e=500, acd_d=500)),
    ("bw50_vao13", dict(vao=13.0, bw=50, h1=55, h3=15, laje_e="LP40", laje_d="LP40", vao_laje_e=12.0, vao_laje_d=12.0)),
    ("bw50_vao14_pesado", dict(vao=14.0, bw=50, h1=65, h3=20, laje_e="LP50", laje_d="LP50", vao_laje_e=14.0, vao_laje_d=14.0, acd_e=500, acd_d=500)),
    ("bw50_residencial", dict(vao=9.0, bw=50, h1=45, h3=10, uso="residencial", laje_e="LP20", laje_d="LP26,5", vao_laje_e=7.0, vao_laje_d=7.0)),
    ("modelada_fora_catalogo", dict(vao=8.0, bw=40, h1=40, h3=12, laje_e="LP20", laje_d="LP20", vao_laje_e=7.0, vao_laje_d=7.0)),
    ("capa_6", dict(capa=6)),                 # 2026-12-07: capa livre (trava 5/7/10 removida)
    ("capa_negativa", dict(capa=-1)),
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
        out["calc"] = {k: r[k] for k in ("Msd", "MRU", "Vsd", "VRd2", "C228", "H223", "TX_passiva", "TX_prot")}
        out["calc"]["MRU_Msd"] = r["MRU"] / r["Msd"]
    return out


def main():
    saida = []
    for rotulo, kw in CASOS:
        t = time.perf_counter()
        res = dimensionar_t(EntradaVPT(**kw))
        seg = time.perf_counter() - t
        saida.append(serializar(rotulo, kw, res, seg))
        print(f"{rotulo:28s} {'PASSA' if res.passou else 'NÃO PASSA':9s} {res.secao.nome if res.secao else '-':12s} "
              f"{res.mensagem[:60]:60s} {seg:5.1f}s")
    gp = os.path.join(AQUI, "golden", "otimizador_vpt_casos.json")
    json.dump(saida, open(gp, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("golden salvo em", gp)


if __name__ == "__main__":
    main()
