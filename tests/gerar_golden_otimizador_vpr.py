"""Gera tests/golden/otimizador_vpr_casos.json — saída de referência do otimizador da R (fase R2), base de paridade do
porte C# (R3). Rodar só quando o motor/regras da R mudarem de propósito.

Uso: python tests/gerar_golden_otimizador_vpr.py
"""
import json, os, sys, time

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
from vpr_engine import EntradaVPR                     # noqa: E402
from vpr_otimizador import dimensionar_r              # noqa: E402

# (rótulo, kwargs de EntradaVPR, h_alvo = altura da maior L | None)
CASOS = [
    ("V11_sem_alvo", dict(vao=5.29), None),
    ("V11_alvo90", dict(vao=5.29, bw=20, h=50), 90),
    ("V10_30x90_alvo90", dict(vao=6.31, bw=30, h=90), 90),
    ("parede26_alvo90", dict(vao=6.3, h_par=2.6), 90),
    ("parede30_vao10_alvo90", dict(vao=10.0, h_par=3.0), 90),
    ("parede45_vao12_alvo75", dict(vao=12.0, h_par=4.5), 75),
    ("r_mais_alta_que_l", dict(vao=12.0, h_par=4.5), 40),
    ("garagem_caa3_parede30", dict(vao=8.0, h_par=3.0, uso="garagem", caa="III"), 65),
    ("pontual", dict(vao=7.0, h_par=2.6, pontuais=[dict(x=3.5, g1=1.0, g2=0.5, q=0.5), dict(x=0, g1=0, g2=0, q=0)]), 70),
    ("laje_ligada_LP20", dict(vao=7.0, laje="LP20", vao_laje=6.0, rev=100, acd=300), 75),
    ("laje_LP26_vao12", dict(vao=12.0, laje="LP26,5", vao_laje=9.0, rev=200, acd=500), 90),
    ("parede45_vao14", dict(vao=14.0, h_par=4.5), 90),
]


def main():
    saida = []
    for rot, kw, alvo in CASOS:
        e = EntradaVPR(**{k: v for k, v in kw.items() if k != "pontuais"})
        if "pontuais" in kw:
            from vpr_engine import CargaPontual
            e.pontuais = [CargaPontual(**p) for p in kw["pontuais"]]
        t = time.perf_counter()
        r = dimensionar_r(e, h_alvo=alvo)
        seg = time.perf_counter() - t
        out = {"rotulo": rot, "entrada": kw, "h_alvo": alvo, "passou": r.passou, "modo": r.modo,
               "secao": r.secao.nome if r.secao else None,
               "secao_estrutural": r.secao_estrutural.nome if r.secao_estrutural else None,
               "secao_original": r.secao_original, "mensagem": r.mensagem, "avisos": r.avisos,
               "secoes_testadas": r.secoes_testadas, "segundos": round(seg, 2)}
        if r.layout:
            L = r.layout
            out["layout"] = {"cord": list(L.cord), "barras": list(L.barras), "phi_barras": list(L.phi_barras)}
            out["calc"] = {k: r.calc[k] for k in ("Msd", "MRU", "Vsd", "VRd2", "C143", "H140", "TX_passiva", "TX_prot")}
        saida.append(out)
        print(f"{rot:24s} {'PASSA' if r.passou else 'NÃO':5s} {r.modo:2s} {out['secao'] or '-':9s} "
              f"(estr. {out['secao_estrutural'] or '-'}) {r.mensagem[:60]} {seg:.1f}s")
    gp = os.path.join(AQUI, "golden", "otimizador_vpr_casos.json")
    json.dump(saida, open(gp, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("golden salvo em", gp)


if __name__ == "__main__":
    main()
