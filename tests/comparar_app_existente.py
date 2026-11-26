"""Compara o motor do app anterior (CassolPreCalc) com a verdade do Excel (tests/golden/vpl_casos.json)
e, opcionalmente, o otimizador antigo com o nosso (tests/golden/otimizador_casos.json).

O app é um build PyInstaller (Python 3.14). Este script NÃO altera nada em CassolPreCalc/: lê o
CassolPreCalc.exe, extrai os módulos engine/*, ui/* e data/* (bytecode) para uma pasta temporária
e os importa. Por isso precisa rodar com Python 3.14 + pandas:

    py -3.14 tests/comparar_app_existente.py                 # motor x Excel (40 casos)
    py -3.14 tests/comparar_app_existente.py --otimizador    # + otimizador antigo x nosso (15 casos)
    py -3.14 tests/comparar_app_existente.py --md saida.md   # grava as tabelas em Markdown

Como o objetivo é comparar FÓRMULAS, o motor antigo recebe a mesma armadura e as mesmas posições
da planilha (yp equivalente das cordoalhas, ys de cada camada passiva, cordoalha/barra superior).
Para isso, em memória (não no app), são relaxadas três travas de detalhamento do app antigo:
capa ∈ {5,7,10}, validação de camadas compartilhadas e posições fixas das camadas passivas.
Cargas pontuais e parede (C44:F47) não existem no app antigo: esses casos são marcados.
"""
from __future__ import annotations

import argparse
import json
import marshal
import math
import os
import statistics
import struct
import sys
import tempfile
import zlib

AQUI = os.path.dirname(os.path.abspath(__file__))
RAIZ = os.path.dirname(AQUI)
EXE = os.path.join(RAIZ, "CassolPreCalc", "CassolPreCalc.exe")

USO_PSI = {  # B81 -> (psi1, psi2) e código LAJE_Psi do app antigo
    "residencial": (0.4, 0.3, "0"),
    "comercial": (0.6, 0.4, "1"),
    "garagem": (0.7, 0.6, "2"),
}


# ----------------------------------------------------------------------------
# Extração (somente leitura do exe)
# ----------------------------------------------------------------------------
def extrair_modulos(exe: str, destino: str, pacotes=("engine", "ui", "data")) -> int:
    data = open(exe, "rb").read()
    i = data.rfind(b"MEI\014\013\012\013\016")
    if i < 0:
        raise RuntimeError("cookie PyInstaller não encontrado")
    _, pkglen, tocpos, toclen, pyver, _ = struct.unpack("!8sIIii64s", data[i:i + 88])
    if pyver != 314:
        raise RuntimeError(f"build feito com Python {pyver}; rode este script com a mesma versão")
    inicio = len(data) - pkglen
    toc = data[inicio + tocpos:inicio + tocpos + toclen]
    p, pyz = 0, None
    while p < len(toc):
        esz, pos, csz, _, _, typ = struct.unpack("!IIIIBc", toc[p:p + 18])
        if typ == b"z":
            pyz = data[inicio + pos:inicio + pos + csz]
        p += esz
    magic = pyz[4:8]
    (tpos,) = struct.unpack("!i", pyz[8:12])
    indice = marshal.loads(pyz[tpos:])
    n = 0
    for nome, (tipo, pos, tam) in (indice.items() if isinstance(indice, dict) else indice):
        partes = nome.split(".")
        if partes[0] not in pacotes:
            continue
        if tipo == 3:  # namespace package
            os.makedirs(os.path.join(destino, *partes), exist_ok=True)
            continue
        cru = zlib.decompress(pyz[pos:pos + tam])
        alvo = (os.path.join(destino, *partes, "__init__.pyc") if tipo == 1
                else os.path.join(destino, *partes[:-1], partes[-1] + ".pyc"))
        os.makedirs(os.path.dirname(alvo), exist_ok=True)
        with open(alvo, "wb") as f:
            f.write(magic + b"\0" * 12 + cru)
        n += 1
    return n


