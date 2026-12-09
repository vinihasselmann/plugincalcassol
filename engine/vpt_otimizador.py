"""
Otimizador de armadura e seção — VP-T (viga protendida T). Etapa T5.

Cálculo = engine/vpt_engine.py (réplica da planilha VP-T). Regras = respostas do usuário 2026-11-27
(docs/08, docs/03 §VP-T, RT1–RT10). Arquivo INDEPENDENTE do otimizador da VP-L (vpl_otimizador.py não é
importado; a parte igual — geração de layouts, paridade, pontuação — foi copiada). A VP-L é intocável.

  RT1  Candidatas: seção modelada + T do catálogo (catalogo_secoes.json["T"]) com o MESMO bw, da menor
       para a maior (h, depois área, depois hinf). A 1ª aprovada vence (pode REDUZIR). Sem T estendida.
  RT2  Faixa: H223 − 10 ≤ C228 ≤ H223 + 10 (σinf ELS-D × −fctf·10), com e sem protensão. E228/J228 não
       exigidas. Sem cordoalhas: 0,0001 na camada 1 (como na planilha/VP-L).
  RT3  Camadas compartilhadas, limites por bw: 25 → 4/5/4 | 30 → 6/7/6 | 40 → 8/9/8 | 50 → 10/11/10.
  RT4  Paridade igual à VP-L (nunca 1 cordoalha/1 barra; barras pares; cam 1 com ≥ 2 barras…).
  RT5  Cordoalha só Ø12,7 (inclusive cam 3); barras Ø por camada ∈ {10; 12,5; 16; 20; 25}.
  RT6  Barras ys 5/12/18; cordoalhas pela fórmula C153:C155; barra superior 2Ø12,5 (planilha T);
       cabo superior 2Ø9,5 obrigatório com protensão (T7b).
  RT7  Aprovação: verificações da planilha T + MRU/Msd ≥ 1,10 + RT2 + tetos limites_taxas.T (200/160/40).
  RT8  Escolha: mesma ordem lexicográfica da VP-L; custo fora.
  RT9  Entradas fixas: b.capa 40, hc 0, engaste 0 (editável), σinf montagem ≥ 0, PP LP26,5 = 370.
  SL3  Sem laje (laje "0", docs/19): nada muda nas regras; com os DOIS lados "0" e capa 0 calcula com a capa
       simbólica CAPA_ZERO_T = 0,001 cm (SL-e — a planilha T divide por zero com capa 0). hc 0 (RT9) evita a SL-d.
"""
from __future__ import annotations

import json
import os
from dataclasses import dataclass, field, replace
from typing import List, Optional, Tuple

from vpt_engine import CAPA_ZERO_T, CORD_ZERO_T, CamadaBarraT, CamadaCordT, EntradaVPT, calcular

MAX_CAMADA_T = {25: (4, 5, 4), 30: (6, 7, 6), 40: (8, 9, 8), 50: (10, 11, 10)}
MISULA = 10.0            # h.2 de todo o catálogo T
_CATALOGO_PATH = os.path.join(os.path.dirname(os.path.abspath(__file__)), "catalogo_secoes.json")


@dataclass
class ConfigT:
    tol_faixa: float = 10.0                      # RT2: H223 ± tol
    phi_cord: float = 12.7                       # RT5
    phi_barra_inf: Tuple[float, ...] = (10.0, 12.5, 16.0, 20.0, 25.0)
    ys_barras: Tuple[float, float, float] = (5.0, 12.0, 18.0)
    n_cord_sup: int = 2                          # RT6 / T7b
    phi_cord_sup: float = 9.5
    n_barra_sup: int = 2                         # RT6: planilha T
    phi_barra_sup: float = 12.5
    # 2026-12-07 (usuário): "ato_sup" (J112, σsup no ato) DISPENSADA em todas as vigas — só aviso; 2 cord. sup. continuam fixas
    checks: Tuple[str, ...] = ("ato_inf", "montagem_sup", "montagem_inf",
                               "elsd_sup_capa", "elsd_sup_pre", "elsd_sup_pre_total",
                               "elsf_sup_capa", "elsf_sup_pre", "elsf_sup_pre_total",
                               "elu_flexao", "elu_biela", "dominio")
    mru_msd_min: float = 1.10
    taxa_passiva_max: float = 200.0              # limites_taxas.T
    taxa_passiva_max_sem_protensao: float = 160.0
    taxa_protendida_max: float = 40.0


