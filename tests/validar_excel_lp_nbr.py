"""Validação do motor da calculadora NBR (engine/lp_nbr_engine.py) contra as planilhas PREENCHIM+CONT (etapa JC2).

Cada caso escreve entradas na aba "Calculadora …" de uma CÓPIA da planilha (a original não é alterada), recalcula no
Excel/LibreOffice e compara TODAS as células vivas do motor (268). N casos por arquivo (LP26,5 e LP20). Erro do Excel
(#DIV/0!, #NUM!…) = NaN no motor ("#ERRO" no golden).
Com --gravar-golden regrava tests/golden/lp_nbr_casos.json (entradas + todas as células, para o porte C# e o pytest).

Uso (planilhas só no PC da empresa):
  python tests/validar_excel_lp_nbr.py <pasta_tmp> [N] [--recalculador auto|excel|libreoffice] [--gravar-golden]
"""
import argparse
import json
import math
import os
import random
import sys
import warnings

import openpyxl

warnings.filterwarnings("ignore")
AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
sys.path.insert(0, AQUI)
import lp_nbr_engine as m  # noqa: E402
from recalcular import RECALCULADORES, recalcular  # noqa: E402

PLANILHAS = {
    "LP26,5": os.path.join(AQUI, "..", "referencias", "LAJE - LP26,5 PREENCHIM+CONT.xlsx"),
    "LP20": os.path.join(AQUI, "..", "referencias", "LAJE - LP20 PREENCHIM+CONT.xlsx"),
}
MARCELO = os.path.join(AQUI, "..", "referencias", "teste", "LAJE 01 - LP26,5 SC2500 LMÁX=07,80M_PLANILHA MARCELO.xlsx")
N_ALV = {"LP20": 6, "LP26,5": 5}          # nº de alvéolos da seção (planilha de cortante, D12)
GOLDEN = os.path.join(AQUI, "golden", "lp_nbr_casos.json")

ap = argparse.ArgumentParser()
ap.add_argument("saida")
ap.add_argument("n", nargs="?", type=int, default=40)
ap.add_argument("--recalculador", choices=RECALCULADORES, default="auto")
ap.add_argument("--gravar-golden", action="store_true")
ARGS = ap.parse_args()
os.makedirs(ARGS.saida, exist_ok=True)
random.seed(1486)


def marcelo():
    """Entradas do caso real (LA01 SC 2500, planilha do Marcelo) — só as que diferem do modelo."""
    wb = openpyxl.load_workbook(MARCELO)
    ws = wb.worksheets[0]
    return {k: ws[k[2:]].value for k in m.CONSTANTES["LP26,5"] if k.startswith("C!")}


def casos(lp):
    c = [("planilha como salva", {})]
    if lp == "LP26,5":
        c.append(("Marcelo LA01 SC2500 (2 alvéolos, sem continuidade)", marcelo()))
        c.append(("Marcelo + continuidade γ 0,3/0,3", {**marcelo(), "C!D26": 0.3, "C!D27": 0.3}))
        c.append(("Marcelo capa 70, 3 alvéolos", {**marcelo(), "C!D73": 70, "C!D74": 3}))
    c.append(("sem alvéolos (D74 = 0)", {"C!D74": 0}))
    c.append(("todos os alvéolos", {"C!D74": N_ALV[lp]}))
    c.append(("γ máximos 0,84", {"C!D26": 0.84, "C!D27": 0.84}))
    c.append(("sem capa (D73 = 0)", {"C!D73": 0}))
    c.append(("cordoalhas 9,5 + 12,7 e 2 superiores", {"C!D37": 4, "C!D40": 5, "C!D106": 2}))
    c.append(("sem cabos", {"C!D37": 0, "C!D40": 0}))
    while len(c) < ARGS.n:
        i = len(c)
        e = {
            "C!D23": round(random.uniform(4, 12), 2),
            "C!D24": random.choice([0.1, 0.12, 0.15, 0.2]),
            "C!D26": random.choice([0, 0, 0.1, 0.3, 0.5, 0.84]),
            "C!D27": random.choice([0, 0, 0.1, 0.3, 0.5, 0.84]),
            "C!D28": round(random.uniform(1, 30), 2),
            "C!D29": round(random.uniform(0, 10), 2),
            "C!D37": random.choice([0, 0, 0, 2, 4]),
            "C!D40": random.choice([0, 3, 5, 7, 8, 10, 12]),
            "C!D41": random.choice([106, 106.4, 100, 110]),
            "C!D44": random.choice([3, 5, 7]),
            "C!D45": random.choice([15, 20, 25]),
            "C!D55": random.choice([40, 45, 50]),
            "C!D56": random.choice([25, 30, 35]),
            "C!D57": random.choice([25, 30, 35, 40]),
            "C!D73": random.choice([40, 50, 60, 70, 80, 100, 120]),
            "C!D74": random.randint(0, N_ALV[lp]),
            "C!D101": random.choice([1, 2]),
            "C!D106": random.choice([0, 0, 2]),
        }
        c.append((f"aleatório {i}", e))
    return c[:max(ARGS.n, 1)]


