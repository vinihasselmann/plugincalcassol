"""
Otimizador de armadura e seção - VP-L (viga protendida L)

Decisão do usuário (2026-11-26, "opção B" — docs/07 §8): o CÁLCULO é o do motor desta pasta
(engine/vpl_engine.py, réplica da planilha), e as REGRAS de detalhamento e de troca de seção são as
do app existente (calcvigas-main/engine/structural_frame.py::_optimize_vpl_case), transcritas aqui.
Ver docs/03-regras-de-dimensionamento.md.

  R1  Seções candidatas: a modelada (mesmo fora do catálogo) + todas as L do catálogo da mesma
      laje, com h = hinf + laje + capa DO MODELO, da menor para a maior (h·bw). (O app exige capa 5
      para casar com o catálogo; aqui a capa do modelo é usada — decisão 2026-11-26.)
      Catálogo L só até L85; acima: L "estendidas" com hinf +5, +10… até l_h_max (P13/P17, só VP-L). A primeira seção com solução aprovada vence
      → pode REDUZIR a seção modelada.
  R2  Faixa: C143 dentro de H140 ± 10 kgf/cm², com ou sem protensão (E143/J143 da planilha não são
      exigidas). Sem cordoalhas usa 0,0001 na camada 1 (exigência da planilha).
  R3  Camadas compartilhadas: cordoalhas + barras da mesma camada ≤ limite do bw; a camada seguinte
      só é usada com a anterior completa (cordoalhas + barras). Camada 1 com ≥ 2 barras.
  R4  Limites por camada: bw 25 → 4/5/4 | 30 → 6/7/6 | 40 → 8/9/8 | 50 → 10/11/10.
  R5  Paridade: cordoalhas ≠ 1 em cada camada; cordoalhas na cam 2/3 só com as anteriores ocupadas;
      barras pares (0, 2, 4…) em todas as camadas.
  R6  Cordoalha inferior só Ø12,7. Barras: Ø independente por camada entre 10/12,5/16/20/25.
  R7  Superior: com protensão 2 Ø9,5 (CABO EQ.); sempre 2 Ø10 na BARRA SUP.
  R8  Posição das barras ys = 5 / 12 / 18 (cam 1/2/3). Cordoalhas pela fórmula da planilha
      C96:C98 (o app usa 4,1/8,1/12,1 fixos; diferença < 0,04 cm com Ø12,7 e cob 2,5).
  R9  Aprovação: verificações da planilha (Config.checks) + MRU/Msd ≥ 1,10 + R2 + taxa passiva
      ≤ 200 (≤ 160 sem protensão) + taxa protendida ≤ 40 kg/m³.
  R10 Escolha na seção: menor tupla de _pontuacao (mesma ordem lexicográfica do app).
  R11 Capa só 5, 7 ou 10 cm.
"""
from __future__ import annotations

import json
import os
from dataclasses import dataclass, field, replace
from typing import List, Optional, Tuple

from vpl_engine import CORD_ZERO, LAJES, CamadaBarra, CamadaCord, EntradaVPL, calcular

MAX_CAMADA = {25: (4, 5, 4), 30: (6, 7, 6), 40: (8, 9, 8), 50: (10, 11, 10)}
CAPA_CATALOGO = 5.0      # capa com que o catálogo L foi desenhado (hsup = laje + 5)
_CATALOGO_PATH = os.path.join(os.path.dirname(os.path.abspath(__file__)), "catalogo_secoes.json")


@dataclass
class Config:
    tol_c143: float = 10.0                       # faixa H140 ± tol (app: VPL_SIGMA_INF_TOLERANCE)
    phi_cord: float = 12.7                       # app: CORD_DIAM_OPTIONS = (12.7,)
    phi_barra_inf: Tuple[float, ...] = (10.0, 12.5, 16.0, 20.0, 25.0)
    ys_barras: Tuple[float, float, float] = (5.0, 12.0, 18.0)   # app: PASSIVE_LAYER_YS
    n_cord_sup: int = 2
    phi_cord_sup: float = 9.5
    n_barra_sup: int = 2
    phi_barra_sup: float = 10.0
    # 2026-12-07 (usuário): "ato_sup" (J112, σsup no ato) DISPENSADA em todas as vigas — só aviso; 2 cord. sup. continuam fixas
    checks: Tuple[str, ...] = ("ato_inf", "montagem_sup", "montagem_inf",
                               "elsd_sup", "elsf_sup", "elu_flexao", "elu_biela", "dominio")
    mru_msd_min: float = 1.10
    taxa_passiva_max: float = 200.0
    taxa_passiva_max_sem_protensao: float = 160.0
    taxa_protendida_max: float = 40.0
    l_passo_extra: float = 5.0                   # P13: L acima do catálogo, de 5 em 5 cm (0 = desliga)
    l_h_max: float = 120.0                       # P13: altura máxima da L estendida (confirmado 2026-11-26)
    l_h_catalogo_max: float = 85.0               # P17: catálogo L só até L85; acima → L estendida


