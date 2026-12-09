"""Gera tests/golden/otimizador_vpt_sem_laje.json e otimizador_vpi_sem_laje.json — saída de referência dos
otimizadores T e I com laje "0" (viga sem laje, docs/19 SL3), base de paridade do porte C# (SL4).
Arquivos PRÓPRIOS: os goldens otimizador_vpt_casos.json / otimizador_vpi_casos.json não mudam.

Uso: python tests/gerar_golden_otimizador_sem_laje.py
"""
import json, os, sys, time

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
sys.path.insert(0, AQUI)
from vpt_engine import EntradaVPT                                  # noqa: E402
from vpi_engine import EntradaVPI                                  # noqa: E402
from vpt_otimizador import dimensionar_t                           # noqa: E402
from vpi_otimizador import dimensionar_i, carregar_catalogo        # noqa: E402
import gerar_golden_otimizador_vpt as gt                           # noqa: E402
import gerar_golden_otimizador_vpi as gi                           # noqa: E402

_CAT_I = {s["nome"]: s for s in carregar_catalogo()["I"]}
_GEOM_I = ("bs", "bw", "ba", "h1", "h2", "h3", "h4", "h5")


def sem(*lados):
    """Lados sem laje: modelo "0" e vão/revestimento/acidental 0."""
    d = {}
    for l in lados:
        d.update({f"laje_{l}": "0", f"vao_laje_{l}": 0, f"rev_{l}": 0, f"acd_{l}": 0})
    return d


def sec_i(nome, **kw):
    s = _CAT_I[nome]
    d = {k: s[k] for k in _GEOM_I}
    d.update(kw)
    return d


CASOS_T = [
    # os dois lados "0" e capa 0 → capa simbólica 0,001 (SL-e); cargas só digitadas (SL-c)
    ("t_sem_laje_capa0_cargas", dict(vao=8.0, bw=40, h1=35, h3=10, capa=0, sc_g1=1.0, sc_g2=0.5, sc_q=1.5, **sem("e", "d"))),
    ("t_sem_laje_capa5", dict(vao=10.0, bw=40, h1=45, h3=15, capa=5, sc_g1=0.8, sc_g2=0.3, sc_q=1.0, **sem("e", "d"))),
    ("t_um_lado_sem_laje", dict(vao=9.0, bw=30, h1=35, h3=10, laje_e="LP26,5", vao_laje_e=9.0, **sem("d"))),
]

CASOS_I = [
    # caso do usuário (2026-12-08): calha J trocada por I, sem laje, cargas nas distribuídas
    ("i_sem_laje_capa0_cargas", sec_i("I3-90x40", vao=12.0, capa=0, sc_g1=1.2, sc_g2=0.4, sc_q=1.5, **sem("e", "d"))),
    ("i_sem_laje_capa10", sec_i("I3-90x40", vao=14.0, capa=10, sc_g1=0.5, sc_g2=0.3, sc_q=1.0, **sem("e", "d"))),
    ("i_um_lado_sem_laje", sec_i("I3-90x40", vao=13.0, laje_e="0", vao_laje_e=0, rev_e=0, acd_e=0,
                                 laje_d="LP26,5", vao_laje_d=8.0, rev_d=150, acd_d=500)),
]


def main():
    for nome, casos, fazer, ser in (
            ("otimizador_vpt_sem_laje.json", CASOS_T, lambda kw: dimensionar_t(EntradaVPT(**kw)), gt.serializar),
            ("otimizador_vpi_sem_laje.json", [(r, {"b_capa": 40, **kw}) for r, kw in CASOS_I],   # RI9: b.capa 40 na entrada
             lambda kw: dimensionar_i(EntradaVPI(**kw)), gi.serializar)):
        saida = []
        for rotulo, kw in casos:
            t = time.perf_counter()
            res = fazer(kw)
            seg = time.perf_counter() - t
            out = ser(rotulo, kw, res, seg)
            out["capa_calculo"] = res.entrada.capa if res.entrada else None
            saida.append(out)
            print(f"{rotulo:26s} {'PASSA' if res.passou else 'NÃO PASSA':9s} {res.secao.nome if res.secao else '-':14s} "
                  f"{(res.mensagem or '')[:50]:50s} {seg:5.1f}s")
        gp = os.path.join(AQUI, "golden", nome)
        json.dump(saida, open(gp, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
        print("golden salvo em", gp)


if __name__ == "__main__":
    main()
