"""
Motor da laje alveolar protendida LP — réplica da planilha `referencias/LAJE 01 - LP26,5 SC2000 LMÁX=07,80M.xlsx`, aba
`Plan1` (etapa J2, 2026-12-04). Mapeamento célula a célula em docs/02-planilha-LP.md; decisões em docs/12-plano-lajes.md.

Arquivo PRÓPRIO: nada é importado dos motores das vigas (a VP-L não pode mudar — usuário).

Só as fórmulas VIVAS (as que chegam a J3:J8). Continuidade (N:V), concretagem de alvéolos (B36:E42), vãos máximos
(N18:O26) e frete ficam de fora — continuidade e alvéolos em standby (J13/J14).

A planilha é uma VERIFICAÇÃO POR TABELA, por metro de largura (J11):
  q = PP + SC + (capa + 1 cm)·25   [kgf/m²]
  M = q·L²/8 [kgf·m/m]   V = q·L/2 [kgf/m]   (serviço, sem majoração)
  cada LP testa 3 configurações de cordoalhas da tabela (regra J2), da menor para a maior; a 1ª com
  Mmáx ≥ M, Vmáx ≥ V e vão máximo ≥ L vence; senão "NÃO PASSA". LP15 tem lógica própria (J3) — copiada como está.
"""
from __future__ import annotations

import re
from dataclasses import dataclass
from typing import Dict, List, Optional, Tuple

NAO_PASSA = "NÃO PASSA"


@dataclass(frozen=True)
class Config:
    """Uma linha da tabela de cordoalhas (texto exatamente como na planilha; Mmáx kgf·m/m; Vmáx kgf/m)."""
    texto: str
    m_max: float
    v_max: float
    celula: str          # célula do texto (ex.: "F24")


@dataclass(frozen=True)
class TabelaLP:
    nome: str            # "LP26,5" (como no parâmetro Modelo do Revit)
    linha: int           # linha da planilha (3..8)
    pp: float            # C{linha} — peso próprio, kgf/m²
    vao_max: float       # C45:C50 — vão máximo, m
    celula_vao_max: str
    configs: Tuple[Config, ...]      # tabela completa (da maior para a menor, como na planilha)
    testadas: Tuple[int, ...]        # índices em `configs` testados, na ORDEM DA FÓRMULA (menor → maior)
    saida: str           # J{linha}


def _c(texto, m, v, cel):
    return Config(texto, float(m), float(v), cel)


# Tabelas da Plan1 (constantes). "testadas" = as 3 linhas que a fórmula J confere (SJ1 = regra J2).
TABELAS: Dict[str, TabelaLP] = {t.nome: t for t in (
    TabelaLP("LP15", 3, 245, 9.5, "C45",
             (_c("9 x 9,5mm", 6490, 6000, "B13"), _c("7 x 9,5mm", 5180, 5254, "B14"), _c("5 x 9,5mm", 3760, 4509, "B15")),
             (1, 0), "J3"),                                           # lógica própria (ver _escolha_lp15)
    TabelaLP("LP20", 4, 285, 12, "C46",
             (_c("7 x 12,7mm", 11900, 6087, "B21"), _c("5 x 12,7mm", 8850, 5023, "B22"),
              _c("7 x 9,5mm", 6930, 4425, "B23"), _c("5 x 9,5mm", 4960, 3837, "B24")),
             (2, 1, 0), "J4"),                                        # E22, E21, E20
    TabelaLP("LP26,5", 5, 370, 15, "C47",
             (_c("10 x 12,7mm", 21850, 7879, "F13"), _c("8 x 12,7mm", 17950, 6900, "F14"),
              _c("6 x 12,7mm", 13700, 5921, "F15"), _c("4 x 12,7mm", 9040, 4941, "F16"),
              _c("6 x 9,5mm", 7470, 4608, "F17"), _c("4 x 9,5mm", 5040, 4066, "F18")),
             (2, 1, 0), "J5"),                                        # I15, I14, I13
    TabelaLP("LP32", 6, 410, 16, "C48",
             (_c("11 x 12,7mm", 29890, 10192, "F24"), _c("10 x 12,7mm", 27450, 9604, "F25"),
              _c("9 x 12,7mm", 25020, 9017, "F26"), _c("8 x 12,7mm", 22410, 8430, "F27"),
              _c("7 x 12,7mm", 19680, 7842, "F28"), _c("5 x 12,7mm", 14330, 6668, "F29")),
             (4, 2, 0), "J6"),                                        # I28, I26, I24
    TabelaLP("LP40", 7, 470, 17, "C49",
             (_c("14 x 12,7mm", 44230, 12514, "J13"), _c("13 x 12,7mm", 41340, 11915, "J14"),
              _c("11 x 12,7mm", 35400, 10717, "J15"), _c("10 x 12,7mm", 32490, 10118, "J16"),
              _c("9 x 12,7mm", 29670, 9519, "J17"), _c("8 x 12,7mm", 26580, 8920, "J18"),
              _c("7 x 12,7mm", 23200, 8321, "J19"), _c("5 x 12,7mm", 17000, 7122, "J20")),
             (2, 1, 0), "J7"),                                        # M15, M14, M13
    TabelaLP("LP50", 8, 650, 17, "C50",
             (_c("14 x 12,7mm", 55820, 14697, "J25"), _c("13 x 12,7mm", 52430, 14078, "J26"),
              _c("11 x 12,7mm", 44840, 12838, "J27"), _c("10 x 12,7mm", 40780, 12218, "J28"),
              _c("9 x 12,7mm", 37030, 11599, "J29"), _c("8 x 12,7mm", 33270, 10979, "J30"),
              _c("7 x 12,7mm", 29110, 10359, "J31"), _c("5 x 12,7mm", 20980, 9119, "J32")),
             (2, 1, 0), "J8"),                                        # M27, M26, M25
)}

