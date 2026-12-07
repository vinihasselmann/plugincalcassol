"""Validação do motor da cortante LP (engine/lp_cortante_engine.py) contra a planilha (etapa JA2). Cada caso escreve
entradas nas 6 abas (LP15…LP50) de uma CÓPIA da planilha (a original não é alterada), recalcula no Excel/LibreOffice e
compara todas as células de `celulas(lp)` (37 por aba). 40 casos × 6 abas = 240 verificações.

Escrita por aba: D11 capa, M9/M10/M11 cabos, M12 Fpi, I11 alvéolos, H12 fck do preenchimento, W2 carga, W4 vão.
Na cópia: W2 da LP26,5 (fórmula "=3500+320+250") vira valor e W5 da LP32 (11 520 digitado) vira "=(W4*W2)/2", como nas
outras abas (SJ12, docs/02-planilha-LP-cortante.md).
Só com --gravar-golden regrava tests/golden/lp_cortante_casos.json (para o porte C#, JA4).

Uso:
  python tests/validar_excel_lp_cortante.py "referencias/LAJES DIMENSIONAMENTO A CORTANTE.xlsx" <pasta_tmp> [N]
         [--recalculador auto|excel|libreoffice] [--gravar-golden]
"""
import argparse
import dataclasses
import json
import os
import random
import re
import sys
import warnings

import openpyxl

warnings.filterwarnings("ignore")
AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
sys.path.insert(0, AQUI)
from lp_cortante_engine import SECOES, EntradaCortanteLP, calcular, celulas, entrada_padrao  # noqa: E402
from lp_engine import TABELAS, EntradaLP  # noqa: E402  (só para gerar casos realistas: configurações e q)
from lp_engine import calcular as calcular_lp  # noqa: E402
from recalcular import RECALCULADORES, recalcular  # noqa: E402

ap = argparse.ArgumentParser()
ap.add_argument("planilha")
ap.add_argument("saida")
ap.add_argument("n", nargs="?", type=int, default=40)
ap.add_argument("--recalculador", choices=RECALCULADORES, default="auto")
ap.add_argument("--gravar-golden", action="store_true", help="regrava tests/golden/lp_cortante_casos.json")
ARGS = ap.parse_args()
os.makedirs(ARGS.saida, exist_ok=True)
random.seed(29)
ABAS = list(SECOES)


def cabos(texto):
    """'10 x 12,7mm' → (n_95, n_127)."""
    m = re.match(r"(\d+) x ([\d,]+)mm", texto)
    n, d = int(m[1]), m[2]
    return (n, 0) if d == "9,5" else (0, n)


def q_do_motor(lp, sc, capa, vao):
    return calcular_lp(EntradaLP(sc, vao, capa))["lps"][lp]["q"]


def maior_testada(lp):
    t = TABELAS[lp]
    return t.configs[min(t.testadas)].texto


def padrao(lp, capa, cfg, n_alv, sc=2000, vao=7.9):
    n95, n127 = cabos(cfg)
    return entrada_padrao(lp, capa, n95, n127, min(n_alv, SECOES[lp].n_alveolos), q_do_motor(lp, sc, capa, vao), vao)


def casos_fixos():
    c = []
    # 0 — valores salvos em cada aba (W2/W4 onde faltam; LP32: q·L/2 = 11 520 com L = 10)
    salvo = {
        "LP15": EntradaCortanteLP("LP15", 5, 0, 9, 0, 6327, 2, 40, 3000, 8),
        "LP20": EntradaCortanteLP("LP20", 7, 0, 0, 7, 10640, 0, 30, 3000, 8),
        "LP26,5": EntradaCortanteLP("LP26,5", 10, 0, 0, 10, 10640, 5, 40, 3500 + 320 + 250, 7.3),
        "LP32": EntradaCortanteLP("LP32", 6, 0, 0, 11, 11400, 2, 40, 2304, 10),
        "LP40": EntradaCortanteLP("LP40", 5, 0, 0, 14, 10640, 2, 40, 3000, 8),
        "LP50": EntradaCortanteLP("LP50", 7, 0, 0, 14, 11400, 0, 30, 3000, 8),
    }
    c.append(("planilha como salva", salvo))
    c.append(("LA01 (SC2000 capa 7 vão 7,90) sem alvéolos", {lp: padrao(lp, 7, maior_testada(lp), 0) for lp in ABAS}))
    c.append(("LA01 com 2 alvéolos (padrão JQ12)", {lp: padrao(lp, 7, maior_testada(lp), 2) for lp in ABAS}))
    c.append(("todos os alvéolos", {lp: padrao(lp, 5, maior_testada(lp), 99) for lp in ABAS}))
    c.append(("capa 0, 1 alvéolo", {lp: padrao(lp, 0, maior_testada(lp), 1, 500, 6) for lp in ABAS}))
    c.append(("capa 6, 4 alvéolos", {lp: padrao(lp, 6, maior_testada(lp), 4, 1200, 8) for lp in ABAS}))
    c.append(("capa 10, 3 alvéolos", {lp: padrao(lp, 10, maior_testada(lp), 3, 1500, 9) for lp in ABAS}))
    c.append(("menor configuração testada, 2 alvéolos", {
        lp: padrao(lp, 5, TABELAS[lp].configs[max(TABELAS[lp].testadas)].texto, 2, 800, 7) for lp in ABAS}))
    c.append(("mistura fio 7 + 9,5 + 12,7", {
        lp: EntradaCortanteLP(lp, 5, 2, 3, 4, 10640, 2, 40, 2500, 8) for lp in ABAS}))
    c.append(("sem cabos (Np = 0), 2 alvéolos", {
        lp: EntradaCortanteLP(lp, 5, 0, 0, 0, 10640, 2, 40, 1000, 6) for lp in ABAS}))
    c.append(("fck do preenchimento 50", {
        lp: dataclasses.replace(padrao(lp, 7, maior_testada(lp), 2), fck_alv=50) for lp in ABAS}))
    c.append(("fck do preenchimento 25", {
        lp: dataclasses.replace(padrao(lp, 5, maior_testada(lp), 2), fck_alv=25) for lp in ABAS}))
    c.append(("Fpi 11 400 com 12,7", {
        lp: dataclasses.replace(padrao(lp, 5, maior_testada(lp), 2), fpi=11400) for lp in ABAS}))
    return c


