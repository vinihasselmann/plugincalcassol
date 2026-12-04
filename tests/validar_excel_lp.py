"""Validação do motor da laje LP (engine/lp_engine.py) contra a planilha (etapa J2). Escreve cada caso (L3 sobrecarga,
L4 vão, L5 capa) numa CÓPIA da planilha (a original não é alterada), recalcula no Excel/LibreOffice e compara J3:J8
(texto da escolha) e F/H/I das linhas 3–8 (q, M, V). Casos: os 3 pisos do modelo 30.352-01, o caso da planilha,
fronteiras exatas (M = Mmáx, V = Vmáx, LP15 estrita), vãos acima do máximo e aleatórios (semente 23).
Só com --gravar-golden regrava tests/golden/lp_casos.json (para o porte C#, J6).

Uso:
  python tests/validar_excel_lp.py "referencias/LAJE 01 - LP26,5 SC2000 LMÁX=07,80M.xlsx" <pasta_tmp> [N]
         [--recalculador auto|excel|libreoffice] [--gravar-golden]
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
from lp_engine import EntradaLP, TABELAS, calcular  # noqa: E402
from recalcular import RECALCULADORES, recalcular  # noqa: E402

ap = argparse.ArgumentParser()
ap.add_argument("planilha")
ap.add_argument("saida")
ap.add_argument("n", nargs="?", type=int, default=40)
ap.add_argument("--recalculador", choices=RECALCULADORES, default="auto")
ap.add_argument("--gravar-golden", action="store_true", help="regrava tests/golden/lp_casos.json")
ARGS = ap.parse_args()
os.makedirs(ARGS.saida, exist_ok=True)
random.seed(23)


def sc_para(lp, alvo_q, capa):
    """SC que faz q = alvo_q exatamente (q = PP + SC + (capa+1)·25)."""
    return alvo_q - TABELAS[lp].pp - ((capa + 1) / 100) * 2500


def casos_fixos():
    c = [
        ("modelo LA03 LP20 SC500", EntradaLP(500, 7.8, 5)),
        ("modelo LA02 LP20 SC1000", EntradaLP(1000, 7.8, 5)),
        ("modelo LA01 LP26,5 SC2000 capa7", EntradaLP(2000, 7.8, 7)),
        ("planilha SC2000 vão 7,80", EntradaLP(2000, 7.8, 5)),
    ]
    # fronteiras exatas (M = q·L²/8 e V = q·L/2 exatos em ponto flutuante): vão 4 → M = 2q; vão 2 → V = q
    c += [
        ("LP20 7x9,5 M = Mmáx (6930), V ok", EntradaLP(sc_para("LP20", 6930 / 8, 5), 8.0, 5)),      # vão 8 → M = 8q
        ("LP26,5 6x12,7 V = Vmáx (5921)", EntradaLP(sc_para("LP26,5", 5921, 5), 2.0, 5)),
        ("LP32 7x12,7 V = Vmáx (7842)", EntradaLP(sc_para("LP32", 7842, 5), 2.0, 5)),
        ("LP40 11x12,7 M = Mmáx (35400), V ok", EntradaLP(sc_para("LP40", 35400 / 32, 5), 16.0, 5)),  # vão 16 → M = 32q
        ("LP15 M = 5180 (estrita → 9x9,5)", EntradaLP(sc_para("LP15", 5180 / 2, 5), 4.0, 5)),
        ("LP15 M = 6490 (passa 9x9,5)", EntradaLP(sc_para("LP15", 6490 / 2, 5), 4.0, 5)),
        ("LP15 M um pouco > 6490 (NÃO PASSA)", EntradaLP(sc_para("LP15", 6490 / 2, 5) + 0.01, 4.0, 5)),
        ("LP15 V = 5254 (estrita → 9x9,5)", EntradaLP(sc_para("LP15", 5254, 5), 2.0, 5)),
        ("LP15 V > 6000 com M baixo (9x9,5 sem conferir V)", EntradaLP(sc_para("LP15", 7000, 5), 2.0, 5)),
        ("LP15 vão 10 > 9,5 com carga baixa", EntradaLP(100, 10.0, 0)),
        ("LP20 vão 12,5 > 12 (vão máximo)", EntradaLP(50, 12.5, 5)),
        ("LP20 vão = 12 (vão máximo exato)", EntradaLP(50, 12.0, 5)),
        ("LP26,5 vão 15,5", EntradaLP(100, 15.5, 5)),
        ("LP40/50 vão 17,5", EntradaLP(100, 17.5, 5)),
        ("capa 0", EntradaLP(400, 6.0, 0)),
        ("capa 7", EntradaLP(800, 7.2, 7)),
        ("capa 10", EntradaLP(1500, 9.0, 10)),
        ("SC 0", EntradaLP(0, 8.0, 5)),
    ]
    return c


def caso_aleatorio(i):
    return (f"aleatório {i}", EntradaLP(sc=random.choice([0, 150, 300, 400, 500, 800, 1000, 1500, 2000, 3000, 5000]),
                                        vao=round(random.uniform(3, 18), 2), capa=random.choice([0, 5, 5, 7, 10])))


def escrever(e, path):
    wb = openpyxl.load_workbook(ARGS.planilha)
    ws = wb["Plan1"]
    ws["L3"] = e.sc
    ws["L4"] = e.vao
    ws["L5"] = e.capa
    wb.save(path)


casos = casos_fixos()
casos += [caso_aleatorio(i) for i in range(max(0, ARGS.n - len(casos)))]
arqs = []
for i, (_, e) in enumerate(casos):
    p = os.path.join(ARGS.saida, f"lp_{i:03d}.xlsx")
    escrever(e, p)
    arqs.append(p)
rec = os.path.join(ARGS.saida, "recalc")
usado = recalcular(arqs, rec, ARGS.recalculador)
print("recalculador:", usado)

CEL = {}
for t in TABELAS.values():
    CEL[t.saida] = t.saida
    for col in "FHI":
        CEL[f"{col}{t.linha}"] = f"{col}{t.linha}"

falhas = 0
pior = 0.0
golden = []
for i, (nome, e) in enumerate(casos):
    ws = openpyxl.load_workbook(os.path.join(rec, f"lp_{i:03d}.xlsx"), data_only=True)["Plan1"]
    r = calcular(e)
    excel = {k: ws[c].value for k, c in CEL.items()}
    for k, xv in excel.items():
        mv = r[k]
        if isinstance(mv, str) or isinstance(xv, str):
            if mv != xv:
                print(f"caso {i} ({nome}) {k}: excel={xv!r} motor={mv!r}")
                falhas += 1
            continue
        err = abs(xv - mv) / max(1e-12, abs(xv))
        pior = max(pior, err)
        if err > 1e-12:
            print(f"caso {i} ({nome}) {k}: excel={xv} motor={mv} err={err:.2e}")
            falhas += 1
    golden.append({"nome": nome, "entrada": dataclasses.asdict(e), "excel": excel,
                   "motor": {lp: {k: v for k, v in d.items()} for lp, d in r["lps"].items()}})

print(f"motor LP x {usado}: {len(casos)} casos, {len(CEL)} células cada; diferenças: {falhas}; maior erro relativo: {pior:.2e}")
gpath = os.path.join(AQUI, "golden", "lp_casos.json")
if ARGS.gravar_golden:
    json.dump(golden, open(gpath, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("golden salvo em", gpath)
else:
    print("golden NÃO regravado (use --gravar-golden)")