# ----------------------------------------------------------------------------
# Motor antigo x Excel
# ----------------------------------------------------------------------------
# chave do golden -> (chave no resultado do app antigo, descrição)
EQUIVALENCIA = {
    "Msd": ("Msd", "Msd ELU (C159)"),
    "MRU": ("MRU", "MRU (C201)"),
    "Vsd": ("Vsd", "Vsd (C206)"),
    "VRd2": ("VRd2", "VRd2 (C210)"),
    "C143": ("sigma_inf_D", "σinf ELS-D (C143)"),
    "H140": ("lim_inf_F", "limite fissuração (H140)"),
    "C142": ("sigma_sup_D", "σsup ELS-D (C142)"),
    "H142": ("sigma_sup_F", "σsup ELS-F (H142)"),
    "H143": ("sigma_inf_F", "σinf ELS-F (H143)"),
    "H112": ("sigma_sup_ato", "σsup ato (H112)"),
    "H113": ("sigma_inf_ato", "σinf ato (H113)"),
    "cg_f": ("cg_f", "cg seção composta (C69)"),
    "TX_passiva": ("taxa_armadura_passiva", "taxa passiva (C233)"),
    "TX_prot": ("taxa_armadura_protendida", "taxa protendida (C235)"),
}
SEM_EQUIVALENTE = {
    "C131": "montagem σsup (C131) — app antigo não verifica montagem",
    "C132": "montagem σinf (C132) — app antigo não verifica montagem",
    "ix": "Ix com armadura homogeneizada (C64) — app antigo usa Ix bruto, sem aço",
    "custo": "custo/m (C241) — app antigo não calcula custo",
}


def params_antigos(e: dict, vpl_engine) -> dict:
    """EntradaVPL (dict do golden) -> params de engine.runner.run_case, mesma armadura/posições."""
    _, lp = vpl_engine.LAJES[e["laje"]]
    hsup = lp + e["capa"] + e["hs"]
    psi1, psi2, _ = USO_PSI[e["uso"]]
    # cordoalhas inferiores: total e yp equivalente da planilha (C99)
    cord = [c for c in e["cord"]]
    n_cord = sum(int(c["n"]) for c in cord)                    # 0,0001 -> 0
    c96 = e["cob"] + 1 + cord[0]["phi"] / 20
    ys_c = [c96, c96 + 4, c96 + 8]
    areas = [vpl_engine.CORDOALHAS[c["phi"]] * int(c["n"]) for c in cord]
    yp = sum(a * y for a, y in zip(areas, ys_c)) / sum(areas) if n_cord else None
    b = e["barras"]
    p = {
        "h": e["h"], "bw": e["bw"], "bf": e["bf"], "hsup": hsup, "hinf": e["h"] - hsup,
        "hs": e["hs"], "cob": e["cob"], "capa": e["capa"],
        "fck": e["fck"], "fckj": e["fckj"], "fck_capa": e["fck_cp"], "caa": e["caa"],
        "fat_pi": e["fat_pi"], "dpi": e["dpi"], "dps": e["dps"],
        "vao_viga": e["vao"], "lp_type": e["laje"], "vao_laje": e["vao_laje"],
        "acd": e["acd"], "rev": e["rev"], "psi1": psi1, "psi2": psi2,
        "n_cord": n_cord, "yp": yp, "diam_mm": cord[0]["phi"],
        "n_cord_sup": int(e["cord_sup"]["n"]), "diam_cord_sup_mm": e["cord_sup"]["phi"],
        "yp_cord_sup": -(e["cob"] + 1 + e["cord_sup"]["phi"] / 20),        # C101
        "n_barras_c1": int(b[0]["n"]), "n_barras_c2": int(b[1]["n"]), "n_barras_c3": int(b[2]["n"]),
        "diam_barra_c1_mm": b[0]["phi"] or 12.5, "diam_barra_c2_mm": b[1]["phi"] or 12.5,
        "diam_barra_c3_mm": b[2]["phi"] or 12.5,
        "n_barras_sup": int(e["barra_sup"]["n"]), "diam_barra_sup_mm": e["barra_sup"]["phi"],
        "ys_barra_sup": -(e["cob"] + 0.8 + e["barra_sup"]["phi"] / 20),    # C153
    }
    ys_bar = {"n_barras_c1": b[0]["ys"] or 5.0, "n_barras_c2": b[1]["ys"] or 12.0,
              "n_barras_c3": b[2]["ys"] or 18.0}
    return p, ys_bar


