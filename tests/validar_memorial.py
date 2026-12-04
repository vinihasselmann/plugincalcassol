"""Aceite dos memoriais (docs/15-memoriais.md, ME2): os .xlsx gerados pelo C# (planilha-modelo + entradas dos goldens),
recalculados no Excel/LibreOffice, têm que dar os MESMOS valores que os goldens (que vieram do próprio Excel).

Uso:
  1) gerar (C#):  set CASSOL_MEMORIAL_SAIDA=<pasta>  e  dotnet test src -c Release --filter Exportar_para_validacao_no_Excel
  2) validar:     python tests/validar_memorial.py <pasta> [--recalculador auto|excel|libreoffice]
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

# largura colaborante máxima (só informativa): o Excel pode contar 1 ponto do diagrama a mais/menos (validar_excel_vpt/vpi.py)
FOLGADAS = {"DT118", "H47", "DT109", "H52", "H51"}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("pasta")
    ap.add_argument("--recalculador", choices=RECALCULADORES, default="auto")
    a = ap.parse_args()
    indice = json.load(open(os.path.join(a.pasta, "indice.json"), encoding="utf-8"))
    rec = os.path.join(a.pasta, "recalc")
    usado = recalcular([os.path.join(a.pasta, c["arquivo"]) for c in indice], rec, a.recalculador)
    print("recalculador:", usado)
    falhas, n_cmp, pior = 0, 0, 0.0
    for c in indice:
        ws = openpyxl.load_workbook(os.path.join(rec, c["arquivo"]), data_only=True)[c["aba"]]
        for cel, esp in c["esperado"].items():
            val = ws[cel].value
            n_cmp += 1
            if isinstance(esp, str) or isinstance(val, str) or esp is None or val is None:
                if esp != val:
                    print(f"{c['arquivo']} {cel}: esperado={esp!r} memorial={val!r}")
                    falhas += 1
                continue
            if isinstance(esp, bool) or isinstance(val, bool):
                if bool(esp) != bool(val):
                    print(f"{c['arquivo']} {cel}: esperado={esp!r} memorial={val!r}"); falhas += 1
                continue
            err = abs(val - esp) / max(1e-12, abs(esp)) if esp != 0 else abs(val)
            if cel in FOLGADAS:
                continue
            pior = max(pior, err)
            if err > 1e-9:
                print(f"{c['arquivo']} {cel}: esperado={esp} memorial={val} err={err:.2e}")
                falhas += 1
    print(f"{len(indice)} memoriais, {n_cmp} células comparadas, {falhas} diferenças, pior erro relativo {pior:.1e}")
    sys.exit(1 if falhas else 0)


if __name__ == "__main__":
    main()