# Tabela de esforços por capa (JQ10, 2026-12-07): "referencias/TABELA DE ESFORCOS LAJES CASSOL.xls", aba Plan1 — Mmáx (kgf·m/m)
# e Vmáx (kgf/m) por LP × configuração × capa {0 = sem capa, 5, 6, 7 cm}, fck 30. A coluna capa 5 = tabela da planilha LP (a LP32
# da planilha usa a de capa 7). Usada só com EntradaLP.tabela_capa = True (otimizador / plugin); a réplica da planilha não muda.
TABELA_CAPAS: Dict[str, Dict[str, Dict[int, Tuple[float, float]]]] = {
    "LP15": {
        "9 x 9,5mm": {0: (4130, 4444), 5: (6490, 6000), 6: (6680, 6304), 7: (7070, 6607)},
        "7 x 9,5mm": {0: (3350, 3880), 5: (5180, 5254), 6: (5310, 5522), 7: (5620, 5788)},
        "5 x 9,5mm": {0: (2460, 3317), 5: (3760, 4509), 6: (3870, 4741), 7: (4100, 4970)},
    },
    "LP20": {
        "7 x 12,7mm": {0: (8400, 4952), 5: (11900, 6087), 6: (12060, 6309), 7: (12600, 6529)},
        "5 x 12,7mm": {0: (6340, 4075), 5: (8850, 5023), 6: (8950, 5208), 7: (9310, 5392)},
        "7 x 9,5mm": {0: (4970, 3580), 5: (6930, 4425), 6: (7230, 4590), 7: (7270, 4752)},
        "5 x 9,5mm": {0: (3500, 3094), 5: (4960, 3837), 6: (5020, 3980), 7: (5250, 4123)},
    },
    "LP26,5": {
        "10 x 12,7mm": {0: (16400, 6802), 5: (21850, 7879), 6: (21940, 8090), 7: (22710, 8299)},
        "8 x 12,7mm": {0: (13600, 5950), 5: (17950, 6900), 6: (17970, 7085), 7: (18570, 7269)},
        "6 x 12,7mm": {0: (10600, 5098), 5: (13700, 5921), 6: (13780, 6080), 7: (14240, 6238)},
        "4 x 12,7mm": {0: (7210, 4246), 5: (9040, 4941), 6: (9350, 5075), 7: (9690, 5208)},
        "6 x 9,5mm": {0: (6000, 3956), 5: (7470, 4608), 6: (7780, 4734), 7: (8030, 4858)},
        "4 x 9,5mm": {0: (4030, 3485), 5: (5040, 4066), 6: (5210, 4178), 7: (5410, 4288)},
    },
    "LP32": {
        "11 x 12,7mm": {0: (21550, 8638), 5: (27950, 9756), 6: (29090, 9975), 7: (29890, 10192)},
        "10 x 12,7mm": {0: (21400, 8140), 5: (25650, 9194), 6: (26820, 9400), 7: (27450, 9604)},
        "9 x 12,7mm": {0: (19500, 7642), 5: (23340, 8633), 6: (24300, 8826), 7: (25020, 9017)},
        "8 x 12,7mm": {0: (17640, 7145), 5: (20970, 8071), 6: (21900, 8251), 7: (22410, 8430)},
        "7 x 12,7mm": {0: (15680, 6647), 5: (18600, 7509), 6: (19120, 7677), 7: (19680, 7842)},
        "5 x 12,7mm": {0: (11400, 5652), 5: (13560, 6386), 6: (13910, 6528), 7: (14330, 6668)},
    },
    "LP40": {
        "14 x 12,7mm": {0: (37850, 11383), 5: (44230, 12514), 6: (45020, 12736), 7: (46090, 12955)},
        "13 x 12,7mm": {0: (35900, 10840), 5: (41340, 11915), 6: (42310, 12125), 7: (43310, 12334)},
        "11 x 12,7mm": {0: (30950, 9755), 5: (35400, 10717), 6: (36200, 10905), 7: (37470, 11090)},
        "10 x 12,7mm": {0: (28380, 9212), 5: (32490, 10118), 6: (33260, 10294), 7: (34500, 10469)},
        "9 x 12,7mm": {0: (25850, 8669), 5: (29670, 9519), 6: (30270, 9684), 7: (30990, 9847)},
        "8 x 12,7mm": {0: (23200, 8126), 5: (26580, 8920), 6: (27180, 9073), 7: (27830, 9226)},
        "7 x 12,7mm": {0: (20500, 7583), 5: (23200, 8321), 6: (23780, 8463), 7: (24320, 8604)},
        "5 x 12,7mm": {0: (15400, 6497), 5: (17000, 7122), 6: (17330, 7242), 7: (17720, 7361)},
    },
    "LP50": {
        "14 x 12,7mm": {0: (50210, 13701), 5: (55820, 14697), 6: (56930, 14890), 7: (58010, 15081)},
        "13 x 12,7mm": {0: (46950, 13128), 5: (52430, 14078), 6: (53430, 14261), 7: (54450, 14442)},
        "11 x 12,7mm": {0: (40310, 11984), 5: (44840, 12838), 6: (45710, 13002), 7: (46570, 13165)},
        "10 x 12,7mm": {0: (37060, 11411), 5: (40780, 12218), 6: (41950, 12373), 7: (42750, 12526)},
        "9 x 12,7mm": {0: (33470, 10839), 5: (37030, 11599), 6: (37780, 11744), 7: (38480, 11887)},
        "8 x 12,7mm": {0: (30200, 10266), 5: (33270, 10979), 6: (33880, 11115), 7: (34520, 11249)},
        "7 x 12,7mm": {0: (26380, 9694), 5: (29110, 10359), 6: (29640, 10486), 7: (30240, 10610)},
        "5 x 12,7mm": {0: (18990, 8549), 5: (20980, 9119), 6: (21550, 9227), 7: (21970, 9333)},
    },
}


