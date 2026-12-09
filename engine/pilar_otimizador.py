"""Otimizador dos pilares (fase PI5 — docs/21, regras RP1–RP13 e PQ17).

Junta os três motores no fluxo manual de hoje (Ftool → REV.09 → P-Calc → TAXA):

1. `esforcos_pcalc` — as 2 combinações que o projetista digita no P-Calc: N = −Fz máx e −Fz mín (REV.09, H7/H8), Mx topo e
   Mx base do pórtico (RP11: topo = o do pórtico), My = 10 % de Mx (RP2). Valores com 2 casas, como digitados
   (HALF_UP sobre 15 algarismos — `arred2`).
2. `otimizar_pilar` — RP8/RP9: dimensionamento automático do P-Calc (menor custo) na seção atual; não arma (nenhum Ø
   passa, As > As,máx = 4 %, erro de 2ª ordem/Nrd) → próxima seção do catálogo. **PQ17 (proposta, a confirmar)**: nunca
   reduz; candidatas = seções retangulares da BASES (nome = dimensões; nas duas orientações) com as duas dimensões ≥ as
   atuais, da menor área para a maior (empate: maior dimensão no plano do pórtico primeiro). A 1ª que arma vence.
3. `dimensionar_portico` — itera pórtico ↔ seções: seção que muda altera rigidez (momentos) e peso próprio (Fz) → refaz
   tudo até nenhuma seção mudar (as seções só crescem, então termina).

Convenções: seção (b, h) em m — h = dimensão no plano do pórtico (RP13) = hy do P-Calc (Mx); b = hx. Vinculação
biapoiada, l = altura do tramo (PC7). Configuração = a do `P1` (RP1).
"""
from __future__ import annotations

import os
import re
import sys
from dataclasses import dataclass, field, replace
from decimal import ROUND_HALF_UP, Decimal
from typing import List, Optional, Sequence, Tuple

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pcalc_engine as pe  # noqa: E402
import pilar_levantamento as pl  # noqa: E402
import portico as po  # noqa: E402

FRACAO_MY = 0.10        # RP2


def arred2(x: float) -> float:
    """2 casas, meio para longe do zero, sobre o valor com 15 algarismos (como digitado no P-Calc)."""
    return float(Decimal(format(x, ".15g")).quantize(Decimal("0.01"), rounding=ROUND_HALF_UP))


def config_cassol() -> pe.Config:
    """Configuração do projeto `P1` (RP1): fck 50 MPa; o resto = padrão do P-Calc (= P1)."""
    return pe.Config(fck=0.5)


# ----------------------------------------------------------------------------------------------------------------
# catálogo de seções (BASES!SEÇÃO_PILAR)
# ----------------------------------------------------------------------------------------------------------------
@dataclass(frozen=True)
class SecaoPilar:
    nome: str          # nome do catálogo (REV.09, B2)
    b: float           # m — fora do plano do pórtico (hx do P-Calc)
    h: float           # m — no plano do pórtico (hy do P-Calc)

    @property
    def area(self) -> float:
        return self.b * self.h


_RE_RET = re.compile(r"^(\d+)[xX](\d+)$")


def catalogo_retangular() -> List[SecaoPilar]:
    """Seções retangulares da BASES cujo nome bate com as dimensões (exclui H e equivalentes como "60x74"), nas duas
    orientações, sem repetição."""
    out: List[SecaoPilar] = []
    vistos = set()
    for nome, a, b, _vol in pl.BASES["SECAO_PILAR"]:
        if not isinstance(nome, str):
            continue
        m = _RE_RET.match(nome)
        if not m:
            continue
        da, db = int(m.group(1)), int(m.group(2))
        if abs(a * 100 - da) > 1e-9 or abs(b * 100 - db) > 1e-9:
            continue
        for bb, hh in ((da, db), (db, da)):
            if (bb, hh) in vistos:
                continue
            vistos.add((bb, hh))
            out.append(SecaoPilar(nome, bb / 100.0, hh / 100.0))
    return out


