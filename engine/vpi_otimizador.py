"""
Otimizador de armadura e seção — VP-I (viga protendida I). Etapa I5.

Cálculo = engine/vpi_engine.py (réplica da planilha VP-I). Regras = respostas do usuário 2026-12-03
(docs/09, docs/03 §VP-I, RI1–RI10). Arquivo INDEPENDENTE dos otimizadores da VP-L e da VP-T (nada é importado
deles; a parte igual — geração de layouts, paridade, pontuação — foi copiada). VP-L e VP-T são intocáveis.

  RI1  Candidatas: seção modelada + I do catálogo (engine/catalogo_vpi.json — só formas 1, 3, 4 e 6) com o
       MESMO b (mesa inferior), QUALQUER forma, da menor para a maior (h, depois área, depois nome). A 1ª
       aprovada vence (pode REDUZIR e trocar de forma). Sem "I estendida". Seção modelada fora do catálogo é
       testada com aviso (forma 7 é barrada antes, na leitura do Revit).
  RI2  Faixa da tensão inferior perto de zero: −10 ≤ C221 ≤ +10 kgf/cm² (σinf ELS-D; era ±5 até 2026-12-09), com e sem protensão.
       E221 e J221 não exigidas (SI9). Sem cordoalhas: 0,0001 na camada 1 (como na planilha/VP-L/VP-T).
  RI3  Camadas compartilhadas, limites pela mesa inferior: 40 → 8/9/8 | 50 → 10/11/10 | 55 → 10/11/10.
  RI4  Paridade igual à VP-L/VP-T (nunca 1 cordoalha/1 barra; barras pares; cam 1 com ≥ 2 barras…).
  RI5  Cordoalha só Ø12,7; barras Ø por camada ∈ {10; 12,5; 16; 20; 25}.
  RI6  Barras ys 5/12/18; cordoalhas pela fórmula C147:C149; cabo superior 2Ø9,5 obrigatório com protensão
       (0 sem); barra superior 2Ø10.
  RI7  Aprovação: verificações da planilha I + MRU/Msd ≥ 1,10 + RI2 + tetos da I 200 / 160 / **50** (I14).
  RI8  Escolha: mesma ordem lexicográfica da VP-L/VP-T; custo fora.
  RI9  b.capa vem da base (padrão 40 em config/padroes_vpi.json; digitável por marca — M1, 2026-12-03); demais
       entradas também vêm da base (padrões da I).
"""
from __future__ import annotations

import json
import os
from dataclasses import dataclass, field, replace
from typing import List, Optional, Tuple

from vpi_engine import CORD_ZERO_I, CamadaBarraI, CamadaCordI, EntradaVPI, calcular

MAX_CAMADA_I = {40: (8, 9, 8), 50: (10, 11, 10), 55: (10, 11, 10)}
_CATALOGO_PATH = os.path.join(os.path.dirname(os.path.abspath(__file__)), "catalogo_vpi.json")
_GEOM = ("bs", "bw", "ba", "h1", "h2", "h3", "h4", "h5")


@dataclass
class ConfigI:
    faixa_min: float = -10.0                     # RI2 (2026-12-09: −10…+10, era −5…+5 — editável na janela)
    faixa_max: float = 10.0
    phi_cord: float = 12.7                       # RI5
    phi_barra_inf: Tuple[float, ...] = (10.0, 12.5, 16.0, 20.0, 25.0)
    ys_barras: Tuple[float, float, float] = (5.0, 12.0, 18.0)
    n_cord_sup: int = 2                          # RI6
    phi_cord_sup: float = 9.5
    n_barra_sup: int = 2
    phi_barra_sup: float = 10.0
    # 2026-12-07 (usuário): "ato_sup" (J112, σsup no ato) DISPENSADA em todas as vigas — só aviso; 2 cord. sup. continuam fixas
    checks: Tuple[str, ...] = ("ato_inf", "montagem_sup", "montagem_inf",
                               "elsd_sup_capa", "elsd_sup_pre", "elsd_sup_pre_total",
                               "elsf_sup_capa", "elsf_sup_pre", "elsf_sup_pre_total",
                               "elu_flexao", "elu_biela", "dominio")
    mru_msd_min: float = 1.10
    taxa_passiva_max: float = 200.0              # limites_taxas.I
    taxa_passiva_max_sem_protensao: float = 160.0
    taxa_protendida_max: float = 50.0            # I14 (usuário 2026-12-03): 50 na I (L/T seguem 40)