def capacidade(lp: str, texto: str, capa: float) -> Tuple[float, float]:
    """(Mmáx, Vmáx) da configuração na capa real (JQ10). Capa da tabela (0/5/6/7) → valor exato; entre colunas → interpolação
    linear; acima de 7 cm (ex.: 10) → regra de três com a variação por cm entre as capas 5 e 7 (decisão do usuário 2026-12-07)."""
    col = TABELA_CAPAS[lp][texto]
    if capa < 0:
        raise ValueError(f"capa negativa: {capa}")
    if capa in col:
        return col[capa]
    if capa > 7:
        a, b = 5, 7
    else:
        ks = sorted(col)
        a = max(k for k in ks if k < capa)
        b = min(k for k in ks if k > capa)
    f = (capa - a) / (b - a)
    return (col[a][0] + (col[b][0] - col[a][0]) * f, col[a][1] + (col[b][1] - col[a][1]) * f)


ORDEM_LP: Tuple[str, ...] = tuple(TABELAS)      # LP15 → LP50 (ordem de espessura; usada para sugerir troca — J15)


@dataclass
class EntradaLP:
    sc: float = 2000.0       # L3 — SOBRECARGA (kgf/m²) — LAJE-Sobrecarga
    vao: float = 7.8         # L4 — VÃO (m) — vão geométrico (docs/12)
    capa: float = 5.0        # L5 — CAPA (cm) — camada de capeamento do piso
    tabela_capa: bool = False  # JQ10: True = Mmáx/Vmáx da TABELA_CAPAS na capa real (plugin); False = réplica da planilha (capa 5)


def normalizar_lp(modelo: str) -> str:
    """'LP26.5' / 'lp26,5' / ' LP20 ' → 'LP26,5' / 'LP20' (o Revit às vezes usa ponto)."""
    s = (modelo or "").strip().upper().replace(".", ",")
    if s.startswith("LP"):
        s = "LP" + s[2:].strip()
    return s


def cabos(texto: str) -> Optional[Tuple[int, float]]:
    """'11 x 12,7mm' → (11, 12.7). 'NÃO PASSA' → None. (J10: LAJE-Número de Cabos / LAJE-Diâmetro dos Cabos)"""
    m = re.fullmatch(r"\s*(\d+)\s*x\s*(\d+(?:[.,]\d+)?)\s*mm\s*", texto or "")
    return (int(m.group(1)), float(m.group(2).replace(",", "."))) if m else None


