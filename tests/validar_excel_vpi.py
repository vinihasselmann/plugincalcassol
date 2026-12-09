"""VP-I (etapa I2): gera casos aleatórios (semente fixa), grava cópias da planilha VP-I, recalcula no
Excel ou LibreOffice (tests/recalcular.py), compara TODAS as células que o motor replica e, com
--gravar-golden, grava tests/golden/vpi_casos.json e tests/golden/vpi_motor_completo.json.

Uso:
  python tests/validar_excel_vpi.py "referencias/VIGA 01 - VPI 50X90.xlsx" <pasta_tmp> [N]
         [--recalculador auto|excel|libreoffice] [--gravar-golden]

Independente da VP-L e da VP-T (não toca nos validadores nem nos goldens delas).
"""
import argparse, dataclasses, json, os, random, re, sys, warnings
import openpyxl

warnings.filterwarnings("ignore")
AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
sys.path.insert(0, AQUI)
from vpi_engine import (EntradaVPI, CamadaCordI, CamadaBarraI, LAJES_I, USO_TXT_I, CORD_ZERO_I, calcular)
from recalcular import recalcular, RECALCULADORES

CELULA = re.compile(r"^[A-Z]{1,2}\d+$")
# DT109/H52/H51 (largura colaborante máxima, só informativa — referência do b.capa na janela): contam pontos do
# diagrama com M- = 0; no apoio o Excel pode contar um ponto a mais/menos. Tolerância: 1 passo (20·vão/100) + 1.
INFORMATIVAS = {"DT109", "H52", "H51"}
with open(os.path.join(AQUI, "..", "engine", "catalogo_vpi.json"), encoding="utf-8") as f:
    SECOES = json.load(f)["I"]


def caso_aleatorio(i):
    e = EntradaVPI()
    if i == 0:
        return e                                    # o caso salvo na planilha (VIGA 01)
    r = random
    e.caa = r.choice(["I", "II", "III", "IV"])
    e.vao = round(r.uniform(6, 18), 2)
    e.fck = r.choice([40, 45, 50, 50, 55, 60])      # > 50 cobre o 2º ramo de Eci/fctm/Eci.j
    e.fckj = r.choice([25, 30, 35])
    e.fck_cp = r.choice([30, 35, 40, 55])
    e.cob = r.choice([2.5, 3])
    if r.random() < 0.85:
        s = r.choice(SECOES)
        e.bs, e.bw, e.ba = s["bs"], s["bw"], s["ba"]
        e.h1, e.h2, e.h3, e.h4, e.h5 = s["h1"], s["h2"], s["h3"], s["h4"], s["h5"]
    else:                                           # fora do catálogo (topo ≠ base)
        e.bw = r.choice([40, 50]); e.bs = e.bw + r.choice([0, 10, 25]); e.ba = r.choice([10, 15, 20])
        e.h1, e.h2, e.h3, e.h4, e.h5 = r.choice([8, 10]), r.choice([7, 8, 10]), r.choice([34, 54, 64]), \
            r.choice([7, 8, 10]), r.choice([10, 15, 24])
    e.capa = r.choice([5, 7, 10])
    e.b_capa = r.choice([40, 40, 100, 170])
    e.sc_g1 = r.choice([0, 0, 0.5]); e.sc_g2 = r.choice([0, 0, 0.3]); e.sc_q = r.choice([0, 0, 0.8])
    lps = [k for k in LAJES_I if k != "0"]   # "0" (sem laje) tem casos próprios (docs/19)
    e.laje_e = r.choice(lps)
    e.laje_d = e.laje_e if r.random() < 0.5 else r.choice(lps)
    e.rev_e, e.rev_d = r.choice([100, 150, 200]), r.choice([100, 150, 200])
    e.acd_e, e.acd_d = r.choice([200, 300, 500, 800, 1000]), r.choice([200, 300, 500, 800, 1000])
    e.vao_laje_e, e.vao_laje_d = round(r.uniform(4, 12), 1), round(r.uniform(4, 12), 1)
    e.eng_e = r.choice([0, 0, 0, 1, 0.5])
    e.eng_d = r.choice([0, 0, 0, 1, 0.5])
    e.h_par = r.choice([0, 0, 3])
    e.qm = r.choice([0, 0, 0.2])
    e.uso = r.choice(list(USO_TXT_I))
    n1 = r.choice([CORD_ZERO_I, 2, 4, 6, 8, 10])
    n2 = r.choice([0, 2, 3, 4, 6]) if n1 >= 4 else 0
    n3 = r.choice([0, 2, 4]) if n2 >= 2 else 0
    phi = r.choice([12.7, 12.7, 9.5, 15.2])
    e.cord = [CamadaCordI(n1, phi), CamadaCordI(n2, phi), CamadaCordI(n3, r.choice([12.7, 15.2]))]
    e.cord_sup = CamadaCordI(r.choice([0, 2]), 9.5)
    e.barras = [CamadaBarraI(5, 2, r.choice([10, 12.5, 16, 20, 25, 32])),
                CamadaBarraI(12, r.choice([0, 2, 4]), r.choice([10, 16, 20])),
                CamadaBarraI(18, r.choice([0, 0, 2]), r.choice([12.5, 25]))]
    e.barra_sup = CamadaBarraI(0, 2, r.choice([10, 12.5, 16]))
    e.fck_mt = r.choice([30, 35])
    return e