def candidatas(atual: SecaoPilar, catalogo: Optional[Sequence[SecaoPilar]] = None) -> List[SecaoPilar]:
    """PQ17: a atual primeiro; depois as do catálogo com b ≥ e h ≥ as atuais, por área (empate: maior h)."""
    cat = catalogo_retangular() if catalogo is None else list(catalogo)
    tol = 1e-9
    maiores = [s for s in cat if s.b >= atual.b - tol and s.h >= atual.h - tol
               and not (abs(s.b - atual.b) < tol and abs(s.h - atual.h) < tol)]
    maiores.sort(key=lambda s: (round(s.area, 9), -s.h))
    return [atual] + maiores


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
        return f is not None and f.secao != self.tentativas[0].secao


def dados_pcalc(secao: SecaoPilar, altura_tramo: float, esforcos, config: Optional[pe.Config] = None,
                barras=None) -> pe.Dados:
    cfg = config_cassol() if config is None else replace(config)
    sec = pe.secao_retangular(round(secao.b * 100, 9), round(secao.h * 100, 9), 1, round(altura_tramo * 100, 9))
    return pe.Dados(cfg, sec, barras or [], esforcos)


def avaliar_secao(secao: SecaoPilar, altura_tramo: float, esforcos, config: Optional[pe.Config] = None) -> ResultadoSecao:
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
    arma = v.resultados.fsMin >= 1.0 and not erros
    return ResultadoSecao(secao, arma, "" if arma else ("; ".join(erros) or "FS < 1"), esc[1], esc[2], esc[3],
                          len(barras), area, rho, pl.taxa_ca(rho), v.resultados.fsMin, esc[5], resumo)


def otimizar_pilar(nome: str, atual: SecaoPilar, altura_tramo: float, esforcos, config: Optional[pe.Config] = None,
                   catalogo: Optional[Sequence[SecaoPilar]] = None) -> ResultadoPilar:
    tent = []
    for s in candidatas(atual, catalogo):
        r = avaliar_secao(s, altura_tramo, esforcos, config)
        tent.append(r)
        if r.arma:
            break
    return ResultadoPilar(nome, esforcos, tent)


# ----------------------------------------------------------------------------------------------------------------
# pórtico inteiro
# ----------------------------------------------------------------------------------------------------------------
@dataclass
class PilarDoPortico:
    secao: SecaoPilar
    levantamento: pl.EntradaPilar          # aba do pilar na REV.09 (B2 = seção é trocada junto)


@dataclass
class ResultadoPortico:
    iteracoes: int
    secoes: List[SecaoPilar]
    pilares: List[ResultadoPilar]
    fz: List[Tuple[float, float]]          # (Fz máx, Fz mín) da última rodada
    portico: po.ResultadoCassol


def dimensionar_portico(entrada: po.EntradaPortico, pilares: List[PilarDoPortico], obra: pl.Obra,
                        config: Optional[pe.Config] = None, catalogo: Optional[Sequence[SecaoPilar]] = None,
                        max_iter: int = 10) -> ResultadoPortico:
    """Pórtico (momentos) + REV.09 (Fz) + P-Calc por pilar, até as seções pararem de mudar. `entrada.pilares[k]` e
    `pilares[k]` são o mesmo pilar; altura do tramo = `entrada.pilares[k].altura`."""
    secoes = [p.secao for p in pilares]
    for it in range(1, max_iter + 1):
        ent = replace(entrada, pilares=[replace(pp, b=s.b, h=s.h) for pp, s in zip(entrada.pilares, secoes)])
        rp = po.portico_cassol(ent)
        resultados, fz, novas = [], [], []
        for k, (pp, p) in enumerate(zip(ent.pilares, pilares)):
            lev = pl.calcular(replace(p.levantamento, secao=secoes[k].nome), obra)
            fz.append((lev["H7"], lev["H8"]))
            esf = esforcos_pcalc(lev["H7"], lev["H8"], rp.pior[k].M_topo, rp.pior[k].M_base)
            r = otimizar_pilar(pp.nome, secoes[k], pp.altura, esf, config, catalogo)
            resultados.append(r)
            novas.append(r.final.secao if r.final else secoes[k])
        if novas == secoes:
            return ResultadoPortico(it, secoes, resultados, fz, rp)
        secoes = novas
    raise RuntimeError(f"Pórtico: seções não estabilizaram em {max_iter} iterações.")