@dataclass
class SecaoT:
    nome: str
    bw: float
    hinf: float          # h.1
    h3: float            # mesa
    h: float             # altura pré-moldada (h.1 + 10 + h.3)
    area: float          # m² do pré-moldado
    tipo: str = "catalogo"   # "catalogo" | "modelada" (fora do catálogo)


@dataclass
class LayoutT:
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
class ResultadoT:
    passou: bool
    modo: str = ""                 # "CA" (sem protensão) | "CP"
    secao: Optional[SecaoT] = None
    entrada: Optional[EntradaVPT] = None
    calc: Optional[dict] = None
    layout: Optional[LayoutT] = None
    secao_original: str = ""
    mensagem: str = ""
    secoes_testadas: List[str] = field(default_factory=list)
    avisos: List[str] = field(default_factory=list)


# ----------------------------------------------------------------------------
# Catálogo e candidatas (RT1)
# ----------------------------------------------------------------------------
def carregar_catalogo(path=_CATALOGO_PATH):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def rotulo_t(h, hinf, bw) -> str:
    return f"T{h:g}/{hinf:g}x{bw:g}"


def _area_pre(bw, hinf, h3) -> float:
    bs = bw + 40
    return (bw * hinf + (bw + bs) / 2 * MISULA + bs * h3) / 1e4


def sequencia_secoes_t(base: EntradaVPT, catalogo=None) -> Tuple[List[SecaoT], List[str]]:
    """Modelada + T do catálogo com o mesmo bw, ordenadas por (h, área, hinf)."""
    catalogo = catalogo or carregar_catalogo()
    h_mod = base.h1 + base.h2 + base.h3
    cands = {}
    for s in catalogo["T"]:
        if abs(s["bw"] - base.bw) < 1e-6:
            sec = SecaoT(s["nome"], s["bw"], s["hinf"], s["h_mesa"], s["h"], s["area"])
            cands[(float(sec.hinf), float(sec.h3))] = sec
    avisos = []
    chave_mod = (float(base.h1), float(base.h3))
    if chave_mod not in cands or abs(base.h2 - MISULA) > 1e-9:
        cands[chave_mod] = SecaoT(rotulo_t(h_mod, base.h1, base.bw), base.bw, base.h1, base.h3, h_mod,
                                  _area_pre(base.bw, base.h1, base.h3), "modelada")
        avisos.append(f"Seção modelada {cands[chave_mod].nome} não existe no catálogo T (testada assim mesmo)")
    ordem = sorted(cands.values(), key=lambda s: (s.h, s.area, s.hinf))
    return ordem, avisos


# ----------------------------------------------------------------------------
# Layouts (RT3–RT5) — mesma ordem de geração da VP-L/app (copiada, não importada)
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


def layouts_t(bw, cfg: Optional[ConfigT] = None):
    cfg = cfg or ConfigT()
    m1, m2, m3 = MAX_CAMADA_T[int(round(bw))]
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
        return LayoutT(tuple(cord), tuple(barras), tuple(phis))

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


def montar_t(base: EntradaVPT, sec: SecaoT, L: LayoutT, cfg: ConfigT) -> EntradaVPT:
    c1 = L.cord[0] if L.n_cord > 0 else CORD_ZERO_T
    return replace(
        base, bw=sec.bw, h1=sec.hinf, h2=MISULA, h3=sec.h3, hc=0,
        cord=[CamadaCordT(c1, cfg.phi_cord), CamadaCordT(L.cord[1], cfg.phi_cord),
              CamadaCordT(L.cord[2], cfg.phi_cord)],
        cord_sup=CamadaCordT(cfg.n_cord_sup if L.n_cord > 0 else 0, cfg.phi_cord_sup),
        barras=[CamadaBarraT(cfg.ys_barras[i], L.barras[i], L.phi_barras[i]) for i in range(3)],
        barra_sup=CamadaBarraT(0, cfg.n_barra_sup, cfg.phi_barra_sup),
    )