def sem_laje(e, i):
    """SL2 (docs/19): variantes sem laje — 0: os dois lados "0" e capa 0; 1: direita "0"; 2: esquerda "0";
    3: os dois lados "0" com capa. Lado sem laje: vão, revestimento e acidental 0."""
    k = i % 4
    lados = ("e", "d") if k in (0, 3) else ("d",) if k == 1 else ("e",)
    for l in lados:
        setattr(e, f"laje_{l}", "0"); setattr(e, f"vao_laje_{l}", 0); setattr(e, f"rev_{l}", 0); setattr(e, f"acd_{l}", 0)
    if k == 0:
        e.capa = 0
    if k in (0, 3):   # sem laje nos dois lados: cargas distribuídas digitadas (C56:C58) em metade dos casos
        e.sc_g1, e.sc_g2, e.sc_q = (round(random.uniform(0.2, 1.5), 2), round(random.uniform(0, 0.8), 2),
                                    round(random.uniform(0, 1.2), 2)) if i % 8 < 4 else (0, 0, 0)
    return e


def escrever(src, e, caminho):
    wb = openpyxl.load_workbook(src)
    ws = wb.worksheets[0]
    S = ws.__setitem__
    S("C5", e.caa); S("C6", e.vao); S("C7", e.fck); S("C8", e.fckj); S("C9", e.fck_cp); S("C10", e.cob)
    S("C13", e.es); S("C19", e.alfa_sec)
    S("C41", e.bs); S("C42", e.bw); S("C43", e.ba)
    S("C44", e.h1); S("C45", e.h2); S("C46", e.h3); S("C47", e.h4); S("C48", e.h5)
    S("C51", e.capa); S("C52", e.b_capa)
    S("C56", e.sc_g1); S("C57", e.sc_g2); S("C58", e.sc_q)
    S("C63", 0 if e.laje_e == "0" else e.laje_e); S("F63", e.rev_e); S("G63", e.acd_e); S("H63", e.vao_laje_e)
    S("C64", 0 if e.laje_d == "0" else e.laje_d); S("F64", e.rev_d); S("G64", e.acd_d); S("H64", e.vao_laje_d)
    S("C67", e.eng_e); S("C68", e.eng_d); S("C76", e.h_par); S("C115", e.qm)
    S("B121", USO_TXT_I[e.uso])
    for k, c in enumerate(e.cord):
        S(f"D{147 + k}", c.n); S(f"E{147 + k}", c.phi)
    S("D152", e.cord_sup.n); S("E152", e.cord_sup.phi); S("O152", e.fat_ps); S("C154", e.fat_pi)
    S("N156", e.pista); S("N157", e.acomodacao); S("C173", e.pf)
    for k, b in enumerate(e.barras):
        S(f"C{181 + k}", b.ys); S(f"D{181 + k}", b.n); S(f"E{181 + k}", b.phi)
    S("D186", e.barra_sup.n); S("E186", e.barra_sup.phi)
    S("H197", e.fck_mt); S("C198", e.sinf_lim_mt); S("C216", e.sinf_lim_elsd); S("C329", e.n_ram)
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
    random.seed(213 if a.sem_laje else 13)
    casos = [sem_laje(caso_aleatorio(i + 1), i) for i in range(a.n)] if a.sem_laje else [caso_aleatorio(i) for i in range(a.n)]
    arqs = []
    for i, e in enumerate(casos):
        p = os.path.join(a.saida, f"vpi_{i:03d}.xlsx"); escrever(a.planilha, e, p); arqs.append(p)
    rec = os.path.join(a.saida, "recalc")
    usado = recalcular(arqs, rec, a.recalculador)
    print("recalculador:", usado)

    golden, completo, pior, dif, n_cmp, erros_motor = [], [], 0.0, 0, 0, 0
    for i, e in enumerate(casos):
        ws = openpyxl.load_workbook(os.path.join(rec, f"vpi_{i:03d}.xlsx"), data_only=True).worksheets[0]
        try:
            r = calcular(e)
        except Exception as ex:
            r = None
            erros_motor += 1
            print(f"caso {i}: motor erro {ex}; Excel C302={ws['C302'].value!r}")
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
                continue
            if isinstance(xv, (int, float)) and isinstance(mv, (int, float)):
                err = abs(xv - mv) / max(1e-6, abs(xv)); pior = max(pior, err); n_cmp += 1
                if err > 1e-9:
                    print(f"caso {i} {k}: excel={xv} motor={mv} err={err:.2e}"); dif += 1
            elif xv != mv:
                print(f"caso {i} {k}: excel={xv!r} motor={mv!r}"); dif += 1
    print(f"motor x {usado}: {a.n} casos, {n_cmp} valores numéricos comparados; diferenças: {dif}; "
          f"maior erro relativo: {pior:.2e}; casos com erro no motor: {erros_motor}")
    if a.gravar_golden:
        gp = os.path.join(AQUI, "golden", "vpi_sem_laje_casos.json" if a.sem_laje else "vpi_casos.json")
        json.dump(golden, open(gp, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
        print("golden salvo em", gp)
        gc = os.path.join(AQUI, "golden", "vpi_sem_laje_motor_completo.json" if a.sem_laje else "vpi_motor_completo.json")
        json.dump(completo, open(gc, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
        print("golden completo do motor (porte C#) salvo em", gc)
    else:
        print("golden NÃO gravado (use --gravar-golden)")


if __name__ == "__main__":
    main()
