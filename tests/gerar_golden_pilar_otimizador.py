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
    return {"nome": r.nome, "atual": _sec(r.atual), "esforcos": r.esforcos,
            "tentativas": [_res_secao(t) for t in r.tentativas]}


def _regra(r):
    return {"face_min_cm": r.face_min_cm, "dim_max_cm": r.dim_max_cm, "passo_cm": r.passo_cm, "teto_taxa": r.teto_taxa,
            "lambda_max": r.lambda_max, "proporcao_max": r.proporcao_max, "lado_maior_min_cm": r.lado_maior_min_cm}


def casos_pilar():
    """RP14: a faixa (face mín. = bw da viga, dim. máx.) fica estreita para o golden não levar horas em Python."""
    def R(face, dmax, teto_taxa=200.0):          # golden gerado com teto 200 e sem RP16 (gravados em cada caso)
        return o.RegraSecoes(face, dmax, 5, teto_taxa=teto_taxa, lambda_max=None, proporcao_max=None, lado_maior_min_cm=None)
    return [
        ("P1-50x60", o.secao(50, 60), 15.18, (157.16404, 129.3314, 0.0, 37.47230514236717), R(55, 70)),
        ("troca-30x30", o.secao(30, 30), 6.0, (80.0, 50.0, 0.0, 14.0), R(30, 45)),
        ("reduz-40x40", o.secao(40, 40), 8.0, (40.0, -6.0, 0.0, 9.0), R(25, 40)),
        ("bw-viga-35", o.secao(40, 50), 7.0, (120.0, 90.0, -6.0, 12.0), R(20, 50).com_bw(32)),
        ("teto-300", o.secao(50, 60), 15.18, (157.16404, 129.3314, 0.0, 37.47230514236717), R(50, 55, teto_taxa=300)),
    ]


def main():
    out = []
    for cid, sec, l, (fmax, fmin, mt, mb), regra in casos_pilar():
        t0 = time.time()
        esf = o.esforcos_pcalc(fmax, fmin, mt, mb)
        r = o.otimizar_pilar(cid, sec, l, esf, regra=regra)
        out.append({"id": cid, "tipo": "pilar", "entrada": {"secao": _sec(sec), "altura_tramo": l, "fz_max": fmax,
                                                            "fz_min": fmin, "m_topo": mt, "m_base": mb,
                                                            "regra": _regra(regra)},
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
    regra = o.RegraSecoes(60, 65, 5, teto_taxa=200.0, lambda_max=None, proporcao_max=None, lado_maior_min_cm=None)
    pilares = [o.PilarDoPortico(o.secao(50, 50), lev, regra) for _ in ent.pilares]
    r = o.dimensionar_portico(ent, pilares, ob)
    out.append({"id": "PORTICO-0X", "tipo": "portico",
                "entrada": {"secao_inicial": _sec(pilares[0].secao), "regra": _regra(regra), "pilar": pilar,
                            "obra": obra},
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
