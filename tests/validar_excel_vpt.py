"""VP-T (etapa T2): gera casos aleatórios (semente fixa), grava cópias da planilha VP-T, recalcula no
Excel ou LibreOffice (tests/recalcular.py), compara TODAS as células que o motor replica e, com
--gravar-golden, grava tests/golden/vpt_casos.json.

Uso:
  python tests/validar_excel_vpt.py "referencias/VIGA 00 - VPT 00X00.xlsx" <pasta_tmp> [N]
         [--recalculador auto|excel|libreoffice] [--gravar-golden]

Independente da VP-L (não toca em validar_excel.py nem nos goldens VP-L).
"""
import argparse, dataclasses, json, os, random, re, sys, warnings
import openpyxl

warnings.filterwarnings("ignore")
AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
sys.path.insert(0, AQUI)
from vpt_engine import (EntradaVPT, CamadaCordT, CamadaBarraT, LAJES_T, USO_TXT_T, CORD_ZERO_T, calcular)
from recalcular import recalcular, RECALCULADORES

CELULA = re.compile(r"^[A-Z]{1,2}\d+$")
# DT118/H47 (largura colaborante máxima, só informativa) contam pontos do diagrama com M- = 0; no apoio o
# Excel pode ficar a 1 ULP do Python dentro da própria potência x² e contar um ponto a mais/menos.
# Tolerância: 1 passo do diagrama (20·vão/100 cm) + 1 (ROUNDDOWN). Nenhuma saída usa essas células.
INFORMATIVAS = {"DT118", "H47"}
# combinações (bw, h1) do catálogo T + algumas fora dele
BW_H1 = [(25, 25), (30, 25), (30, 35), (30, 45), (30, 55), (40, 25), (40, 35), (40, 45), (40, 55), (40, 65),
         (50, 45), (50, 55), (50, 65)]


def caso_aleatorio(i):
    e = EntradaVPT()
    if i == 0:
        return e                                    # o modelo salvo na planilha
    r = random
    e.caa = r.choice(["I", "II", "III", "IV"])
    e.vao = round(r.uniform(5, 14), 2)
    e.fck = r.choice([40, 45, 50])
    e.fckj = r.choice([25, 30, 35])
    e.fck_cp = r.choice([30, 35, 40])
    e.cob = r.choice([2.5, 3])
    e.bw, e.h1 = r.choice(BW_H1)
    e.h3 = r.choice([10, 15, 20])
    e.capa = r.choice([5, 7, 10])
    e.b_capa = r.choice([40, 40, 60, 100])
    lps = [k for k in LAJES_T if k != "0"]   # "0" (sem laje) tem casos próprios (docs/19)
    e.laje_e = r.choice(lps)
    e.laje_d = e.laje_e if r.random() < 0.5 else r.choice(lps)   # metade com h.4 > 0
    e.rev_e, e.rev_d = r.choice([100, 150, 200]), r.choice([100, 150, 200])
    e.acd_e, e.acd_d = r.choice([200, 300, 500, 1000]), r.choice([200, 300, 500, 1000])
    e.vao_laje_e, e.vao_laje_d = round(r.uniform(4, 12), 1), round(r.uniform(4, 12), 1)
    e.eng_e = r.choice([0, 0, 0, 1, 0.5])
    e.eng_d = r.choice([0, 0, 0, 1, 0.5])
    e.h_par = r.choice([0, 0, 3])
    e.uso = r.choice(list(USO_TXT_T))
    n1 = r.choice([CORD_ZERO_T, 2, 4, 6, 8])
    n2 = r.choice([0, 2, 3, 4]) if n1 >= 4 else 0
    n3 = r.choice([0, 2]) if n2 >= 2 else 0
    phi = r.choice([12.7, 12.7, 9.5, 15.2])
    e.cord = [CamadaCordT(n1, phi), CamadaCordT(n2, phi), CamadaCordT(n3, r.choice([12.7, 15.2]))]
    e.cord_sup = CamadaCordT(r.choice([0, 2]), 9.5)
    e.barras = [CamadaBarraT(5, 2, r.choice([10, 12.5, 16, 20, 25, 32])),
                CamadaBarraT(12, r.choice([0, 2, 4]), r.choice([10, 16, 20])),
                CamadaBarraT(18, r.choice([0, 0, 2]), r.choice([12.5, 25]))]
    e.barra_sup = CamadaBarraT(0, 2, r.choice([10, 12.5, 16]))
    e.fck_mt = r.choice([30, 35])
    return e


from vpt_engine import CAPA_ZERO_T   # noqa: E402  (docs/19 SL-e: capa simbólica da T sem laje)


def sem_laje(e, i):
    """SL2 (docs/19): variantes sem laje — 0: os dois lados "0" e capa 0; 1: direita "0"; 2: esquerda "0";
    3: os dois lados "0" com capa. Lado sem laje: vão, revestimento e acidental 0."""
    k = i % 4
    lados = ("e", "d") if k in (0, 3) else ("d",) if k == 1 else ("e",)
    for l in lados:
        setattr(e, f"laje_{l}", "0"); setattr(e, f"vao_laje_{l}", 0); setattr(e, f"rev_{l}", 0); setattr(e, f"acd_{l}", 0)
    if k == 0:
        e.capa = CAPA_ZERO_T   # capa 0 sem laje: a planilha divide por a.cap = 0 (E109 → #DIV/0!) — docs/19 SL-e
    return e


