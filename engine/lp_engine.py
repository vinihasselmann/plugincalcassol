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

ORDEM_LP: Tuple[str, ...] = tuple(TABELAS)      # LP15 → LP50 (ordem de espessura; usada para sugerir troca — J15)


@dataclass
class EntradaLP:
    sc: float = 2000.0       # L3 — SOBRECARGA (kgf/m²) — LAJE-Sobrecarga
    vao: float = 7.8         # L4 — VÃO (m) — vão geométrico (docs/12)
    capa: float = 5.0        # L5 — CAPA (cm) — camada de capeamento do piso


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


def _escolha_lp15(t: TabelaLP, h: float, i: float) -> str:
    """J3 = IF(H3<C14, IF(I3<D14, B14, B13), IF(H3>C13, "NÃO PASSA", B13)) — copiado como está (J3/SJ2):
    comparações estritas, sem conferir a cortante da 9×9,5 nem o vão máximo."""
    c13, c14 = t.configs[0], t.configs[1]
    if h < c14.m_max:
        return c14.texto if i < c14.v_max else c13.texto
    return NAO_PASSA if h > c13.m_max else c13.texto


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
        escolha = _escolha_lp15(t, h, i)
    else:
        escolha = NAO_PASSA
        for k in t.testadas:                   # menor → maior: o IF mais externo é o da menor configuração
            c = t.configs[k]
            checks[c.texto] = (c.m_max >= h) and (c.v_max >= i) and (t.vao_max >= g)   # AND(M≥H, V≥I, vão_máx≥G)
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