@dataclass
class Secao:
    nome: str
    bw: float
    bf: float
    h: float
    tipo: str = "fixa"          # "fixa" (catálogo) | "modelada" (fora do catálogo) | "estendida" (P13)


@dataclass
class Layout:
    cord: Tuple[int, int, int]
    barras: Tuple[int, int, int]
    phi_barras: Tuple[float, float, float]

    @property
    def n_cord(self):
        return sum(self.cord)

    @property
    def estagio(self):
        if self.cord[2] + self.barras[2] > 0:
            return 3
        if self.cord[1] + self.barras[1] > 0:
            return 2
        return 1


@dataclass
class Resultado:
    passou: bool
    modo: str = ""                 # "CA" (sem protensão) | "CP" (protendida)
    secao: Optional[Secao] = None
    entrada: Optional[EntradaVPL] = None
    calc: Optional[dict] = None
    layout: Optional[Layout] = None
    secao_original: str = ""
    mensagem: str = ""             # "aumentar/reduzir seção para …" ou motivo de não passar
    secoes_testadas: List[str] = field(default_factory=list)
    avisos: List[str] = field(default_factory=list)


# ----------------------------------------------------------------------------
# Catálogo e seções candidatas (R1)
# ----------------------------------------------------------------------------
def carregar_catalogo(path=_CATALOGO_PATH):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def _hsup(base: EntradaVPL) -> float:
    _, lp = LAJES[base.laje]
    return lp + base.capa          # planilha: hinf = h - capa - lp


def rotulo(h, hinf, bw) -> str:
    return f"L{h:g}/{hinf:g}x{bw:g}"


def sequencia_secoes(base: EntradaVPL, catalogo=None,
                     cfg: Optional[Config] = None) -> Tuple[List[Secao], List[str]]:
    """Modelada + catálogo L da mesma laje, ordenadas por (h·bw, h, bw) — como o app.
    Capa (decisão 2026-11-26): o catálogo é desenhado com capa 5 (hsup = laje + 5); as formas
    definem bw, bf e hinf, e a altura usa a capa do MODELO: h = hinf + laje + capa.
    Ex.: LP26,5 (27 na planilha) com capa 7 → L74/40x40, L84/50x40, L94/60x40.
    Se a modelada coincide (h, bw) com uma do catálogo, vale a do catálogo.
    P13/P17 (decisão 2026-11-26, SÓ VIGA L): o catálogo vale até L85 (cfg.l_h_catalogo_max; L87/L92/L97
    do DWG ficam de fora). Acima da maior L do catálogo para a laje, a altura cresce de
    cfg.l_passo_extra em cfg.l_passo_extra cm (hinf +5, +10…) até cfg.l_h_max → tipo "estendida"."""
    cfg = cfg or Config()
    catalogo = catalogo or carregar_catalogo()
    _, lp = LAJES[base.laje]
    hsup = _hsup(base)
    cands = {(float(base.h), float(base.bw)): Secao(rotulo(base.h, base.h - hsup, base.bw),
                                                    base.bw, base.bf, base.h, "modelada")}
    topo = None
    for s in catalogo["L_fixa"]:
        if (abs(s["hsup"] - (lp + CAPA_CATALOGO)) < 1e-6 and abs(s["bw"] - base.bw) < 1e-6
                and s["h"] <= cfg.l_h_catalogo_max + 1e-9):
            h = s["hinf"] + hsup
            nome = s["nome"] if abs(base.capa - CAPA_CATALOGO) < 1e-9 else rotulo(h, s["hinf"], s["bw"])
            cands[(float(h), float(s["bw"]))] = Secao(nome, s["bw"], s["bf"], h)
            if topo is None or s["hinf"] > topo["hinf"]:
                topo = s
    if topo is not None and cfg.l_passo_extra > 0:
        hinf = topo["hinf"] + cfg.l_passo_extra
        while hinf + hsup <= cfg.l_h_max + 1e-9:
            h = hinf + hsup
            cands.setdefault((float(h), float(topo["bw"])),
                             Secao(rotulo(h, hinf, topo["bw"]), topo["bw"], topo["bf"], h, "estendida"))
            hinf += cfg.l_passo_extra
    avisos = []
    if cands[(float(base.h), float(base.bw))].tipo == "modelada":
        avisos.append(f"Seção modelada {cands[(float(base.h), float(base.bw))].nome} não existe no "
                      f"catálogo L para laje {base.laje} com capa {base.capa:g} cm (testada assim mesmo)")
    ordem = sorted(cands.items(), key=lambda kv: (kv[0][0] * kv[0][1], kv[0]))
    return [s for _, s in ordem], avisos


