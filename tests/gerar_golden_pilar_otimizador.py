"""Golden do otimizador dos pilares (PI5): engine/pilar_otimizador.py → tests/golden/pilar_otimizador_casos.json.

Lento em Python (1–3 min por seção dimensionada); o porte C# reproduz em segundos.
Uso: .venv\\Scripts\\python tests/gerar_golden_pilar_otimizador.py
"""
import json
import os
import sys
import time

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
import pilar_levantamento as pl  # noqa: E402
import pilar_otimizador as o  # noqa: E402
import portico as po  # noqa: E402

sys.stdout.reconfigure(encoding="utf-8")


def _lev_golden(i):
    g = json.load(open(os.path.join(AQUI, "golden", "pilar_levantamento_casos.json"), encoding="utf-8"))
    return g[i]["pilar"], g[i]["obra"]


def _entradas(pilar, obra):
    ob = dict(obra)
    ob["lajes"] = [pl.LajeObra(**x) for x in ob["lajes"]]
    ob["arrimos"] = [pl.ArrimoObra(**x) for x in ob["arrimos"]]
    ob["vigas"] = [tuple(v) for v in ob["vigas"]]
    p = dict(pilar)
    for k in ("lajes", "vigas", "arrimos"):
        p[k] = [tuple(x) for x in p[k]]
    p["escada"], p["fechamento"] = tuple(p["escada"]), tuple(p["fechamento"])
    return pl.EntradaPilar(**p), pl.Obra(**ob)


def _sec(s):
    return {"nome": s.nome, "b": s.b, "h": s.h}


def _res_secao(t):
    return {"secao": _sec(t.secao), "arma": t.arma, "motivo": t.motivo, "fi": t.fi, "nLadoX": t.n_lado_x,
            "nLadoY": t.n_lado_y, "nBarras": t.n_barras, "areaAs": t.area_as, "rho": t.rho, "taxa": t.taxa,
            "fsMin": t.fs_min, "obs": t.obs,
            "opcoes": [{"fi": f, "obs": ob, "area": a} for f, ob, a in t.opcoes]}


def _res_pilar(r):
    return {"nome": r.nome, "esforcos": r.esforcos, "tentativas": [_res_secao(t) for t in r.tentativas]}


def casos_pilar():
    return [
        ("P1-50x60", o.SecaoPilar("50x60", 0.5, 0.6), 15.18, (157.16404, 129.3314, 0.0, 37.47230514236717)),
        ("troca-30x30", o.SecaoPilar("30x30", 0.3, 0.3), 6.0, (80.0, 50.0, 0.0, 14.0)),
        ("tracao-40x40", o.SecaoPilar("40x40", 0.4, 0.4), 8.0, (40.0, -6.0, 0.0, 9.0)),
        ("curv-dupla-40x50", o.SecaoPilar("40x50", 0.4, 0.5), 7.0, (120.0, 90.0, -6.0, 12.0)),
    ]


def main():
    out = []
    for cid, sec, l, (fmax, fmin, mt, mb) in casos_pilar():
        t0 = time.time()
        esf = o.esforcos_pcalc(fmax, fmin, mt, mb)
        r = o.otimizar_pilar(cid, sec, l, esf)
        out.append({"id": cid, "tipo": "pilar", "entrada": {"secao": _sec(sec), "altura_tramo": l, "fz_max": fmax,
                                                            "fz_min": fmin, "m_topo": mt, "m_base": mb},
                    "saida": _res_pilar(r)})
        f = r.final
        print(f"{cid}: {len(r.tentativas)} seções, final {f.secao.nome if f else '—'} "
              f"{f.secao.b if f else ''}x{f.secao.h if f else ''} taxa {f.taxa if f else '—'} ({time.time() - t0:.0f} s)",
              flush=True)

    # pórtico 0X com o P1 da REV.09 em todos os pilares (cargas iguais), pilares 50x50 de partida
    t0 = time.time()
    pilar, obra = _lev_golden(0)
    lev, ob = _entradas(pilar, obra)
    ent = po.portico_0x()
    pilares = [o.PilarDoPortico(o.SecaoPilar("50x50", 0.5, 0.5), lev) for _ in ent.pilares]
    r = o.dimensionar_portico(ent, pilares, ob)
    out.append({"id": "PORTICO-0X", "tipo": "portico",
                "entrada": {"secao_inicial": _sec(pilares[0].secao), "pilar": pilar, "obra": obra},
                "saida": {"iteracoes": r.iteracoes, "secoes": [_sec(s) for s in r.secoes], "fz": r.fz,
                          "pilares": [_res_pilar(p) for p in r.pilares]}})
    print(f"PORTICO-0X: {r.iteracoes} iterações, seções {[s.nome + f' {s.b}x{s.h}' for s in r.secoes]} "
          f"({time.time() - t0:.0f} s)", flush=True)

    p = os.path.join(AQUI, "golden", "pilar_otimizador_casos.json")
    with open(p, "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False, indent=1)
    print(f"{len(out)} casos → {p}")


if __name__ == "__main__":
    main()