# ----------------------------------------------------------------------------
# Avaliação (RT7) e pontuação (RT8)
# ----------------------------------------------------------------------------
def distancia_faixa_t(r: dict, cfg: ConfigT) -> float:
    lo, hi = r["H223"] - cfg.tol_faixa, r["H223"] + cfg.tol_faixa
    if lo <= r["C228"] <= hi:
        return 0.0
    return min(abs(r["C228"] - lo), abs(r["C228"] - hi))


def estrutural_ok_t(r: dict, cfg: ConfigT) -> bool:
    return all(r["checks"][k] for k in cfg.checks)


def aprovado_t(r: dict, L: LayoutT, cfg: ConfigT) -> bool:
    return (estrutural_ok_t(r, cfg)
            and r["TX_passiva"] <= cfg.taxa_passiva_max
            and r["TX_prot"] <= cfg.taxa_protendida_max
            and (L.n_cord > 0 or r["TX_passiva"] <= cfg.taxa_passiva_max_sem_protensao)
            and r["MRU"] / r["Msd"] >= cfg.mru_msd_min
            and distancia_faixa_t(r, cfg) == 0)


def motivos_reprovacao_t(r: Optional[dict], L: Optional[LayoutT], cfg: ConfigT) -> List[str]:
    if r is None:
        return ["cálculo inválido (#DIV/0! ou #NUM! na planilha)"]
    m = [f"verificação {k} da planilha" for k in cfg.checks if not r["checks"][k]]
    if r["TX_passiva"] > cfg.taxa_passiva_max:
        m.append(f"taxa passiva {r['TX_passiva']:.1f} > {cfg.taxa_passiva_max:g}")
    if L is not None and L.n_cord == 0 and r["TX_passiva"] > cfg.taxa_passiva_max_sem_protensao:
        m.append(f"taxa passiva sem protensão {r['TX_passiva']:.1f} > {cfg.taxa_passiva_max_sem_protensao:g}")
    if r["TX_prot"] > cfg.taxa_protendida_max:
        m.append(f"taxa protendida {r['TX_prot']:.1f} > {cfg.taxa_protendida_max:g}")
    if r["MRU"] / r["Msd"] < cfg.mru_msd_min:
        m.append(f"MRU/Msd {r['MRU'] / r['Msd']:.3f} < {cfg.mru_msd_min:g}")
    if distancia_faixa_t(r, cfg) > 0:
        m.append(f"C228 {r['C228']:.1f} fora de H223 ± {cfg.tol_faixa:g} ({r['H223']:.1f})")
    return m


def pontuacao_t(r: dict, L: LayoutT, cfg: ConfigT) -> tuple:
    n_barras = sum(L.barras)
    phi_min = min((L.phi_barras[i] for i in range(3) if L.barras[i] > 0), default=0)
    d_mru = abs(r["MRU"] / r["Msd"] - cfg.mru_msd_min)
    tx_prot = r["TX_prot"] if L.n_cord > 0 else float("inf")
    # 2026-12-07 (usuário): MENOS BARRAS primeiro (bitola maior em vez de muitas barras finas), depois MENOS CORDOALHAS; o resto
    # desempata (taxa passiva escolhe a mais leve entre as de mesma quantidade). Antes (app): estágio → nº de barras → …
    return (n_barras, L.n_cord, L.estagio, distancia_faixa_t(r, cfg), L.cord[2], r["TX_passiva"], tx_prot, d_mru, phi_min)


def _pont_reserva(r: Optional[dict], cfg: ConfigT) -> tuple:
    if r is None:
        return (1, 0.0)
    return (0 if estrutural_ok_t(r, cfg) else 1, -(r["MRU"] / r["Msd"]))


def _mensagem_troca(original: SecaoT, escolhida: SecaoT) -> str:
    if escolhida.nome == original.nome:
        return ""
    acao = "reduzir" if (escolhida.h, escolhida.area) < (original.h, original.area) else "aumentar"
    return f"{acao} seção para {escolhida.nome}"


AVISO_CAPA_ZERO_T = ("Viga sem laje dos dois lados com capa 0: calculada com capa simbólica 0,001 cm "
                     "(a planilha T divide por zero com capa 0 — docs/19 SL-e)")
AVISO_ATO_SUP = "σsup no ato da protensão excede (J112) — verificação dispensada (decisão do usuário 2026-12-07)"


