"""PI6d (docs/21): memoriais dos pilares (REV.09 preenchida pelo C#) recalculados no Excel têm que dar o Fz do plugin.

Uso:
  1) gerar (C#):  set CASSOL_MEMORIAL_PILARES=<pasta>  e  dotnet test src -c Release --filter MemorialPilaresTests
  2) validar:     python tests/validar_memorial_pilares.py <pasta> [--recalculador auto|excel|libreoffice]
Compara P{n}!H7 (Fz máx), P{n}!H8 (Fz mín) e RESUMO!D (TAXA) de cada aba preenchida.
"""
import argparse
import json
import os
import sys
import warnings

import openpyxl

warnings.filterwarnings("ignore")
AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, AQUI)
from recalcular import recalcular, RECALCULADORES  # noqa: E402


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("pasta")
    ap.add_argument("--recalculador", choices=RECALCULADORES, default="auto")
    a = ap.parse_args()
    indice = json.load(open(os.path.join(a.pasta, "indice.json"), encoding="utf-8"))
    arqs = [os.path.join(a.pasta, i["arquivo"]) for i in indice]
    rec = os.path.join(a.pasta, "recalc")
    print("recalculador:", recalcular(arqs, rec, a.recalculador))
    n, dif, pior = 0, 0, 0.0
    for i in indice:
        wb = openpyxl.load_workbook(os.path.join(rec, i["arquivo"]), data_only=True)
        for k, aba in enumerate(i["abas"]):
            ws = wb[aba["aba"]]
            pares = [("H7", ws["H7"].value, aba["H7"]), ("H8", ws["H8"].value, aba["H8"]),
                     ("TAXA", wb["RESUMO "][f"D{3 + k}"].value, aba["taxa"])]
            for nome, xv, esp in pares:
                n += 1
                if not isinstance(xv, (int, float)):
                    dif += 1
                    print(f"{i['arquivo']} {aba['aba']} {nome}: Excel {xv!r} × plugin {esp}")
                    continue
                err = abs(xv - esp) / max(abs(esp), 1e-12) if esp else abs(xv)
                pior = max(pior, err)
                if err > 1e-9:
                    dif += 1
                    print(f"{i['arquivo']} {aba['aba']} {nome}: Excel {xv} × plugin {esp}")
    print(f"{len(indice)} arquivos, {n} valores, {dif} diferenças, erro máx {pior:.1e}")
    sys.exit(1 if dif else 0)


if __name__ == "__main__":
    main()
