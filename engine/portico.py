"""Pórtico plano (fase PI4a — docs/21): substitui o Ftool no fluxo dos pilares.

Duas camadas:
1. `resolver` — pórtico plano pelo método dos deslocamentos (barras de Euler-Bernoulli com rótulas nas extremidades por
   condensação estática, apoios por grau de liberdade, cargas nodais e distribuídas uniformes em direção global).
   Python puro (porte direto para C#).
2. `portico_cassol` — o modelo do fluxo manual (RP3/RP4/RP6): pilares engastados na base, topo ligado por vigas
   **rotuladas nas duas pontas**, vento 80 kgf/m² × faixa × 0,7 no 1º pilar e 0,4 no último, **nos dois sentidos**
   (vale o pior por pilar), cargas verticais e momentos de excentricidade no topo.

Unidades: o modelo roda em kN e m, como o Ftool do usuário (`referencias/PÓRTICO 0X.ftl`), e os resultados saem em tf e
tf·m com **g = 9,81** (o mesmo fator do .ftl: 80 kgf/m² × 9 m × 0,7 × 9,81/1000 = 4,94424 kN/m).
Altura do pilar = altura livre (o 1,20 m de engastamento da família não entra — RP4).

Convenção dos esforços de extremidade (eixo local x da barra de i para j; pilar: i = base, j = topo): N, V, M agindo NA
barra, M anti-horário positivo. Para o P-Calc: Mx base = M_i e Mx topo = M_j do pilar (momentos de extremidade, o mesmo
sentido de leitura do P-Calc — mesmo sinal nas duas pontas = curvatura dupla).
"""
from __future__ import annotations

import math
from dataclasses import dataclass, field
from typing import Dict, List, Optional, Sequence, Tuple

G = 9.81                # kN por tf (o do .ftl)
E_C50 = 3.7e7           # kN/m² — material "C50" do .ftl
A_VIGA_FTOOL = 0.01     # m² — seção "GENERICO" (1 × 0,01 m) das vigas rotuladas no .ftl
I_VIGA_FTOOL = 0.01 * 1.0 ** 3 / 12.0


# ----------------------------------------------------------------------------------------------------------------
# 1. solver genérico
# ----------------------------------------------------------------------------------------------------------------
@dataclass
class No:
    x: float
    y: float
    apoio: Tuple[bool, bool, bool] = (False, False, False)   # restringe (ux, uy, rz)


@dataclass
class Barra:
    i: int
    j: int
    E: float
    A: float
    I: float
    rotula_i: bool = False
    rotula_j: bool = False
    nome: str = ""


@dataclass
class CargaNo:
    no: int
    fx: float = 0.0
    fy: float = 0.0
    mz: float = 0.0


@dataclass
class CargaBarra:
    """Carga uniforme ao longo da barra, em direção GLOBAL, por metro de barra (kN/m)."""
    barra: int
    qx: float = 0.0
    qy: float = 0.0


@dataclass
class ResultadoPortico:
    deslocamentos: List[Tuple[float, float, float]]           # por nó (ux, uy, rz)
    reacoes: List[Tuple[float, float, float]]                 # por nó (só nos apoios ≠ 0)
    extremidades: List[Tuple[float, float, float, float, float, float]]  # por barra: Ni, Vi, Mi, Nj, Vj, Mj (local)


def _geom(nos, b):
    xi, yi = nos[b.i].x, nos[b.i].y
    xj, yj = nos[b.j].x, nos[b.j].y
    L = math.hypot(xj - xi, yj - yi)
    return L, (xj - xi) / L, (yj - yi) / L


