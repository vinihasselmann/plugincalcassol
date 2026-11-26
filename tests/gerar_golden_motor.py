"""Gera tests/golden/vpl_motor_completo.json: TODAS as saídas do motor Python (oráculo validado
contra o Excel) para o porte C# conferir também os valores intermediários.

Casos: as 40 entradas de tests/golden/vpl_casos.json (verdade do Excel) + as soluções das 19
entradas de tests/golden/otimizador_casos.json (cobrem 0,0001 cordoalha, ys 5/12/18, capa 7…).
Uso: python tests/gerar_golden_motor.py
"""
import dataclasses
import json
import os
import sys

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
from vpl_engine import CamadaBarra, CamadaCord, CargaPontual, EntradaVPL, calcular  # noqa: E402


def _entrada(d):
    d = dict(d)
    d["pontuais"] = [CargaPontual(**p) for p in d["pontuais"]]
    d["cord"] = [CamadaCord(**c) for c in d["cord"]]
    d["cord_sup"] = CamadaCord(**d["cord_sup"])
    d["barras"] = [CamadaBarra(**b) for b in d["barras"]]
    d["barra_sup"] = CamadaBarra(**d["barra_sup"])
    return EntradaVPL(**d)


def main():
    entradas = [("excel", i, c["entrada"]) for i, c in
                enumerate(json.load(open(os.path.join(AQUI, "golden", "vpl_casos.json"), encoding="utf-8")))]
    entradas += [("otimizador", i, c["solucao"]) for i, c in
                 enumerate(json.load(open(os.path.join(AQUI, "golden", "otimizador_casos.json"), encoding="utf-8")))
                 if c["solucao"]]
    casos = []
    for origem, i, d in entradas:
        r = calcular(_entrada(d))
        valores = {k: v for k, v in r.items() if isinstance(v, (int, float)) and not isinstance(v, bool)}
        casos.append({
            "origem": f"{origem}[{i}]",
            "entrada": dataclasses.asdict(_entrada(d)),
            "valores": valores,
            "custo": r["custo"],
            "dominio": r["dominio"],
            "checks": r["checks"],
        })
    destino = os.path.join(AQUI, "golden", "vpl_motor_completo.json")
    json.dump(casos, open(destino, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print(f"{len(casos)} casos, {len(casos[0]['valores'])} grandezas cada -> {destino}")


if __name__ == "__main__":
    main()