def _aviso_ato_sup(res) -> None:
    if res.calc and not res.calc["checks"].get("ato_sup", True) and AVISO_ATO_SUP not in res.avisos:
        res.avisos.append(AVISO_ATO_SUP)


# ----------------------------------------------------------------------------
# Dimensionamento
# ----------------------------------------------------------------------------
def dimensionar_t(base: EntradaVPT, cfg: Optional[ConfigT] = None, catalogo=None) -> ResultadoT:
    cfg = cfg or ConfigT()
    res = ResultadoT(False)
    if not base.capa >= 0:                       # capa livre (2026-12-07: trava 5/7/10 removida); só não pode ser negativa
        res.mensagem = f"Capa {base.capa:g} cm inválida (negativa)"
        res.avisos.append(res.mensagem)
        return res
    if base.laje_e == "0" and base.laje_d == "0" and base.capa == 0:
        base = replace(base, capa=CAPA_ZERO_T)
        res.avisos.append(AVISO_CAPA_ZERO_T)
    if int(round(base.bw)) not in MAX_CAMADA_T:
        res.mensagem = f"bw {base.bw:g} sem limites de camada cadastrados"
        res.avisos.append(res.mensagem)
        return res

    seq, avisos = sequencia_secoes_t(base, catalogo)
    res.avisos += avisos
    original = next(s for s in seq if (s.hinf, s.h3) == (base.h1, base.h3))
    res.secao_original = original.nome
    todos = list(layouts_t(base.bw, cfg))

    reserva = None
    melhor_estr = None
    for sec in seq:
        res.secoes_testadas.append(sec.nome)
        melhor = None
        for L in todos:
            e = montar_t(base, sec, L, cfg)
            try:
                r = calcular(e)
            except (ZeroDivisionError, ValueError):
                r = None
            if reserva is None or _pont_reserva(r, cfg) < _pont_reserva(reserva[2], cfg):
                reserva = (sec, e, r, L)
            if r is None:
                continue
            if estrutural_ok_t(r, cfg):
                p = pontuacao_t(r, L, cfg)
                if melhor_estr is None or p < melhor_estr[0]:
                    melhor_estr = (p, sec, e, r, L)
                if aprovado_t(r, L, cfg) and (melhor is None or p < melhor[0]):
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
    elif reserva:
        res.secao, res.entrada, res.calc, res.layout = reserva
    res.modo = ("CP" if res.layout and res.layout.n_cord > 0 else "CA") if res.layout else ""
    motivos = motivos_reprovacao_t(res.calc, res.layout, cfg)
    res.mensagem = (f"Nenhuma seção T do catálogo (bw {base.bw:g}) passou com taxa CA <= {cfg.taxa_passiva_max:g} "
                    f"e taxa CP <= {cfg.taxa_protendida_max:g}, MRU/Msd >= {cfg.mru_msd_min:g} e "
                    f"H223 - {cfg.tol_faixa:g} <= C228 <= H223 + {cfg.tol_faixa:g}.")
    res.avisos.append(res.mensagem)
    if motivos:
        res.avisos.append("Melhor tentativa reprova por: " + "; ".join(motivos))
    return res


def resumo_t(res: ResultadoT) -> str:
    if not res.passou:
        return f"NÃO PASSOU — {'; '.join(res.avisos)}. Seções testadas: {', '.join(res.secoes_testadas) or '-'}"
    e, r, s = res.entrada, res.calc, res.secao
    L = [f"{s.nome} bw={s.bw:g} hinf={s.hinf:g} mesa={s.h3:g} h={s.h:g} — "
         f"{'SEM protensão' if res.modo == 'CA' else 'PROTENDIDA'}"
         f"{'  [' + res.mensagem.upper() + ']' if res.mensagem else ''}",
         f"  testadas: {', '.join(res.secoes_testadas)}"]
    for i, c in enumerate(e.cord, 1):
        n = 0 if c.n == CORD_ZERO_T else c.n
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
    L.append(f"  C228={r['C228']:.1f}  H223={r['H223']:.1f} kgf/cm²")
    L.append(f"  Tx passiva={r['TX_passiva']:.1f}  Tx protendida={r['TX_prot']:.1f} kg/m³")
    for a in res.avisos:
        L.append(f"  AVISO: {a}")
    return "\n".join(L)
