"""
Otimizador de seção e armadura — viga calha J (VP-J), fase CL3 (2026-12-08). Arquivo PRÓPRIO: nada é importado do
otimizador da L (a L não pode mudar); geração de layouts, aprovação e pontuação são CÓPIAS das regras da L (docs/03),
com as regras da calha (docs/18-plano-VPJ.md §5b):

  RCL5 Seções de 5 em 5 cm como a R (bw × h, h = lado MENOR) + a seção modelada (mesmo fora do passo); a 1ª que passa
       vence (pode reduzir). Ordem (QC15, proposta): pela LARGURA e depois pela altura — a menor largura que cabe o canal,
       subindo a altura; só alarga quando nem h_max passa (a ordem por área da R testava larguras demais: até 220 mil
       arranjos por seção com bw 70). O CANAL é da marca (editável) e fica FIXO ao trocar a
       seção; a diferença lado maior − lado menor também fica fixa.
       Geometria mínima (QC14, proposta): parede no topo do canal (bw − larg. topo)/2 ≥ parede_min (8 cm = J60-40x60) e
       maciço abaixo do canal hinf = h − capa − profundidade ≥ hinf_min (25 cm: barras até ys 18 + cobrimento).
  RCL6 Protensão e camadas da L (R2–R10 de docs/03): Ø12,7, 2 Ø9,5 sup. com protensão, 2 Ø10 sup. sempre, barras ys 5/12/18
       Ø 10–25 pares, faixa C143 = H140 ± 10, sem cordoalha 0,0001 na cam 1; limite por camada (cordoalhas + barras):
       30/35 → 6/7/6; 40/45 → 8/9/8; 50/55 → 10/11/10; 60/65 → 12/13/12; 70 → 14/15/14.
  RCL7 Aprovação = a da L: checks da planilha (sem J112 — aviso), MRU/Msd ≥ 1,10, CA ≤ 200 (≤ 160 sem protensão), CP ≤ 40
       (tetos da linha "J" de limites_taxas na integração).
  Escolha na seção = pontuação da L (menos barras → menos cordoalhas → estágio → …).
"""
from __future__ import annotations

import math
from dataclasses import dataclass, field, replace
from typing import List, Optional, Tuple

from vpj_engine import CORD_ZERO, CamadaBarra, CamadaCord, EntradaVPJ, calcular

MAX_CAMADA_J = {30: (6, 7, 6), 35: (6, 7, 6), 40: (8, 9, 8), 45: (8, 9, 8), 50: (10, 11, 10), 55: (10, 11, 10),
                60: (12, 13, 12), 65: (12, 13, 12), 70: (14, 15, 14)}


@dataclass
class ConfigJ:
    tol_c143: float = 10.0
    phi_cord: float = 12.7
    phi_barra_inf: Tuple[float, ...] = (10.0, 12.5, 16.0, 20.0, 25.0)
    ys_barras: Tuple[float, float, float] = (5.0, 12.0, 18.0)
    n_cord_sup: int = 2
    phi_cord_sup: float = 9.5
    n_barra_sup: int = 2
    phi_barra_sup: float = 10.0
    # "ato_sup" (J112) dispensada em todas as vigas (2026-12-07) — só aviso
    checks: Tuple[str, ...] = ("ato_inf", "montagem_sup", "montagem_inf",
                               "elsd_sup", "elsf_sup", "elu_flexao", "elu_biela", "dominio")
    mru_msd_min: float = 1.10
    taxa_passiva_max: float = 200.0
    taxa_passiva_max_sem_protensao: float = 160.0
    taxa_protendida_max: float = 40.0
    bw_min: float = 30.0
    bw_max: float = 70.0
    h_min: float = 40.0
    h_max: float = 150.0
    passo: float = 5.0
    parede_min: float = 8.0      # QC14 (proposta): parede no topo do canal ≥ 8 cm
    hinf_min: float = 25.0       # QC14 (proposta): maciço abaixo do canal ≥ 25 cm


@dataclass(frozen=True)
class SecaoJ:
    bw: float
    h: float                      # lado MENOR (seção resistente — RCL1)
    h_maior: float
    tipo: str = "passo"           # "passo" (5 em 5) | "modelada"

    @property
    def nome(self) -> str:
        return f"J{self.bw:g}x{self.h:g}"

    @property
    def tipo_revit(self) -> str:
        """Nome do tipo na família CASSOL-PREO-Viga-J (Renumerar D9): J{altura}-{largura}x{lado menor}cm."""
        return f"J{max(self.h, self.h_maior):g}-{self.bw:g}x{self.h:g}cm"


@dataclass
class LayoutJ:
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
class ResultadoJ:
    passou: bool
    modo: str = ""                     # "CA" | "CP"
    secao: Optional[SecaoJ] = None
    secao_original: str = ""
    entrada: Optional[EntradaVPJ] = None
    calc: Optional[dict] = None
    layout: Optional[LayoutJ] = None
    mensagem: str = ""
    secoes_testadas: List[str] = field(default_factory=list)
    avisos: List[str] = field(default_factory=list)