def _k_local(b: Barra, L: float, q_loc: Tuple[float, float]):
    """Rigidez 6×6 e forças de engastamento perfeito (reações da barra engastada, agindo NA barra) em coordenadas locais,
    com as rótulas condensadas. q_loc = (qx', qy') por metro."""
    EA, EI = b.E * b.A, b.E * b.I
    k = [[0.0] * 6 for _ in range(6)]
    k[0][0] = k[3][3] = EA / L
    k[0][3] = k[3][0] = -EA / L
    c = EI / L ** 3
    kb = [[12 * c, 6 * L * c, -12 * c, 6 * L * c],
          [6 * L * c, 4 * L * L * c, -6 * L * c, 2 * L * L * c],
          [-12 * c, -6 * L * c, 12 * c, -6 * L * c],
          [6 * L * c, 2 * L * L * c, -6 * L * c, 4 * L * L * c]]
    idx = (1, 2, 4, 5)
    for a in range(4):
        for bb in range(4):
            k[idx[a]][idx[bb]] = kb[a][bb]
    qx, qy = q_loc
    fe = [-qx * L / 2, -qy * L / 2, -qy * L * L / 12, -qx * L / 2, -qy * L / 2, qy * L * L / 12]
    # condensação estática das rotações liberadas (rótula = momento nulo na extremidade)
    for r in ([2] if b.rotula_i else []) + ([5] if b.rotula_j else []):
        krr = k[r][r]
        if krr == 0.0:
            continue
        col = [k[a][r] for a in range(6)]
        lin = [k[r][m] for m in range(6)]
        fr = fe[r]
        for a in range(6):
            for m in range(6):
                k[a][m] -= col[a] * lin[m] / krr
            fe[a] -= col[a] * fr / krr
        for a in range(6):
            k[r][a] = 0.0
            k[a][r] = 0.0
        fe[r] = 0.0
    return k, fe


def _t(c, s):
    t = [[0.0] * 6 for _ in range(6)]
    for o in (0, 3):
        t[o][o], t[o][o + 1] = c, s
        t[o + 1][o], t[o + 1][o + 1] = -s, c
        t[o + 2][o + 2] = 1.0
    return t


def _mul(a, v):
    return [sum(a[r][m] * v[m] for m in range(len(v))) for r in range(len(a))]


def _mul_t(a, v):  # aᵀ·v
    return [sum(a[m][r] * v[m] for m in range(len(v))) for r in range(len(a[0]))]


def _resolver_sistema(K, F):
    """Eliminação de Gauss com pivotamento parcial."""
    n = len(F)
    A = [row[:] + [F[r]] for r, row in enumerate(K)]
    for col in range(n):
        piv = max(range(col, n), key=lambda r: abs(A[r][col]))
        if abs(A[piv][col]) < 1e-300:
            raise ValueError("Pórtico instável (matriz singular) — confira apoios e rótulas.")
        A[col], A[piv] = A[piv], A[col]
        p = A[col][col]
        for r in range(col + 1, n):
            f = A[r][col] / p
            if f != 0.0:
                Ar, Ac = A[r], A[col]
                for m in range(col, n + 1):
                    Ar[m] -= f * Ac[m]
    x = [0.0] * n
    for r in range(n - 1, -1, -1):
        s = A[r][n] - sum(A[r][m] * x[m] for m in range(r + 1, n))
        x[r] = s / A[r][r]
    return x


