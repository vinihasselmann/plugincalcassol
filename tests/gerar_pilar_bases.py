"""Extrai as tabelas da aba BASES da planilha REV.09 (valores calculados pelo Excel) para engine/pilar_bases.json (PI3).
As terças W (TIPO_COB "TERÇA W 37/53") dependem da obra e são calculadas no motor (engine/pilar_levantamento.py).
Uso: python tests/gerar_pilar_bases.py"""
import json
import os
import warnings

import openpyxl

warnings.filterwarnings("ignore")
AQUI = os.path.dirname(os.path.abspath(__file__))
PLANILHA = os.path.join(AQUI, "..", "referencias", "PILARES - LEVANTAMENTO DE ESFORÇOS REV.09.xlsx")
SAIDA = os.path.join(AQUI, "..", "engine", "pilar_bases.json")


def tabela(ws, ref):
    linhas = [[c.value for c in r] for r in ws[ref]]
    return linhas[1:]  # sem o cabeçalho


def main():
    ws = openpyxl.load_workbook(PLANILHA, data_only=True)["BASES "]
    bases = {
        "fonte": "referencias/PILARES - LEVANTAMENTO DE ESFORÇOS REV.09.xlsx, aba BASES (valores do Excel)",
        "DADOS_LAJE": tabela(ws, "A1:F12"),     # LAJES, PESO, SEÇÃO, ÁREA ALVÉOLO, ESPESSURA CAP, PESO CAP
        "SECAO_PILAR": tabela(ws, "H1:K44"),    # Seção, A, B, VOLUME (= A×B, m²)
        "FECHAMENTO_LATERAL": tabela(ws, "D15:E21"),
        "TIPO_COB": tabela(ws, "A15:B23"),      # COBERTURA, PESO (kgf/m²) — terças W calculadas no motor
        "TIPO_TELHAS": tabela(ws, "D23:E28"),
        "TERCA_W_PESO_W": {"TERÇA W 37": ws["B16"].value, "TERÇA W 53": ws["B17"].value},
    }
    with open(SAIDA, "w", encoding="utf-8") as f:
        json.dump(bases, f, ensure_ascii=False, indent=1)
    print("gravado", SAIDA)


if __name__ == "__main__":
    main()
