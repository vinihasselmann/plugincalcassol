"""
Otimizador de seção e armadura — viga R (VP-R), fase R2 (2026-12-03). Arquivo PRÓPRIO: nada é importado do otimizador
da L (a L não pode mudar — usuário); a geração de layouts e a pontuação são CÓPIAS das regras da L (docs/03), com as
regras da R (docs/10-plano-VPR.md):

  RR1 Seções bw ≥ 20 e h ≥ 30, de 5 em 5 cm (até bw_max/h_max), por área crescente (empate: menor bw); a 1ª que passa
      define bw e h estrutural.
  RR2 Em cada seção: 1º SÓ BARRAS com as regras do "Testar sem protensão" (sem montagem_inf e sem a faixa C143);
      só se nenhuma passar, COM PROTENSÃO (regras normais da L, faixa H140 ± 10).
  RR3 Protensão só com bw ≥ 25.
  RR4 Aprovação: verificações da planilha (Config.checks da L), MRU/Msd ≥ 1,10, taxa CA ≤ 160 só barras; com protensão
      CA ≤ 200 e CP ≤ 40.
  RR5 Altura final = altura da maior viga L do projeto (h_alvo, depois de dimensionada); se a R precisar de mais, fica a
      dela (aviso). Na altura da maior L a seção é refeita do bw mínimo, de 5 em 5 (a 1ª que passa; 2026-12-03 —
      antes ficava presa ao bw estrutural).
  RR7 Sem protensão: 0,01 cordoalha na camada 2 (planilha à mão; tudo zero quebra a planilha). Barras ys 5/12/18,
      Ø 10–25, pares, cam 1 ≥ 2; superior 2Ø10; com protensão Ø12,7 + 2Ø9,5 sup.
  RR8 Limite por camada (cordoalhas + barras): 15/20 → 2/2/2; 25 → 4/5/4; 30/35 → 6/7/6; 40/45 → 8/9/8; 50 → 10/11/10.
"""
from __future__ import annotations

import math
from dataclasses import dataclass, field, replace
from typing import List, Optional, Tuple

from vpr_engine import CamadaBarra, CamadaCord, EntradaVPR, calcular

MAX_CAMADA_R = {15: (2, 2, 2), 20: (2, 2, 2), 25: (4, 5, 4), 30: (6, 7, 6), 35: (6, 7, 6),
                40: (8, 9, 8), 45: (8, 9, 8), 50: (10, 11, 10)}
CORD_ZERO_R = 0.01           # na camada 2 (RR7)


@dataclass
class ConfigR:
    tol_c143: float = 10.0
    phi_cord: float = 12.7
    phi_barra_inf: Tuple[float, ...] = (10.0, 12.5, 16.0, 20.0, 25.0)
    ys_barras: Tuple[float, float, float] = (5.0, 12.0, 18.0)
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
    bw_min: float = 20.0  # 2026-12-03: bw mínimo da R = 20 (usuário; antes 15)
    bw_max: float = 50.0
    h_min: float = 30.0
    h_max: float = 120.0
    passo: float = 5.0
    bw_min_protensao: float = 25.0


@dataclass(frozen=True)
class SecaoR:
    bw: float
    h: float

    @property
    def nome(self) -> str:
        return f"R{self.bw:g}x{self.h:g}"

    @property
    def tipo_revit(self) -> str:
        return f"R{self.h:g}-{self.bw:g}x{self.h:g}cm"


@dataclass
class LayoutR:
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
class ResultadoR:
    passou: bool
    modo: str = ""                     # "CA" | "CP"
    secao: Optional[SecaoR] = None     # seção final (gravada)
    secao_estrutural: Optional[SecaoR] = None   # 1ª que passou (antes de igualar a altura)
    secao_original: str = ""
    h_alvo: Optional[float] = None
    entrada: Optional[EntradaVPR] = None
    calc: Optional[dict] = None
    layout: Optional[LayoutR] = None
    mensagem: str = ""
    secoes_testadas: List[str] = field(default_factory=list)
    avisos: List[str] = field(default_factory=list)


