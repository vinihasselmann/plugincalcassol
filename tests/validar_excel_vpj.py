"""Validação do motor da calha J (engine/vpj_engine.py — cópia do motor da L) contra a planilha nova
'referencias/VIGA 00 - VPJ 00X00.xlsx' (etapa CL2). Gera casos J/U aleatórios (semente 23), escreve cada um numa CÓPIA da
planilha (a original não é alterada), recalcula no Excel/LibreOffice e compara. Só com --gravar-golden regrava
tests/golden/vpj_casos.json (entrada + células do Excel + todas as saídas escalares do motor, para o porte C#).

Uso:
  python tests/validar_excel_vpj.py "referencias/VIGA 00 - VPJ 00X00.xlsx" <pasta_tmp> [N]
         [--recalculador auto|excel|libreoffice] [--gravar-golden]
"""
import os, json, dataclasses, random, sys, warnings, argparse
import openpyxl
warnings.filterwarnings("ignore")
AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, '..', 'engine'))
sys.path.insert(0, AQUI)
from vpj_engine import EntradaVPJ, CamadaCord, CamadaBarra, CargaPontual, LAJES, calcular
from recalcular import recalcular, RECALCULADORES

ap = argparse.ArgumentParser()
ap.add_argument("planilha")
ap.add_argument("saida")
ap.add_argument("n", nargs="?", type=int, default=40)
ap.add_argument("--recalculador", choices=RECALCULADORES, default="auto")
ap.add_argument("--gravar-golden", action="store_true", help="regrava tests/golden/vpj_casos.json")
ARGS = ap.parse_args()
SRC, OUT, N = ARGS.planilha, ARGS.saida, ARGS.n
os.makedirs(OUT, exist_ok=True)
random.seed(23)

USO_TXT = {
    "residencial": "Locais em que não há predominancia de pesos de equipamentos que permaneçam fixos por longos periodos de tempo, nem de elevadas concentrações de pessoas.",
    "comercial": "Locais em que há predominancia de pesos de equipamentos que permaneçam fixos por longos periodos de tempo, ou de elevadas concentrações de pessoas.",
    "garagem": "Bibliotecas, arquivos, oficinas e garagens.",
}


def caso_aleatorio(i):
    e = EntradaVPJ()
    if i == 0:
        return e                                    # J60-40x60 do Paletrans (padrão da planilha: LP20 só à esquerda)
    if i == 1:                                      # U central: lajes dos dois lados + reação de terça W pelas SC
        return EntradaVPJ(laje_d="LP26,5", vao_laje_d=8, rev_d=150, acd_d=500, sc_g1=0.7, sc_g2=0.6, sc_q=0.25)
    if i == 2:                                      # sem laje nos dois lados: só canal, água e SC (calha só de cobertura)
        return EntradaVPJ(laje_e="0", vao_laje_e=0, rev_e=0, acd_e=0, sc_g1=0.7, sc_g2=0.6, sc_q=0.25)
    e.caa = random.choice(["I", "II", "III", "IV"])
    e.vao = round(random.uniform(4, 15), 2)
    e.fck = random.choice([40, 45, 50])
    e.fckj = random.choice([25, 30, 35])
    e.bw = random.choice(range(30, 65, 5))
    e.h = random.choice(range(40, 125, 5))
    e.canal_topo = random.choice(range(15, e.bw - 9))
    e.canal_fundo = random.choice(range(10, e.canal_topo + 1))
    e.canal_prof = random.choice(range(10, min(40, e.h - 20) + 1))
    e.h_maior = e.h + random.choice([0, 0, 5, 10, 20, 30])
    for lado in ("e", "d"):
        m = random.choice(list(LAJES) + ["0"])
        setattr(e, f"laje_{lado}", m)
        sem = m == "0" and random.random() < 0.7     # "0" com vão 0 (plugin) ou com vão digitado (a capa ainda carrega)
        setattr(e, f"vao_laje_{lado}", 0 if sem else round(random.uniform(3, 12), 2))
        setattr(e, f"rev_{lado}", 0 if sem else random.choice([0, 100, 200]))
        setattr(e, f"acd_{lado}", 0 if sem else random.choice([200, 300, 500]))
    e.capa_laje = random.choice([0, 5, 5, 7, 10])
    if random.random() < 0.5:
        e.sc_g1, e.sc_g2, e.sc_q = (round(random.uniform(0, 1.5), 3) for _ in range(3))
    e.uso = random.choice(list(USO_TXT))
    e.h_par = random.choice([0, 0, 0, 2.6])
    if random.random() < 0.2:
        e.capa, e.b_capa = 5, random.choice([0, e.bw])
    if random.random() < 0.2:
        e.pontuais = [CargaPontual(round(e.vao * 0.4, 2), 1, 0.5, 0.5), CargaPontual()]
    lim = {30: 6, 35: 7, 40: 8, 45: 9, 50: 10, 55: 11, 60: 12}[e.bw]
    n1 = random.choice(range(2, lim + 1, 2))
    n2 = random.choice([0, 2, 4]) if n1 == lim else 0
    e.cord = [CamadaCord(n1, 12.7), CamadaCord(n2, 12.7), CamadaCord(0, 12.7)]
    e.cord_sup = CamadaCord(random.choice([0, 2]), 9.5)
    e.barras = [CamadaBarra(5, 2, random.choice([10, 12.5, 16, 20, 25])),
                CamadaBarra(12, random.choice([0, 2]), random.choice([10, 16])), CamadaBarra(18, 0, 20)]
    e.barra_sup = CamadaBarra(0, 2, 10)
    return e


def escrever(e, path):
    wb = openpyxl.load_workbook(SRC)
    ws = wb.active
    S = lambda c, v: ws.__setitem__(c, v)
    S("C2", e.caa); S("C3", e.vao); S("C4", e.fck); S("C5", e.fckj); S("C6", e.fck_cp); S("C7", e.cob)
    S("C29", e.bw); S("C31", e.b_capa); S("C32", e.h); S("C33", e.capa); S("C34", e.hs)
    S("K38", e.canal_topo); S("K39", e.canal_fundo); S("K40", e.canal_prof); S("K41", e.h_maior)
    for r, lado in ((39, "e"), (41, "d")):
        m = getattr(e, f"laje_{lado}")
        S(f"C{r}", 0 if m == "0" else m)            # "0" = número 0 (texto dá #N/D no PROCV, como na T/I)
        S(f"F{r}", getattr(e, f"rev_{lado}")); S(f"G{r}", getattr(e, f"acd_{lado}")); S(f"H{r}", getattr(e, f"vao_laje_{lado}"))
    S("K43", e.capa_laje); S("K44", e.sc_g1); S("K45", e.sc_g2); S("K46", e.sc_q); S("C47", e.h_par)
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
    "bf": "C30", "lp": "C40", "pp_e": "D39", "pp_d": "D41", "cap": "E39", "a_canal": "K42", "ac": "C35",
    "pp_viga": "C75", "g1": "C77", "g2": "C78", "q": "C79",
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
print(f"motor J x {usado}: {N} casos, {len(CELLS)} grandezas cada; diferenças: {falhas}; maior erro relativo: {pior:.2e}")

gpath = os.path.join(AQUI, "golden", "vpj_casos.json")
if ARGS.gravar_golden:
    json.dump(golden, open(gpath, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("golden salvo em", gpath)
else:
    print("golden NÃO regravado (use --gravar-golden)")
