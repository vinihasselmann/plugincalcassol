"""Gera tests/golden/otimizador_lp_casos.json — saída de referência do otimizador da laje LP (J5) para o porte C# (J6).

Uso: python tests/gerar_golden_otimizador_lp.py
"""
import dataclasses
import json
import os
import sys

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
from lp_otimizador import dimensionar_marca  # noqa: E402

# (nome, marca, modelo, sc, capa, vãos dos pisos em m)
CASOS = [
    ("LA03 modelo", "LA03", "LP20", 500, 5, [7.8, 5.876, 4.737]),
    ("LA02 mercado", "LA02", "LP20", 1000, 5, [7.8, 7.8, 5.876]),
    ("LA01 cortante → LP32", "LA01", "LP26.5", 2000, 7, [7.8]),
    ("LP15 leve", "LA10", "LP15", 300, 5, [5.0]),
    ("LP15 momento entre 7x9,5 e 9x9,5", "LA11", "LP15", 500, 5, [7.0]),
    ("LP15 vão 10 (planilha não confere)", "LA12", "LP15", 100, 0, [10.0]),
    ("LP20 vão 12,5 > máx → LP26,5", "LA13", "LP20", 50, 5, [12.5]),
    ("LP20 vão 12 exato", "LA14", "LP20", 50, 5, [12.0, 11.0]),
    ("LP26,5 vão 15,5 → LP32", "LA15", "LP26,5", 100, 5, [15.5]),
    ("LP32 só 3 configs (9x12,7)", "LA16", "LP32", 21000 / 32 - 410 - 150, 5, [16.0]),
    ("LP32 pesada: nada passa", "LA17", "LP32", 3000, 5, [9.0]),
    ("LP40 vão 17,5: nada passa", "LA18", "LP40", 100, 5, [17.5]),
    ("LP50 pesada: nada passa", "LA19", "LP50", 5000, 10, [12.0]),
    ("capa 10 SC 1500 LP26,5", "LA20", "LP26,5", 1500, 10, [9.0]),
    ("SC 0 LP20", "LA21", "LP20", 0, 5, [8.0]),
    ("maior vão vale (3 pisos)", "LA22", "LP20", 400, 5, [6.0, 9.6, 7.2]),
    ("garagem 400 LP26,5 vão 11", "LA23", "LP26,5", 400, 5, [11.0]),
    ("LP40 SC 2000 vão 10", "LA24", "LP40", 2000, 5, [10.0]),
    ("LP20 SC 800 capa 7", "LA25", "LP20", 800, 7, [7.2]),
    ("LP50 vão 16 SC 1000", "LA26", "LP50", 1000, 5, [16.0]),
]


def gerar():
    out = []
    for nome, marca, modelo, sc, capa, vaos in CASOS:
        r = dimensionar_marca(marca, modelo, sc, capa, vaos)
        saida = {**dataclasses.asdict(r), "mensagem": r.mensagem}
        if r.alveolos is not None:                                   # JA3
            saida["alveolos"]["texto"] = r.alveolos.texto
        out.append({"nome": nome, "entrada": {"marca": marca, "modelo": modelo, "sc": sc, "capa": capa, "vaos": vaos},
                    "saida": saida})
    return out


if __name__ == "__main__":
    g = gerar()
    p = os.path.join(AQUI, "golden", "otimizador_lp_casos.json")
    json.dump(g, open(p, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    for c in g:
        a = c["saida"].get("alveolos")
        print(f"{c['nome']:38s} {c['saida']['mensagem']}" + (f"  | alvéolos: {a['texto']}" if a else ""))
    print("golden salvo em", p)