# ----------------------------------------------------------------------------
# Seções (RR1)
# ----------------------------------------------------------------------------
def _faixa(a, b, passo):
    n = int(math.floor((b - a) / passo + 1e-9))
    return [a + i * passo for i in range(n + 1)]


def sequencia_secoes_r(cfg: ConfigR, bw_min: Optional[float] = None) -> List[SecaoR]:
    bws = _faixa(bw_min if bw_min is not None else cfg.bw_min, cfg.bw_max, cfg.passo)
    hs = _faixa(cfg.h_min, cfg.h_max, cfg.passo)
    return sorted((SecaoR(bw, h) for bw in bws for h in hs), key=lambda s: (s.bw * s.h, s.bw))


# ----------------------------------------------------------------------------
# Layouts (cópia das regras R3–R6 da L com os limites da R)
# ----------------------------------------------------------------------------
def _pares_camada(limite: int):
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


def layouts_r(bw, cfg: Optional[ConfigR] = None):
    cfg = cfg or ConfigR()
    m1, m2, m3 = MAX_CAMADA_R[int(round(bw))]
    prot = bw >= cfg.bw_min_protensao
    vistos = set()

    def emitir(cord, barras, phis):
        if not prot and any(cord):
            return None
        if not layout_valido(cord, barras):
            return None
        chave = tuple(x for i in range(3)
                      for x in (cord[i], cfg.phi_cord if cord[i] else 0, barras[i], phis[i] if barras[i] else 0))
        if chave in vistos:
            return None
        vistos.add(chave)
        return LayoutR(tuple(cord), tuple(barras), tuple(phis))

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


def montar_r(base: EntradaVPR, sec: SecaoR, L: LayoutR, cfg: ConfigR) -> EntradaVPR:
    if L.n_cord > 0:
        cord = [CamadaCord(L.cord[i], cfg.phi_cord) for i in range(3)]
    else:
        cord = [CamadaCord(0, cfg.phi_cord), CamadaCord(CORD_ZERO_R, cfg.phi_cord), CamadaCord(0, cfg.phi_cord)]
    return replace(
        base, bw=sec.bw, bf=sec.bw, h=sec.h, cord=cord,
        cord_sup=CamadaCord(cfg.n_cord_sup if L.n_cord > 0 else 0, cfg.phi_cord_sup),
        barras=[CamadaBarra(cfg.ys_barras[i], L.barras[i], L.phi_barras[i]) for i in range(3)],
        barra_sup=CamadaBarra(0, cfg.n_barra_sup, cfg.phi_barra_sup),
    )


# ----------------------------------------------------------------------------
# Aprovação (RR2/RR4) e pontuação (cópia da R10 da L)
# ----------------------------------------------------------------------------
def config_so_barras(cfg: ConfigR) -> ConfigR:
    return replace(cfg, checks=tuple(k for k in cfg.checks if k != "montagem_inf"), tol_c143=math.inf)


def distancia_faixa_r(r: dict, cfg: ConfigR) -> float:
    lo, hi = r["H140"] - cfg.tol_c143, r["H140"] + cfg.tol_c143
    if lo <= r["C143"] <= hi:
        return 0.0
    return min(abs(r["C143"] - lo), abs(r["C143"] - hi))


def estrutural_ok_r(r: dict, cfg: ConfigR) -> bool:
    return all(r["checks"][k] for k in cfg.checks)


def aprovado_r(r: dict, L: LayoutR, cfg: ConfigR) -> bool:
    return (estrutural_ok_r(r, cfg)
            and r["TX_passiva"] <= cfg.taxa_passiva_max
            and r["TX_prot"] <= cfg.taxa_protendida_max
            and (L.n_cord > 0 or r["TX_passiva"] <= cfg.taxa_passiva_max_sem_protensao)
            and r["MRU"] / r["Msd"] >= cfg.mru_msd_min
            and distancia_faixa_r(r, cfg) == 0)