# ----------------------------------------------------------------------------
# Seções (RCL5)
# ----------------------------------------------------------------------------
def _faixa(a, b, passo):
    n = int(math.floor((b - a) / passo + 1e-9))
    return [a + i * passo for i in range(n + 1)]


def geometria_ok(base: EntradaVPJ, bw: float, h: float, cfg: ConfigJ) -> bool:
    return ((bw - base.canal_topo) / 2 >= cfg.parede_min - 1e-9
            and h - base.capa - base.canal_prof >= cfg.hinf_min - 1e-9
            and int(round(bw)) in MAX_CAMADA_J)


def sequencia_secoes_j(base: EntradaVPJ, cfg: Optional[ConfigJ] = None) -> List[SecaoJ]:
    cfg = cfg or ConfigJ()
    delta = base.h_maior - base.h
    cands = {}
    for bw in _faixa(cfg.bw_min, cfg.bw_max, cfg.passo):
        for h in _faixa(cfg.h_min, cfg.h_max, cfg.passo):
            if geometria_ok(base, bw, h, cfg):
                cands[(float(bw), float(h))] = SecaoJ(bw, h, h + delta)
    if geometria_ok(base, base.bw, base.h, cfg):
        cands.setdefault((float(base.bw), float(base.h)), SecaoJ(base.bw, base.h, base.h_maior, "modelada"))
    return sorted(cands.values(), key=lambda s: (s.bw, s.h))


# ----------------------------------------------------------------------------
# Layouts (cópia das regras R3–R6 da L com os limites da J)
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


def layouts_j(bw, cfg: Optional[ConfigJ] = None):
    cfg = cfg or ConfigJ()
    m1, m2, m3 = MAX_CAMADA_J[int(round(bw))]
    vistos = set()

    def emitir(cord, barras, phis):
        if not layout_valido(cord, barras):
            return None
        chave = tuple(x for i in range(3)
                      for x in (cord[i], cfg.phi_cord if cord[i] else 0, barras[i], phis[i] if barras[i] else 0))
        if chave in vistos:
            return None
        vistos.add(chave)
        return LayoutJ(tuple(cord), tuple(barras), tuple(phis))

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


def montar_j(base: EntradaVPJ, sec: SecaoJ, L: LayoutJ, cfg: ConfigJ) -> EntradaVPJ:
    c1 = L.cord[0] if L.n_cord > 0 else CORD_ZERO
    return replace(
        base, bw=sec.bw, h=sec.h, h_maior=sec.h_maior,
        cord=[CamadaCord(c1, cfg.phi_cord), CamadaCord(L.cord[1], cfg.phi_cord), CamadaCord(L.cord[2], cfg.phi_cord)],
        cord_sup=CamadaCord(cfg.n_cord_sup if L.n_cord > 0 else 0, cfg.phi_cord_sup),
        barras=[CamadaBarra(cfg.ys_barras[i], L.barras[i], L.phi_barras[i]) for i in range(3)],
        barra_sup=CamadaBarra(0, cfg.n_barra_sup, cfg.phi_barra_sup),
    )


# ----------------------------------------------------------------------------
# Aprovação (RCL7) e pontuação (cópia da R10 da L)
# ----------------------------------------------------------------------------
def distancia_faixa_j(r: dict, cfg: ConfigJ) -> float:
    lo, hi = r["H140"] - cfg.tol_c143, r["H140"] + cfg.tol_c143
    if lo <= r["C143"] <= hi:
        return 0.0
    return min(abs(r["C143"] - lo), abs(r["C143"] - hi))


def estrutural_ok_j(r: dict, cfg: ConfigJ) -> bool:
    return all(r["checks"][k] for k in cfg.checks)


def aprovado_j(r: dict, L: LayoutJ, cfg: ConfigJ) -> bool:
    return (estrutural_ok_j(r, cfg)
            and r["TX_passiva"] <= cfg.taxa_passiva_max
            and r["TX_prot"] <= cfg.taxa_protendida_max
            and (L.n_cord > 0 or r["TX_passiva"] <= cfg.taxa_passiva_max_sem_protensao)
            and r["MRU"] / r["Msd"] >= cfg.mru_msd_min
            and distancia_faixa_j(r, cfg) == 0)


def pontuacao_j(r: dict, L: LayoutJ, cfg: ConfigJ) -> tuple:
    n_barras = sum(L.barras)
    phi_min = min((L.phi_barras[i] for i in range(3) if L.barras[i] > 0), default=0)
    d_mru = abs(r["MRU"] / r["Msd"] - cfg.mru_msd_min)
    tx_prot = r["TX_prot"] if L.n_cord > 0 else float("inf")
    return (n_barras, L.n_cord, L.estagio, distancia_faixa_j(r, cfg), L.cord[2], r["TX_passiva"], tx_prot, d_mru, phi_min)


