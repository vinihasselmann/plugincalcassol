"""Gera tests/golden/pontuais_ti.json — referência das CARGAS PONTUAIS nas vigas T e I (M2, extensão nossa,
2026-12-03) para o porte C#: casos do motor (todas as saídas) e do otimizador. Os goldens antigos (sem pontuais) não
mudam. Rodar só quando a regra das pontuais mudar de propósito.

Uso: python tests/gerar_golden_pontuais.py
"""
import dataclasses, json, os, random, sys, time

AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
sys.path.insert(0, AQUI)
import vpt_engine as T                                   # noqa: E402
import vpi_engine as I                                   # noqa: E402
from vpt_otimizador import dimensionar_t                 # noqa: E402
from vpi_otimizador import dimensionar_i                 # noqa: E402
import validar_excel_vpt as VT                           # noqa: E402  (gerador de casos aleatórios da T)
import validar_excel_vpi as VI                           # noqa: E402


def _motor(mod, cls, base, rnd):
    L = base.vao
    pts = [cls(round(rnd.uniform(0.1, 0.9) * L, 3), rnd.choice([0, 1.5, 4]), rnd.choice([0, 2, 6]), rnd.choice([0, 3, 8]))
           for _ in range(rnd.choice([1, 2]))]
    pts += [cls()] * (2 - len(pts))
    e = dataclasses.replace(base, pontuais=pts)
    r = mod.calcular(e)
    return {"entrada": dataclasses.asdict(e),
            "motor": {k: v for k, v in r.items() if isinstance(v, (int, float, str, bool, dict))}}


def _otim(dim, e):
    t = time.perf_counter()
    res = dim(e)
    out = {"entrada": dataclasses.asdict(e), "passou": res.passou, "modo": res.modo,
           "secao": res.secao.nome if res.secao else None, "mensagem": res.mensagem,
           "secoes_testadas": res.secoes_testadas, "avisos": res.avisos, "segundos": round(time.perf_counter() - t, 2)}
    if res.layout:
        L = res.layout
        out["layout"] = {"cord": list(L.cord), "barras": list(L.barras), "phi_barras": list(L.phi_barras)}
        out["calc"] = {k: res.calc[k] for k in ("Msd", "MRU", "Vsd", "VRd2", "TX_passiva", "TX_prot")}
    return out


def main():
    rnd = random.Random(29)
    random.seed(13); casos_i = [VI.caso_aleatorio(i) for i in range(12)]
    random.seed(11); casos_t = [VT.caso_aleatorio(i) for i in range(12)]
    motor_t, motor_i = [], []
    for e in casos_t:
        try:
            motor_t.append(_motor(T, T.CargaPontualT, e, rnd))
        except (ZeroDivisionError, ValueError):
            pass
    for e in casos_i:
        try:
            motor_i.append(_motor(I, I.CargaPontualI, e, rnd))
        except (ZeroDivisionError, ValueError):
            pass
    # otimizador: vigas moderadas com 1–2 pontuais (b/bw 40 — rápidas)
    ot_t = [_otim(dimensionar_t, T.EntradaVPT(vao=8.0, bw=40, h1=35, h3=10, laje_e="LP20", laje_d="LP20", vao_laje_e=7.0,
                                              vao_laje_d=7.0, pontuais=[T.CargaPontualT(4.0, 1.0, 1.0, 2.0), T.CargaPontualT()])),
            _otim(dimensionar_t, T.EntradaVPT(vao=9.0, bw=40, h1=45, h3=15, laje_e="LP26,5", laje_d="LP20", vao_laje_e=8.0,
                                              vao_laje_d=6.0, eng_e=1, pontuais=[T.CargaPontualT(3.0, 2.0, 0, 1.0),
                                                                                 T.CargaPontualT(6.5, 0, 1.5, 0)]))]
    ot_i = [_otim(dimensionar_i, I.EntradaVPI(b_capa=40, vao=10.0, bs=40, bw=40, ba=10, h1=10, h2=8, h3=54, h4=8, h5=10,
                                              laje_e="LP20", laje_d="LP20", vao_laje_e=6.0, vao_laje_d=6.0, acd_e=300, acd_d=300,
                                              pontuais=[I.CargaPontualI(5.0, 1.0, 2.0, 2.0), I.CargaPontualI()])),
            _otim(dimensionar_i, I.EntradaVPI(b_capa=40, vao=9.0, bs=40, bw=40, ba=10, h1=8, h2=7, h3=34, h4=7, h5=24,
                                              laje_e="LP20", laje_d="LP20", vao_laje_e=6.0, vao_laje_d=6.0, acd_e=300, acd_d=300,
                                              eng_d=0.5, pontuais=[I.CargaPontualI(2.5, 0, 3.0, 0), I.CargaPontualI(6.0, 1.0, 0, 2.0)]))]
    saida = {"motor_t": motor_t, "motor_i": motor_i, "otimizador_t": ot_t, "otimizador_i": ot_i}
    gp = os.path.join(AQUI, "golden", "pontuais_ti.json")
    json.dump(saida, open(gp, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print(f"motor T {len(motor_t)}, motor I {len(motor_i)}; otimizador T "
          f"{[(c['passou'], c['secao'], c['segundos']) for c in ot_t]}; I {[(c['passou'], c['secao'], c['segundos']) for c in ot_i]}")
    print("golden salvo em", gp)


if __name__ == "__main__":
    main()