@dataclass
class SecaoI:
    nome: str
    forma: str
    bs: float
    bw: float
    ba: float
    h1: float
    h2: float
    h3: float
    h4: float
    h5: float
    h: float             # altura pré-moldada (h.1 + … + h.5)
    area: float          # m² do pré-moldado
    tipo: str = "catalogo"   # "catalogo" | "modelada" (fora do catálogo)

    def geometria(self):
        return tuple(float(getattr(self, k)) for k in _GEOM)


@dataclass
class LayoutI:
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
class ResultadoI:
    passou: bool
    modo: str = ""                 # "CA" (sem protensão) | "CP"
    secao: Optional[SecaoI] = None
    entrada: Optional[EntradaVPI] = None
    calc: Optional[dict] = None
    layout: Optional[LayoutI] = None
    secao_original: str = ""
    mensagem: str = ""
    secoes_testadas: List[str] = field(default_factory=list)
    avisos: List[str] = field(default_factory=list)


# ----------------------------------------------------------------------------
# Catálogo e candidatas (RI1)
# ----------------------------------------------------------------------------
def carregar_catalogo(path=_CATALOGO_PATH):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def _area_pre(g) -> float:
    bs, bw, ba, h1, h2, h3, h4, h5 = g
    return (bw * h1 + (bw + ba) / 2 * h2 + ba * h3 + (ba + bs) / 2 * h4 + bs * h5) / 1e4


def secao_da_entrada(base: EntradaVPI, catalogo=None) -> SecaoI:
    """A seção modelada: a do catálogo com a mesma geometria, senão 'modelada' (fora do catálogo)."""
    catalogo = catalogo or carregar_catalogo()
    g = tuple(float(getattr(base, k)) for k in _GEOM)
    for s in catalogo["I"]:
        if tuple(float(s[k]) for k in _GEOM) == g:
            return _secao(s)
    h = sum(g[3:])
    return SecaoI(f"I-{h:g}x{base.bw:g}", "modelada", *g, h, _area_pre(g), "modelada")


def _secao(s) -> SecaoI:
    return SecaoI(s["nome"], s["forma"], s["bs"], s["bw"], s["ba"], s["h1"], s["h2"], s["h3"], s["h4"], s["h5"],
                  s["h"], s["area"])


def sequencia_secoes_i(base: EntradaVPI, catalogo=None) -> Tuple[List[SecaoI], List[str]]:
    """Modelada + I do catálogo com o mesmo b (bw), qualquer forma, ordenadas por (h, área, nome)."""
    catalogo = catalogo or carregar_catalogo()
    cands = {}
    for s in catalogo["I"]:
        if abs(s["bw"] - base.bw) < 1e-6:
            sec = _secao(s)
            cands[sec.geometria()] = sec
    avisos = []
    mod = secao_da_entrada(base, catalogo)
    if mod.tipo == "modelada":
        cands[mod.geometria()] = mod
        avisos.append(f"Seção modelada {mod.nome} não existe no catálogo I (testada assim mesmo)")
    ordem = sorted(cands.values(), key=lambda s: (s.h, s.area, s.nome))
    return ordem, avisos


# ----------------------------------------------------------------------------
# Layouts (RI3–RI5) — mesma ordem de geração da VP-L/VP-T (copiada, não importada)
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


def layouts_i(bw, cfg: Optional[ConfigI] = None):
    cfg = cfg or ConfigI()
    m1, m2, m3 = MAX_CAMADA_I[int(round(bw))]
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
        return LayoutI(tuple(cord), tuple(barras), tuple(phis))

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


