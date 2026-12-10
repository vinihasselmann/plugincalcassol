"""Otimizador dos pilares (fase PI5 — docs/21, regras RP1–RP13 e PQ17).

Junta os três motores no fluxo manual de hoje (Ftool → REV.09 → P-Calc → TAXA):

1. `esforcos_pcalc` — as 2 combinações que o projetista digita no P-Calc: N = −Fz máx e −Fz mín (REV.09, H7/H8), Mx topo e
   Mx base do pórtico (RP11: topo = o do pórtico), My = 10 % de Mx (RP2). Valores com 2 casas, como digitados
   (HALF_UP sobre 15 algarismos — `arred2`).
2. `otimizar_pilar` — RP8/RP9/RP14: dimensionamento automático do P-Calc (menor custo); não arma (nenhum Ø passa,
   As > As,máx = 4 %, erro de 2ª ordem/Nrd) → próxima seção. **RP14 (PQ17, usuário 2026-12-10)**: não há catálogo —
   formas de 5 em 5 cm (retangulares ou quadradas), menor face ≥ 20 cm e ≥ bw das vigas que apoiam no pilar; da menor
   área para a maior (empate: maior dimensão no plano do pórtico); a 1ª que arma vence — **pode reduzir**.
   **RP16** (usuário, 2026-12-10): λ ≤ 140 (era 120 — PQ22) nas duas direções e lado maior ≤ 2 × menor (evita 25x90).
   **RP15** (usuário, 2026-12-10): "arma" exige também TAXA-CA ≤ teto (padrão 250 kg/m³, editável — `RegraSecoes.teto_taxa`).
3. `dimensionar_portico` — itera pórtico ↔ seções: seção que muda altera rigidez (momentos) e peso próprio (Fz) → refaz
   tudo até nenhuma seção mudar (da 2ª rodada em diante as seções só crescem, então termina).

Convenções: seção (b, h) em m — h = dimensão no plano do pórtico (RP13) = hy do P-Calc (Mx); b = hx. Vinculação
biapoiada, l = altura do tramo (PC7). Configuração = a do `P1` (RP1).
"""
from __future__ import annotations

import math
import os
import sys
from dataclasses import dataclass, field, replace
from decimal import ROUND_HALF_UP, Decimal
from typing import List, Optional, Tuple

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pcalc_engine as pe  # noqa: E402
import pilar_levantamento as pl  # noqa: E402
import portico as po  # noqa: E402

FRACAO_MY = 0.10        # RP2
LAMBDA_MAX = 140.0      # RP16 (usuário, 2026-12-10; 120 → 140 pela PQ22): esbeltez máxima λ (l = altura livre, nas duas direções)
LADO_MAIOR_MIN = 40.0   # PQ25 (usuário, 2026-12-10): seção mínima 30x40 (com face mín. 30 e passo 10)
PROPORCAO_MAX = 2.0     # RP16: lado maior / lado menor
TETO_TAXA = 250.0       # RP15 (usuário, 2026-12-10): TAXA-CA máxima do pilar, kg/m³ — padrão (editável: config/padroes_pilares.json)


def arred2(x: float) -> float:
    """2 casas, meio para longe do zero, sobre o valor com 15 algarismos (como digitado no P-Calc)."""
    return float(Decimal(format(x, ".15g")).quantize(Decimal("0.01"), rounding=ROUND_HALF_UP))


def config_cassol() -> pe.Config:
    """Configuração do projeto `P1` (RP1): fck 50 MPa; o resto = padrão do P-Calc (= P1)."""
    return pe.Config(fck=0.5)


# ----------------------------------------------------------------------------------------------------------------
# seções candidatas (RP14 — PQ17 respondida 2026-12-10: não há catálogo de pilares)
# ----------------------------------------------------------------------------------------------------------------
@dataclass(frozen=True)
class SecaoPilar:
    nome: str          # "bxh" em cm (b fora do plano, h no plano do pórtico)
    b: float           # m — fora do plano do pórtico (hx do P-Calc)
    h: float           # m — no plano do pórtico (hy do P-Calc)

    @property
    def area(self) -> float:
        return self.b * self.h


def secao(b_cm: int, h_cm: int) -> SecaoPilar:
    return SecaoPilar(f"{b_cm}x{h_cm}", b_cm / 100.0, h_cm / 100.0)


@dataclass(frozen=True)
class RegraSecoes:
    """RP14: formas retangulares ou quadradas; a menor face ≥ `face_min` (e ≥ o bw das vigas que apoiam no pilar); limite
    superior `dim_max`. **PQ25 (usuário, 2026-12-10): de 10 em 10 cm como a tabela SEÇÃO_PILAR da planilha, seção mínima
    30x40** (menor face ≥ 30, lado maior ≥ `lado_maior_min`) — era 5 em 5 a partir de 20x20 (o golden guarda a regra antiga)."""
    face_min_cm: float = 30.0
    dim_max_cm: int = 100
    passo_cm: int = 10
    teto_taxa: float = TETO_TAXA        # RP15: seção cuja TAXA-CA passa do teto não serve
    lambda_max: Optional[float] = LAMBDA_MAX       # RP16: λ = √12·l/dim nas duas direções (None = sem limite)
    proporcao_max: Optional[float] = PROPORCAO_MAX  # RP16: lado maior ≤ proporção × lado menor (None = sem limite)
    lado_maior_min_cm: Optional[float] = LADO_MAIOR_MIN  # PQ25: seção mínima 30x40 → lado maior ≥ 40 (None = sem regra)

    def com_bw(self, bw_vigas_cm: float) -> "RegraSecoes":
        return replace(self, face_min_cm=max(self.face_min_cm, bw_vigas_cm))