def mmax_vmax(t: TabelaLP, c: Config, e: "EntradaLP") -> Tuple[float, float]:
    """Mmáx/Vmáx usados: da planilha (capa 5) ou, com e.tabela_capa, da TABELA_CAPAS na capa real (JQ10)."""
    return capacidade(t.nome, c.texto, e.capa) if e.tabela_capa else (c.m_max, c.v_max)


def _escolha_lp15(t: TabelaLP, h: float, i: float, e: "EntradaLP") -> str:
    """J3 = IF(H3<C14, IF(I3<D14, B14, B13), IF(H3>C13, "NÃO PASSA", B13)) — copiado como está (J3/SJ2):
    comparações estritas, sem conferir a cortante da 9×9,5 nem o vão máximo."""
    c13, c14 = t.configs[0], t.configs[1]
    (m13, _), (m14, v14) = mmax_vmax(t, c13, e), mmax_vmax(t, c14, e)
    if h < m14:
        return c14.texto if i < v14 else c13.texto
    return NAO_PASSA if h > m13 else c13.texto


def calcular_lp(t: TabelaLP, e: EntradaLP) -> dict:
    """Linha {t.linha} da Plan1 + a escolha J{t.linha}."""
    d = e.sc                                   # D = $L$3
    g_capa = ((e.capa + 1) / 100) * 2500       # E = (($L$5+1)/100)*2500
    q = t.pp + d + g_capa                      # F = C + D + E
    g = e.vao                                  # G = L$4
    h = (q * g ** 2) / 8                       # H = (F*G^2)/8
    i = (q * g) / 2                            # I = (F*G)/2
    checks: Dict[str, bool] = {}
    if t.nome == "LP15":
        escolha = _escolha_lp15(t, h, i, e)
    else:
        escolha = NAO_PASSA
        for k in t.testadas:                   # menor → maior: o IF mais externo é o da menor configuração
            c = t.configs[k]
            m_max, v_max = mmax_vmax(t, c, e)
            checks[c.texto] = (m_max >= h) and (v_max >= i) and (t.vao_max >= g)   # AND(M≥H, V≥I, vão_máx≥G)
        for k in t.testadas:
            if checks[t.configs[k].texto]:
                escolha = t.configs[k].texto
                break
    cb = cabos(escolha)
    return {"lp": t.nome, "pp": t.pp, "sc": d, "g_capa": g_capa, "q": q, "vao": g, "msd": h, "vsd": i,
            "vao_max": t.vao_max, "checks": checks, "escolha": escolha, "passou": escolha != NAO_PASSA,
            "n_cabos": cb[0] if cb else None, "diametro": cb[1] if cb else None}


def calcular(e: EntradaLP) -> dict:
    """Todas as LP (linhas 3–8), como a planilha. Chaves 'J3'..'J8' = textos das saídas; 'lps' = detalhes por LP."""
    lps = {nome: calcular_lp(t, e) for nome, t in TABELAS.items()}
    r = {"lps": lps}
    for nome, t in TABELAS.items():
        r[t.saida] = lps[nome]["escolha"]
        r[f"H{t.linha}"] = lps[nome]["msd"]
        r[f"I{t.linha}"] = lps[nome]["vsd"]
        r[f"F{t.linha}"] = lps[nome]["q"]
    return r


def verificar(modelo: str, e: EntradaLP) -> dict:
    """A laje modelada (LP do parâmetro Modelo) + sugestão de troca (J15: a próxima LP mais espessa que passa)."""
    nome = normalizar_lp(modelo)
    if nome not in TABELAS:
        raise KeyError(f"LP desconhecida: {modelo!r} (conhecidas: {', '.join(TABELAS)})")
    r = calcular(e)
    atual = r["lps"][nome]
    sugestao = None
    if not atual["passou"]:
        for outra in ORDEM_LP[ORDEM_LP.index(nome) + 1:]:
            if r["lps"][outra]["passou"]:
                sugestao = r["lps"][outra]
                break
    return {"lp": nome, "resultado": atual, "sugestao": sugestao, "todas": r["lps"]}


if __name__ == "__main__":       # caso da planilha (SC 2000, vão 7,80, capa 5)
    res = calcular(EntradaLP())
    for nome, t in TABELAS.items():
        x = res["lps"][nome]
        print(f"{nome:7s} q={x['q']:7.1f} M={x['msd']:10.3f} V={x['vsd']:9.1f} -> {x['escolha']}")
