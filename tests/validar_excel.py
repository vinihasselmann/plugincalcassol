"""Gera casos aleatórios, recalcula a planilha original no LibreOffice, compara com o motor
e grava tests/golden/vpl_casos.json (casos de referência usados pelos testes automáticos).

Uso: python tests/validar_excel.py "referencias/VIGA_00 - VPL_00X00.xlsx" /tmp/val 40
Requer LibreOffice (soffice) no PATH.
"""
import os, json, dataclasses, random, subprocess, sys, shutil, warnings
import openpyxl
warnings.filterwarnings("ignore")
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'engine'))
from vpl_engine import *

SRC = sys.argv[1]
OUT = sys.argv[2]
N = int(sys.argv[3]) if len(sys.argv) > 3 else 40
os.makedirs(OUT, exist_ok=True)
random.seed(7)

USO_TXT = {
    "residencial": "Locais em que não há predominancia de pesos de equipamentos que permaneçam fixos por longos periodos de tempo, nem de elevadas concentrações de pessoas.",
    "comercial": "Locais em que há predominancia de pesos de equipamentos que permaneçam fixos por longos periodos de tempo, ou de elevadas concentrações de pessoas.",
    "garagem": "Bibliotecas, arquivos, oficinas e garagens.",
}

def caso_aleatorio(i):
    e = EntradaVPL()
    if i == 0:
        return e  # caso original
    e.caa = random.choice(["I", "II", "III", "IV"])
    e.vao = round(random.uniform(5, 14), 2)
    e.fck = random.choice([40, 45, 50])
    e.fckj = random.choice([25, 30, 35])
    e.bw = random.choice([30, 40, 50])
    e.h = random.choice([45, 50, 55, 60, 65, 70, 80, 90])
    e.laje = random.choice(list(LAJES))
    e.capa = random.choice([5, 6, 8])
    e.rev = random.choice([100, 150, 200])
    e.acd = random.choice([200, 300, 500, 1000])
    e.vao_laje = round(random.uniform(4, 12), 1)
    e.h_par = random.choice([0, 0, 3])
    e.uso = random.choice(list(USOS))
    if random.random() < 0.4:
        e.pontuais = [CargaPontual(round(e.vao * 0.3, 2), 2, 1, 1), CargaPontual(round(e.vao * 0.7, 2), 1.5, 0.5, 1)]
    phi = random.choice([9.5, 12.7, 15.2])
    n1 = random.choice([CORD_ZERO, 2, 4, 6])
    e.cord = [CamadaCord(n1, phi), CamadaCord(random.choice([0, 3, 5]) if n1 >= 4 else 0, phi), CamadaCord(0, phi)]
    e.cord_sup = CamadaCord(random.choice([0, 2]), 9.5)
    e.barras = [CamadaBarra(e.cob + 0.8 + 0.8, 2, random.choice([10, 12.5, 16, 20])),
                CamadaBarra(13, random.choice([0, 3]), 12.5), CamadaBarra(0, 0, 0)]
    e.barra_sup = CamadaBarra(0, 2, random.choice([10, 12.5]))
    return e

def escrever(e, path):
    wb = openpyxl.load_workbook(SRC)
    ws = wb.active
    S = lambda c, v: ws.__setitem__(c, v)
    S("C2", e.caa); S("C3", e.vao); S("C4", e.fck); S("C5", e.fckj); S("C6", e.fck_cp); S("C7", e.cob)
    S("C29", e.bw); S("C30", e.bf); S("C31", e.b_capa); S("C32", e.h); S("C33", e.capa); S("C34", e.hs)
    S("C39", e.laje); S("F39", e.rev); S("G39", e.acd); S("H39", e.vao_laje); S("C47", e.h_par)
    S("B81", USO_TXT[e.uso])
    for k, p in enumerate(e.pontuais):
        r = 44 + k
        S(f"C{r}", p.x); S(f"D{r}", p.g1); S(f"E{r}", p.g2); S(f"F{r}", p.q)
    for k, c in enumerate(e.cord):
        S(f"D{96+k}", c.n); S(f"E{96+k}", c.phi)
    S("D101", e.cord_sup.n); S("E101", e.cord_sup.phi)
    for k, b in enumerate(e.barras):
        S(f"C{148+k}", b.ys); S(f"D{148+k}", b.n); S(f"E{148+k}", b.phi)
    S("D153", e.barra_sup.n); S("E153", e.barra_sup.phi)
    wb.save(path)

CELLS = {
    "Msd": "C159", "C143": "C143", "H140": "H140", "H143": "H143", "C142": "C142", "H142": "H142",
    "H112": "H112", "H113": "H113", "C131": "C131", "C132": "C132", "MRU": "C201", "Vsd": "C206",
    "VRd2": "C210", "TX_passiva": "C233", "TX_prot": "C235", "custo": "C241", "ix": "C64", "cg_f": "C69",
}

casos = [caso_aleatorio(i) for i in range(N)]
for i, e in enumerate(casos):
    escrever(e, f"{OUT}/caso_{i:03d}.xlsx")
rec = f"{OUT}/recalc"
os.makedirs(rec, exist_ok=True)
subprocess.run(["soffice", "--headless", "--calc", "--convert-to", "xlsx", "--outdir", rec] +
               [f"{OUT}/caso_{i:03d}.xlsx" for i in range(N)], check=True, capture_output=True)

pior = 0; falhas = 0; golden = []
for i, e in enumerate(casos):
    ws = openpyxl.load_workbook(f"{rec}/caso_{i:03d}.xlsx", data_only=True).active
    golden.append({"entrada": dataclasses.asdict(e),
                   "excel": {k: ws[c].value for k, c in CELLS.items()},
                   "excel_celulas": CELLS})
    try:
        r = calcular(e)
    except Exception as ex:
        print(i, "motor erro", ex); falhas += 1; continue
    for k, cell in CELLS.items():
        xv, mv = ws[cell].value, r[k]
        if not isinstance(xv, (int, float)) or mv is None:
            if (mv is None) != (not isinstance(xv, (int, float))):
                print(f"caso {i} {k}: excel={xv!r} motor={mv!r}"); falhas += 1
            continue
        err = abs(xv - mv) / max(1e-6, abs(xv))
        pior = max(pior, err)
        if err > 1e-9:
            print(f"caso {i} {k}: excel={xv} motor={mv} err={err:.2e}"); falhas += 1
print(f"{N} casos, {len(CELLS)} grandezas cada; diferenças: {falhas}; maior erro relativo: {pior:.2e}")
gpath = os.path.join(os.path.dirname(os.path.abspath(__file__)), "golden", "vpl_casos.json")
json.dump(golden, open(gpath, "w"), ensure_ascii=False, indent=1)
print("golden salvo em", gpath)
