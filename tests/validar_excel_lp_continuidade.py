"""Validação da continuidade simples (engine/lp_continuidade.py, etapa JK1) contra o bloco N:V da planilha simples
`referencias/LAJE 01 - LP26,5 SC2000 LMÁX=07,80M.xlsx` (aba Plan1). Escreve cada caso (L3 SC, L4 vão, L5 capa, L6 fck capa,
P1 momento de continuidade) numa CÓPIA, recalcula no Excel/LibreOffice e compara N:V das linhas 3–8 (48 células por caso).
Erros do Excel (#NUM! — SJ14) têm de ser None no motor. Só com --gravar-golden regrava tests/golden/lp_continuidade_casos.json.

Uso:
  python tests/validar_excel_lp_continuidade.py "referencias/LAJE 01 - LP26,5 SC2000 LMÁX=07,80M.xlsx" <pasta_tmp> [N]
         [--recalculador auto|excel|libreoffice] [--gravar-golden]
"""
import argparse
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
from lp_continuidade import calcular  # noqa: E402
from lp_engine import EntradaLP, TABELAS  # noqa: E402
from recalcular import RECALCULADORES, recalcular  # noqa: E402

ap = argparse.ArgumentParser()
ap.add_argument("planilha")
ap.add_argument("saida")
ap.add_argument("n", nargs="?", type=int, default=40)
ap.add_argument("--recalculador", choices=RECALCULADORES, default="auto")
ap.add_argument("--gravar-golden", action="store_true")
ARGS = ap.parse_args()
os.makedirs(ARGS.saida, exist_ok=True)
random.seed(29)

# (nome, sc, vão, capa, fck capa, P1)
CASOS = [
    ("planilha P1 = 0", 2000, 7.8, 5, 40, 0),
    ("docs/17 P1 = 3000", 2000, 7.8, 5, 40, 3000),
    ("docs/17 P1 = 8000 (LP15 #NUM!)", 2000, 7.8, 5, 40, 8000),
    ("LA01 capa 7 P1 2500", 2000, 7.9, 7, 40, 2500),
    ("LA01 capa 8 SC2500", 2500, 7.8, 8, 40, 4000),
    ("fck capa 30", 1500, 9.0, 5, 30, 5000),
    ("fck capa 35", 1000, 7.2, 7, 35, 1200),
    ("capa 0", 400, 6.0, 0, 40, 600),
    ("capa 10", 1500, 9.0, 10, 40, 9000),
    ("P1 enorme (todas #NUM!)", 2000, 7.8, 5, 40, 200000),
    ("P1 pequeno", 500, 5.0, 5, 40, 100),
    ("SC 0", 0, 8.0, 5, 40, 2000),
    ("vão longo", 800, 14.0, 5, 40, 15000),
    ("P1 com decimais", 1234.5, 6.37, 6, 40, 3456.7),
]


def caso_aleatorio(i):
    return (f"aleatório {i}", random.choice([0, 300, 500, 1000, 1500, 2000, 3000, 5000]), round(random.uniform(3, 16), 2),
            random.choice([0, 5, 5, 6, 7, 10]), random.choice([30, 35, 40, 40, 45]),
            random.choice([0, 100, 500, 1000, 2000, 3000, 5000, 8000, 12000, 20000, round(random.uniform(0, 15000), 1)]))


casos = CASOS + [caso_aleatorio(i) for i in range(max(0, ARGS.n - len(CASOS)))]
arqs = []
for i, (_, sc, vao, capa, fck, p1) in enumerate(casos):
    wb = openpyxl.load_workbook(ARGS.planilha)
    ws = wb["Plan1"]
    ws["L3"], ws["L4"], ws["L5"], ws["L6"], ws["P1"] = sc, vao, capa, fck, p1
    p = os.path.join(ARGS.saida, f"lpk_{i:03d}.xlsx")
    wb.save(p)
    arqs.append(p)
rec = os.path.join(ARGS.saida, "recalc")
usado = recalcular(arqs, rec, ARGS.recalculador)
print("recalculador:", usado)

CEL = [f"{col}{t.linha}" for t in TABELAS.values() for col in "NOPQRTUV"]
falhas, pior, golden = 0, 0.0, []
for i, (nome, sc, vao, capa, fck, p1) in enumerate(casos):
    ws = openpyxl.load_workbook(os.path.join(rec, f"lpk_{i:03d}.xlsx"), data_only=True)["Plan1"]
    e = EntradaLP(sc, vao, capa)
    r = calcular(e, p1, fck)
    excel = {}
    for k in CEL:
        xv, mv = ws[k].value, r[k]
        if isinstance(xv, str) and xv.startswith("#"):
            excel[k] = None
            if mv is not None:
                print(f"caso {i} ({nome}) {k}: excel={xv} motor={mv}")
                falhas += 1
            continue
        excel[k] = xv
        if mv is None or xv is None:
            print(f"caso {i} ({nome}) {k}: excel={xv!r} motor={mv!r}")
            falhas += 1
            continue
        err = abs(xv - mv) / max(1e-12, abs(xv)) if xv != 0 else abs(mv)
        pior = max(pior, err)
        if err > 1e-12:
            print(f"caso {i} ({nome}) {k}: excel={xv} motor={mv} err={err:.2e}")
            falhas += 1
    golden.append({"nome": nome, "entrada": {"sc": sc, "vao": vao, "capa": capa, "fck_capa": fck, "p1": p1},
                   "excel": excel})

print(f"continuidade x {usado}: {len(casos)} casos, {len(CEL)} células cada; diferenças: {falhas}; maior erro relativo: {pior:.2e}")
gpath = os.path.join(AQUI, "golden", "lp_continuidade_casos.json")
if ARGS.gravar_golden:
    json.dump(golden, open(gpath, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("golden salvo em", gpath)
else:
    print("golden NÃO regravado (use --gravar-golden)")