def _entrada(m, d):
    """dict (asdict de EntradaVPL) -> EntradaVPL do nosso motor (igual a tests/test_vpl.py)."""
    d = dict(d)
    d["pontuais"] = [m.CargaPontual(**p) for p in d["pontuais"]]
    d["cord"] = [m.CamadaCord(**c) for c in d["cord"]]
    d["cord_sup"] = m.CamadaCord(**d["cord_sup"])
    d["barras"] = [m.CamadaBarra(**b) for b in d["barras"]]
    d["barra_sup"] = m.CamadaBarra(**d["barra_sup"])
    return m.EntradaVPL(**d)


def rel(a, b):
    return abs(a - b) / max(abs(b), 1e-9)


def comparar_motor(runner, vpl_engine, golden):
    runner.ALLOWED_CAPAS = set(range(0, 51))                 # trava de capa (em memória)
    runner._validate_shared_layer_layout = lambda params: None  # trava de camadas (em memória)
    linhas, erros, avisos_caso = [], [], {}
    for i, g in enumerate(golden):
        e = g["entrada"]
        p, ys_bar = params_antigos(e, vpl_engine)
        runner.PASSIVE_LAYER_YS = ys_bar                      # posições da planilha (em memória)
        r = runner.run_case(p)
        tem_pontual = any(x["g1"] or x["g2"] or x["q"] for x in e["pontuais"]) or e["h_par"]
        if tem_pontual:
            avisos_caso[i] = "cargas pontuais/parede (o app antigo ignora)"
        if r.get("status") == "ERRO":
            erros.append((i, r.get("erro_msg")))
            continue
        for k, (ka, _) in EQUIVALENCIA.items():
            xv, av = g["excel"].get(k), r.get(ka)
            if isinstance(xv, (int, float)) and isinstance(av, (int, float)) and not math.isnan(av):
                linhas.append((i, k, xv, av, rel(av, xv), bool(tem_pontual)))
    return linhas, erros, avisos_caso


def tabela_motor(linhas, erros, n_casos):
    out = ["| Grandeza | Casos | Dif. rel. mediana | Dif. rel. máx. | Casos com dif. > 1% | "
           "Mediana sem cargas pontuais |", "|---|---|---|---|---|---|"]
    for k, (_, desc) in EQUIVALENCIA.items():
        ds = [l[4] for l in linhas if l[1] == k]
        ds_sp = [l[4] for l in linhas if l[1] == k and not l[5]]
        if not ds:
            out.append(f"| {desc} | 0 | — | — | — | — |")
            continue
        med_sp = f"{statistics.median(ds_sp):.1%}" if ds_sp else "—"
        out.append(f"| {desc} | {len(ds)} | {statistics.median(ds):.1%} | {max(ds):.1%} | "
                   f"{sum(d > 0.01 for d in ds)} | {med_sp} |")
    for k, desc in SEM_EQUIVALENTE.items():
        out.append(f"| {desc} | — | sem equivalente | | | |")
    txt = "\n".join(out)
    txt += f"\n\nCasos golden: {n_casos}; rodaram no app antigo: {n_casos - len(erros)}; com erro: {len(erros)}.\n"
    for i, msg in erros:
        txt += f"- caso {i}: {msg}\n"
    return txt


def tabela_caso0(linhas):
    out = ["| Grandeza | Excel | App antigo | Dif. |", "|---|---|---|---|"]
    for i, k, xv, av, d, _ in linhas:
        if i == 0:
            out.append(f"| {EQUIVALENCIA[k][1]} | {xv:.3f} | {av:.3f} | {d:.1%} |")
    return "\n".join(out)