def resolver(nos: Sequence[No], barras: Sequence[Barra], cargas_nos: Sequence[CargaNo] = (),
             cargas_barras: Sequence[CargaBarra] = ()) -> ResultadoPortico:
    n = len(nos)
    ndof = 3 * n
    K = [[0.0] * ndof for _ in range(ndof)]
    F = [0.0] * ndof
    for c in cargas_nos:
        F[3 * c.no] += c.fx
        F[3 * c.no + 1] += c.fy
        F[3 * c.no + 2] += c.mz
    q_barra: Dict[int, List[float]] = {}
    for c in cargas_barras:
        q = q_barra.setdefault(c.barra, [0.0, 0.0])
        q[0] += c.qx
        q[1] += c.qy
    dados = []
    for ib, b in enumerate(barras):
        L, c, s = _geom(nos, b)
        qg = q_barra.get(ib, [0.0, 0.0])
        q_loc = (c * qg[0] + s * qg[1], -s * qg[0] + c * qg[1])
        k, fe = _k_local(b, L, q_loc)
        t = _t(c, s)
        kt = [[sum(k[a][m] * t[m][bb] for m in range(6)) for bb in range(6)] for a in range(6)]     # k·T
        kg = [[sum(t[m][a] * kt[m][bb] for m in range(6)) for bb in range(6)] for a in range(6)]    # Tᵀ·(k·T)
        feg = _mul_t(t, fe)
        d = [3 * b.i, 3 * b.i + 1, 3 * b.i + 2, 3 * b.j, 3 * b.j + 1, 3 * b.j + 2]
        for a in range(6):
            F[d[a]] -= feg[a]           # cargas equivalentes nos nós = − reações de engastamento
            for bb in range(6):
                K[d[a]][d[bb]] += kg[a][bb]
        dados.append((d, k, t, fe))
    # graus de liberdade sem rigidez (rotação de nó só com barras rotuladas) → travados
    livres = []
    for g in range(ndof):
        no, comp = divmod(g, 3)
        if nos[no].apoio[comp]:
            continue
        if all(K[g][m] == 0.0 for m in range(ndof)) and F[g] == 0.0:
            continue
        livres.append(g)
    Kl = [[K[a][b] for b in livres] for a in livres]
    Fl = [F[a] for a in livres]
    ul = _resolver_sistema(Kl, Fl)
    U = [0.0] * ndof
    for g, v in zip(livres, ul):
        U[g] = v
    ext = []
    R = [0.0] * ndof
    for d, k, t, fe in dados:
        ul_b = _mul(t, [U[g] for g in d])
        f = [a + b for a, b in zip(_mul(k, ul_b), fe)]
        ext.append(tuple(f))
        fg = _mul_t(t, f)
        for a in range(6):
            R[d[a]] += fg[a]
    for c in cargas_nos:
        R[3 * c.no] -= c.fx
        R[3 * c.no + 1] -= c.fy
        R[3 * c.no + 2] -= c.mz
    reacoes = [tuple(R[3 * i + m] if nos[i].apoio[m] else 0.0 for m in range(3)) for i in range(n)]
    desl = [tuple(U[3 * i + m] for m in range(3)) for i in range(n)]
    return ResultadoPortico(desl, reacoes, ext)


# ----------------------------------------------------------------------------------------------------------------
# 2. pórtico Cassol (fluxo do Ftool)
# ----------------------------------------------------------------------------------------------------------------
@dataclass
class PilarPortico:
    nome: str
    x: float                      # m (posição no corte)
    altura: float                 # m — altura LIVRE (tramo)
    b: float                      # m — dimensão fora do plano do pórtico
    h: float                      # m — dimensão no plano do pórtico (flexão do pórtico)
    y_base: float = 0.0
    carga_topo: float = 0.0       # tf, vertical para baixo (reações das vigas, cobertura…)
    momento_topo: float = 0.0     # tf·m, excentricidade das vigas do plano (RP6), anti-horário +
    faixa_vento: Optional[float] = None   # m — faixa própria do pilar (RP3, 2026-12-10); None = a do pórtico


@dataclass
class EntradaPortico:
    pilares: List[PilarPortico]
    faixa_vento: float = 9.0              # m — LMAX (maior distância entre pórticos)
    pressao_vento: float = 80.0           # kgf/m²
    coef_barlavento: float = 0.7          # 1º pilar no sentido do vento
    coef_sotavento: float = 0.4           # último pilar
    E: float = E_C50                      # kN/m²
    a_viga: float = A_VIGA_FTOOL          # m² — vigas rotuladas (biela): seção do .ftl
    i_viga: float = I_VIGA_FTOOL
    vento_inicio: bool = True             # 1º pilar (menor x) é de fachada (recebe vento) — RP3, 2026-12-10
    vento_fim: bool = True                # último pilar é de fachada


@dataclass
class EsforcosPilar:
    nome: str
    caso: str                     # "vento →" / "vento ←"
    N: float                      # tf (compressão +)
    M_base: float                 # tf·m — momento de extremidade na base (P-Calc: Mx base)
    M_topo: float                 # tf·m — momento de extremidade no topo (P-Calc: Mx topo)
    V_base: float                 # tf


@dataclass
class ResultadoCassol:
    casos: Dict[str, List[EsforcosPilar]]          # por caso, um por pilar
    pior: List[EsforcosPilar]                      # por pilar, o caso de maior |M base| (RP3)
    q_vento: Tuple[float, float]                   # kN/m (barlavento, sotavento)