def caso_aleatorio(i):
    ent = {}
    for lp in ABAS:
        t = TABELAS[lp]
        cfg = random.choice(t.configs).texto
        capa = random.choice([0, 5, 5, 6, 7, 7, 10])
        n95, n127 = cabos(cfg)
        e = entrada_padrao(lp, capa, n95, n127, random.randint(0, SECOES[lp].n_alveolos),
                           # 2 casas: com 16 algarismos o Excel lê a carga com 15 e o W5 difere em 1 ULP
                           q=round(random.choice([300, 600, 1000, 1500, 2500, 4000, 6000]) + random.uniform(0, 500), 2),
                           vao=round(random.uniform(3, 16), 2))
        if random.random() < 0.3:
            e = dataclasses.replace(e, fck_alv=random.choice([25, 30, 35, 40, 50]))
        if random.random() < 0.2:
            e = dataclasses.replace(e, fpi=random.choice([6327, 10640, 11400, 12160]))
        ent[lp] = e
    return (f"aleatório {i}", ent)


def escrever(ent, path):
    wb = openpyxl.load_workbook(ARGS.planilha)
    for lp, e in ent.items():
        ws = wb[lp]
        ws["D11"] = e.capa
        ws["M9"], ws["M10"], ws["M11"] = e.n_fio7, e.n_95, e.n_127
        ws["M12"] = e.fpi
        ws["I11"] = e.n_alv
        ws["H12"] = e.fck_alv
        ws["W2"] = e.q
        ws["W4"] = e.vao
        ws["W5"] = "=(W4*W2)/2"          # LP32 tinha valor digitado; nas outras é a mesma fórmula
    wb.save(path)


casos = casos_fixos()
casos += [caso_aleatorio(i) for i in range(max(0, ARGS.n - len(casos)))]
arqs = []
for i, (_, ent) in enumerate(casos):
    p = os.path.join(ARGS.saida, f"lpc_{i:03d}.xlsx")
    escrever(ent, p)
    arqs.append(p)
rec = os.path.join(ARGS.saida, "recalc")
usado = recalcular(arqs, rec, ARGS.recalculador)
print("recalculador:", usado)

falhas = 0
pior = 0.0
ncel = 0
golden = []
for i, (nome, ent) in enumerate(casos):
    wb = openpyxl.load_workbook(os.path.join(rec, f"lpc_{i:03d}.xlsx"), data_only=True)
    g = {"nome": nome, "entradas": {}, "excel": {}}
    for lp, e in ent.items():
        ws = wb[lp]
        r = calcular(e)
        excel = {}
        for var, cel in celulas(lp).items():
            xv = ws[cel].value
            excel[var] = xv
            mv = r[var]
            ncel += 1
            if xv is None or isinstance(xv, str) or mv is None:
                if not (mv is None and (xv is None or isinstance(xv, str))) and mv != xv:
                    print(f"caso {i} ({nome}) {lp} {var} {cel}: excel={xv!r} motor={mv!r}")
                    falhas += 1
                continue
            err = abs(xv - mv) / max(1e-300, abs(xv)) if xv != 0 else abs(mv)
            pior = max(pior, err)
            if err > 1e-12:
                print(f"caso {i} ({nome}) {lp} {var} {cel}: excel={xv!r} motor={mv!r} err={err:.2e}")
                falhas += 1
        g["entradas"][lp] = dataclasses.asdict(e)
        g["excel"][lp] = excel
    golden.append(g)

print(f"motor cortante LP x {usado}: {len(casos)} casos x {len(ABAS)} abas, {ncel} células; "
      f"diferenças: {falhas}; maior erro relativo: {pior:.2e}")
gpath = os.path.join(AQUI, "golden", "lp_cortante_casos.json")
if ARGS.gravar_golden:
    json.dump(golden, open(gpath, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("golden salvo em", gpath)
else:
    print("golden NÃO regravado (use --gravar-golden)")