def motivos_reprovacao_r(r: Optional[dict], L: Optional[LayoutR], cfg: ConfigR) -> List[str]:
    if r is None:
        return ["cálculo inválido (#DIV/0! ou #NUM! na planilha)"]
    m = [f"verificação {k} da planilha" for k in cfg.checks if not r["checks"][k]]
    if r["TX_passiva"] > cfg.taxa_passiva_max:
        m.append(f"taxa CA {r['TX_passiva']:.1f} > {cfg.taxa_passiva_max:g}")
    if L is not None and L.n_cord == 0 and r["TX_passiva"] > cfg.taxa_passiva_max_sem_protensao:
        m.append(f"taxa CA {r['TX_passiva']:.1f} > {cfg.taxa_passiva_max_sem_protensao:g} (sem protensão)")
    if r["TX_prot"] > cfg.taxa_protendida_max:
        m.append(f"taxa CP {r['TX_prot']:.1f} > {cfg.taxa_protendida_max:g}")
    if r["MRU"] / r["Msd"] < cfg.mru_msd_min:
        m.append(f"MRU/Msd {r['MRU'] / r['Msd']:.2f} < {cfg.mru_msd_min:g}")
    if distancia_faixa_r(r, cfg) > 0:
        m.append(f"C143 {r['C143']:.1f} fora da faixa H140 {r['H140']:.1f} ± {cfg.tol_c143:g}")
    return m


def pontuacao_r(r: dict, L: LayoutR, cfg: ConfigR) -> tuple:
    n_barras = sum(L.barras)
    phi_min = min((L.phi_barras[i] for i in range(3) if L.barras[i] > 0), default=0)
    d_mru = abs(r["MRU"] / r["Msd"] - cfg.mru_msd_min)
    tx_prot = r["TX_prot"] if L.n_cord > 0 else float("inf")
    # 2026-12-07 (usuário): MENOS BARRAS primeiro (bitola maior em vez de muitas barras finas), depois MENOS CORDOALHAS; o resto
    # desempata (taxa passiva escolhe a mais leve entre as de mesma quantidade). Antes (app): estágio → nº de barras → …
    return (n_barras, L.n_cord, L.estagio, distancia_faixa_r(r, cfg), L.cord[2], r["TX_passiva"], tx_prot, d_mru, phi_min)


AVISO_ATO_SUP = "σsup no ato da protensão excede (J112) — verificação dispensada (decisão do usuário 2026-12-07)"


def _aviso_ato_sup(res) -> None:
    if res.calc and not res.calc["checks"].get("ato_sup", True) and AVISO_ATO_SUP not in res.avisos:
        res.avisos.append(AVISO_ATO_SUP)


# ----------------------------------------------------------------------------
# Dimensionamento
# ----------------------------------------------------------------------------
_CACHE_LAYOUTS = {}


def _layouts(bw, cfg):
    k = (bw, cfg.phi_cord, cfg.phi_barra_inf, cfg.bw_min_protensao)
    if k not in _CACHE_LAYOUTS:
        todos = list(layouts_r(bw, cfg))
        _CACHE_LAYOUTS[k] = ([L for L in todos if L.n_cord == 0], [L for L in todos if L.n_cord > 0])
    return _CACHE_LAYOUTS[k]


def _melhor(base, sec, lays, cfg_ap, cfg):
    melhor = None
    for L in lays:
        e = montar_r(base, sec, L, cfg)
        try:
            r = calcular(e)
        except (ZeroDivisionError, ValueError):
            continue
        if aprovado_r(r, L, cfg_ap):
            p = pontuacao_r(r, L, cfg_ap)
            if melhor is None or p < melhor[0]:
                melhor = (p, e, r, L)
    return melhor


def testar_secao(base: EntradaVPR, sec: SecaoR, cfg: ConfigR):
    """RR2: só barras (regras relaxadas); senão com protensão (regras normais). → (modo, entrada, calc, layout) ou None."""
    ca, cp = _layouts(sec.bw, cfg)
    m = _melhor(base, sec, ca, config_so_barras(cfg), cfg)
    if m:
        return "CA", m[1], m[2], m[3]
    if cp:
        m = _melhor(base, sec, cp, cfg, cfg)
        if m:
            return "CP", m[1], m[2], m[3]
    return None


