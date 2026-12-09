"""Golden do P-Calc 1.4 (fase PI2a — docs/21, docs/02-pcalc.md).

Roda o cálculo do PRÓPRIO P-Calc (jar descompactado do referencias/PCalc-1.4.exe, só local em
ferramentas/pcalc-local/pcalc.jar — ver ferramentas/pcalc/README.md) pelo script jjs ferramentas/pcalc/oraculo.js,
sem abrir janela, e grava tests/golden/pcalc_casos.json (verdade para o porte Python/C#).

Uso: .venv\\Scripts\\python tests/gerar_golden_pcalc.py
Precisa do Java 8 (jjs). Casos: seções do catálogo de pilares (BASES da REV.09), os 2 vínculos, os 5 métodos de
2ª ordem, as 3 opções de "quando calcular", as 3 de fluência, fck ≤ e > 50 MPa, armação pela tela "Armação"
(nx, ny, d', Ø) e por coordenadas, tração, seção que não resiste ao Nd, FS < 1, e o dimensionamento automático.
"""
from __future__ import annotations

import json
import math
import os
import subprocess
import sys
import tempfile
from pathlib import Path

RAIZ = Path(__file__).resolve().parents[1]
JAR = RAIZ / "ferramentas" / "pcalc-local" / "pcalc.jar"
ORACULO = RAIZ / "ferramentas" / "pcalc" / "oraculo.js"
SAIDA = RAIZ / "tests" / "golden" / "pcalc_casos.json"
JJS_PADRAO = r"C:\Program Files\Java\jre1.8.0_481\bin\jjs.exe"


def esf(n, mx_base, mx_topo=0.01, fator_my=0.10, my_topo=0.0):
    """Linha de esforços do P-Calc: [N, Mx topo, My topo, Mx base, My base] (tf, tf·m)."""
    return [n, mx_topo, my_topo, mx_base, round(fator_my * mx_base, 4)]


def arm(nx, ny, fi, cob=2.5, est=0.5, dl=None):
    """Armação pela tela "Armação": nx barras nos lados horizontais, ny nos verticais, d' = cob + est + Ø/2."""
    if dl is None:
        dl = round(cob + est + fi / 2.0, 3)
    return {"nx": nx, "ny": ny, "dL": dl, "fi": fi}


def caso(id_, hx, hy, l, n_m, armacao=None, vinc=1, modo="verificar", **config):
    c = {"id": id_, "modo": modo, "config": {"fck": 0.5, **config},
         "secao": {"hx": hx, "hy": hy, "vinculacao": vinc, "l": l}, "esforcos": n_m}
    if armacao is not None:
        if isinstance(armacao, list):
            c["barras"] = armacao
        else:
            c["armacao"] = armacao
    return c