AVISO_ATO_SUP = "σsup no ato da protensão excede (J112) — verificação dispensada (decisão do usuário 2026-12-07)"
AVISO_TORCAO = "torção (laje de um lado só) não verificada — como na planilha (RCL9)"


def laje_de_um_lado_so(b: EntradaVPJ) -> bool:
    """J1 (2026-12-09): RCL9 — carga de laje só num dos lados (o outro "0" ou vão 0) → aviso de torção."""
    tem = lambda m, v: m != "0" and v > 0      # noqa: E731
    return tem(b.laje_e, b.vao_laje_e) != tem(b.laje_d, b.vao_laje_d)


def _aviso_ato_sup(res) -> None:
    if res.calc and not res.calc["checks"].get("ato_sup", True) and AVISO_ATO_SUP not in res.avisos:
        res.avisos.append(AVISO_ATO_SUP)


# ----------------------------------------------------------------------------
# Dimensionamento
# ----------------------------------------------------------------------------
_CACHE_LAYOUTS = {}


def _layouts(bw, cfg):
    k = (int(round(bw)), cfg.phi_cord, cfg.phi_barra_inf)
    if k not in _CACHE_LAYOUTS:
        _CACHE_LAYOUTS[k] = list(layouts_j(bw, cfg))
    return _CACHE_LAYOUTS[k]


def _mensagem_troca(original: Optional[SecaoJ], final: SecaoJ) -> str:
    if original is None or (original.bw, original.h) == (final.bw, final.h):
        return ""
    acao = "reduzir" if final.bw * final.h < original.bw * original.h else "aumentar"
    return f"{acao} seção para {final.tipo_revit}"


def dimensionar_j(base: EntradaVPJ, cfg: Optional[ConfigJ] = None) -> ResultadoJ:
    """base = entrada da marca (vão, canal, lajes, SC, concreto…; bw/h/h_maior = seção modelada)."""
    cfg = cfg or ConfigJ()
    res = ResultadoJ(False)
    original = SecaoJ(base.bw, base.h, base.h_maior, "modelada") if base.bw > 0 and base.h > 0 else None
    res.secao_original = original.tipo_revit if original else ""
    if laje_de_um_lado_so(base):
        res.avisos.append(AVISO_TORCAO)
    if original is not None and not geometria_ok(base, base.bw, base.h, cfg):
        res.avisos.append(f"seção modelada {original.tipo_revit} fora da geometria mínima (parede ≥ {cfg.parede_min:g}, "
                          f"maciço ≥ {cfg.hinf_min:g} cm ou bw sem limites de camada) — não testada")
    seq = sequencia_secoes_j(base, cfg)
    if not seq:
        res.mensagem = "Nenhuma seção J cabe o canal informado (parede/maciço mínimos)."
        res.avisos.append(res.mensagem)
        return res

    melhor_estr = None
    for sec in seq:
        res.secoes_testadas.append(sec.nome)
        melhor = None
        for L in _layouts(sec.bw, cfg):
            e = montar_j(base, sec, L, cfg)
            try:
                r = calcular(e)
            except (ZeroDivisionError, ValueError):
                continue
            if estrutural_ok_j(r, cfg):
                p = pontuacao_j(r, L, cfg)
                if melhor_estr is None or p < melhor_estr[0]:
                    melhor_estr = (p, sec, e, r, L)
                if aprovado_j(r, L, cfg) and (melhor is None or p < melhor[0]):
                    melhor = (p, sec, e, r, L)
        if melhor:
            _, sec_ok, e, r, L = melhor
            res.passou, res.modo = True, ("CP" if L.n_cord > 0 else "CA")
            res.secao, res.entrada, res.calc, res.layout = sec_ok, e, r, L
            res.mensagem = _mensagem_troca(original, sec_ok)
            _aviso_ato_sup(res)
            return res

    if melhor_estr:
        _, res.secao, res.entrada, res.calc, res.layout = melhor_estr
        res.modo = "CP" if res.layout.n_cord > 0 else "CA"
    res.mensagem = (f"Nenhuma seção J (bw {cfg.bw_min:g}–{cfg.bw_max:g}, h {cfg.h_min:g}–{cfg.h_max:g}) passou com taxa CA "
                    f"<= {cfg.taxa_passiva_max:g} e taxa CP <= {cfg.taxa_protendida_max:g}, MRU/Msd >= {cfg.mru_msd_min:g} e "
                    f"H140 - {cfg.tol_c143:g} <= C143 <= H140 + {cfg.tol_c143:g}.")
    res.avisos.append(res.mensagem)
    return res


def resumo_j(res: ResultadoJ) -> str:
    if not res.passou:
        return f"NÃO PASSOU — {'; '.join(res.avisos)}"
    r, L = res.calc, res.layout
    return (f"{res.secao.tipo_revit} ({res.modo}) cord {L.cord} barras {L.barras} Ø {L.phi_barras} — Msd {r['Msd']:.2f} "
            f"MRU {r['MRU']:.2f} TX CA {r['TX_passiva']:.1f} TX CP {r['TX_prot']:.1f} · {res.mensagem}")