def montar_i(base: EntradaVPI, sec: SecaoI, L: LayoutI, cfg: ConfigI) -> EntradaVPI:
    c1 = L.cord[0] if L.n_cord > 0 else CORD_ZERO_I
    return replace(
        base, bs=sec.bs, bw=sec.bw, ba=sec.ba, h1=sec.h1, h2=sec.h2, h3=sec.h3, h4=sec.h4, h5=sec.h5,
        cord=[CamadaCordI(c1, cfg.phi_cord), CamadaCordI(L.cord[1], cfg.phi_cord),
              CamadaCordI(L.cord[2], cfg.phi_cord)],
        cord_sup=CamadaCordI(cfg.n_cord_sup if L.n_cord > 0 else 0, cfg.phi_cord_sup),
        barras=[CamadaBarraI(cfg.ys_barras[i], L.barras[i], L.phi_barras[i]) for i in range(3)],
        barra_sup=CamadaBarraI(0, cfg.n_barra_sup, cfg.phi_barra_sup),
    )


# ----------------------------------------------------------------------------
# Avaliação (RI7) e pontuação (RI8)
# ----------------------------------------------------------------------------
def distancia_faixa_i(r: dict, cfg: ConfigI) -> float:
    s = r["C221"]
    if cfg.faixa_min <= s <= cfg.faixa_max:
        return 0.0
    return min(abs(s - cfg.faixa_min), abs(s - cfg.faixa_max))


def estrutural_ok_i(r: dict, cfg: ConfigI) -> bool:
    return all(r["checks"][k] for k in cfg.checks)


def aprovado_i(r: dict, L: LayoutI, cfg: ConfigI) -> bool:
    return (estrutural_ok_i(r, cfg)
            and r["TX_passiva"] <= cfg.taxa_passiva_max
            and r["TX_prot"] <= cfg.taxa_protendida_max
            and (L.n_cord > 0 or r["TX_passiva"] <= cfg.taxa_passiva_max_sem_protensao)
            and r["MRU"] / r["Msd"] >= cfg.mru_msd_min
            and distancia_faixa_i(r, cfg) == 0)


def motivos_reprovacao_i(r: Optional[dict], L: Optional[LayoutI], cfg: ConfigI) -> List[str]:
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
    if distancia_faixa_i(r, cfg) > 0:
        m.append(f"C221 {r['C221']:.1f} fora da faixa {cfg.faixa_min:g} … {cfg.faixa_max:g}")
    return m


def pontuacao_i(r: dict, L: LayoutI, cfg: ConfigI) -> tuple:
    n_barras = sum(L.barras)
    phi_min = min((L.phi_barras[i] for i in range(3) if L.barras[i] > 0), default=0)
    d_mru = abs(r["MRU"] / r["Msd"] - cfg.mru_msd_min)
    tx_prot = r["TX_prot"] if L.n_cord > 0 else float("inf")
    # 2026-12-07 (usuário): MENOS BARRAS primeiro (bitola maior em vez de muitas barras finas), depois MENOS CORDOALHAS; o resto
    # desempata (taxa passiva escolhe a mais leve entre as de mesma quantidade). Antes (app): estágio → nº de barras → …
    return (n_barras, L.n_cord, L.estagio, distancia_faixa_i(r, cfg), L.cord[2], r["TX_passiva"], tx_prot, d_mru, phi_min)


def _pont_reserva(r: Optional[dict], cfg: ConfigI) -> tuple:
    if r is None:
        return (1, 0.0)
    return (0 if estrutural_ok_i(r, cfg) else 1, -(r["MRU"] / r["Msd"]))


def _mensagem_troca(original: SecaoI, escolhida: SecaoI) -> str:
    if escolhida.nome == original.nome:
        return ""
    acao = "reduzir" if (escolhida.h, escolhida.area) < (original.h, original.area) else "aumentar"
    return f"{acao} seção para {escolhida.nome}"


