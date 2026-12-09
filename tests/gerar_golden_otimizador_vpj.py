"""Gera tests/golden/otimizador_vpj_casos.json — saída de referência do otimizador da calha J (fase CL3), base de paridade
do porte C# (CL4). Rodar só quando o motor/regras da J mudarem de propósito.

Uso: python tests/gerar_golden_otimizador_vpj.py
"""
import json, os, sys, time

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
from vpj_engine import CargaPontual, EntradaVPJ      # noqa: E402
from vpj_otimizador import ConfigJ, dimensionar_j    # noqa: E402

# (rótulo, kwargs de EntradaVPJ, kwargs de ConfigJ)
# J1 (2026-12-09): a cobertura W saiu da J — a reação das terças entra pelas SC-G1/SC-G2/SC-Q (W1: W37 vão 20 m, 1 lado =
# 0,67 / 0,58 / 0,25 tf/m; 2 lados = o dobro). Padrão: LP20 vão 7,5 só à esquerda.
W37_20 = dict(sc_g1=0.6668, sc_g2=0.58, sc_q=0.25)
SEM_LAJE = dict(laje_e="0", vao_laje_e=0, rev_e=0, acd_e=0)
CASOS = [
    ("J60_padrao_LP20_esq", dict(), {}),
    ("J_beirada_so_W37", dict(**SEM_LAJE, **W37_20), {}),
    ("U_lajes_dois_lados_e_W", dict(laje_d="LP20", vao_laje_d=7.5, rev_d=200, acd_d=300,
                                    sc_g1=1.3336, sc_g2=1.16, sc_q=0.5), {}),
    ("vao15_so_W", dict(vao=15, **SEM_LAJE, **W37_20), {}),
    ("lado_maior_90", dict(vao=8, h=80, h_maior=90), {}),
    ("canal_largo_modelada_fora", dict(canal_topo=30, canal_fundo=26, canal_prof=25, bw=45, h=70, h_maior=70), {}),
    ("vao6", dict(vao=6), {}),
    ("LP26_dir_vao10", dict(vao=10, **SEM_LAJE, laje_d="LP26,5", vao_laje_d=9, rev_d=150, acd_d=500), {}),
    ("zero_com_vao_capa7", dict(vao=9, laje_e="0", vao_laje_e=6, capa_laje=7), {}),
    ("caa3_garagem", dict(caa="III", uso="garagem", vao=9), {}),
    ("pontual", dict(vao=10, pontuais=[dict(x=4, g1=1.0, g2=0.5, q=0.5), dict(x=0, g1=0, g2=0, q=0)]), {}),
    ("capa5_bcapa40", dict(capa=5, b_capa=40, h=65, h_maior=65), {}),
    ("parede26", dict(vao=9, h_par=2.6), {}),
    ("nao_passa_limitado", dict(vao=18, laje_d="LP26,5", vao_laje_d=10, rev_d=200, acd_d=500), dict(bw_max=40, h_max=60)),
]


def main():
    saida = []
    for rot, kw, kc in CASOS:
        e = EntradaVPJ(**{k: v for k, v in kw.items() if k != "pontuais"})
        if "pontuais" in kw:
            e.pontuais = [CargaPontual(**p) for p in kw["pontuais"]]
        t = time.perf_counter()
        r = dimensionar_j(e, ConfigJ(**kc))
        seg = time.perf_counter() - t
        out = {"rotulo": rot, "entrada": kw, "config": kc, "passou": r.passou, "modo": r.modo,
               "secao": r.secao.tipo_revit if r.secao else None, "secao_original": r.secao_original,
               "mensagem": r.mensagem, "avisos": r.avisos, "secoes_testadas": r.secoes_testadas, "segundos": round(seg, 2)}
        if r.layout:
            L = r.layout
            out["layout"] = {"cord": list(L.cord), "barras": list(L.barras), "phi_barras": list(L.phi_barras)}
            out["calc"] = {k: r.calc[k] for k in ("Msd", "MRU", "Vsd", "VRd2", "C143", "H140", "TX_passiva", "TX_prot")}
        saida.append(out)
        print(f"{rot:28s} {'PASSA' if r.passou else 'NÃO':5s} {r.modo:2s} {out['secao'] or '-':14s} {r.mensagem[:50]} {seg:.1f}s")
    gp = os.path.join(AQUI, "golden", "otimizador_vpj_casos.json")
    json.dump(saida, open(gp, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("golden salvo em", gp)


if __name__ == "__main__":
    main()