def escrever(src, e, caminho):
    wb = openpyxl.load_workbook(src)
    ws = wb.worksheets[0]
    S = ws.__setitem__
    S("C5", e.caa); S("C6", e.vao); S("C7", e.fck); S("C8", e.fckj); S("C9", e.fck_cp); S("C10", e.cob)
    S("C13", e.es); S("C18", e.alfa_t)
    S("C38", e.bw); S("C39", e.h1); S("C40", e.h2); S("C41", e.h3); S("C42", e.hc); S("C46", e.capa); S("C47", e.b_capa)
    S("C67", 0 if e.laje_e == "0" else e.laje_e); S("F67", e.rev_e); S("G67", e.acd_e); S("H67", e.vao_laje_e)
    S("C68", 0 if e.laje_d == "0" else e.laje_d); S("F68", e.rev_d); S("G68", e.acd_d); S("H68", e.vao_laje_d)
    S("C71", e.eng_e); S("C72", e.eng_d); S("C81", e.h_par); S("C124", e.qm)
    S("B128", USO_TXT_T[e.uso])
    for k, c in enumerate(e.cord):
        S(f"D{153 + k}", c.n); S(f"E{153 + k}", c.phi)
    S("D158", e.cord_sup.n); S("E158", e.cord_sup.phi); S("N158", e.fat_ps); S("C160", e.fat_pi)
    S("M162", e.pista); S("M163", e.acomodacao); S("C180", e.pf)
    for k, b in enumerate(e.barras):
        S(f"C{188 + k}", b.ys); S(f"D{188 + k}", b.n); S(f"E{188 + k}", b.phi)
    S("D193", e.barra_sup.n); S("E193", e.barra_sup.phi)
    S("H204", e.fck_mt); S("C205", e.sinf_lim_mt); S("C223", e.sinf_lim_elsd); S("C334", e.n_ram); S("C354", e.frete)
    wb.save(caminho)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("planilha"); ap.add_argument("saida")
    ap.add_argument("n", nargs="?", type=int, default=40)
    ap.add_argument("--recalculador", choices=RECALCULADORES, default="auto")
    ap.add_argument("--gravar-golden", action="store_true")
    ap.add_argument("--sem-laje", action="store_true", help="casos sem laje (docs/19, SL2): goldens *_sem_laje_*")
    a = ap.parse_args()
    os.makedirs(a.saida, exist_ok=True)
    random.seed(211 if a.sem_laje else 11)
    casos = [sem_laje(caso_aleatorio(i + 1), i) for i in range(a.n)] if a.sem_laje else [caso_aleatorio(i) for i in range(a.n)]
    arqs = []
    for i, e in enumerate(casos):
        p = os.path.join(a.saida, f"vpt_{i:03d}.xlsx"); escrever(a.planilha, e, p); arqs.append(p)
    rec = os.path.join(a.saida, "recalc")
    usado = recalcular(arqs, rec, a.recalculador)
    print("recalculador:", usado)

    golden, pior, dif, n_cmp, erros_motor, n_info = [], 0.0, 0, 0, 0, 0
    completo = []
    for i, e in enumerate(casos):
        ws = openpyxl.load_workbook(os.path.join(rec, f"vpt_{i:03d}.xlsx"), data_only=True).worksheets[0]
        try:
            r = calcular(e)
        except Exception as ex:
            r = None
            erros_motor += 1
            print(f"caso {i}: motor erro {ex}; Excel C307={ws['C307'].value!r}")
        celulas = sorted(k for k in (r or {}) if CELULA.match(k)) if r else []
        excel = {k: ws[k].value for k in celulas}
        golden.append({"entrada": dataclasses.asdict(e), "excel": excel,
                       "erro_motor": None if r else "exceção"})
        completo.append({"entrada": dataclasses.asdict(e),
                         "motor": {k: v for k, v in (r or {}).items() if isinstance(v, (int, float, str, bool, dict))}})
        for k in celulas:
            xv, mv = excel[k], r[k]
            if k in INFORMATIVAS and isinstance(xv, (int, float)):
                if abs(xv - mv) > 20 * e.vao / 100 + 1 + 1e-9:
                    print(f"caso {i} {k} (informativa): excel={xv} motor={mv}"); dif += 1
                elif xv != mv:
                    n_info += 1
                continue
            if isinstance(xv, (int, float)) and isinstance(mv, (int, float)):
                err = abs(xv - mv) / max(1e-6, abs(xv)); pior = max(pior, err); n_cmp += 1
                if err > 1e-9:
                    print(f"caso {i} {k}: excel={xv} motor={mv} err={err:.2e}"); dif += 1
            elif xv != mv:
                print(f"caso {i} {k}: excel={xv!r} motor={mv!r}"); dif += 1
    print(f"motor x {usado}: {a.n} casos, {n_cmp} valores numéricos comparados; diferenças: {dif}; "
          f"maior erro relativo: {pior:.2e}; casos com erro no motor: {erros_motor}; "
          f"DT118/H47 informativas dentro da tolerância de 1 ponto: {n_info}")
    if a.gravar_golden:
        gp = os.path.join(AQUI, "golden", "vpt_sem_laje_casos.json" if a.sem_laje else "vpt_casos.json")
        json.dump(golden, open(gp, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
        print("golden salvo em", gp)
        gc = os.path.join(AQUI, "golden", "vpt_sem_laje_motor_completo.json" if a.sem_laje else "vpt_motor_completo.json")
        json.dump(completo, open(gc, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
        print("golden completo do motor (porte C#) salvo em", gc)
    else:
        print("golden NÃO gravado (use --gravar-golden)")


if __name__ == "__main__":
    main()