AVISO_ATO_SUP = "σsup no ato da protensão excede (J112) — verificação dispensada (decisão do usuário 2026-12-07)"


def _aviso_ato_sup(res) -> None:
    if res.calc and not res.calc["checks"].get("ato_sup", True) and AVISO_ATO_SUP not in res.avisos:
        res.avisos.append(AVISO_ATO_SUP)


# ----------------------------------------------------------------------------
# Dimensionamento
# ----------------------------------------------------------------------------
def dimensionar_i(base: EntradaVPI, cfg: Optional[ConfigI] = None, catalogo=None) -> ResultadoI:
    cfg = cfg or ConfigI()
    res = ResultadoI(False)
    if not base.capa >= 0:                       # capa livre (2026-12-07: trava 5/7/10 removida); só não pode ser negativa
        res.mensagem = f"Capa {base.capa:g} cm inválida (negativa)"
        res.avisos.append(res.mensagem)
        return res
    if int(round(base.bw)) not in MAX_CAMADA_I:
        res.mensagem = f"b {base.bw:g} (mesa inferior) sem limites de camada cadastrados"
        res.avisos.append(res.mensagem)
        return res

    catalogo = catalogo or carregar_catalogo()
    seq, avisos = sequencia_secoes_i(base, catalogo)
    res.avisos += avisos
    original = secao_da_entrada(base, catalogo)
    res.secao_original = original.nome
    todos = list(layouts_i(base.bw, cfg))

    reserva = None
    melhor_estr = None
    for sec in seq:
        res.secoes_testadas.append(sec.nome)
        melhor = None
        for L in todos:
            e = montar_i(base, sec, L, cfg)
            try:
                r = calcular(e)
            except (ZeroDivisionError, ValueError):
                r = None
            if reserva is None or _pont_reserva(r, cfg) < _pont_reserva(reserva[2], cfg):
                reserva = (sec, e, r, L)
            if r is None:
                continue
            if estrutural_ok_i(r, cfg):
                p = pontuacao_i(r, L, cfg)
                if melhor_estr is None or p < melhor_estr[0]:
                    melhor_estr = (p, sec, e, r, L)
                if aprovado_i(r, L, cfg) and (melhor is None or p < melhor[0]):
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
    motivos = motivos_reprovacao_i(res.calc, res.layout, cfg)
    res.mensagem = (f"Nenhuma seção I do catálogo (b {base.bw:g}) passou com taxa CA <= {cfg.taxa_passiva_max:g} "
                    f"e taxa CP <= {cfg.taxa_protendida_max:g}, MRU/Msd >= {cfg.mru_msd_min:g} e "
                    f"{cfg.faixa_min:g} <= C221 <= {cfg.faixa_max:g}.")
    res.avisos.append(res.mensagem)
    if motivos:
        res.avisos.append("Melhor tentativa reprova por: " + "; ".join(motivos))
    return res


def resumo_i(res: ResultadoI) -> str:
    if not res.passou:
        return f"NÃO PASSOU — {'; '.join(res.avisos)}. Seções testadas: {', '.join(res.secoes_testadas) or '-'}"
    e, r, s = res.entrada, res.calc, res.secao
    L = [f"{s.nome} ({s.forma}) b={s.bw:g} alma={s.ba:g} h={s.h:g} — "
         f"{'SEM protensão' if res.modo == 'CA' else 'PROTENDIDA'}"
         f"{'  [' + res.mensagem.upper() + ']' if res.mensagem else ''}",
         f"  testadas: {', '.join(res.secoes_testadas)}"]
    for i, c in enumerate(e.cord, 1):
        n = 0 if c.n == CORD_ZERO_I else c.n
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
    L.append(f"  C221={r['C221']:.1f} kgf/cm² (faixa −5 … +5)")
    L.append(f"  Tx passiva={r['TX_passiva']:.1f}  Tx protendida={r['TX_prot']:.1f} kg/m³")
    for a in res.avisos:
        L.append(f"  AVISO: {a}")
    return "\n".join(L)
