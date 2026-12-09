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
    # JC3 (2026-12-08): calculadora NBR (LP20/LP26,5) — alvéolos e continuidade (γM,A, γM,B)
    ("LA01 SC 2500 (Marcelo) → NBR 2 alvéolos", "LA01", "LP26,5", 2500, 7, [7.9]),
    ("LA01 SC 2500 capa 8 vão 7,80", "LA01", "LP26,5", 2500, 8, [7.8]),
    ("LP26,5 SC 3500: nem NBR", "LA27", "LP26,5", 3500, 7, [7.9]),
    ("LP26,5 SC 3500 γ 0,5/0,5 → 3 alvéolos", "LA27", "LP26,5", 3500, 7, [7.9], 0.5, 0.5),
    ("LP26,5 SC 1500 vão 8: NBR sem preenchimento", "LA28", "LP26,5", 1500, 5, [8.0]),
    ("LP20 SC 1500 vão 8: nem NBR", "LA03", "LP20", 1500, 5, [8.0]),
    ("LP20 SC 1000 vão 8,5 γ 0,3/0", "LA29", "LP20", 1000, 5, [8.5], 0.3, 0.0),
    # Continuidade automática (usuário 2026-12-08): menor γM (= nos dois apoios) que passa
    ("auto: LA01 SC 2500 → γ 0 (= Marcelo)", "LA01", "LP26,5", 2500, 7, [7.9], "auto"),
    ("auto: LA01 SC 3000 → γ mínimo", "LA01", "LP26,5", 3000, 7, [7.9], "auto"),
    ("auto: LA27 SC 3500 → γ mínimo", "LA27", "LP26,5", 3500, 7, [7.9], "auto"),
    ("auto: LP26,5 SC 5000: nada passa", "LA30", "LP26,5", 5000, 7, [7.9], "auto"),
    ("auto: LP20 SC 1500 vão 8", "LA03", "LP20", 1500, 5, [8.0], "auto"),
    ("auto: LP20 SC 1000 vão 8,5", "LA29", "LP20", 1000, 5, [8.5], "auto"),
    # JK (2026-12-08): continuidade simples (bloco N:V) — P1 automático (menor que passa) ou digitado ("p1", valor)
    ("JK auto: LP40 SC 2000 vão 10 (cortante: não resolve)", "LA24", "LP40", 2000, 5, [10.0], "auto"),
    ("JK auto: LP15 momento", "LA11", "LP15", 800, 5, [7.0], "auto"),
    ("JK auto: LP32 SC 1500 vão 11 (momento e cortante)", "LA31", "LP32", 1500, 5, [11.0], "auto"),
    ("JK auto: LP32 SC 800 vão 13", "LA32", "LP32", 800, 5, [13.0], "auto"),
    ("JK auto: LP20 SC 800 vão 9", "LA33", "LP20", 800, 5, [9.0], "auto"),
    ("JK auto: LP26,5 SC 500 vão 14", "LA34", "LP26,5", 500, 5, [14.0], "auto"),
    ("JK P1 digitado 3000: LP32 SC 800 vão 13", "LA32", "LP32", 800, 5, [13.0], "p1", 3000),
    ("JK P1 digitado pequeno: LP32 SC 800 vão 13", "LA32", "LP32", 800, 5, [13.0], "p1", 500),
    ("JK fck capa 30: LP20 SC 800 vão 9", "LA33", "LP20", 800, 5, [9.0], "fck", 30),
    ("JK capa 7: LP20 SC 300 vão 12", "LA35", "LP20", 300, 7, [12.0], "auto"),
]


def gerar():
    out = []
    for nome, marca, modelo, sc, capa, vaos, *gamas in CASOS:
        p1 = gamas[1] if gamas[:1] == ["p1"] else None                 # JK: None = automático
        fck = gamas[1] if gamas[:1] == ["fck"] else None
        auto = gamas == ["auto"] or p1 is not None or fck is not None
        ga, gb = (0.0, 0.0) if auto or not gamas else gamas
        r = dimensionar_marca(marca, modelo, sc, capa, vaos, ga, gb, fck_capa=fck, auto_continuidade=auto, p1=p1)
        saida = {**dataclasses.asdict(r), "mensagem": r.mensagem}
        if r.alveolos is not None:                                   # JA3
            saida["alveolos"]["texto"] = r.alveolos.texto
        if r.continuidade is not None:                               # JK
            saida["continuidade"]["texto"] = r.continuidade.texto
        out.append({"nome": nome, "entrada": {"marca": marca, "modelo": modelo, "sc": sc, "capa": capa, "vaos": vaos,
                                              "gama_a": ga, "gama_b": gb, "auto_continuidade": auto,
                                              "p1": p1, "fck_capa": fck},
                    "saida": saida})
    return out


if __name__ == "__main__":
    g = gerar()
    p = os.path.join(AQUI, "golden", "otimizador_lp_casos.json")
    json.dump(g, open(p, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    for c in g:
        a = c["saida"].get("alveolos")
        k = c["saida"].get("continuidade")
        print(f"{c["nome"]:38s} {c['saida']['mensagem']}" + (f"  | alvéolos: {a['texto']}" if a else "")
              + (f"  | continuidade: {k['texto']}" if k else ""))
    print("golden salvo em", p)