def _mensagem_troca(original: Optional[SecaoR], final: SecaoR) -> str:
    if original is None or (original.bw, original.h) == (final.bw, final.h):
        return ""
    acao = "reduzir" if final.bw * final.h < original.bw * original.h else "aumentar"
    return f"{acao} seção para {final.nome}"


def dimensionar_r(base: EntradaVPR, cfg: Optional[ConfigR] = None, h_alvo: Optional[float] = None) -> ResultadoR:
    """base = entrada da marca (vão, parede, laje, uso, concreto…; bw/h = seção modelada). h_alvo = altura da maior L."""
    cfg = cfg or ConfigR()
    res = ResultadoR(False, h_alvo=h_alvo)
    original = SecaoR(base.bw, base.h) if base.bw > 0 and base.h > 0 else None
    res.secao_original = original.nome if original else ""

    achou = None
    for sec in sequencia_secoes_r(cfg):
        res.secoes_testadas.append(sec.nome)
        t = testar_secao(base, sec, cfg)
        if t:
            achou = (sec, t)
            break
    if achou is None:
        res.mensagem = (f"Nenhuma seção R (bw {cfg.bw_min:g}–{cfg.bw_max:g}, h {cfg.h_min:g}–{cfg.h_max:g}) passou com taxa CA "
                        f"<= {cfg.taxa_passiva_max_sem_protensao:g} (só barras) ou com protensão (bw >= {cfg.bw_min_protensao:g}).")
        res.avisos.append(res.mensagem)
        return res

    sec_e, t = achou
    res.secao_estrutural = sec_e
    final, tf = sec_e, t
    if h_alvo is not None and h_alvo > sec_e.h:          # RR5: iguala à maior L
        final, tf = None, None
        bw = cfg.bw_min   # 2026-12-03 (usuário): na altura da maior L a largura é refeita do bw mínimo
        while bw <= cfg.bw_max + 1e-9:
            s = SecaoR(bw, h_alvo)
            res.secoes_testadas.append(s.nome)
            tt = testar_secao(base, s, cfg)
            if tt:
                final, tf = s, tt
                break
            bw += cfg.passo
        if final is None:
            res.secao, (res.modo, res.entrada, res.calc, res.layout) = sec_e, t
            res.mensagem = f"não passou com h {h_alvo:g} (altura da maior L) — mantida {sec_e.nome}"
            res.avisos.append(res.mensagem)
            res.passou = True
            _aviso_ato_sup(res)
            return res
        if final.bw != sec_e.bw:
            res.avisos.append(f"com h {h_alvo:g} (maior L) a largura ficou {final.bw:g} (estrutural {sec_e.nome})")
    elif h_alvo is not None and h_alvo < sec_e.h:
        res.avisos.append(f"a R precisa de h {sec_e.h:g} > altura da maior L ({h_alvo:g}) — mantida a altura da R")

    res.passou = True
    res.secao = final
    res.modo, res.entrada, res.calc, res.layout = tf
    _aviso_ato_sup(res)
    partes = []
    if final.h != sec_e.h:
        partes.append(f"altura igualada à maior L (estrutural {sec_e.nome})")
    troca = _mensagem_troca(original, final)
    if troca:
        partes.append(troca)
    if res.modo == "CA" and res.calc["checks"]["montagem_inf"] is False:
        res.avisos.append("só barras: σinf na montagem não exigida (regra da R)")
    res.mensagem = "; ".join(partes)
    return res


def resumo_r(res: ResultadoR) -> str:
    if not res.passou:
        return f"NÃO PASSOU — {'; '.join(res.avisos)}"
    r, L = res.calc, res.layout
    return (f"{res.secao.nome} ({res.modo}) cord {L.cord} barras {L.barras} Ø {L.phi_barras} — Msd {r['Msd']:.2f} "
            f"MRU {r['MRU']:.2f} TX CA {r['TX_passiva']:.1f} TX CP {r['TX_prot']:.1f} · {res.mensagem}")
