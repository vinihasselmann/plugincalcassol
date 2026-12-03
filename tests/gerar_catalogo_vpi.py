"""Gera engine/catalogo_vpi.json (etapa I0) — catálogo da viga I com a geometria completa de cada seção.

Fonte: engine/catalogo_secoes.json["I"] (nomes, h, b, áreas da prancha S01-B) + regras por forma transcritas dos
desenhos (referencias/render/06…11_*.png; docs/09-plano-VPI.md §Catálogo I). O catalogo_secoes.json é travado
(tests/test_vpl_intocavel.py) e NÃO é alterado — o catálogo da I vive em arquivo próprio.

Decisões do usuário (2026-12-03, docs/09 I2): formas 2 e 5 fora (mesa superior mais larga que a base); forma 7 fora
do automático (cavidade na mesa); I1-80x50 vale a geometria do desenho (0,277 m²; o 0,273 da prancha é erro de texto).

Uso: python tests/gerar_catalogo_vpi.py
"""
import json
import os

RAIZ = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

# Regras por forma (cm). Seção de baixo para cima: mesa inferior bw×h1, mísula h2 (bw→ba), alma ba×h3,
# mísula h4 (ba→bs), mesa superior bs×h5. b do nome = bw (mesa inferior).
FORMAS = {
    "FORMA 1": dict(h1=8, h2=7, h3=34, h4=7, base_h5=56, recuo_alma=30),
    "FORMA 3": dict(h1=10, h2=8, h3=54, h4=8, base_h5=80, recuo_alma=30),
    "FORMA 4": dict(h1=10, h2=8, h3=64, h4=8, base_h5=90, recuo_alma=29),
    "FORMA 6": dict(h1=10, h2=10, h3=75, h4=10, base_h5=105, recuo_alma=39),
}
EXCLUIDAS = {
    "FORMA 2": "mesa superior mais larga que a base — não considerar (usuário 2026-12-03)",
    "FORMA 5": "mesa superior mais larga que a base — não considerar (usuário 2026-12-03)",
    "FORMA 7": "mesa superior com cavidade — fora do dimensionamento automático (usuário 2026-12-03)",
}
AREA_CORRIGIDA = {"I1-80x50": "prancha diz 0,273 m²; vale a geometria do desenho (usuário 2026-12-03)"}

# Nome do tipo na família Revit CASSOL-PREO-Viga-I (varredura dos 69 tipos do modelo 30.352-01, 2026-12-03 —
# docs/09 §Família I no Revit): "I{h}-{b}x{h}cm"; quando duas formas têm o mesmo h e b, a de mesa superior mais
# grossa leva "_MS{h5}cm" (a família também usa _MS nas I4-120x40 e I4-125x40). Tipo novo do plugin = este + "-{marca}".
COM_SUFIXO_MS = {"I3-100x40", "I3-100x50", "I3-105x40", "I3-105x50",
                 "I4-120x40", "I4-120x50", "I4-125x40", "I4-125x50"}


def tipo_revit(sec):
    base = f"I{sec['h']:g}-{sec['b']:g}x{sec['h']:g}cm"
    return base + (f"_MS{sec['h5']:g}cm" if sec["nome"] in COM_SUFIXO_MS else "")


def area_cm2(s):
    return (s["bw"] * s["h1"] + (s["bw"] + s["ba"]) / 2 * s["h2"] + s["ba"] * s["h3"]
            + (s["ba"] + s["bs"]) / 2 * s["h4"] + s["bs"] * s["h5"])


def gerar():
    with open(os.path.join(RAIZ, "engine", "catalogo_secoes.json"), encoding="utf-8") as f:
        fonte = json.load(f)["I"]
    secoes = []
    for s in fonte:
        regra = FORMAS.get(s["forma"])
        if regra is None:
            continue
        h, b = s["h"], s["b"]
        sec = {
            "nome": s["nome"], "forma": s["forma"], "h": h, "b": b,
            "bw": b, "ba": b - regra["recuo_alma"], "bs": b,
            "h1": regra["h1"], "h2": regra["h2"], "h3": regra["h3"], "h4": regra["h4"], "h5": h - regra["base_h5"],
        }
        a = area_cm2(sec) / 1e4
        sec["area"] = round(a, 4)
        sec["area_prancha"] = s["area"]
        sec["tipo_revit"] = tipo_revit(sec)
        if s["nome"] in AREA_CORRIGIDA:
            sec["obs"] = AREA_CORRIGIDA[s["nome"]]
        secoes.append(sec)
    return {
        "_fonte": "engine/catalogo_secoes.json['I'] + desenhos das formas (referencias/render/06…11) — docs/09 §Catálogo I",
        "_convencao": "cm; area em m² (calculada pela geometria). Nome I{forma}-{h}x{b}; b = bw = mesa inferior. "
                      "Trechos de baixo para cima: bw×h1, mísula h2 (bw→ba), alma ba×h3, mísula h4 (ba→bs), bs×h5 "
                      "(células C41:C48 da planilha VP-I). tipo_revit = nome do tipo na família CASSOL-PREO-Viga-I.",
        "_excluidas": EXCLUIDAS,
        "I": secoes,
    }


if __name__ == "__main__":
    cat = gerar()
    destino = os.path.join(RAIZ, "engine", "catalogo_vpi.json")
    with open(destino, "w", encoding="utf-8", newline="\n") as f:
        json.dump(cat, f, ensure_ascii=False, indent=1)
        f.write("\n")
    print(f"{len(cat['I'])} seções → {destino}")
