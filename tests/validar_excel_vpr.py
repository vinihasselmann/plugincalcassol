"""Validação do motor da R (engine/vpr_engine.py — cópia do motor da L) contra a PRÓPRIA planilha da L, como o usuário
faz à mão (planilha_mao/VIGA 11 - VAR 20X50): bf = bw, laje "0", capa 0, parede digitada. Gera casos R aleatórios
(semente 17), escreve cada um numa CÓPIA da planilha (a original não é alterada), recalcula no Excel/LibreOffice e
compara. Só com --gravar-golden regrava tests/golden/vpr_casos.json (entrada + células do Excel + todas as saídas
escalares do motor, para o porte C#).

Uso:
  python tests/validar_excel_vpr.py "referencias/VIGA_00 - VPL_00X00.xlsx" <pasta_tmp> [N]
         [--recalculador auto|excel|libreoffice] [--gravar-golden]
"""
import os, json, dataclasses, random, sys, warnings, argparse
import openpyxl
warnings.filterwarnings("ignore")
AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, '..', 'engine'))
sys.path.insert(0, AQUI)
from vpr_engine import EntradaVPR, CamadaCord, CamadaBarra, CargaPontual, LAJES, calcular
from recalcular import recalcular, RECALCULADORES

ap = argparse.ArgumentParser()
ap.add_argument("planilha")
ap.add_argument("saida")
ap.add_argument("n", nargs="?", type=int, default=40)
ap.add_argument("--recalculador", choices=RECALCULADORES, default="auto")
ap.add_argument("--gravar-golden", action="store_true", help="regrava tests/golden/vpr_casos.json")
ARGS = ap.parse_args()
SRC, OUT, N = ARGS.planilha, ARGS.saida, ARGS.n
os.makedirs(OUT, exist_ok=True)
random.seed(17)

USO_TXT = {
    "residencial": "Locais em que não há predominancia de pesos de equipamentos que permaneçam fixos por longos periodos de tempo, nem de elevadas concentrações de pessoas.",
    "comercial": "Locais em que há predominancia de pesos de equipamentos que permaneçam fixos por longos periodos de tempo, ou de elevadas concentrações de pessoas.",
    "garagem": "Bibliotecas, arquivos, oficinas e garagens.",
}


def caso_aleatorio(i):
    e = EntradaVPR()
    if i == 0:
        return e                                    # V11 com capa 0 (padrão da R)
    if i == 1:
        return EntradaVPR(capa=5)                   # V11 exatamente como na planilha à mão
    e.caa = random.choice(["I", "II", "III", "IV"])
    e.vao = round(random.uniform(3, 12), 2)
    e.fck = random.choice([40, 45, 50])
    e.fckj = random.choice([25, 30, 35])
    e.bw = random.choice(range(15, 55, 5))
    e.bf = e.bw
    e.h = random.choice(range(30, 125, 5))
    e.uso = random.choice(list(USO_TXT))
    e.h_par = random.choice([0, 0, 2.6, 3.0, 4.5])            # parede (caixa ligada/desligada)
    if random.random() < 0.25:                                # laje ligada (raro na R)
        e.laje = random.choice([k for k in LAJES if k != "0"])
        e.vao_laje = round(random.uniform(3, 9), 1)
        e.rev = random.choice([100, 200]); e.acd = random.choice([200, 500])
        e.capa = random.choice([0, 5])
    if random.random() < 0.2:
        e.pontuais = [CargaPontual(round(e.vao * 0.4, 2), 1, 0.5, 0.5), CargaPontual()]
    if e.bw >= 25 and random.random() < 0.4:                  # RR3: protensão só com bw ≥ 25
        e.cord = [CamadaCord(random.choice([2, 4]), 12.7), CamadaCord(0, 12.7), CamadaCord(0, 12.7)]
        e.cord_sup = CamadaCord(2, 9.5)
    else:                                                     # sem protensão: 0,01 na camada 2 (planilha à mão)
        e.cord = [CamadaCord(0, 12.7), CamadaCord(0.01, 12.7), CamadaCord(0, 12.7)]
    e.barras = [CamadaBarra(5, 2, random.choice([10, 12.5, 16, 20, 25])),
                CamadaBarra(12, random.choice([0, 2]), random.choice([10, 16])), CamadaBarra(18, 0, 20)]
    e.barra_sup = CamadaBarra(0, 2, 10)
    return e


def escrever(e, path):
    wb = openpyxl.load_workbook(SRC)
    ws = wb.active
    S = lambda c, v: ws.__setitem__(c, v)
    S("C2", e.caa); S("C3", e.vao); S("C4", e.fck); S("C5", e.fckj); S("C6", e.fck_cp); S("C7", e.cob)
    S("C29", e.bw); S("C30", e.bf); S("C31", e.b_capa); S("C32", e.h); S("C33", e.capa); S("C34", e.hs)
    S("C39", 0 if e.laje == "0" else e.laje)                  # na planilha a linha "sem laje" é o número 0
    S("F39", e.rev); S("G39", e.acd); S("H39", e.vao_laje); S("C47", e.h_par)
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
usado = recalcular([f"{OUT}/caso_{i:03d}.xlsx" for i in range(N)], rec, ARGS.recalculador)
print("recalculador:", usado)

pior = 0; falhas = 0; golden = []
for i, e in enumerate(casos):
    ws = openpyxl.load_workbook(f"{rec}/caso_{i:03d}.xlsx", data_only=True).active
    try:
        r = calcular(e)
    except Exception as ex:
        print(i, "motor erro", ex); falhas += 1; continue
    golden.append({"entrada": dataclasses.asdict(e),
                   "excel": {k: ws[c].value for k, c in CELLS.items()}, "excel_celulas": CELLS,
                   "motor": {k: v for k, v in r.items() if isinstance(v, (int, float, str, bool, dict))}})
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
print(f"motor R x {usado}: {N} casos, {len(CELLS)} grandezas cada; diferenças: {falhas}; maior erro relativo: {pior:.2e}")

gpath = os.path.join(AQUI, "golden", "vpr_casos.json")
if ARGS.gravar_golden:
    json.dump(golden, open(gpath, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("golden salvo em", gpath)
else:
    print("golden NÃO regravado (use --gravar-golden)")