# ----------------------------------------------------------------------------
# Distribuições em camadas (R3–R6) — mesma ordem de geração do app
# ----------------------------------------------------------------------------
def _pares_camada(limite: int):
    """(n_barras, n_cord) com total 1..limite, sem 1 barra nem 1 cordoalha."""
    for total in range(1, limite + 1):
        for nb in range(0, total + 1):
            nc = total - nb
            if nb == 1 or nc == 1:
                continue
            yield nb, nc


def layout_valido(cord, barras) -> bool:
    for i in range(3):
        if cord[i] == 1:
            return False
        if barras[i] == 1 or barras[i] % 2 != 0:
            return False
    if cord[1] > 0 and cord[0] == 0:
        return False
    if cord[2] > 0 and (cord[0] == 0 or cord[1] == 0):
        return False
    return True


def layouts(bw, cfg: Optional[Config] = None):
    """Gera os layouts na ordem do app (estágio 1, 2, 3 × Ø por camada), sem repetição."""
    cfg = cfg or Config()
    m1, m2, m3 = MAX_CAMADA[int(round(bw))]
    vistos = set()

    def emitir(cord, barras, phis):
        if not layout_valido(cord, barras):
            return None
        chave = tuple(x for i in range(3)
                      for x in (cord[i], cfg.phi_cord if cord[i] else 0,
                                barras[i], phis[i] if barras[i] else 0))
        if chave in vistos:
            return None
        vistos.add(chave)
        return Layout(tuple(cord), tuple(barras), tuple(phis))

    for estagio in (1, 2, 3):
        for d1 in cfg.phi_barra_inf:
            for d2 in cfg.phi_barra_inf:
                for d3 in cfg.phi_barra_inf:
                    phis = (d1, d2, d3)
                    for nb1 in range(2, m1 + 1):
                        for nc1 in range(0, m1 - nb1 + 1, 2):
                            L = emitir((nc1, 0, 0), (nb1, 0, 0), phis)
                            if L:
                                yield L
                            if estagio == 1 or nb1 + nc1 < m1:
                                continue
                            for nb2, nc2 in _pares_camada(m2):
                                L = emitir((nc1, nc2, 0), (nb1, nb2, 0), phis)
                                if L:
                                    yield L
                                if estagio == 2 or nb2 + nc2 < m2:
                                    continue
                                for nb3, nc3 in _pares_camada(m3):
                                    L = emitir((nc1, nc2, nc3), (nb1, nb2, nb3), phis)
                                    if L:
                                        yield L


def montar(base: EntradaVPL, sec: Secao, L: Layout, cfg: Config) -> EntradaVPL:
    c1 = L.cord[0] if L.n_cord > 0 else CORD_ZERO
    return replace(
        base, bw=sec.bw, bf=sec.bf, h=sec.h,
        cord=[CamadaCord(c1, cfg.phi_cord), CamadaCord(L.cord[1], cfg.phi_cord),
              CamadaCord(L.cord[2], cfg.phi_cord)],
        cord_sup=CamadaCord(cfg.n_cord_sup if L.n_cord > 0 else 0, cfg.phi_cord_sup),
        barras=[CamadaBarra(cfg.ys_barras[i], L.barras[i], L.phi_barras[i]) for i in range(3)],
        barra_sup=CamadaBarra(0, cfg.n_barra_sup, cfg.phi_barra_sup),
    )


