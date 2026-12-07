"""Ferramenta de análise de planilha (etapa T1 e próximas tipologias) — NÃO faz parte do motor.

Monta o grafo de dependências de uma aba (fórmulas + nomes definidos), e responde:
- quais células são entradas (constantes usadas por alguma fórmula que chega às saídas);
- quais fórmulas/blocos influenciam as saídas (fechamento de precedentes);
- quais células NÃO influenciam nenhuma saída (ex.: blocos desligados, gráficos);
- nomes definidos, nomes com #REF! e se são usados.

Uso:
  python tests/mapear_planilha.py <planilha.xlsx> <saida.json> [--saidas C344,C346,...] [--aba LP20]
Sem --saidas usa todas as células-verificação ("Tensão ok"/"Excede"/textos) + taxas informadas.
"""
import argparse
import json
import re
import sys
import warnings
from collections import defaultdict

import openpyxl
from openpyxl.formula import Tokenizer
from openpyxl.utils import column_index_from_string, get_column_letter, range_boundaries

warnings.filterwarnings("ignore")

REF_RE = re.compile(r"^(?:'?(?P<sheet>[^'!]+)'?!)?\$?(?P<c1>[A-Z]{1,3})\$?(?P<r1>\d+)(?::\$?(?P<c2>[A-Z]{1,3})\$?(?P<r2>\d+))?$")


def expandir(ref):
    """'A1' ou 'A1:B3' (com $) → lista de endereços."""
    m = REF_RE.match(ref.replace("$", ""))
    if not m:
        return None
    c1, r1 = column_index_from_string(m["c1"]), int(m["r1"])
    if m["c2"]:
        c2, r2 = column_index_from_string(m["c2"]), int(m["r2"])
    else:
        c2, r2 = c1, r1
    return [f"{get_column_letter(c)}{r}" for r in range(min(r1, r2), max(r1, r2) + 1)
            for c in range(min(c1, c2), max(c1, c2) + 1)]


def analisar(caminho, saidas=None, aba=None):
    wb = openpyxl.load_workbook(caminho)
    wv = openpyxl.load_workbook(caminho, data_only=True)
    ws = wb[aba] if aba else wb.worksheets[0]
    wsv = wv[aba] if aba else wv.worksheets[0]

    nomes = {}
    nomes_ref = []
    for n, d in wb.defined_names.items():
        txt = d.attr_text
        if "#REF!" in txt:
            nomes_ref.append(n)
            nomes[n.lower()] = None
            continue
        alvo = txt.split("!")[-1]
        nomes[n.lower()] = expandir(alvo)

    formulas, constantes = {}, {}
    for row in ws.iter_rows():
        for c in row:
            if c.value is None:
                continue
            if isinstance(c.value, str) and c.value.startswith("="):
                formulas[c.coordinate] = c.value
            else:
                constantes[c.coordinate] = c.value

    prec = {}
    usa_nome = defaultdict(set)
    nomes_quebrados_usados = defaultdict(set)
    for addr, f in formulas.items():
        deps = set()
        try:
            toks = Tokenizer(f).items
        except Exception:
            toks = []
        for t in toks:
            if t.type != "OPERAND" or t.subtype != "RANGE":
                continue
            v = t.value
            k = v.lower()
            if k in nomes:
                usa_nome[k].add(addr)
                if nomes[k] is None:
                    nomes_quebrados_usados[k].add(addr)
                else:
                    deps.update(nomes[k])
                continue
            if "#REF!" in v:
                nomes_quebrados_usados["#REF!"].add(addr)
                continue
            ex = expandir(v.split("!")[-1])
            if ex is not None:
                deps.update(ex)
        prec[addr] = deps

    if not saidas:
        saidas = [a for a, f in formulas.items()
                  if re.search(r'"(Tensão ok|Excede|Redimensionar)"|"A viga|"A biela|"Para a armadura', f)]

    # fechamento de precedentes
    vistos, pilha = set(), list(saidas)
    while pilha:
        a = pilha.pop()
        if a in vistos:
            continue
        vistos.add(a)
        pilha.extend(prec.get(a, ()))

    entradas = sorted((a for a in vistos if a in constantes), key=_ordem)
    formulas_vivas = sorted((a for a in vistos if a in formulas), key=_ordem)
    formulas_mortas = sorted((a for a in formulas if a not in vistos), key=_ordem)
    vazias_ref = sorted((a for a in vistos if a not in formulas and a not in constantes), key=_ordem)

    def val(a):
        v = wsv[a].value
        return v if isinstance(v, (int, float, str, bool)) or v is None else str(v)

    return {
        "arquivo": caminho, "aba": ws.title,
        "n_formulas": len(formulas), "n_constantes": len(constantes),
        "saidas": saidas,
        "entradas": [{"celula": a, "valor": constantes[a], "rotulo": _rotulo(ws, a)} for a in entradas],
        "celulas_vazias_referenciadas": vazias_ref,
        "formulas_vivas": [{"celula": a, "formula": formulas[a], "valor": val(a), "rotulo": _rotulo(ws, a)}
                           for a in formulas_vivas],
        "formulas_mortas": [{"celula": a, "formula": formulas[a]} for a in formulas_mortas],
        "nomes": {n: (v[0] if v and len(v) == 1 else (f"{v[0]}:{v[-1]}" if v else "#REF!")) for n, v in nomes.items()},
        "nomes_ref_quebrados": nomes_ref,
        "nomes_ref_quebrados_usados_por": {k: sorted(v, key=_ordem) for k, v in nomes_quebrados_usados.items()},
        "nomes_nao_usados": sorted(n for n in nomes if n not in usa_nome),
    }


def _ordem(a):
    m = re.match(r"([A-Z]+)(\d+)", a)
    return (int(m[2]), column_index_from_string(m[1]))


def _rotulo(ws, a):
    """Rótulo = primeira célula de texto à esquerda na mesma linha."""
    m = re.match(r"([A-Z]+)(\d+)", a)
    c, r = column_index_from_string(m[1]), int(m[2])
    for cc in range(c - 1, 0, -1):
        v = ws.cell(r, cc).value
        if isinstance(v, str) and not v.startswith("="):
            return v.strip()[:60]
    return ""


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("planilha")
    ap.add_argument("saida")
    ap.add_argument("--saidas", default="")
    ap.add_argument("--aba", default=None, help="aba a analisar (padrão: a primeira)")
    a = ap.parse_args()
    res = analisar(a.planilha, [s.strip() for s in a.saidas.split(",") if s.strip()] or None, a.aba)
    json.dump(res, open(a.saida, "w", encoding="utf-8"), ensure_ascii=False, indent=1, default=str)
    print(f"{res['aba']}: {res['n_formulas']} fórmulas, {len(res['formulas_vivas'])} vivas, "
          f"{len(res['formulas_mortas'])} mortas, {len(res['entradas'])} entradas; "
          f"saídas {len(res['saidas'])}; #REF! usados: {res['nomes_ref_quebrados_usados_por']}", file=sys.stderr)
