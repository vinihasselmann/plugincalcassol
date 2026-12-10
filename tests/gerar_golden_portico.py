"""Golden do pórtico plano (PI4a → porte C# na PI5): entradas + esforços de engine/portico.py.
Validação do motor: tests/test_portico.py (soluções fechadas + PÓRTICO 0X.ftl = planilha REV.09).
Uso: python tests/gerar_golden_portico.py"""
import dataclasses
import json
import os
import random
import sys

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
import portico as po  # noqa: E402

SECOES = [(0.3, 0.3), (0.4, 0.4), (0.4, 0.6), (0.5, 0.5), (0.5, 0.6), (0.5, 0.7), (0.6, 0.6), (0.7, 0.7), (0.8, 0.8)]


def casos():
    cs = [("PORTICO-0X", po.portico_0x())]
    for i in range(24):
        r = random.Random(500 + i)
        n = r.randint(2, 5)
        xs, x = [], 0.0
        for _ in range(n):
            xs.append(round(x, 2))
            x += r.uniform(6, 30)
        pil = []
        for k, xk in enumerate(xs):
            b, h = r.choice(SECOES)
            if r.random() < 0.3:
                b, h = h, b
            pil.append(po.PilarPortico(f"P{k + 1}", xk, round(r.uniform(4, 16), 2), b, h,
                                       y_base=r.choice([0.0, 0.0, round(r.uniform(-1, 1), 2)]),
                                       carga_topo=r.choice([0.0, round(r.uniform(10, 200), 2)]),
                                       momento_topo=r.choice([0.0, 0.0, round(r.uniform(-5, 5), 2)])))
        e = po.EntradaPortico(pil, faixa_vento=round(r.uniform(5, 12), 2), pressao_vento=r.choice([80.0, 60.0, 100.0]),
                              a_viga=r.choice([po.A_VIGA_FTOOL, 0.2, 1.0]))
        cs.append((f"ALEATORIO-{i:02}", e))
    # RP3 (2026-12-10): só o pilar de fachada recebe vento, com a faixa própria
    for i in range(8):
        r = random.Random(900 + i)
        n = r.randint(1, 4)
        pil = [po.PilarPortico(f"P{k + 1}", round(k * r.uniform(8, 25), 2), round(r.uniform(5, 14), 2), *r.choice(SECOES),
                               carga_topo=round(r.uniform(0, 80), 2),
                               faixa_vento=r.choice([None, round(r.uniform(5, 23), 2)])) for k in range(n)]
        e = po.EntradaPortico(pil, faixa_vento=round(r.uniform(5, 23), 2), vento_inicio=r.random() < 0.6,
                              vento_fim=r.random() < 0.6)
        cs.append((f"FACHADA-{i:02}", e))
    return cs


def main():
    out = []
    for nome, e in casos():
        r = po.portico_cassol(e)
        out.append({"id": nome, "entrada": dataclasses.asdict(e),
                    "q_vento": list(r.q_vento),
                    "casos": {c: [dataclasses.asdict(x) for x in l] for c, l in r.casos.items()},
                    "pior": [dataclasses.asdict(x) for x in r.pior]})
    p = os.path.join(AQUI, "golden", "portico_casos.json")
    with open(p, "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False, indent=1)
    print(len(out), "casos →", p)


if __name__ == "__main__":
    main()