# ----------------------------------------------------------------------------
# Avaliação (R9) e pontuação (R10)
# ----------------------------------------------------------------------------
def distancia_faixa(r: dict, cfg: Config) -> float:
    lo, hi = r["H140"] - cfg.tol_c143, r["H140"] + cfg.tol_c143
    if lo <= r["C143"] <= hi:
        return 0.0
    return min(abs(r["C143"] - lo), abs(r["C143"] - hi))


def estrutural_ok(r: dict, cfg: Config) -> bool:
    """Verificações da planilha (sem E143/J143) — equivale ao status PASSA do app."""
    return all(r["checks"][k] for k in cfg.checks)


def aprovado(r: dict, L: Layout, cfg: Config) -> bool:
    return (estrutural_ok(r, cfg)
            and r["TX_passiva"] <= cfg.taxa_passiva_max
            and r["TX_prot"] <= cfg.taxa_protendida_max
            and (L.n_cord > 0 or r["TX_passiva"] <= cfg.taxa_passiva_max_sem_protensao)
            and r["MRU"] / r["Msd"] >= cfg.mru_msd_min
            and distancia_faixa(r, cfg) == 0)


def pontuacao(r: dict, L: Layout, cfg: Config) -> tuple:
    n_barras = sum(L.barras)
    phi_min = min((L.phi_barras[i] for i in range(3) if L.barras[i] > 0), default=0)
    d_mru = abs(r["MRU"] / r["Msd"] - cfg.mru_msd_min)
    tx_prot = r["TX_prot"] if L.n_cord > 0 else float("inf")   # app: "taxa or inf"
    # 2026-12-07 (usuário): MENOS BARRAS primeiro (bitola maior em vez de muitas barras finas), depois MENOS CORDOALHAS; o resto
    # desempata (taxa passiva escolhe a mais leve entre as de mesma quantidade). Antes (app): estágio → nº de barras → …
    return (n_barras, L.n_cord, L.estagio, distancia_faixa(r, cfg), L.cord[2], r["TX_passiva"], tx_prot, d_mru, phi_min)


def _pont_reserva(r: Optional[dict], cfg: Config) -> tuple:
    if r is None:
        return (1, 0.0)
    return (0 if estrutural_ok(r, cfg) else 1, -(r["MRU"] / r["Msd"]))


def _mensagem_troca(original: Secao, escolhida: Secao) -> str:
    if escolhida.nome == original.nome:
        return ""
    acao = "reduzir" if escolhida.h * escolhida.bw < original.h * original.bw else "aumentar"
    return f"{acao} seção para {escolhida.nome}"


AVISO_ATO_SUP = "σsup no ato da protensão excede (J112) — verificação dispensada (decisão do usuário 2026-12-07)"


def _aviso_ato_sup(res) -> None:
    if res.calc and not res.calc["checks"].get("ato_sup", True) and AVISO_ATO_SUP not in res.avisos:
        res.avisos.append(AVISO_ATO_SUP)