def escrever(planilha, ent, path):
    wb = openpyxl.load_workbook(planilha)
    ws = wb.worksheets[0]
    for k, v in ent.items():
        assert k.startswith("C!"), k
        ws[k[2:]] = v
    wb.save(path)


def igual(motor, excel):
    if isinstance(excel, str) and excel.startswith("#"):
        return isinstance(motor, float) and math.isnan(motor), 0.0
    if isinstance(excel, bool) or isinstance(motor, bool):
        return motor == excel, 0.0
    if isinstance(excel, (int, float)):
        if not isinstance(motor, (int, float)) or math.isnan(motor):
            return False, 0.0
        d = abs(motor - excel) / max(1.0, abs(excel))
        return d <= 1e-12, d
    if excel is None:
        return motor in ("", 0, 0.0), 0.0
    return motor == excel, 0.0


todos = []
for lp, planilha in PLANILHAS.items():
    for i, (nome, ent) in enumerate(casos(lp)):
        p = os.path.join(ARGS.saida, f"nbr_{lp.replace(',', '_')}_{i:03d}.xlsx")
        escrever(planilha, ent, p)
        todos.append((lp, nome, ent, p))
rec = os.path.join(ARGS.saida, "recalc")
print("recalculador:", recalcular([t[3] for t in todos], rec, ARGS.recalculador))

falhas, pior, ncel, golden = 0, 0.0, 0, []
ABAS = {"C": None, "G": "Geral", "F": "Calculo de Flechas"}
for lp, nome, ent, p in todos:
    wb = openpyxl.load_workbook(os.path.join(rec, os.path.basename(p)), data_only=True)
    abas = {"C": wb.worksheets[0], "G": wb["Geral"], "F": wb["Calculo de Flechas"]}
    c = m.calcular_celulas(lp, ent)
    dif = []
    for k, val in c.items():
        if k in m.CONSTANTES[lp] or k in ent:
            continue
        ex = abas[k[0]][k[2:]].value
        ok, d = igual(val, ex)
        ncel += 1
        pior = max(pior, d)
        if not ok:
            dif.append((k, val, ex))
    if dif:
        falhas += 1
        print(f"✗ {lp} {nome}: {len(dif)} diferenças, ex.: {dif[:4]}")
    golden.append({"lp": lp, "caso": nome, "entrada": ent,
                   "saida": {k: ("#ERRO" if isinstance(v, float) and math.isnan(v) else v)
                             for k, v in c.items() if v is not None}})

print(f"{len(todos)} casos, {ncel} células comparadas: {falhas} casos com diferença; erro relativo máx {pior:.1e}")
if ARGS.gravar_golden:
    with open(GOLDEN, "w", encoding="utf-8") as f:
        json.dump(golden, f, ensure_ascii=False, indent=1)
    print("golden gravado:", GOLDEN)
sys.exit(1 if falhas else 0)