def _modelo(e: EntradaPortico, sentido: int):
    """sentido +1: vento da esquerda para a direita (0,7 no 1º pilar, 0,4 no último); −1: o contrário. Só recebe vento o
    pilar de fachada (`vento_inicio`/`vento_fim`), com a sua faixa (`faixa_vento` do pilar, senão a do pórtico)."""
    nos: List[No] = []
    barras: List[Barra] = []
    cn: List[CargaNo] = []
    cb: List[CargaBarra] = []

    def q_base(k):                                                  # kN/m (80 kgf/m² × 9,81/1000 × faixa)
        f = e.pilares[k].faixa_vento
        return e.pressao_vento * G / 1000.0 * (e.faixa_vento if f is None else f)

    q_base_portico = e.pressao_vento * G / 1000.0 * e.faixa_vento
    q_bar = q_base_portico * e.coef_barlavento
    q_sot = q_base_portico * e.coef_sotavento
    ordem = sorted(range(len(e.pilares)), key=lambda k: e.pilares[k].x)
    for k, p in enumerate(e.pilares):
        nos.append(No(p.x, p.y_base, (True, True, True)))
        nos.append(No(p.x, p.y_base + p.altura))
        barras.append(Barra(2 * k, 2 * k + 1, e.E, p.b * p.h, p.b * p.h ** 3 / 12.0, nome=p.nome))
        if p.carga_topo:
            cn.append(CargaNo(2 * k + 1, fy=-p.carga_topo * G))
        if p.momento_topo:
            cn.append(CargaNo(2 * k + 1, mz=p.momento_topo * G))
    for a, b in zip(ordem, ordem[1:]):
        barras.append(Barra(2 * a + 1, 2 * b + 1, e.E, e.a_viga, e.i_viga, True, True, nome="viga"))
    if len(ordem) >= 1:
        if sentido > 0:
            (primeiro, exp_p), (ultimo, exp_u) = (ordem[0], e.vento_inicio), (ordem[-1], e.vento_fim)
        else:
            (primeiro, exp_p), (ultimo, exp_u) = (ordem[-1], e.vento_fim), (ordem[0], e.vento_inicio)
        if exp_p:
            cb.append(CargaBarra(primeiro, qx=sentido * (q_base(primeiro) * e.coef_barlavento)))
        if ultimo != primeiro and exp_u:
            cb.append(CargaBarra(ultimo, qx=sentido * (q_base(ultimo) * e.coef_sotavento)))
    return nos, barras, cn, cb, (q_bar, q_sot)


def portico_cassol(e: EntradaPortico) -> ResultadoCassol:
    casos: Dict[str, List[EsforcosPilar]] = {}
    q = (0.0, 0.0)
    for sentido, nome_caso in ((+1, "vento →"), (-1, "vento ←")):
        nos, barras, cn, cb, q = _modelo(e, sentido)
        r = resolver(nos, barras, cn, cb)
        lista = []
        for k, p in enumerate(e.pilares):
            Ni, Vi, Mi, Nj, Vj, Mj = r.extremidades[k]
            lista.append(EsforcosPilar(p.nome, nome_caso, N=Ni / G, M_base=Mi / G, M_topo=Mj / G, V_base=Vi / G))
        casos[nome_caso] = lista
    pior = []
    for k in range(len(e.pilares)):
        a, b = casos["vento →"][k], casos["vento ←"][k]
        pior.append(b if abs(b.M_base) > abs(a.M_base) * (1 + 1e-9) else a)   # empate → 1º sentido
    return ResultadoCassol(casos, pior, q)


def portico_0x() -> EntradaPortico:
    """O `referencias/PÓRTICO 0X.ftl` do usuário: 3 pilares R-50x50 (C50) de 15,18 m em x = 0 / 24,46 / 48,92,
    vigas GENERICO rotuladas, vento 80 kgf/m² × 9 m × 0,7 / 0,4."""
    return EntradaPortico(pilares=[PilarPortico(f"P{k + 1}", x, 15.18, 0.5, 0.5) for k, x in
                                   enumerate((0.0, 24.46, 48.92))])
