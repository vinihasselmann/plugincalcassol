"""Gera tests/golden/sem_protensao.json — regra "Testar viga sem protensão" (último recurso, L e T; 2026-12-03).

Casos = TODOS os casos dos goldens do otimizador L (otimizador_casos.json) e T (otimizador_vpt_casos.json) + V08 (rampa,
planilha_mao/VIGA 08). Para cada caso grava a rodada 1 (otimizador de sempre) e o resultado com a opção ligada.
Garantia exigida pelo usuário: todo caso que passa na rodada 1 fica IDÊNTICO (tests/test_sem_protensao.py confere).
Os goldens antigos não mudam (este arquivo é separado).

Uso: python tests/gerar_golden_sem_protensao.py
"""
import dataclasses, json, os, sys, time

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
sys.path.insert(0, AQUI)
from vpt_engine import EntradaVPT                              # noqa: E402
import vpl_otimizador as OL                                    # noqa: E402
import vpt_otimizador as OT                                    # noqa: E402
import sem_protensao as SP                                     # noqa: E402
from test_vpl import _entrada as entrada_l                     # noqa: E402

# V08 (obra 30.352-01, viga T de rampa): T55-40x35 no modelo, vão 2,475 m, LP20 dos dois lados (vão 7,8),
# rev 200 + acd 800, capa 5. À mão (planilha_mao/VIGA 08 - VPT): passa em T45/25x40 só com 2Ø20.
V08 = dict(vao=2.475, bw=40, h1=35, h3=10, capa=5, laje_e="LP20", laje_d="LP20", vao_laje_e=7.8, vao_laje_d=7.8,
           rev_e=200, rev_d=200, acd_e=800, acd_d=800, uso="residencial")


def ser(res):
    out = {"passou": res.passou, "modo": res.modo, "secao": res.secao.nome if res.secao else None,
           "secao_original": res.secao_original, "mensagem": res.mensagem, "secoes_testadas": res.secoes_testadas,
           "avisos": res.avisos}
    if res.layout:
        L = res.layout
        out["layout"] = {"cord": list(L.cord), "barras": list(L.barras), "phi_barras": list(L.phi_barras)}
    if res.calc:
        r = res.calc
        out["calc"] = {k: r[k] for k in ("Msd", "MRU", "TX_passiva", "TX_prot") if k in r}
        out["calc"]["checks"] = dict(r["checks"])
    return out


def main():
    saida = {"L": [], "T": []}
    gl = json.load(open(os.path.join(AQUI, "golden", "otimizador_casos.json"), encoding="utf-8"))
    for i, c in enumerate(gl):
        e = entrada_l(c["entrada"])
        t = time.perf_counter()
        r1 = OL.dimensionar(e)
        r2 = r1 if r1.passou else (SP.rodada2_l(e, r1) or r1)
        saida["L"].append({"rotulo": f"caso {i:02d}", "entrada": c["entrada"], "rodada1": ser(r1), "com_opcao": ser(r2)})
        print(f"L caso {i:02d} {'PASSA' if r1.passou else 'NÃO':5s} → {'PASSA' if r2.passou else 'NÃO':5s} "
              f"{r2.secao.nome if r2.secao else '-':12s} {r2.mensagem[:50]} ({time.perf_counter() - t:.0f}s)")
    gt = json.load(open(os.path.join(AQUI, "golden", "otimizador_vpt_casos.json"), encoding="utf-8"))
    for rot, kw in [(c["rotulo"], c["entrada"]) for c in gt] + [("V08_rampa", V08)]:
        e = EntradaVPT(**kw)
        t = time.perf_counter()
        r1 = OT.dimensionar_t(e)
        r2 = r1 if r1.passou else (SP.rodada2_t(e, r1) or r1)
        saida["T"].append({"rotulo": rot, "entrada": kw, "rodada1": ser(r1), "com_opcao": ser(r2)})
        print(f"T {rot:24s} {'PASSA' if r1.passou else 'NÃO':5s} → {'PASSA' if r2.passou else 'NÃO':5s} "
              f"{r2.secao.nome if r2.secao else '-':12s} {r2.mensagem[:50]} ({time.perf_counter() - t:.0f}s)")
    gp = os.path.join(AQUI, "golden", "sem_protensao.json")
    json.dump(saida, open(gp, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("golden salvo em", gp)


if __name__ == "__main__":
    main()
