"""PI3 (docs/21): engine/pilar_levantamento.py × "PILARES - LEVANTAMENTO DE ESFORÇOS REV.09.xlsx" recalculada no Excel.

Cada caso preenche a aba P1, a aba DADOS DA OBRA e RESUMO!J3, recalcula e compara todas as fórmulas usadas.
Uso: python tests/validar_excel_pilares.py <saida> [n=40] [--recalculador auto|excel|libreoffice] [--gravar-golden]
Com --gravar-golden regrava tests/golden/pilar_levantamento_casos.json (para o porte C#).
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
import pilar_levantamento as pl  # noqa: E402
from recalcular import RECALCULADORES, recalcular  # noqa: E402

PLANILHA = os.path.join(AQUI, "..", "referencias", "PILARES - LEVANTAMENTO DE ESFORÇOS REV.09.xlsx")
ABA, OBRA = "P1", "DADOS DA OBRA "
SAIDAS_PILAR = (["E2", "E4", "E5", "D8", "E8"] + [f"{c}{i}" for i in range(11, 17) for c in "DE"] +
                [f"E{i}" for i in range(19, 29)] + [f"E{i}" for i in range(31, 36)] +
                ["E37", "E38", "E41", "H2", "H3", "H4", "H5", "H7", "H8", "H11", "H12", "H13"])

ap = argparse.ArgumentParser()
ap.add_argument("saida")
ap.add_argument("n", nargs="?", type=int, default=40)
ap.add_argument("--recalculador", choices=RECALCULADORES, default="auto")
ap.add_argument("--gravar-golden", action="store_true")
ARGS = ap.parse_args()

SECOES = [l[0] for l in pl.BASES["SECAO_PILAR"] if l[0]] + ["80x80", "h 50x100", "45x45"]   # caixa / inexistente
COBS = [l[0] for l in pl.BASES["TIPO_COB"]] + ["telha w 53e", "OUTRA"]
LPS = [l[0] for l in pl.BASES["DADOS_LAJE"]] + ["LP 20", "lp 26,5"]                           # sem o espaço final
FECH = [l[0] for l in pl.BASES["FECHAMENTO_LATERAL"]] + ["PH 15", None]
TELHAS = [l[0] for l in pl.BASES["TIPO_TELHAS"]] + ["NENHUMA"]
RHOS = [0.0262, 0.0224, 0.000625, 0.0275, 0.0125, 0.0056, 0.04, 0.004]


def caso(i):
    r = random.Random(7000 + i)
    if i == 0:   # a planilha como veio (P1 da obra de referência)
        return (pl.EntradaPilar(numero=1, secao="50x60", altura=15.18, tipo_cob="TELHA W 53E", area_cob=129,
                                vigas=[(1, 9.95, 11.2, 27.47)], altura_tramo=15.18, momento_topo=0.01,
                                momento_base=37.47, pcalc=0.0262), pl.Obra())
    obra = pl.Obra(
        utilidades=r.choice([80, 0, round(r.uniform(0, 120), 1)]), acidental=r.choice([25, 50, round(r.uniform(0, 80), 1)]),
        vao_tercas=r.choice([24.45, round(r.uniform(8, 30), 2), 0]), tipo_telha=r.choice(TELHAS),
        lajes=[pl.LajeObra(n, r.choice(LPS), r.choice([5, 6, 7, 8, 9, 10, 4, None]), r.choice([300, 500, 1000, None]))
               for n in range(1, r.randint(0, 6) + 1)],
        vigas=[(n, round(r.uniform(0.1, 0.6), 4)) for n in range(1, r.randint(1, 8) + 1)],
        arrimos=[pl.ArrimoObra(n, r.choice([0, None, r.choice(LPS)]), round(r.uniform(0.05, 0.4), 3))
                 for n in range(1, r.randint(0, 4) + 1)])
    if r.random() < 0.3 and obra.lajes:   # laje com número em texto (SUMIFS equipara "2" e 2)
        obra.lajes[0].numero = str(obra.lajes[0].numero)
    altura = round(r.uniform(3, 16), 2)
    p = pl.EntradaPilar(
        numero=i + 1, secao=r.choice(SECOES), altura=altura, tipo_cob=r.choice(COBS + [None]),
        area_cob=round(r.uniform(0, 400), 2), condutor150=r.choice([None, 1]), condutor200=r.choice([None, None, 1]),
        condutor250=r.choice([None, None, 2]), alpendre_area=r.choice([0, round(r.uniform(0, 60), 1)]),
        alpendre_util=r.choice([20, 0, 35]),
        lajes=[(r.choice([1, 2, 3, 7, None]), round(r.uniform(5, 80), 2)) for _ in range(r.randint(0, 6))],
        vigas=[(r.choice([1, 2, 3, 9]), round(r.uniform(3, 15), 2), r.choice([1, 2, 11.2]), round(r.uniform(0, 60), 2))
               for _ in range(r.randint(0, 10))],
        arrimos=[(r.choice([1, 2, 3]), round(r.uniform(1, 10), 2)) for _ in range(r.randint(0, 5))],
        escada=r.choice([(None, None, None, None), (0.12, round(r.uniform(2, 15), 2), 2.5, round(r.uniform(1, 6), 2))]),
        fechamento=(r.choice(FECH), round(r.uniform(0, 80), 2), r.choice(FECH), round(r.uniform(0, 40), 2)),
        altura_tramo=altura, momento_topo=round(r.uniform(-5, 5), 2), momento_base=round(r.uniform(0, 80), 2),
        pcalc=RHOS[i % len(RHOS)] if i < 16 else round(r.uniform(0.004, 0.04), 4))
    return p, obra


def escrever(p, obra, path):
    wb = openpyxl.load_workbook(PLANILHA)
    ws, wo, wr = wb[ABA], wb[OBRA], wb["RESUMO "]
    ws["C1"], ws["B2"], ws["D2"] = p.numero, p.secao, p.altura
    ws["B4"], ws["D4"] = p.tipo_cob, p.area_cob
    ws["K3"], ws["K4"], ws["K5"] = p.condutor150, p.condutor200, p.condutor250
    ws["B8"], ws["C8"] = p.alpendre_area, p.alpendre_util
    for k in range(6):
        b, c = p.lajes[k] if k < len(p.lajes) else (None, None)
        ws[f"B{11 + k}"], ws[f"C{11 + k}"] = b, c
    for k in range(10):
        a, b, c, d = p.vigas[k] if k < len(p.vigas) else (None, None, None, None)
        ws[f"A{19 + k}"], ws[f"B{19 + k}"], ws[f"C{19 + k}"], ws[f"D{19 + k}"] = a, b, c, d
    for k in range(5):
        b, c = p.arrimos[k] if k < len(p.arrimos) else (None, None)
        ws[f"B{31 + k}"], ws[f"C{31 + k}"] = b, c
    ws["A38"], ws["B38"], ws["C38"], ws["D38"] = p.escada
    ws["A41"], ws["B41"], ws["C41"], ws["D41"] = p.fechamento
    ws["H11"], ws["H12"], ws["H13"] = p.altura_tramo, p.momento_topo, p.momento_base
    wr["J3"] = p.pcalc
    wo["P2"], wo["P8"], wo["P11"], wo["P12"] = obra.utilidades, obra.acidental, obra.vao_tercas, obra.tipo_telha
    for k in range(26):
        l = obra.lajes[k] if k < len(obra.lajes) else pl.LajeObra()
        wo[f"A{2 + k}"], wo[f"B{2 + k}"], wo[f"C{2 + k}"], wo[f"D{2 + k}"] = l.numero, l.lp, l.cp, l.sobrecarga
        g, h = obra.vigas[k] if k < len(obra.vigas) else (None, None)
        wo[f"G{2 + k}"], wo[f"H{2 + k}"] = g, h
        a = obra.arrimos[k] if k < len(obra.arrimos) else pl.ArrimoObra()
        wo[f"J{2 + k}"], wo[f"K{2 + k}"], wo[f"L{2 + k}"] = a.numero, a.lp, a.secao_pm
    wb.save(path)


def ler_excel(path, n_lajes, n_arr):
    wb = openpyxl.load_workbook(path, data_only=True)
    ws, wo, wb_, wr = wb[ABA], wb[OBRA], wb["BASES "], wb["RESUMO "]
    v = {k: ws[k].value for k in SAIDAS_PILAR}
    v["BASES!B19"], v["BASES!B20"] = wb_["B19"].value, wb_["B20"].value
    for k in range(n_lajes):
        v[f"OBRA!E{2 + k}"] = wo[f"E{2 + k}"].value
    for k in range(n_arr):
        v[f"OBRA!M{2 + k}"] = wo[f"M{2 + k}"].value
    v["RESUMO!D"] = wr["D3"].value
    v["RESUMO!E"], v["RESUMO!F"] = wr["E3"].value, wr["F3"].value
    return v


def main():
    casos = [caso(i) for i in range(ARGS.n)]
    os.makedirs(ARGS.saida, exist_ok=True)
    arqs = []
    for i, (p, obra) in enumerate(casos):
        a = os.path.join(ARGS.saida, f"pilar_{i:03}.xlsx")
        escrever(p, obra, a)
        arqs.append(a)
    rec = os.path.join(ARGS.saida, "recalc")
    print("recalculador:", recalcular(arqs, rec, ARGS.recalculador))
    dif, pior, n_val, golden = 0, 0.0, 0, []
    for i, (p, obra) in enumerate(casos):
        xl = ler_excel(os.path.join(rec, f"pilar_{i:03}.xlsx"), len(obra.lajes), len(obra.arrimos))
        m = pl.calcular(p, obra)
        m["RESUMO!E"], m["RESUMO!F"] = m["H8"], m["H7"]
        for k, xv in xl.items():
            mv = m[k]
            n_val += 1
            if isinstance(xv, str) or isinstance(mv, Exception):   # erro do Excel (#DIV/0!) × erro do motor
                ok = isinstance(xv, str) and xv.startswith("#") and isinstance(mv, Exception)
                err = 0.0 if ok else 1.0
            else:
                xv = 0.0 if xv is None else xv
                err = abs(xv - mv) / max(abs(xv), 1e-12) if xv else abs(mv)
            pior = max(pior, err)
            if err > 1e-12:
                dif += 1
                print(f"caso {i} {k}: Excel {xv!r} × motor {mv!r}")
        golden.append({"pilar": dataclasses.asdict(p), "obra": dataclasses.asdict(obra),
                       "excel": {k: (None if isinstance(v, str) else v) for k, v in xl.items()}})
    print(f"{len(casos)} casos, {n_val} valores, {dif} diferenças, pior erro relativo {pior:.1e}")
    if ARGS.gravar_golden:
        gp = os.path.join(AQUI, "golden", "pilar_levantamento_casos.json")
        with open(gp, "w", encoding="utf-8") as f:
            json.dump(golden, f, ensure_ascii=False, indent=1)
        print("golden salvo em", gp)


if __name__ == "__main__":
    main()