# ----------------------------------------------------------------------------
# Otimizador antigo x nosso
# ----------------------------------------------------------------------------
def comparar_otimizador(sf, casos):
    out = ["| # | Vão | Laje | Vão laje | acd | Seção modelada | Nosso: seção / modo / armadura / Tx CA / Tx CP | "
           "App antigo: seção / armadura / Tx CA / Tx CP / status |", "|---|---|---|---|---|---|---|---|"]
    for i, c in enumerate(casos):
        e = c["entrada"]
        _, _, psi_cod = USO_PSI[e["uso"]]
        linha = {  # mesma forma que a tabela do Revit chega ao app (cm, colunas canônicas)
            "id_elemento": f"V{i:02d}", "tipo_elemento": "VPL", "nome_tipo": "L",
            "peca_altura_pre": e["h"], "peca_largura_pre": e["bw"],
            "vao_viga": e["vao"] * 100, "lp_type": e["laje"], "vao_laje": e["vao_laje"] * 100,
            "acd": e["acd"], "rev": e["rev"], "capa": e["capa"], "laje_psi": psi_cod,
            "fck": e["fck"], "fckj": e["fckj"], "fck_capa": e["fck_cp"],
        }
        params = sf._vpl_params(linha)
        params["caa"] = e["caa"]
        r = sf._optimize_vpl_case(params)
        if c["passou"]:
            s = c["solucao"]
            nc = "+".join(f"{x['n'] if x['n'] >= 1 else 0:g}" for x in s["cord"])
            nb = "+".join(f"{x['n']:g}" for x in s["barras"][:2])
            arm = (f"cord {nc} Ø{s['cord'][0]['phi']:g}; " if c["modo"] == "CP" else "") + \
                f"barras {nb} Ø{s['barras'][0]['phi']:g}"
            nosso = (f"{c['secao']['nome']} / {c['modo']} / {arm} / "
                     f"{c.get('_tx_ca', 0):.0f} / {c.get('_tx_cp', 0):.0f}")
        else:
            nosso = "não passa"
        ant_sec = r.get("secao") or r.get("secao_original") or "—"
        nc = "+".join(str(int(r.get(f"n_cord_c{j}") or 0)) for j in (1, 2, 3))
        nb = "+".join(str(int(r.get(f"n_barras_c{j}") or 0)) for j in (1, 2, 3))
        db = "/".join(f"{r.get(f'diam_barra_c{j}_mm') or 0:g}" for j in (1, 2, 3)
                      if int(r.get(f"n_barras_c{j}") or 0))
        arm = (f"cord {nc} Ø12,7; " if nc != "0+0+0" else "") + f"barras {nb} Ø{db}"
        ant = (f"{ant_sec} / {arm} / {r.get('taxa_armadura_passiva', float('nan')):.0f} / "
               f"{r.get('taxa_armadura_protendida', float('nan')):.0f} / {r.get('status')}")
        out.append(f"| {i} | {e['vao']:g} | {e['laje']} | {e['vao_laje']:g} | {e['acd']:g} | "
                   f"L{e['h']:g}/{e['h'] - (5 + {'LP15':15,'LP20':20,'LP26,5':27,'LP32':32}[e['laje']]):g}x{e['bw']:g} | "
                   f"{nosso} | {ant} |")
    return "\n".join(out)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--otimizador", action="store_true")
    ap.add_argument("--md", help="grava as tabelas em Markdown neste arquivo")
    args = ap.parse_args()

    tmp = tempfile.mkdtemp(prefix="cassolprecalc_")
    n = extrair_modulos(EXE, tmp)
    sys.path.insert(0, tmp)
    sys.path.insert(0, os.path.join(RAIZ, "engine"))
    import engine.runner as runner          # noqa: E402  (app antigo)
    import engine.structural_frame as sf    # noqa: E402  (app antigo)
    import vpl_engine                        # noqa: E402  (nosso motor, por nome de arquivo)

    golden = json.load(open(os.path.join(AQUI, "golden", "vpl_casos.json"), encoding="utf-8"))
    linhas, erros, _ = comparar_motor(runner, vpl_engine, golden)
    md = [f"Módulos extraídos do exe: {n} (em {tmp})\n",
          "## Motor antigo x Excel (40 casos golden)\n", tabela_motor(linhas, erros, len(golden)),
          "\n### Caso 0 (caso original da planilha)\n", tabela_caso0(linhas)]

    if args.otimizador:
        # recarrega o módulo para desfazer os relaxamentos feitos na comparação do motor
        import importlib
        importlib.reload(runner)
        importlib.reload(sf)
        casos = json.load(open(os.path.join(AQUI, "golden", "otimizador_casos.json"), encoding="utf-8"))
        for c in casos:
            if c["passou"]:
                rr = vpl_engine.calcular(_entrada(vpl_engine, c["solucao"]))
                c["_tx_ca"], c["_tx_cp"] = rr["TX_passiva"], rr["TX_prot"]
        md += ["\n## Otimizador antigo x nosso (15 casos de tests/golden/otimizador_casos.json)\n",
               comparar_otimizador(sf, casos)]

    texto = "\n".join(md)
    print(texto)
    if args.md:
        with open(args.md, "w", encoding="utf-8") as f:
            f.write(texto)


if __name__ == "__main__":
    sys.path.insert(0, AQUI)
    main()