def casos():
    cs = []
    # 1. o projeto real do usuário, lido do arquivo e montado do zero (têm de ser iguais)
    cs.append({"id": "P1-arquivo", "arquivo": "referencias/P1", "modo": "verificar"})
    p1 = [[-155.08, 0.01, 0, 37.47, 3.74], [-127.43, 0.01, 0, 37.47, 3.74]]
    cs.append(caso("P1-novo", 60, 60, 1518, p1, {"nx": 5, "ny": 5, "dL": 5, "fi": 2.5}))

    # 2. seções do catálogo × fluxo Cassol (Fz máx / Fz mín, My = 10 % Mx, base engastada, topo ~0)
    tab = [  # hx, hy, l, Nmáx, Nmín, Mx base, armação
        (30, 30, 600, -45.0, -30.0, 6.5, arm(3, 3, 1.6)),
        (40, 40, 720, -80.0, -55.0, 14.0, arm(3, 3, 2.0)),
        (40, 60, 900, -120.0, -90.0, 25.0, arm(3, 4, 2.0)),
        (60, 40, 900, -120.0, -90.0, 25.0, arm(4, 3, 2.0)),
        (50, 50, 1000, -150.0, -110.0, 30.0, arm(4, 4, 2.0)),
        (50, 60, 1200, -160.0, -120.0, 35.0, arm(4, 5, 2.5)),
        (70, 70, 1400, -250.0, -180.0, 60.0, arm(5, 5, 2.5)),
        (80, 80, 1600, -350.0, -260.0, 90.0, arm(6, 6, 2.5)),
        (50, 100, 1200, -300.0, -220.0, 120.0, arm(4, 7, 2.5)),
        (30, 50, 650, -60.0, -40.0, 12.0, arm(3, 4, 1.6)),
    ]
    for hx, hy, l, nmax, nmin, mx, a in tab:
        cs.append(caso(f"S{hx}x{hy}-L{l}", hx, hy, l, [esf(nmax, mx), esf(nmin, mx)], a))

    # 3. métodos de 2ª ordem (1–5) e quando calcular (1 sempre, 2 se λ ≥ λ1, 3 nunca) — mesma seção
    base = [esf(-140.0, 32.0, mx_topo=-12.0, my_topo=1.0), esf(-100.0, 32.0, mx_topo=8.0)]
    for met in (1, 2, 3, 4, 5):
        for quando in (1, 2):
            cs.append(caso(f"M{met}-C{quando}", 50, 60, 1100, base, arm(4, 4, 2.0),
                           metodoSegOrd=met, calcular2ord=quando))
    cs.append(caso("M1-C2-curto", 50, 60, 350, base, arm(4, 4, 2.0), calcular2ord=2))
    cs.append(caso("C3-sem2ord", 50, 60, 1100, base, arm(4, 4, 2.0), calcular2ord=3))

    # 4. balanço (lfl = 2l) com os métodos 1, 3 e 4
    bal = [esf(-90.0, 22.0, mx_topo=3.0), esf(-60.0, 18.0)]
    for met in (1, 3, 4):
        cs.append(caso(f"Balanco-M{met}", 50, 50, 500, bal, arm(4, 4, 2.0), vinc=2, metodoSegOrd=met))

    # 5. fluência (λ > 90 para a opção 2 valer) e fck
    esbelto = [esf(-70.0, 12.0), esf(-50.0, 12.0)]
    for fl in (1, 2, 3):
        cs.append(caso(f"Fluencia{fl}-l95", 40, 40, 1100, esbelto, arm(3, 3, 2.0), considerarFluencia=fl))
    for fl in (1, 2, 3):
        cs.append(caso(f"Fluencia{fl}-M4", 40, 40, 1100, esbelto, arm(3, 3, 2.0), considerarFluencia=fl,
                       metodoSegOrd=4))
    cs.append(caso("Fluencia1-M4-l70", 40, 40, 800, esbelto, arm(3, 3, 2.0), considerarFluencia=1, metodoSegOrd=4))
    for fck in (0.3, 0.35, 0.4, 0.6, 0.7):
        cs.append(caso(f"fck{int(fck * 100)}", 50, 50, 900, [esf(-130.0, 28.0), esf(-95.0, 28.0)],
                       arm(4, 4, 2.0), fck=fck))

    # 6. curvatura simples × dupla (αb), momento mínimo governando, My relevante
    cs.append(caso("CurvDupla", 50, 50, 800, [[-120.0, -20.0, 2.0, 25.0, -2.5]], arm(4, 4, 2.0)))
    cs.append(caso("CurvSimples", 50, 50, 800, [[-120.0, 20.0, 2.0, 25.0, 2.5]], arm(4, 4, 2.0)))
    cs.append(caso("MomMin", 40, 40, 500, [esf(-200.0, 0.5)], arm(3, 3, 2.0)))
    cs.append(caso("Obliqua", 40, 60, 800, [[-110.0, 5.0, 8.0, 20.0, 14.0]], arm(3, 4, 2.0), metodoSegOrd=5))

    # 7. tração, seção que não resiste ao Nd, FS < 1, única seção
    cs.append(caso("Tracao", 40, 40, 600, [[25.0, 0.01, 0, 8.0, 0.8], esf(-40.0, 8.0)], arm(3, 3, 2.0)))
    cs.append(caso("NaoResisteNd", 30, 30, 500, [esf(-400.0, 5.0)], arm(2, 2, 1.6)))
    cs.append(caso("FSmenor1", 40, 40, 900, [esf(-120.0, 30.0)], arm(2, 2, 1.25)))
    cs.append(caso("UnicaSecao", 50, 50, 0, [[-150.0, 25.0, 4.0, 0, 0]], arm(4, 4, 2.0), vinc=0))

    # 8. armação por coordenadas (assimétrica) e d' diferente
    barras = [[5, 5, math.pi * 2.0 ** 2 / 4, 2.0], [45, 5, math.pi * 2.0 ** 2 / 4, 2.0],
              [5, 55, math.pi * 2.5 ** 2 / 4, 2.5], [45, 55, math.pi * 2.5 ** 2 / 4, 2.5],
              [25, 55, math.pi * 1.6 ** 2 / 4, 1.6]]
    cs.append(caso("Coordenadas", 50, 60, 900, [esf(-110.0, 22.0)], barras))
    cs.append(caso("dL6", 60, 60, 1000, [esf(-180.0, 40.0)], arm(4, 4, 2.5, dl=6.0)))

    # 9. dimensionamento automático (Dimensiona) — menor custo entre os Ø
    for hx, hy, l, n_m in [
        (60, 60, 1518, p1),
        (40, 40, 720, [esf(-80.0, 14.0), esf(-55.0, 14.0)]),
        (50, 60, 1200, [esf(-160.0, 35.0), esf(-120.0, 35.0)]),
        (30, 30, 400, [esf(-40.0, 2.0)]),                          # As,mín governa
        (70, 70, 1400, [esf(-250.0, 60.0), esf(-180.0, 60.0)]),
        (40, 40, 1000, [esf(-150.0, 45.0)]),                       # pode não passar
    ]:
        cs.append(caso(f"Dim-{hx}x{hy}-L{l}", hx, hy, l, n_m, modo="dimensionar"))
    cs.append(caso("Dim-50x50-M3", 50, 50, 1000, [esf(-150.0, 30.0)], modo="dimensionar", metodoSegOrd=3))
    return cs


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    if not JAR.exists():
        sys.exit(f"Falta {JAR} — ver ferramentas/pcalc/README.md (extrair o jar do PCalc-1.4.exe).")
    jjs = os.environ.get("JJS", JJS_PADRAO)
    cs = casos()
    with tempfile.TemporaryDirectory() as tmp:
        ent, sai = Path(tmp) / "casos.json", Path(tmp) / "saida.json"
        ent.write_text(json.dumps(cs), encoding="utf-8")
        subprocess.run([jjs, "-cp", str(JAR), str(ORACULO), "--", str(ent), str(sai)],
                       cwd=RAIZ, check=True, timeout=1800, stdout=subprocess.DEVNULL)
        res = json.loads(sai.read_text(encoding="utf-8"))
    golden = {
        "fonte": "P-Calc 1.4 (referencias/PCalc-1.4.exe), cálculo do próprio programa via ferramentas/pcalc/oraculo.js",
        "unidades": "tf, cm, tf/cm², tf·m; N de compressão negativo; esforcos = [N, MxTopo, MyTopo, MxBase, MyBase]",
        "casos": [{k: v for k, v in r.items() if k != "ms"} for r in res],  # sem o tempo: golden estável
    }
    SAIDA.write_text(json.dumps(golden, ensure_ascii=False), encoding="utf-8")
    for r in res:
        s = r["saida"]
        if r["modo"] == "verificar":
            print(f"{r['id']:<22} FS mín {s['fsMin']:<10} comb {s['combFsMin']}  {r['ms']:.0f} ms")
        else:
            esc = s["opcoes"][s["iCustoMin"]] if s["iCustoMin"] is not None and s["iCustoMin"] >= 0 else None
            txt = "—" if not esc or not esc["barras"] else \
                f"{len(esc['barras'])} Ø{esc['fi'] * 10:g} ({esc['obs'] or 'ok'})"
            print(f"{r['id']:<22} escolhido {txt}  {r['ms']:.0f} ms")
    print(f"{len(res)} casos → {SAIDA.relative_to(RAIZ)} ({SAIDA.stat().st_size / 1e6:.1f} MB)")


if __name__ == "__main__":
    main()
