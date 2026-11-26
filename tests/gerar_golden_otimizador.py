"""Gera tests/golden/otimizador_casos.json: entradas + solução do otimizador Python (referência
para o porte C#). Regras = app existente (opção B, docs/07 §8); paridade das regras conferida com
tests/comparar_otimizador_app.py.  Uso: python tests/gerar_golden_otimizador.py"""
import dataclasses, json, os, random, sys
AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, "..", "engine"))
from vpl_engine import EntradaVPL, LAJES
from vpl_otimizador import Config, dimensionar

random.seed(11)
entradas = []
for i in range(15):
    laje = random.choice(["LP15", "LP20", "LP26,5", "LP32"])
    _, lp = LAJES[laje]
    hinf = random.choice([40, 50, 60])
    entradas.append(EntradaVPL(vao=round(random.uniform(5, 13), 2), laje=laje, acd=random.choice([300, 500]),
                               vao_laje=round(random.uniform(5, 10), 1), bw=40, bf=20, h=hinf + lp + 5,
                               caa=random.choice(["II", "III"]), uso=random.choice(["residencial", "comercial"])))
# casos fixos: só passa em L estendida (P13) | capa 7 (LP20) | seção modelada fora do catálogo
entradas.append(EntradaVPL(vao=14, laje="LP26,5", acd=500, vao_laje=10, bw=40, bf=20, h=72))
entradas.append(EntradaVPL(vao=9, laje="LP20", capa=7, acd=300, vao_laje=7, bw=40, bf=20, h=67))
entradas.append(EntradaVPL(vao=9.61, laje="LP20", acd=300, vao_laje=7.5, bw=40, bf=20, h=70))
# capa do modelo ≠ 5 (decisão 2026-11-26): LP26,5 + capa 7 → L74/L84/L94; vão longo para forçar troca
entradas.append(EntradaVPL(vao=11, laje="LP26,5", capa=7, acd=500, vao_laje=8, bw=40, bf=20, h=74))
# não passa em nenhuma seção, nem nas L estendidas até 120 cm (caminho "NÃO PASSA")
entradas.append(EntradaVPL(vao=20, laje="LP32", acd=500, vao_laje=10, bw=40, bf=20, h=77))

casos = []
for i, e in enumerate(entradas):
    res = dimensionar(e, Config())
    L = res.layout
    casos.append({
        "entrada": dataclasses.asdict(e),
        "passou": res.passou, "modo": res.modo, "avisos": res.avisos, "mensagem": res.mensagem,
        "secao_original": res.secao_original, "secao_tipo": res.secao.tipo if res.secao else None,
        "secoes_testadas": res.secoes_testadas,
        "secao": dataclasses.asdict(res.secao) if res.secao else None,
        "layout": dataclasses.asdict(L) if L else None,
        "solucao": dataclasses.asdict(res.entrada) if res.entrada else None,
        "C143": res.calc["C143"] if res.calc else None,
        "H140": res.calc["H140"] if res.calc else None,
        "TX_passiva": res.calc["TX_passiva"] if res.calc else None,
        "TX_prot": res.calc["TX_prot"] if res.calc else None,
    })
    print(i, res.passou, res.modo, res.secao.nome if res.secao else "-", res.mensagem)
json.dump(casos, open(os.path.join(AQUI, "golden", "otimizador_casos.json"), "w", encoding="utf-8"),
          ensure_ascii=False, indent=1)

# o golden completo do motor inclui as soluções do otimizador → regenerar junto
sys.path.insert(0, AQUI)
import gerar_golden_motor  # noqa: E402
gerar_golden_motor.main()