# ----------------------------------------------------------------------------
# Dimensionamento
# ----------------------------------------------------------------------------
def dimensionar(base: EntradaVPL, cfg: Optional[Config] = None, catalogo=None) -> Resultado:
    cfg = cfg or Config()
    res = Resultado(False)
    if not base.capa >= 0:                       # capa livre (2026-12-07: trava 5/7/10 removida); só não pode ser negativa
        res.mensagem = f"Capa {base.capa:g} cm inválida (negativa)"
        res.avisos.append(res.mensagem)
        return res
    if int(round(base.bw)) not in MAX_CAMADA:
        res.mensagem = f"bw {base.bw:g} sem limites de camada cadastrados"
        res.avisos.append(res.mensagem)
        return res

    seq, avisos = sequencia_secoes(base, catalogo, cfg)
    res.avisos += avisos
    original = next(s for s in seq if (s.h, s.bw) == (base.h, base.bw))
    res.secao_original = original.nome
    todos = list(layouts(base.bw, cfg))

    reserva = None          # melhor resultado qualquer (para relatar quando nada passa)
    melhor_estr = None      # melhor que passa nas verificações mas não nas regras (faixa/taxas/1,10)
    for sec in seq:
        res.secoes_testadas.append(sec.nome)
        melhor = None
        for L in todos:
            e = montar(base, sec, L, cfg)
            try:
                r = calcular(e)
            except (ZeroDivisionError, ValueError):
                r = None
            if reserva is None or _pont_reserva(r, cfg) < _pont_reserva(reserva[2], cfg):
                reserva = (sec, e, r, L)
            if r is None:
                continue
            if estrutural_ok(r, cfg):
                p = pontuacao(r, L, cfg)
                if melhor_estr is None or p < melhor_estr[0]:
                    melhor_estr = (p, sec, e, r, L)
                if aprovado(r, L, cfg) and (melhor is None or p < melhor[0]):
                    melhor = (p, sec, e, r, L)
        if melhor:
            _, sec_ok, e, r, L = melhor
            res.passou, res.modo = True, ("CP" if L.n_cord > 0 else "CA")
            res.secao, res.entrada, res.calc, res.layout = sec_ok, e, r, L
            res.mensagem = _mensagem_troca(original, sec_ok)
            _aviso_ato_sup(res)
            if sec_ok.tipo == "estendida":
                res.avisos.append(f"{sec_ok.nome} é uma L estendida acima do catálogo (altura de "
                                  f"{cfg.l_passo_extra:g} em {cfg.l_passo_extra:g} cm) — conferir a forma")
            return res

    if melhor_estr:
        _, res.secao, res.entrada, res.calc, res.layout = melhor_estr
    elif reserva:
        res.secao, res.entrada, res.calc, res.layout = reserva
    res.modo = ("CP" if res.layout and res.layout.n_cord > 0 else "CA") if res.layout else ""
    res.mensagem = (f"Nenhuma seção cadastrada passou com taxa CA <= {cfg.taxa_passiva_max:g} e taxa CP "
                    f"<= {cfg.taxa_protendida_max:g}, MRU/Msd >= {cfg.mru_msd_min:g} e "
                    f"H140 - {cfg.tol_c143:g} <= C143 <= H140 + {cfg.tol_c143:g}.")
    res.avisos.append(res.mensagem)
    return res


def resumo(res: Resultado) -> str:
    if not res.passou:
        return f"NÃO PASSOU — {'; '.join(res.avisos)}. Seções testadas: {', '.join(res.secoes_testadas) or '-'}"
    e, r, s = res.entrada, res.calc, res.secao
    L = [f"{s.nome} bw={s.bw:g} bf={s.bf:g} h={s.h:g} — "
         f"{'SEM protensão' if res.modo == 'CA' else 'PROTENDIDA'}"
         f"{'  [' + res.mensagem.upper() + ']' if res.mensagem else ''}",
         f"  testadas: {', '.join(res.secoes_testadas)}"]
    for i, c in enumerate(e.cord, 1):
        n = 0 if c.n == CORD_ZERO else c.n
        if n:
            L.append(f"  Cord cam {i}: {n:g} Ø{c.phi:g}")
    for i, b in enumerate(e.barras, 1):
        if b.n:
            L.append(f"  Barra cam {i}: {b.n:g} Ø{b.phi:g} (y={b.ys:g})")
    if e.cord_sup.n:
        L.append(f"  CABO EQ. sup: {e.cord_sup.n:g} Ø{e.cord_sup.phi:g}")
    L.append(f"  BARRA SUP.: {e.barra_sup.n:g} Ø{e.barra_sup.phi:g}")
    L.append(f"  Msd={r['Msd']:.1f}  MRU={r['MRU']:.1f} tfm (MRU/Msd={r['MRU'] / r['Msd']:.2f}) | "
             f"Vsd={r['Vsd']:.1f}  VRd2={r['VRd2']:.1f} tf")
    L.append(f"  C143={r['C143']:.1f}  H140={r['H140']:.1f} kgf/cm²")
    L.append(f"  Tx passiva={r['TX_passiva']:.1f}  Tx protendida={r['TX_prot']:.1f} kg/m³"
             + (f"  custo≈{r['custo']:.0f}/m" if r['custo'] is not None else ""))
    for a in res.avisos:
        L.append(f"  AVISO: {a}")
    return "\n".join(L)
