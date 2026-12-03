"""N2 (docs/11-renumerar.md) — golden da rotina Dynamo referencias/RenomearElementos.dyn executada sobre os tipos de um modelo real.

Executa o CÓDIGO ORIGINAL do nó Python do .dyn (fmt, compute_viga_name, compute_pilar_name, compute_laje_name) — só
get_double/get_marca são trocadas pelos valores lidos do Revit pela ponte Cassol.RevitMcp (coleta só leitura, JSON).
Saída: tests/golden/renumerar_modelo.json (tipo, parâmetros, nome da rotina ou erro) — o C# (Renumerador) tem de bater.

Uso: python tests/gerar_golden_renumerar.py <tipos_modelo.json>
"""
import json, os, sys

AQUI = os.path.dirname(os.path.abspath(__file__))
dyn = json.load(open(os.path.join(AQUI, "..", "referencias", "RenomearElementos.dyn"), encoding="utf-8-sig"))
codigo = next(n["Code"] for n in dyn["Nodes"] if "Code" in n)
inicio, fim = codigo.index("P_SECAO_ALTURA = "), codigo.index("results = {")
ns = {}
exec(codigo[inicio:fim], ns)                         # constantes + funções originais da rotina

dados = json.load(open(sys.argv[1], encoding="utf-8"))
casos = []
for t in dados["tipos"]:
    ns["get_double"] = lambda fs, nome: fs["parametros"].get(nome)
    ns["get_marca"] = lambda fs: fs["marca"]
    if t["familia"] == "Piso":
        nome, erro = ns["compute_laje_name"](t)
    else:
        cfg = next(c for c in ns["FAMILIES"] if c["name"] == t["familia"])
        nome, erro = ns["compute_new_name"](t, cfg)
    casos.append({k: t[k] for k in ("familia", "categoria", "modelo", "id", "nome", "marca", "pecas", "parametros")} |
                 {"nome_rotina": nome, "erro_rotina": erro, "muda": nome is not None and nome != t["nome"], "variante": ""})
    print(f'{t["nome"]:28s} → {nome or "ERRO: " + str(erro)}')
    # variações (mesmo código da rotina): outra marca, sem marca, e parâmetros com decimais difíceis
    for rot, marca, delta in (("marca X99", "X99", 0), ("sem marca", "", 0), ("+0,5", t["marca"], 0.5),
                              ("+0,125", t["marca"], 0.125), ("+2,675", t["marca"], 2.675)):
        v = dict(t, marca=marca, parametros={k: (x + delta if x is not None else None) for k, x in t["parametros"].items()})
        if t["familia"] == "Piso":
            n2, e2 = ns["compute_laje_name"](v)
        else:
            n2, e2 = ns["compute_new_name"](v, next(c for c in ns["FAMILIES"] if c["name"] == t["familia"]))
        casos.append({k: v[k] for k in ("familia", "categoria", "modelo", "id", "nome", "marca", "pecas", "parametros")} |
                     {"nome_rotina": n2, "erro_rotina": e2, "muda": n2 is not None and n2 != t["nome"], "variante": rot})
gp = os.path.join(AQUI, "golden", "renumerar_modelo.json")
json.dump({"modelo": "30.352-01 (lido pela ponte, só leitura)", "ocupados": dados["ocupados"], "casos": casos},
          open(gp, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print("golden salvo em", gp)
