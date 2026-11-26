"""Paridade das REGRAS do otimizador (opção B, docs/07 §8): roda o otimizador do app existente
(calcvigas-main/engine/structural_frame.py::_optimize_vpl_case) trocando apenas o cálculo pelo
nosso motor (engine/vpl_engine.py) e compara a escolha com engine/vpl_otimizador.py.

Se as regras foram transcritas corretamente, a seção e a armadura escolhidas são idênticas.
Não altera calcvigas-main (só importa; a troca do cálculo é em memória).

Uso:  py -3.14 tests/comparar_otimizador_app.py [N_CASOS]   (precisa de pandas; não entra no pytest)
"""
import json
import os
import sys
import time

AQUI = os.path.dirname(os.path.abspath(__file__))
RAIZ = os.path.join(AQUI, "..")
sys.path.insert(0, os.path.join(RAIZ, "engine"))
sys.path.insert(0, os.path.join(RAIZ, "calcvigas-main"))

import vpl_engine as V                      # noqa: E402
import vpl_otimizador as O                  # noqa: E402
from engine import structural_frame as sf   # noqa: E402  (pacote engine do app)

CFG = O.Config()


def _entrada(d):
    d = dict(d)
    d["pontuais"] = [V.CargaPontual(**p) for p in d["pontuais"]]
    d["cord"] = [V.CamadaCord(**c) for c in d["cord"]]
    d["cord_sup"] = V.CamadaCord(**d["cord_sup"])
    d["barras"] = [V.CamadaBarra(**b) for b in d["barras"]]
    d["barra_sup"] = V.CamadaBarra(**d["barra_sup"])
    return V.EntradaVPL(**d)


def adaptador(base):
    """Substituto de run_vpl_case: candidato no formato do app → nosso motor → resultado no formato do app."""
    def run(c):
        n = [int(c.get(f"n_cord_c{i}", 0) or 0) for i in (1, 2, 3)]
        e = V.EntradaVPL(**{**base.__dict__})
        e.h, e.bw, e.bf = float(c["h"]), float(c["bw"]), float(c["bf"])
        e.cord = [V.CamadaCord(n[0] if sum(n) else V.CORD_ZERO, c["diam_mm"]),
                  V.CamadaCord(n[1], c["diam_mm"]), V.CamadaCord(n[2], c["diam_mm"])]
        e.cord_sup = V.CamadaCord(int(c.get("n_cord_sup", 0) or 0), c["diam_cord_sup_mm"])
        e.barras = [V.CamadaBarra(CFG.ys_barras[i - 1], int(c[f"n_barras_c{i}"]), c[f"diam_barra_c{i}_mm"])
                    for i in (1, 2, 3)]
        e.barra_sup = V.CamadaBarra(0, int(c["n_barras_sup"]), c["diam_barra_sup_mm"])
        try:
            r = V.calcular(e)
        except (ZeroDivisionError, ValueError) as exc:
            return {"status": "ERRO", "erro_msg": str(exc), "ok": False}
        ch = r["checks"]
        ok_els = all(ch[k] for k in CFG.checks if k not in ("elu_flexao", "elu_biela"))
        ok = ok_els and ch["elu_flexao"] and ch["elu_biela"]
        out = {k: c[k] for k in c if k.startswith(("n_cord_c", "n_barras_c", "diam_barra_c", "diam_cord_c"))}
        out.update(status="PASSA" if ok else "NAO PASSA", ok=ok, ok_flexao=ch["elu_flexao"],
                   ok_cisalhamento=ch["elu_biela"], ok_els=ok_els,
                   taxa_armadura_passiva=r["TX_passiva"], taxa_armadura_protendida=r["TX_prot"],
                   MRU_MSD=r["MRU"] / r["Msd"], sigma_inf_D=r["C143"], lim_inf_F=r["H140"],
                   h=e.h, bw=e.bw)
        return out
    return run


def params_app(e):
    _, lp = V.LAJES[e.laje]
    return {**sf.VPL_DEFAULTS, "h": e.h, "bw": e.bw, "bf": e.bf, "hinf": e.h - e.capa - lp,
            "hsup": lp + e.capa, "capa": e.capa, "lp_type": e.laje, "vao_viga": e.vao,
            "vao_laje": e.vao_laje, "acd": e.acd, "rev": e.rev}


def assinatura_app(r):
    cam = []
    for i in (1, 2, 3):
        nc, nb = int(r.get(f"n_cord_c{i}") or 0), int(r.get(f"n_barras_c{i}") or 0)
        cam.append((nc, nb, float(r.get(f"diam_barra_c{i}_mm")) if nb else 0))
    return r.get("secao_testada"), tuple(cam)


def assinatura_nossa(res):
    L = res.layout
    cam = tuple((L.cord[i], L.barras[i], float(L.phi_barras[i]) if L.barras[i] else 0) for i in range(3))
    return res.secao.nome, cam


def main(n_casos=None):
    casos = json.load(open(os.path.join(AQUI, "golden", "otimizador_casos.json"), encoding="utf-8"))
    casos = casos[:n_casos] if n_casos else casos
    original = sf.run_vpl_case
    iguais = 0
    try:
        for i, c in enumerate(casos):
            base = _entrada(c["entrada"])
            t = time.time()
            sf.run_vpl_case = adaptador(base)
            ra = sf._optimize_vpl_case(params_app(base))
            ta = time.time() - t
            t = time.time()
            rn = O.dimensionar(base)
            tn = time.time() - t
            a = (ra.get("status") == "PASSA",) + (assinatura_app(ra) if ra.get("status") == "PASSA" else ())
            n = (rn.passou,) + (assinatura_nossa(rn) if rn.passou else ())
            ok = a == n
            # divergência esperada: com capa do modelo ≠ 5 o plugin usa h = hinf + laje + capa
            # (decisão 2026-11-26); o app só casa o catálogo com capa 5 e testa apenas a modelada.
            # e acima do catálogo o plugin usa L estendidas de 5 em 5 cm (P13); o app para no catálogo.
            esperado = not ok and (base.capa != 5 or (rn.passou and rn.secao.tipo == "estendida"))
            iguais += ok or esperado
            tag = "IGUAL " if ok else ("ESPER." if esperado else "DIFERE")
            print(f"{i:2d} {tag} app={a}  nosso={n}  ({ta:.1f}s / {tn:.1f}s)")
    finally:
        sf.run_vpl_case = original
    print(f"\n{iguais}/{len(casos)} casos com a mesma escolha")
    return iguais == len(casos)


if __name__ == "__main__":
    sys.exit(0 if main(int(sys.argv[1]) if len(sys.argv) > 1 else None) else 1)
