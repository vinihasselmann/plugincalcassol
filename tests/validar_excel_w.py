"""W1 (docs/20-plano-J-W-persistencia.md): engine/telha_w.py × referencias/REAÇÃO - TERÇAS W.xlsx recalculada no Excel/LibreOffice.

Uso: python tests/validar_excel_w.py <saida> [n=40] [--recalculador auto|excel|libreoffice] [--gravar-golden]
Só com --gravar-golden regrava tests/golden/telha_w_casos.json (para o porte C#).
"""
import argparse
import dataclasses
import json
import os
import random
import sys
import warnings

import openpyxl

warnings.filterwarnings("ignore")
AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
sys.path.insert(0, AQUI)
from telha_w import TIPOS_W, EntradaW, calcular  # noqa: E402
from recalcular import RECALCULADORES, recalcular  # noqa: E402

PLANILHA = os.path.join(AQUI, "..", "referencias", "REAÇÃO - TERÇAS W.xlsx")
SAIDAS = ("C6", "C16", "C17", "C18", "C20", "C23", "C24", "C25", "C27")

ap = argparse.ArgumentParser()
ap.add_argument("saida")
ap.add_argument("n", nargs="?", type=int, default=40)
ap.add_argument("--recalculador", choices=RECALCULADORES, default="auto")
ap.add_argument("--gravar-golden", action="store_true")
ARGS = ap.parse_args()


def caso(i):
    r = random.Random(1000 + i)
    if i == 0:
        return EntradaW(vao=22.5, tipo="W53E", peso_w=192)      # valores que estão na planilha
    tipo = r.choice(list(TIPOS_W))
    return EntradaW(
        vao=round(r.uniform(6, 26), 2), tipo=tipo, peso_w=r.choice([None, None, round(r.uniform(140, 230), 1)]),
        telha_met=r.choice([0.015, 7, round(r.uniform(0, 15), 2)]), iluminacao=r.choice([8, 0, round(r.uniform(0, 20), 1)]),
        dutos=r.choice([20, 0, round(r.uniform(0, 40), 1)]), sprinkler=r.choice([10, 0, round(r.uniform(0, 25), 1)]),
        forro=r.choice([20, 0, round(r.uniform(0, 40), 1)]), acidental=r.choice([25, 50, round(r.uniform(0, 100), 1)]))


def escrever(e, path):
    wb = openpyxl.load_workbook(PLANILHA)
    ws = wb.worksheets[0]
    c = calcular(e)
    ws["C3"] = e.vao; ws["C5"] = c["C5"]; ws["C7"] = e.telha_met
    ws["C8"] = e.iluminacao; ws["C9"] = e.dutos; ws["C10"] = e.sprinkler; ws["C11"] = e.forro; ws["C13"] = e.acidental
    wb.save(path)


casos = [caso(i) for i in range(ARGS.n)]
os.makedirs(ARGS.saida, exist_ok=True)
arqs = []
for i, e in enumerate(casos):
    p = os.path.join(ARGS.saida, f"w_{i:03}.xlsx")
    escrever(e, p)
    arqs.append(p)
rec = os.path.join(ARGS.saida, "recalc")
print("recalculador:", recalcular(arqs, rec, ARGS.recalculador))

dif, pior, golden = 0, 0.0, []
for i, e in enumerate(casos):
    ws = openpyxl.load_workbook(os.path.join(rec, f"w_{i:03}.xlsx"), data_only=True).worksheets[0]
    m = calcular(e)
    excel = {k: ws[k].value for k in SAIDAS}
    for k, xv in excel.items():
        err = abs(xv - m[k]) / max(abs(xv), 1e-12) if xv else abs(m[k])
        pior = max(pior, err)
        if err > 1e-12:
            dif += 1
            print(f"caso {i} {k}: Excel {xv!r} × motor {m[k]!r}")
    golden.append({"entrada": dataclasses.asdict(e), "excel": excel})
print(f"{len(casos)} casos, {len(casos) * len(SAIDAS)} valores, {dif} diferenças, pior erro relativo {pior:.1e}")
if ARGS.gravar_golden:
    gp = os.path.join(AQUI, "golden", "telha_w_casos.json")
    json.dump(golden, open(gp, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("golden salvo em", gp)