FACE_MIN_ABS_CM = 20.0      # piso absoluto da grade (a regra padrão já pede 30 — PQ25)


def esbeltez(dim_cm: float, altura_m: float) -> float:
    """λ = √12 · l / dim (seção retangular, l = altura livre — biapoiado, PC7)."""
    return math.sqrt(12.0) * altura_m * 100.0 / dim_cm


def candidatas(regra: Optional[RegraSecoes] = None, minimo: Optional[SecaoPilar] = None,
               altura_m: Optional[float] = None) -> List[SecaoPilar]:
    """RP14/RP16: todas as seções b × h da grade (b fora do plano, h no plano; as duas orientações), com a menor face ≥
    face_min, λ ≤ λmáx nas duas direções (se `altura_m`) e lado maior ≤ proporção × menor, da menor área para a maior
    (empate: maior h primeiro). `minimo` (iterações do pórtico): só b ≥ e h ≥."""
    r = RegraSecoes() if regra is None else regra
    fmin = max(FACE_MIN_ABS_CM, r.face_min_cm)
    ini = int(-(-round(fmin, 9) // r.passo_cm) * r.passo_cm)     # 1º múltiplo do passo ≥ face mín.
    dims = list(range(ini, r.dim_max_cm + 1, r.passo_cm))
    tol = 1e-9
    out = []
    for b in dims:
        for h in dims:
            if r.proporcao_max is not None and max(b, h) > r.proporcao_max * min(b, h) + tol:
                continue
            if r.lado_maior_min_cm is not None and max(b, h) < r.lado_maior_min_cm - tol:
                continue
            if r.lambda_max is not None and altura_m is not None and \
                    esbeltez(min(b, h), altura_m) > r.lambda_max + tol:
                continue
            out.append(secao(b, h))
    if minimo is not None:
        out = [s for s in out if s.b >= minimo.b - tol and s.h >= minimo.h - tol]
    out.sort(key=lambda s: (round(s.area, 9), -s.h))
    return out


# ----------------------------------------------------------------------------------------------------------------
# 1 pilar
# ----------------------------------------------------------------------------------------------------------------
def esforcos_pcalc(fz_max: float, fz_min: float, m_topo: float, m_base: float) -> List[List[float]]:
    """[N, Mx topo, My topo, Mx base, My base] × 2 combinações (tf, tf·m; compressão negativa)."""
    mt, mb = arred2(m_topo), arred2(m_base)
    myt, myb = arred2(FRACAO_MY * m_topo), arred2(FRACAO_MY * m_base)
    return [[-arred2(fz_max), mt, myt, mb, myb], [-arred2(fz_min), mt, myt, mb, myb]]


@dataclass
class ResultadoSecao:
    secao: SecaoPilar
    arma: bool
    motivo: str = ""                     # por que não armou
    fi: Optional[float] = None           # cm
    n_lado_x: Optional[int] = None
    n_lado_y: Optional[int] = None
    n_barras: int = 0
    area_as: float = 0.0                 # cm²
    rho: float = 0.0                     # As/Ac
    taxa: Optional[float] = None         # kg/m³ (TAXA-CA)
    fs_min: Optional[float] = None
    obs: str = ""                        # observação do Dimensiona ("nº min de barras", "As = As,min", "")
    opcoes: list = field(default_factory=list)   # (Ø, obs, área) das 7 opções do P-Calc


@dataclass
class ResultadoPilar:
    nome: str
    atual: SecaoPilar
    esforcos: List[List[float]]
    tentativas: List[ResultadoSecao]

    @property
    def final(self) -> Optional[ResultadoSecao]:
        for t in self.tentativas:
            if t.arma:
                return t
        return None

    @property
    def trocou(self) -> bool:
        f = self.final
        return f is not None and f.secao != self.atual


def dados_pcalc(secao: SecaoPilar, altura_tramo: float, esforcos, config: Optional[pe.Config] = None,
                barras=None) -> pe.Dados:
    cfg = config_cassol() if config is None else replace(config)
    sec = pe.secao_retangular(round(secao.b * 100, 9), round(secao.h * 100, 9), 1, round(altura_tramo * 100, 9))
    return pe.Dados(cfg, sec, barras or [], esforcos)


def avaliar_secao(secao: SecaoPilar, altura_tramo: float, esforcos, config: Optional[pe.Config] = None,
                  teto_taxa: float = TETO_TAXA) -> ResultadoSecao:
    d = pe.dimensionar(dados_pcalc(secao, altura_tramo, esforcos, config))
    opcoes = d.resultados.resultadoAs
    resumo = [(o[1], o[5], sum(b[2] for b in o[0]) if o[0] else None) for o in opcoes]
    esc = opcoes[d.resultados.iCustoMin]
    if esc[0] is None:
        motivos = sorted({o[5] for o in opcoes if o[5]})
        return ResultadoSecao(secao, False, "; ".join(motivos) or "nenhum Ø arma", opcoes=resumo)
    barras = esc[0]
    v = pe.verificar(dados_pcalc(secao, altura_tramo, esforcos, config, barras))
    erros = [e for i in range(len(esforcos)) for e in (v.erros.nrd[i], v.erros.ord2[i], v.erros.ord2_mmin[i]) if e]
    area = sum(b[2] for b in barras)
    rho = area / v.secao.areaAc
    taxa = pl.taxa_ca(rho)
    passa = v.resultados.fsMin >= 1.0 and not erros
    arma = passa and taxa <= teto_taxa
    motivo = "" if arma else (("; ".join(erros) or "FS < 1") if not passa else f"TAXA {taxa:g} > teto {teto_taxa:g} kg/m³")
    return ResultadoSecao(secao, arma, motivo, esc[1], esc[2], esc[3],
                          len(barras), area, rho, taxa, v.resultados.fsMin, esc[5], resumo)


def otimizar_pilar(nome: str, atual: SecaoPilar, altura_tramo: float, esforcos, config: Optional[pe.Config] = None,
                   regra: Optional[RegraSecoes] = None, minimo: Optional[SecaoPilar] = None) -> ResultadoPilar:
    """RP8/RP14: as candidatas da menor área para a maior; a 1ª que arma vence (pode reduzir a seção modelada)."""
    tent = []
    teto = (RegraSecoes() if regra is None else regra).teto_taxa
    for s in candidatas(regra, minimo, altura_tramo):
        r = avaliar_secao(s, altura_tramo, esforcos, config, teto)
        tent.append(r)
        if r.arma:
            break
    return ResultadoPilar(nome, atual, esforcos, tent)


# ----------------------------------------------------------------------------------------------------------------
# pórtico inteiro
# ----------------------------------------------------------------------------------------------------------------
@dataclass
class PilarDoPortico:
    secao: SecaoPilar
    levantamento: pl.EntradaPilar          # aba do pilar na REV.09 (B2/área da seção trocadas junto)
    regra: Optional[RegraSecoes] = None    # RP14 (face mín. = bw das vigas apoiadas)


def com_secao(lev: pl.EntradaPilar, s: SecaoPilar) -> pl.EntradaPilar:
    """Aba do pilar com a seção trocada: B2 = nome e área = b·h (seções fora da BASES — RP14)."""
    return replace(lev, secao=s.nome, area_secao=s.area)


@dataclass
class ResultadoPortico:
    iteracoes: int
    secoes: List[SecaoPilar]
    pilares: List[ResultadoPilar]
    fz: List[Tuple[float, float]]          # (Fz máx, Fz mín) da última rodada
    portico: po.ResultadoCassol


def dimensionar_portico(entrada: po.EntradaPortico, pilares: List[PilarDoPortico], obra: pl.Obra,
                        config: Optional[pe.Config] = None, max_iter: int = 10) -> ResultadoPortico:
    """Pórtico (momentos) + REV.09 (Fz) + P-Calc por pilar, até as seções pararem de mudar. `entrada.pilares[k]` e
    `pilares[k]` são o mesmo pilar; altura do tramo = `entrada.pilares[k].altura`. 1ª rodada: escolha livre (RP14,
    pode reduzir); da 2ª em diante a seção só cresce (b ≥ e h ≥ a da rodada anterior) — garante que termina."""
    secoes = [p.secao for p in pilares]
    for it in range(1, max_iter + 1):
        ent = replace(entrada, pilares=[replace(pp, b=s.b, h=s.h) for pp, s in zip(entrada.pilares, secoes)])
        rp = po.portico_cassol(ent)
        resultados, fz, novas = [], [], []
        for k, (pp, p) in enumerate(zip(ent.pilares, pilares)):
            lev = pl.calcular(com_secao(p.levantamento, secoes[k]), obra)
            fz.append((lev["H7"], lev["H8"]))
            esf = esforcos_pcalc(lev["H7"], lev["H8"], rp.pior[k].M_topo, rp.pior[k].M_base)
            r = otimizar_pilar(pp.nome, secoes[k], pp.altura, esf, config, p.regra,
                               None if it == 1 else secoes[k])
            resultados.append(r)
            novas.append(r.final.secao if r.final else secoes[k])
        if novas == secoes:
            return ResultadoPortico(it, secoes, resultados, fz, rp)
        secoes = novas
    raise RuntimeError(f"Pórtico: seções não estabilizaram em {max_iter} iterações.")
