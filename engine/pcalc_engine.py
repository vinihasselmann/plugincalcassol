"""Réplica do P-Calc 1.4 (pilares — fase PI2b, docs/21 e docs/02-pcalc.md).

Espelha, classe por classe e na MESMA ordem de operações, o cálculo do programa (código descompilado só local em
ferramentas/pcalc-local/). Verdade = tests/golden/pcalc_casos.json (gerado pelo próprio P-Calc via
ferramentas/pcalc/oraculo.js). Nada aqui é "corrigido": observações PC1–PC8 em docs/02-pcalc.md §11.

Unidades do programa: tf, cm, tf/cm², tf·m; N de compressão negativo; deformações em ‰.
Esforços por combinação: [N, Mx topo, My topo, Mx base, My base] (característicos).

Só a seção **Retangular** (pilares Cassol). Aritmética Java: divisão por zero dá ±Infinity/NaN (jdiv), sqrt de
negativo dá NaN (jsqrt) — o programa depende disso em testes de convergência.
"""
from __future__ import annotations

import math
from dataclasses import dataclass, field
from decimal import ROUND_HALF_UP, Decimal
from typing import List, Optional

PI = math.pi
INF = math.inf
NAN = math.nan


# ----------------------------------------------------------------------------------------------------------------
# aritmética no estilo Java
# ----------------------------------------------------------------------------------------------------------------
def jdiv(a: float, b: float) -> float:
    if b == 0.0:
        if a == 0.0 or a != a:
            return NAN
        return math.copysign(INF, a) * math.copysign(1.0, b)
    return a / b


def jsqrt(x: float) -> float:
    if x != x or x < 0.0:
        return NAN
    return math.sqrt(x)


def jpow(x: float, y: float) -> float:
    try:
        return math.pow(x, y)
    except (ValueError, OverflowError):
        return NAN


def jatan(x: float) -> float:
    return math.atan(x) if x == x else NAN


def jround(x: float) -> int:
    """Math.round(double) do Java 8."""
    if x == 0.49999999999999994:
        return 0
    return int(math.floor(x + 0.5))


def jmax(a: float, b: float) -> float:
    if a != a:
        return a
    return a if a >= b else b


def jmin(a: float, b: float) -> float:
    if a != a:
        return a
    return a if a <= b else b


def formatar(valor: float, n_casas: int) -> str:
    """DadosUnidades.formatar: String.format("%.nf") (HALF_UP) sem zeros finais."""
    q = Decimal(1).scaleb(-n_casas)
    s = str(Decimal(valor).quantize(q, rounding=ROUND_HALF_UP))
    if "." in s:
        inteira, frac = s.split(".")
        frac = frac.rstrip("0")
        s = inteira + ("." + frac if frac else "")
    return "0" if s == "-0" else s


# ----------------------------------------------------------------------------------------------------------------
# dados de entrada (DadosConfig, DadosSecao, armação, esforços)
# ----------------------------------------------------------------------------------------------------------------
@dataclass
class Config:
    tipoCurvaC: int = 0
    fck: float = 0.2
    fyk: float = 5.0
    modEs: float = 2100.0
    gamaF: float = 1.4
    gamaF3: float = 1.1
    gamaC: float = 1.4
    gamaS: float = 1.15
    coefF: float = 1.0
    taxaAs: List[float] = field(default_factory=lambda: [0.004, 0.04])
    tolIt: int = 1000
    tolSomaN: float = 0.001
    tolVarLn: float = 0.001
    nSecao: int = 400
    considerarFluencia: int = 2
    nGraficoMr: int = 100
    nGraficoMomCruv: int = 30
    limMb: bool = True
    limMomentoMin: bool = True
    calcular2ord: int = 1
    metodoSegOrd: int = 1
    cAA: int = 1
    cobrimento: float = 2.5
    controleCob: bool = False
    fiDim: List[bool] = field(default_factory=lambda: [True, True, True, True, True, False, False])
    espMin: float = 3.0
    fiEst: float = 0.5
    limFiEst: bool = True
    custoAs: float = 4.0
    custoArm: float = 1.0


@dataclass
class Secao:
    tipoVinculacao: int = 1        # 0 única seção · 1 biapoiado · 2 balanço
    tipoSecao: str = "Retangular"
    hx: float = 0.0
    hy: float = 0.0
    xm: float = 0.0
    ym: float = 0.0
    ix: float = 0.0
    iy: float = 0.0
    l: float = 0.0
    areaAc: float = 0.0
    lambdaMax: int = 0
    lambdaX: int = 0
    lambdaY: int = 0


def secao_retangular(hx: float, hy: float, vinculacao: int, l: float) -> Secao:
    """Mesma conta da tela "Geometria" (JFrameSecao)."""
    hx, hy = float(hx), float(hy)
    area = hx * hy
    iy = hy * hx * hx * hx / 12.0
    ix = hx * hy * hy * hy / 12.0
    l_ = 0.0
    lfl = 0.0
    if vinculacao != 0:
        lfl = l_ = float(l)
        if vinculacao == 2:
            lfl = 2.0 * l_
    lx = jround(lfl / math.sqrt(ix / area))
    ly = jround(lfl / math.sqrt(iy / area))
    return Secao(vinculacao, "Retangular", hx, hy, hx / 2.0, hy / 2.0, ix, iy, l_, area, max(lx, ly), lx, ly)


def armacao_tela(secao: Secao, nx: int, ny: int, dL: float, fi: float) -> List[List[float]]:
    """Tela "Armação" (JFrameArmacao1.atualizaSecao), retangular: lista [x, y, As, Ø] na ordem do programa."""
    hx, hy = secao.hx, secao.hy
    asfi = PI * jpow(fi, 2.0) / 4.0
    b = []
    for i in range(nx):
        b.append([dL + (hx - 2.0 * dL) / (nx - 1) * i, dL, asfi, fi])
    for i in range(1, ny - 1):
        b.append([dL, dL + (hy - 2.0 * dL) / (ny - 1) * i, asfi, fi])
        b.append([hx - dL, dL + (hy - 2.0 * dL) / (ny - 1) * i, asfi, fi])
    for i in range(nx):
        b.append([dL + (hx - 2.0 * dL) / (nx - 1) * i, hy - dL, asfi, fi])
    return b


class Erros:
    """DadosErros: iniciarErros insere nulos no início — equivale a listas novas para os índices lidos (PC8)."""

    def __init__(self):
        self.nrd: List[Optional[str]] = []
        self.ord2: List[Optional[str]] = []
        self.ord2_mmin: List[Optional[str]] = []

    def iniciar(self, n):
        self.nrd = [None] * n + self.nrd
        self.ord2 = [None] * n + self.ord2
        self.ord2_mmin = [None] * n + self.ord2_mmin

    def set_2ord(self, comb, s):
        if self.ord2[comb] is None:
            self.ord2[comb] = s

    def set_2ord_mmin(self, comb, s):
        if self.ord2_mmin[comb] is None:
            self.ord2_mmin[comb] = s


class Resultados:
    def __init__(self):
        self.secaoC: list = []
        self.secaoS: list = []
        self.curvasMr: list = []
        self.curvasNrdMrdx: list = []
        self.curvasNrdMrdy: list = []
        self.momCurv: list = []
        self.eiSecX1: list = []
        self.eiSecX2: list = []
        self.eiSecY1: list = []
        self.eiSecY2: list = []
        self.esforcos: list = [None] * 7
        self.momentoMin: list = []
        self.combFsMin = 0
        self.fsMin = 0.0
        self.resultadoAs = None
        self.iCustoMin = -1

    def get_eisec(self, comb, md, eixo):
        ei = 1.0
        if eixo == "x":
            if md > 0.0:
                ei = self.eiSecX1[comb][0] * 1000.0
            if md < 0.0:
                ei = self.eiSecX2[comb][0] * 1000.0
        if eixo == "y":
            if md > 0.0:
                ei = self.eiSecY1[comb][0] * 1000.0
            if md < 0.0:
                ei = self.eiSecY2[comb][0] * 1000.0
        return ei


class Dados:
    def __init__(self, config: Config, secao: Secao, barras, esforcos):
        self.config = config
        self.secao = secao
        self.barras = [list(map(float, b)) for b in barras]
        self.esforcos = [list(map(float, e)) for e in esforcos]
        self.resultados = Resultados()
        self.erros = Erros()

    def limpa_resultados(self):
        self.resultados = Resultados()
        self.erros = Erros()


def _parametros_concreto(fck):
    if fck <= 0.5:
        return 2.0, 2.0, 3.5
    n = 1.4 + 23.4 * jpow(0.9 - fck, 4.0)
    ec2 = min(2.0 + 0.085 * jpow(100.0 * fck - 50.0, 0.53), 2.6)
    ecu = 2.6 + 35.0 * jpow(0.9 - fck, 4.0)
    return n, ec2, ecu


def _rotaciona(coords, teta):
    c, s = math.cos(teta), math.sin(teta)
    return [(c * p[0] + s * p[1], -s * p[0] + c * p[1]) for p in coords]


# ----------------------------------------------------------------------------------------------------------------
# DiscretizaSecao
# ----------------------------------------------------------------------------------------------------------------
def discretiza_secao(d: Dados):
    s = d.secao
    if s.tipoSecao != "Retangular":
        raise NotImplementedError("Só seção Retangular (pilares Cassol).")
    n_secao = d.config.nSecao
    xm, ym, hx, hy = s.xm, s.ym, s.hx, s.hy
    nhx = max(10, int(math.sqrt(hx * n_secao / hy)))
    nhy = max(10, n_secao // nhx)
    c = []
    for iy in range(nhy):
        for ix in range(nhx):
            c.append([(0.5 + ix) * hx / nhx - xm, (0.5 + iy) * hy / nhy - ym, hx * hy / nhx / nhy, hx / nhx,
                      hy / nhy])
    c.append([-xm, -ym, 0.0, 0.0, 0.0])
    c.append([hx - xm, -ym, 0.0, 0.0, 0.0])
    c.append([hx - xm, hy - ym, 0.0, 0.0, 0.0])
    c.append([-xm, hy - ym, 0.0, 0.0, 0.0])
    d.resultados.secaoC = c
    d.resultados.secaoS = [[b[0] - xm, b[1] - ym, b[2]] for b in d.barras]


# ----------------------------------------------------------------------------------------------------------------
# CurvaMr — diagrama de interação Mx × My por combinação (solver com estado entre chamadas: PC6)
# ----------------------------------------------------------------------------------------------------------------
class CurvaMr:
    def __init__(self, d: Dados):
        self.d = d
        cfg = d.config
        self.n, self.ec2, self.ecu = _parametros_concreto(cfg.fck)
        self.fyd = cfg.fyk / cfg.gamaS
        self.fcd = cfg.fck / cfg.gamaC
        self.moduloS = cfg.modEs
        self.secaoC = d.resultados.secaoC
        self.secaoS = d.resultados.secaoS
        self.tipoCurvaC = cfg.tipoCurvaC
        self.xAnterior = 0.0
        self.limXMax = 0.0
        self.limXMin = 0.0
        self.ey = self.fyd / self.moduloS * 1000.0

        n_graf = cfg.nGraficoMr + 1
        gama_f = cfg.gamaF
        nrd_min = 0.0
        nrd_max = 0.0
        for p in self.secaoC:
            nrd_min += self.fc(-self.ec2) * p[2]
        for p in self.secaoS:
            nrd_min += self.fs(-self.ec2) * p[2]
            nrd_max += self.fs(10.0) * p[2]
        self.nrd_min, self.nrd_max = nrd_min, nrd_max
        curvas = []
        for i, e in enumerate(d.esforcos):
            cur = [[0.0] * n_graf for _ in range(5)]
            nd = e[0] * gama_f
            for j in range(n_graf):
                teta = (j * 2) * PI / (n_graf - 1)
                cur[0][j] = nd
                cur[1][j] = teta
                if nrd_min <= nd and nd <= nrd_max:
                    mr = self.calcula_mr(nd, teta)
                    cur[2][j] = mr[0]
                    cur[3][j] = mr[1]
                    continue
                nrd = abs(nrd_min) if nd < 0.0 else abs(nrd_max)
                un = _un_forca()
                d.erros.nrd[i] = ("A seção não resiste ao esforço normal solicitante (Nrd= " + un(nrd) +
                                  " < Nsd= " + un(abs(nd)) + ").")
                cur[2][j] = 0.0
                cur[3][j] = 0.0
            curvas.append(cur)
        d.resultados.curvasMr = curvas

        # curvas Nrd × Mrd (gráficos FCN)
        cx, cy = [], []
        me = self.mom_ext(-self.ec2)
        cx.append([me[1], nrd_min])
        cy.append([me[0], nrd_min])
        meio = n_graf // 2
        for i in range(1, meio):
            ndi = i * (nrd_max - nrd_min) / meio + nrd_min
            cx.append([self.calcula_mr(ndi, 0.0)[1], ndi])
            cy.append([self.calcula_mr(ndi, 1.5707963267948966)[0], ndi])
        me = self.mom_ext(10.0)
        cx.append([me[1], nrd_max])
        cy.append([me[0], nrd_max])
        for i in range(1, meio):
            ndi = (-i) * (nrd_max - nrd_min) / meio + nrd_max
            cx.append([self.calcula_mr(ndi, PI)[1], ndi])
            cy.append([self.calcula_mr(ndi, 4.71238898038469)[0], ndi])
        cx.append(cx[0])
        cy.append(cy[0])
        d.resultados.curvasNrdMrdx = cx
        d.resultados.curvasNrdMrdy = cy

    def fc(self, ec):
        f = 0.0
        if self.tipoCurvaC == 0:
            if -self.ec2 < ec and ec < 0.0:
                f = -0.85 * self.fcd * (1.0 - jpow(1.0 + ec / self.ec2, self.n))
            if -self.ecu * 1.0001 <= ec and ec <= -self.ec2:
                f = -0.85 * self.fcd
        return f

    def fs(self, es):
        f = 0.0
        a = abs(es)
        if a < self.ey:
            f = es * self.fyd / self.ey - self.fc(es)
        if self.ey <= a and a <= 10.1:
            f = self.fyd * es / a - self.fc(es)
        return f

    def func_x(self, x_ln, dd, yc_min, yc_max, yc_rot, ys_rot, nd):
        fi = 0.0
        ecg = 0.0
        ecu, ec2 = self.ecu, self.ec2
        r = jdiv(x_ln, dd)
        if r < ecu / (ecu + 10.0):
            ec = jdiv(-10.0 * x_ln, dd - x_ln)
            fi = jdiv(-ec, x_ln)
            ecg = ec - fi * yc_min
        if ecu / (ecu + 10.0) <= r and jdiv(x_ln, yc_max - yc_min) <= 1.0:
            ec = -ecu
            fi = jdiv(-ec, x_ln)
            ecg = ec - fi * yc_min
        if 1.0 < jdiv(x_ln, yc_max - yc_min):
            ec = jdiv(-ec2 * x_ln, x_ln - (yc_max - yc_min) * (ecu - ec2) / ecu)
            fi = jdiv(-ec, x_ln)
            ecg = ec - fi * yc_min
        soma = 0.0
        fc, fs = self.fc, self.fs
        for p, y in zip(self.secaoC, yc_rot):
            soma += fc(ecg + y * fi) * p[2]
        for p, y in zip(self.secaoS, ys_rot):
            soma += fs(ecg + y * fi) * p[2]
        soma -= nd
        return soma, fi, ecg

    def calcula_mr(self, nd, teta):
        c_rot = _rotaciona(self.secaoC, teta)
        s_rot = _rotaciona(self.secaoS, teta)
        yc = [p[1] for p in c_rot]
        ys = [p[1] for p in s_rot]
        yc_min, yc_max, ys_max = 1.0e11, -1.0e11, -1.0e11
        for y in yc:
            yc_min = jmin(y, yc_min)
            yc_max = jmax(y, yc_max)
        for y in ys:
            ys_max = jmax(y, ys_max)
        dd = ys_max - yc_min
        if teta == 0.0:
            x0, xu = -dd, 2.0 * dd
        else:
            x0, xu = self.limXMin, self.limXMax
        erro_x = self.d.config.tolVarLn
        erro_nd = self.d.config.tolSomaN
        n_cont = self.d.config.tolIt
        f0 = fu = 0.0
        while True:
            f0 = self.func_x(x0, dd, yc_min, yc_max, yc, ys, nd)[0]
            if f0 > 0.0:
                break
            xu, fu = x0, f0
            x0 -= x0 * 10.0
        while True:
            fu = self.func_x(xu, dd, yc_min, yc_max, yc, ys, nd)[0]
            if fu < 0.0:
                break
            x0, f0 = xu, fu
            xu += xu * 10.0
        self.limXMin, self.limXMax = x0, xu
        cont = 0
        fi = ecg = 0.0
        while True:
            if cont == 0 and teta != 0.0:
                x_ln = self.xAnterior
            else:
                x_ln = jdiv(x0 * fu - xu * f0, fu - f0)
            soma, rfi, recg = self.func_x(x_ln, dd, yc_min, yc_max, yc, ys, nd)
            if soma < 0.0:
                xu, fu = x_ln, soma
            else:
                x0, f0 = x_ln, soma
            parar = False
            if abs(jdiv(x_ln - self.xAnterior, jmax(x_ln, self.xAnterior))) < erro_x and abs(soma) < erro_nd:
                parar = True
                fi, ecg = rfi, recg
            if cont >= n_cont:
                parar = True
                fi, ecg = rfi, recg
            cont += 1
            self.xAnterior = x_ln
            if parar:
                break
        mrx = mry = 0.0
        fc, fs = self.fc, self.fs
        for p, y in zip(self.secaoC, yc):
            f = fc(ecg + y * fi)
            mrx += f * p[2] * p[1] / 100.0
            mry += f * p[2] * p[0] / 100.0
        for p, y in zip(self.secaoS, ys):
            f = fs(ecg + y * fi)
            mrx += f * p[2] * p[1] / 100.0
            mry += f * p[2] * p[0] / 100.0
        return [-mry, mrx]

    def mom_ext(self, e):
        mrx = mry = 0.0
        for p in self.secaoC:
            mrx += self.fc(e) * p[2] * p[1] / 100.0
            mry += self.fc(e) * p[2] * p[0] / 100.0
        for p in self.secaoS:
            mrx += self.fs(e) * p[2] * p[1] / 100.0
            mry += self.fs(e) * p[2] * p[0] / 100.0
        return [-mry, mrx]


def _un_forca():
    # unidades padrão do programa: força em kN com 1 casa (indexUnidades[1] = {1, 1}; tf × 10)
    return lambda v: formatar(v * 10.0, 1) + "kN"


# ----------------------------------------------------------------------------------------------------------------
# CurvaMrRotEixos (momento × curvatura numa direção) e ELS (oblíqua) — mesma física, diagrama com betaC
# ----------------------------------------------------------------------------------------------------------------
class _SecaoRot:
    """Partes comuns de CurvaMrRotEixos e ELS (fc/fs com betaC; calculaMrd por bisseção; calculaEcMin)."""

    def _materiais(self, d: Dados, beta_c, fluencia: bool):
        cfg = d.config
        self.d = d
        self.n, self.ec2, self.ecu = _parametros_concreto(cfg.fck)
        self.betaC = beta_c
        self.fyd = cfg.fyk / cfg.gamaS
        self.fcd = cfg.fck / cfg.gamaC
        self.moduloS = cfg.modEs
        self.ey = self.fyd / self.moduloS * 1000.0
        if fluencia and (cfg.considerarFluencia == 1 or (cfg.considerarFluencia == 2 and d.secao.lambdaMax > 90)):
            self.ec2 *= 1.0 + cfg.coefF
            self.ecu *= 1.0 + cfg.coefF
        self.secaoC = d.resultados.secaoC
        self.secaoS = d.resultados.secaoS

    def _sec_rot(self, teta):
        self.c_rot = _rotaciona(self.secaoC, teta)
        self.s_rot = _rotaciona(self.secaoS, teta)
        self.yc = [p[1] for p in self.c_rot]
        self.ys = [p[1] for p in self.s_rot]
        self.yCMin, self.yCMax, self.yAsMax = 1.0e11, -1.0e11, -1.0e11
        for y in self.yc:
            self.yCMin = jmin(y, self.yCMin)
            self.yCMax = jmax(y, self.yCMax)
        for y in self.ys:
            self.yAsMax = jmax(y, self.yAsMax)
        self.dd = self.yAsMax - self.yCMin

    def fc(self, ec):
        f = 0.0
        if -self.ec2 < ec and ec < 0.0:
            f = -self.betaC * self.fcd * (1.0 - jpow(1.0 + ec / self.ec2, self.n))
        if ec <= -self.ec2:
            f = -self.betaC * self.fcd
        return f

    def fs(self, es):
        f = 0.0
        a = abs(es)
        if a < self.ey:
            f = es * self.fyd / self.ey - self.fc(es)
        if self.ey <= a:
            f = self.fyd * es / a - self.fc(es)
        return f

    def func_x(self, x_ln, ec, es, e37):
        fi = 0.0
        ecg = 0.0
        if ec != 0.0:
            fi = jdiv(-ec, x_ln)
            ecg = ec - fi * self.yCMin
        if es != 0.0:
            ec = jdiv(-es * x_ln, self.dd - x_ln)
            fi = jdiv(-ec, x_ln)
            ecg = ec - fi * self.yCMin
        if e37 != 0.0:
            ec = jdiv(e37 * x_ln, x_ln - (self.yCMax - self.yCMin) * (self.ecu - self.ec2) / self.ecu)
            fi = jdiv(-ec, x_ln)
            ecg = ec - fi * self.yCMin
        soma = 0.0
        fc, fs = self.fc, self.fs
        for p, y in zip(self.secaoC, self.yc):
            soma += fc(ecg + y * fi) * p[2]
        for p, y in zip(self.secaoS, self.ys):
            soma += fs(ecg + y * fi) * p[2]
        soma -= self.nd
        return soma, fi, ecg

    def _bissecao(self, ec, es, e37):
        x_min = -self.dd
        x_max = 2.0 * self.dd
        erro_x = self.d.config.tolVarLn
        erro_nd = self.d.config.tolSomaN
        n_cont = self.d.config.tolIt
        cont = 0
        x_ant = 0.0
        ecg = fi = 0.0
        while True:
            x_ln = (x_min + x_max) / 2.0
            soma, fi, ecg = self.func_x(x_ln, ec, es, e37)
            if soma < 0.0:
                if x_ln > 0.0:
                    x_max = x_ln
                elif es == 0.0:
                    x_min = x_ln
                else:
                    x_max = x_ln
                    x_min = 2.0 * x_min
            elif x_ln > 0.0:
                x_min = x_ln
                if jdiv(x_ln, self.dd) >= 1.0:
                    x_max = 2.0 * x_max
            elif es == 0.0:
                x_max = x_ln
                x_min = 2.0 * x_min
            else:
                x_min = x_ln
            parar = abs(jdiv(x_ln - x_ant, jmax(x_ln, x_ant))) < erro_x or abs(soma) < erro_nd
            if cont >= n_cont:
                parar = True
            cont += 1
            x_ant = x_ln
            if parar:
                return fi, ecg

    def calcula_ec_min(self, nd):
        ec_min = -self.ecu
        ec_max = 10.0
        erro_nd = self.d.config.tolSomaN
        n_cont = self.d.config.tolIt
        cont = 0
        eci = 0.0
        if nd != 0.0:
            while True:
                soma = 0.0
                eci = (ec_min + ec_max) / 2.0
                for p in self.secaoC:
                    soma += self.fc(eci) * p[2]
                for p in self.secaoS:
                    soma += self.fs(eci) * p[2]
                soma -= nd
                if soma < 0.0:
                    ec_min = eci
                else:
                    ec_max = eci
                parar = abs(soma) < erro_nd
                if cont >= n_cont:
                    parar = True
                cont += 1
                if parar:
                    break
        return eci


class CurvaMrRotEixos(_SecaoRot):
    def curva(self, d: Dados, nd, teta, gama_f3, beta_c):
        self.nd = nd / gama_f3
        self._materiais(d, beta_c, fluencia=True)
        self._sec_rot(teta)
        m_rot = []
        nd_lim = self._nd_lim()
        if nd_lim[0] <= nd and nd <= nd_lim[1]:
            ec_min = self.calcula_ec_min(nd)
            n_ec = 1.0
            n_ec_max = d.config.nGraficoMomCruv
            # (o programa calcula aqui mRot0/ecMax e não usa — sem efeito, omitido)
            m_i = [self._m0(ec_min), ec_min, 0.0, ec_min, ec_min, ec_min]
            m_rot.append(m_i)
            while m_i[3] > -self.ecu and m_i[4] < 10.0 and m_i[5] > -self.ec2 and n_ec <= n_ec_max:
                m_i = self._mrd(ec_min + (-self.ecu - ec_min) * n_ec / n_ec_max, 0.0, 0.0)
                if m_i[4] > 10.0:
                    m_i = self._mrd(0.0, 10.0, 0.0)
                if m_i[5] < -self.ec2:
                    m_i = self._mrd(0.0, 0.0, -self.ec2)
                if m_i[3] >= -self.ecu and m_i[4] <= 10.0 and m_i[5] >= -self.ec2:
                    m_rot.append(m_i)
                n_ec += 1.0
        return m_rot

    def calcula_mu(self, d: Dados, nd, teta):
        self.nd = nd
        self._materiais(d, 0.85, fluencia=False)
        self._sec_rot(teta)
        m = self._mrd(-self.ecu, 0.0, 0.0)
        if m[4] > 10.0:
            m = self._mrd(0.0, 10.0, 0.0)
        if m[5] < -self.ec2:
            m = self._mrd(0.0, 0.0, -self.ec2)
        return m[0]

    def _mrd(self, ec, es, e37):
        fi, ecg = self._bissecao(ec, es, e37)
        m0 = 0.0
        for p, y in zip(self.secaoC, self.yc):
            m0 = m0 + self.fc(ecg + y * fi) * p[2] * y / 100.0
        for p, y in zip(self.secaoS, self.ys):
            m0 = m0 + self.fs(ecg + y * fi) * p[2] * y / 100.0
        return [m0, ecg, fi * 100.0, ecg + self.yCMin * fi, ecg + self.yAsMax * fi,
                ecg + (self.yCMin + (self.yCMax - self.yCMin) * (self.ecu - self.ec2) / self.ecu) * fi]

    def _nd_lim(self):
        nd_max = nd_min = 0.0
        for p in self.secaoC:
            nd_min += self.fc(-self.ec2) * p[2]
        for p in self.secaoS:
            nd_min += self.fs(-self.ec2) * p[2]
            nd_max += self.fs(10.0) * p[2]
        return nd_min, nd_max

    def _m0(self, e):
        m0 = 0.0
        for p, y in zip(self.secaoC, self.yc):
            m0 += self.fc(e) * p[2] * y / 100.0
        for p, y in zip(self.secaoS, self.ys):
            m0 += self.fs(e) * p[2] * y / 100.0
        return m0


class ELS(_SecaoRot):
    """Rigidez secante para (Nd, Mx, My) — usada no método 5."""

    def calcula(self, d: Dados, nsd, m_ext_x, m_ext_y, fluencia, beta_c):
        self.nd = nsd
        self.mExtX, self.mExtY = m_ext_x, m_ext_y
        self.mExt = math.sqrt(jpow(m_ext_x, 2.0) + jpow(m_ext_y, 2.0))
        self.nCont = d.config.tolIt
        self.erroM = d.config.tolSomaN
        self.erroLN = d.config.tolVarLn
        self._materiais(d, beta_c, fluencia)
        teta_ln = ecg = curv = 0.0
        m_int_x = m_int_y = curv_x = curv_y = ei_x = ei_y = 0.0
        delta = PI / 180
        tol = 100.0 * self.erroLN * PI / 180.0
        if abs(m_ext_x) + abs(m_ext_y) != 0.0:
            t0 = jatan(jdiv(m_ext_y, m_ext_x))
            if m_ext_x < 0.0:
                t0 += PI
            m0 = self._func(t0)
            if abs(m0[0]) < tol:
                teta_ln, ecg, curv, m_int_x, m_int_y = t0, m0[3], m0[4], m0[1], m0[2]
                curv_x = m0[4] * math.cos(t0)
                curv_y = m0[4] * math.sin(t0)
                if abs(m_int_x) > 1.0e-4:
                    ei_x = jdiv(m_int_x, curv_x) * 1000.0
                if abs(m_int_y) > 1.0e-4:
                    ei_y = jdiv(m_int_y, curv_y) * 1000.0
            else:
                t1 = t0 + delta
                m1 = self._func(t1)
                if abs(m0[0]) < abs(m1[0]):
                    delta = -delta * 1.0
                cont = 0
                while True:
                    parar = False
                    if m1[0] * m0[0] > 0.0:
                        t0, m0 = t1, m1
                        t1 = t0 + delta
                        m1 = self._func(t1)
                    else:
                        f0, x0, fu, xu = m0[0], t0, m1[0], t1
                        cont2 = 0
                        while True:
                            parar2 = False
                            xi = jdiv(x0 * fu - xu * f0, fu - f0)
                            fi = self._func(xi)
                            if fi[0] < 0.0:
                                xu, fu = xi, fi[0]
                            else:
                                x0, f0 = xi, fi[0]
                            if abs(fi[0]) < tol:
                                teta_ln, ecg, curv, m_int_x, m_int_y = xi, fi[3], fi[4], fi[1], fi[2]
                                curv_x = fi[4] * math.cos(xi)
                                curv_y = fi[4] * math.sin(xi)
                                if abs(m_int_x) > 1.0e-4:
                                    ei_x = jdiv(m_int_x, curv_x) * 1000.0
                                if abs(m_int_y) > 1.0e-4:
                                    ei_y = jdiv(m_int_y, curv_y) * 1000.0
                                parar2 = True
                            if cont2 >= self.nCont:
                                parar2 = True
                            cont2 += 1
                            if parar2:
                                break
                        parar = True
                    if cont >= self.nCont:
                        parar = True
                    cont += 1
                    if parar:
                        break
        else:
            teta_ln = 0.0
            ecg = self.calcula_ec_min(self.nd)
            curv = 0.0
        return [teta_ln, ecg, curv, m_int_x, m_int_y, curv_x, curv_y, ei_x, ei_y]

    def _mrd(self, ec, es, e37):
        fi, ecg = self._bissecao(ec, es, e37)
        mrx = mry = 0.0
        for p, y in zip(self.secaoC, self.yc):
            f = self.fc(ecg + y * fi)
            mrx += f * p[2] * p[1] / 100.0
            mry += f * p[2] * p[0] / 100.0
        for p, y in zip(self.secaoS, self.ys):
            f = self.fs(ecg + y * fi)
            mrx += f * p[2] * p[1] / 100.0
            mry += f * p[2] * p[0] / 100.0
        return [mrx, -mry, ecg, fi * 100.0, ecg + self.yCMin * fi, ecg + self.yAsMax * fi,
                ecg + (self.yCMin + (self.yCMax - self.yCMin) * (self.ecu - self.ec2) / self.ecu) * fi]

    def _angulos(self, res):
        t_me = jatan(jdiv(self.mExtY, self.mExtX))
        if self.mExtX < 0.0:
            t_me += PI
        t_mi = jatan(jdiv(res[1], res[0]))
        if res[0] < 0.0:
            t_mi += PI
        dif = t_me - t_mi
        if abs(dif) > PI:
            if t_me < 0.0:
                t_me = PI * 2 + t_me
            if t_mi < 0.0:
                t_mi = PI * 2 + t_mi
            dif = t_me - t_mi
        return [dif, res[0], res[1], res[2], res[3]]

    def _func(self, teta):
        m_int = [0.0] * 5
        self._sec_rot(teta)
        x0 = self.calcula_ec_min(self.nd)
        f0 = 0.0
        xu = -self.ecu
        res = self._mrd(xu, 0.0, 0.0)
        if res[5] > 10.0:
            res = self._mrd(0.0, 10.0, 0.0)
        if res[6] < -self.ec2:
            res = self._mrd(0.0, 0.0, -self.ec2)
        xu = res[4]
        fu = math.sqrt(jpow(res[0], 2.0) + jpow(res[1], 2.0))
        if self.mExt < fu:
            cont = 0
            while True:
                parar = False
                xi = jdiv((self.mExt - f0) * (xu - x0), fu - f0) + x0
                res = self._mrd(xi, 0.0, 0.0)
                fi = math.sqrt(jpow(res[0], 2.0) + jpow(res[1], 2.0))
                if fi < self.mExt:
                    x0, f0 = xi, fi
                else:
                    xu, fu = xi, fi
                if abs(jdiv(self.mExt - fi, self.mExt)) < self.erroM:
                    parar = True
                    m_int = self._angulos(res)
                if cont >= self.nCont:
                    parar = True
                cont += 1
                if parar:
                    break
        else:
            m_int = self._angulos(res)
        return m_int


# ----------------------------------------------------------------------------------------------------------------
# CalculaMomCurv — 8 curvas M × 1/r por combinação e EI secante
# ----------------------------------------------------------------------------------------------------------------
def calcula_mom_curv(d: Dados):
    r = d.resultados
    cfg = d.config
    angulos = (0.0, PI, 1.5707963267948966, 4.71238898038469)
    curvas = [[] for _ in range(8)]
    eis = [[] for _ in range(4)]
    for i, e in enumerate(d.esforcos):
        if d.erros.nrd[i] is None:
            nsd = e[0] * cfg.gamaF
            sem = [CurvaMrRotEixos().curva(d, nsd, t, 1.0, 0.85) for t in angulos]
            com = [CurvaMrRotEixos().curva(d, nsd, t, cfg.gamaF3, 1.1) for t in angulos]
            for k in range(4):
                curvas[k].append(sem[k])
                curvas[4 + k].append(com[k])
            for k, t in enumerate(angulos):
                mu = CurvaMrRotEixos().calcula_mu(d, nsd, t)
                eis[k].append(_ei_aprox(com[k], mu / cfg.gamaF3))
        else:
            for k in range(8):
                curvas[k].append(None)
            for k in range(4):
                eis[k].append(None)
    r.momCurv = curvas
    r.eiSecX1, r.eiSecX2, r.eiSecY1, r.eiSecY2 = eis


def _ei_aprox(curva, mi):
    ei = 0.0
    fi = 0.0
    for j in range(len(curva) - 1):
        m1, m2 = curva[j][0], curva[j + 1][0]
        fi1, fi2 = curva[j][2], curva[j + 1][2]
        if not (abs(m1) < abs(mi) and abs(mi) <= abs(m2)):
            continue
        fi_i = jdiv((mi - m1) * (fi2 - fi1), m2 - m1) + fi1
        ei = jdiv(mi, fi_i)
        fi = fi_i
    return [ei, mi, fi]


# ----------------------------------------------------------------------------------------------------------------
# AlphaB e CalculaEsforcos
# ----------------------------------------------------------------------------------------------------------------
def alpha_b(tipo_vinc, md_topo, md_base):
    ab_cal = 1.0
    ab = None
    if tipo_vinc == 1:
        ma = max(abs(md_topo), abs(md_base))
        mb = min(abs(md_topo), abs(md_base))
        if md_topo * -md_base < 0.0:
            mb = -mb
        if ma != 0.0:
            ab_cal = 0.6 + 0.4 * mb / ma
        ab = min(1.0, max(ab_cal, 0.4))
    if tipo_vinc == 2:
        ma = -md_base
        mc = (md_topo - md_base) / 2.0
        if ma != 0.0:
            ab_cal = 0.8 + 0.2 * mc / ma
        ab = min(1.0, max(ab_cal, 0.85))
    return ab


MSG_2ORD = "A determinação dos efeitos de 2ª ordem não convergiu com o número máximo iterações."


class CalculaEsforcos:
    def __init__(self, d: Dados):
        self.d = d
        cfg, s = d.config, d.secao
        self.n = 3
        self.nItMax = 100
        self.tipoVinculacao = s.tipoVinculacao
        self.gamaF = cfg.gamaF
        hx = s.hx / 100.0
        hy = s.hy / 100.0
        self.ac = s.areaAc
        self.fcd = cfg.fck / cfg.gamaC
        self.l = s.l / 100.0
        self.lFlamb = 0.0
        if self.tipoVinculacao == 1:
            self.lFlamb = self.l * 100.0
        if self.tipoVinculacao == 2:
            self.lFlamb = 2.0 * self.l * 100.0
        self.limMb = cfg.limMb
        met = cfg.metodoSegOrd
        c2 = cfg.calcular2ord
        if met == 4 or met == 5:
            self.n = 11
        lamb_x, lamb_y = s.lambdaX, s.lambdaY
        nsd_l, msxd, msyd, msxd2, msyd2, msd_min = [], [], [], [], [], []
        msx_min = msy_min = msx2_min = msy2_min = 0.0
        gf = self.gamaF
        for i, e in enumerate(d.esforcos):
            nsd = gf * e[0]
            nsd_l.append(nsd)
            if self.tipoVinculacao == 0:
                msxd.append([gf * e[1]])
                msyd.append([gf * e[2]])
                msxd2.append(msxd[i])
                msyd2.append(msyd[i])
                if cfg.limMomentoMin:
                    msx2_min = msx_min = abs(nsd * (0.015 + 0.03 * hy))
                    msy2_min = msy_min = abs(nsd * (0.015 + 0.03 * hx))
            if self.tipoVinculacao != 0:
                if d.erros.nrd[i] is None:
                    mx_t = gf * e[1]
                    mx_b = gf * e[3]
                    msxd.append(self._m1(mx_t, mx_b))
                    self._seg_ordem(msxd2, msxd[i], nsd, hy, mx_t, mx_b, "x", i, lamb_x, met, c2)
                    my_t = gf * -e[2]
                    my_b = gf * -e[4]
                    if cfg.considerarFluencia == 0 and nsd < 0.0:
                        raise NotImplementedError("considerarFluencia = 0 (calculaMomentoF) — código morto (PC1).")
                    msyd.append(self._m1(my_t, my_b))
                    self._seg_ordem(msyd2, msyd[i], nsd, hx, my_t, my_b, "y", i, lamb_y, met, c2)
                    if met == 5:
                        if c2 == 1 and nsd < 0.0:
                            m2 = self._p5(nsd, mx_t, mx_b, my_t, my_b, i, "m", True, True)
                            msxd2.append(m2[0])
                            msyd2.append(m2[1])
                        if c2 == 2 and nsd < 0.0:
                            cx = True
                            abx = alpha_b(self.tipoVinculacao, mx_t, mx_b)
                            e1x = max(abs(mx_t), abs(mx_b)) / abs(nsd)
                            l1x = jround(min(90.0, max(35.0, (25.0 + 12.5 * e1x / hy) / abx)))
                            if lamb_x < l1x:
                                cx = False
                            cy = True
                            aby = alpha_b(self.tipoVinculacao, my_t, my_b)
                            e1y = max(abs(my_t), abs(my_b)) / abs(nsd)
                            l1y = jround(min(90.0, max(35.0, (25.0 + 12.5 * e1y / hx) / aby)))
                            if lamb_y < l1y:
                                cy = False
                            m2 = self._p5(nsd, mx_t, mx_b, my_t, my_b, i, "m", cx, cy)
                            msxd2.append(m2[0])
                            msyd2.append(m2[1])
                    if cfg.limMomentoMin:
                        msx2_min = msx_min = abs(nsd * (0.015 + 0.03 * hy))
                        msy2_min = msy_min = abs(nsd * (0.015 + 0.03 * hx))
                        if c2 != 3 and nsd < 0.0:
                            e1 = max(abs(mx_t), abs(mx_b)) / abs(nsd)
                            lamb1 = min(90.0, max(35.0, (25.0 + 12.5 * e1 / hy) / 1.0))
                            if lamb_x > lamb1 or c2 == 1:
                                msx2_min = self._m2_min(nsd, hy, msx_min, "x", i, lamb_x, met, msx2_min)
                            if lamb_y > lamb1 or c2 == 1:
                                msy2_min = self._m2_min(nsd, hx, msy_min, "y", i, lamb_y, met, msy2_min)
                else:
                    msxd.append(None)
                    msxd2.append(None)
                    msyd.append(None)
                    msyd2.append(None)
            msd_min.append([msx_min, msy_min, msx2_min, msy2_min, 0.0])
        d.resultados.esforcos = [nsd_l, msxd, msyd, msxd2, msyd2, None, None]
        d.resultados.momentoMin = msd_min

    def _seg_ordem(self, lista2, md1, nsd, h, m_t, m_b, eixo, comb, lamb, met, c2):
        if c2 == 1 and nsd < 0.0 and met != 5:
            lista2.append(self._metodo(met, nsd, h, md1, m_t, m_b, eixo, comb, lamb))
        if c2 == 2 and nsd < 0.0 and met != 5:
            ab = alpha_b(self.tipoVinculacao, m_t, m_b)
            e1 = max(abs(m_t), abs(m_b)) / abs(nsd)
            lamb1 = jround(min(90.0, max(35.0, (25.0 + 12.5 * e1 / h) / ab)))
            if lamb >= lamb1:
                lista2.append(self._metodo(met, nsd, h, md1, m_t, m_b, eixo, comb, lamb))
            else:
                lista2.append(md1)
        if c2 == 3 or nsd >= 0.0:
            lista2.append(md1)

    def _metodo(self, met, nsd, h, md1, m_t, m_b, eixo, comb, lamb):
        if met == 1:
            return self._p1(nsd, h, md1)
        if met == 2:
            return self._p2(nsd, h, md1)
        if met == 3:
            return self._p3(nsd, h, md1, comb, eixo, lamb)
        if met == 4:
            return self._p4(nsd, m_t, m_b, eixo, comb, "m")
        raise ValueError(met)

    def _m2_min(self, nsd, h, m_min, eixo, comb, lamb, met, atual):
        if met == 1:
            return self._p1(nsd, h, [m_min, m_min, m_min])[1]
        if met == 2:
            return self._p2(nsd, h, [m_min, m_min, m_min])[1]
        if met == 3:
            return self._p3(nsd, h, [m_min, m_min, m_min], comb, eixo, lamb)[1]
        if met == 4:
            arr = self._p4(nsd, m_min, -m_min, eixo, comb, "mMin")
        else:
            if eixo == "x":
                arr = self._p5(nsd, m_min, -m_min, 0.0, 0.0, comb, "mMin", True, False)[0]
            else:
                arr = self._p5(nsd, 0.0, 0.0, m_min, -m_min, comb, "mMin", False, True)[1]
        for v in arr:
            atual = max(atual, abs(v))
        return atual

    def _m1(self, md_topo, md_base):
        n = self.n
        md = [0.0] * n
        met = self.d.config.metodoSegOrd
        if met == 4 or met == 5:
            if self.tipoVinculacao == 1:
                if self.limMb and -md_base * md_topo < 0.0:
                    if abs(md_base) < abs(md_topo):
                        if -abs(md_base) < -0.5 * abs(md_topo):
                            md_base = 0.5 * md_topo
                    elif -abs(md_topo) < -0.5 * abs(md_base):
                        md_topo = 0.5 * md_base
                ry = (md_base + md_topo) / self.l
                for k in range(n):
                    zk = k * self.l / (n - 1)
                    md[k] = -md_base + ry * zk
            if self.tipoVinculacao == 2:
                for k in range(n):
                    zk = k * self.l / (n - 1)
                    md[k] = md_topo + (-md_base - md_topo) * (self.l - zk) / self.l
        else:
            md_i = 0.0
            if self.tipoVinculacao == 1:
                ab = 0.0
                ma = max(abs(md_topo), abs(md_base))
                mb = min(abs(md_topo), abs(md_base))
                if md_topo * -md_base < 0.0:
                    ma = -ma
                if ma != 0.0:
                    ab = min(1.0, max(0.6 + 0.4 * mb / ma, 0.4))
                md_i = -md_base * ab if abs(md_topo) < abs(md_base) else md_topo * ab
            if self.tipoVinculacao == 2:
                ab = 0.0
                ma = -md_base
                mc = (md_topo - md_base) / 2.0
                if ma != 0.0:
                    ab = min(1.0, max(0.8 + 0.2 * mc / ma, 0.85))
                md_i = ma * ab
            md[0] = -md_base
            md[1] = md_i
            md[2] = md_topo
        return md

    def _p1(self, nsd, h, md1):
        md2 = list(md1[:3])
        ni = abs(nsd / self.ac / self.fcd)
        inv_r = min(0.005 / h / (ni + 0.5), 0.005 / h)
        if md2[1] != 0.0:
            md2[1] = md2[1] - nsd * self.lFlamb / 100.0 * self.lFlamb / 100.0 / 10.0 * inv_r * (md2[1] / abs(md2[1]))
        return md2

    def _p2(self, nsd, h, md1):
        md2 = list(md1[:3])
        md1_max = abs(md1[1])
        a = 5.0 * h
        b = -h * h * nsd + nsd * self.lFlamb / 100.0 * self.lFlamb / 100.0 / 320.0 - 5.0 * h * md1_max
        c = nsd * h * h * md1_max
        if md2[1] != 0.0:
            md2[1] = (-b + jsqrt(b * b - 4.0 * a * c)) / 2.0 / a * (md2[1] / abs(md2[1]))
        return md2

    def _p3(self, nsd, h, md1, comb, eixo, lamb):
        md2 = list(md1[:3])
        if md1[1] != 0.0:
            ni = abs(nsd / self.ac / self.fcd)
            kapa = self.d.resultados.get_eisec(comb, md1[1], eixo) / (self.ac * h * h * self.fcd)
            md2[1] = jdiv(md2[1], 1.0 - lamb * lamb / 120.0 / kapa * ni)
        return md2

    def _erro_2ord(self, comb, momento, msg):
        # DadosErros.setListaErro2Ord: só grava se a posição estiver vazia (gravar null não apaga nada)
        if momento == "m":
            self.d.erros.set_2ord(comb, msg)
        if momento == "mMin":
            self.d.erros.set_2ord_mmin(comb, msg)

    def _p4(self, nsd, md_topo, md_base, eixo, comb, momento):
        g3 = self.d.config.gamaF3
        nsd /= g3
        md_topo /= g3
        md_base /= g3
        n, l = self.n, self.l
        md = [0.0] * n
        j = 0
        resultados = []
        res = self.d.resultados
        while True:
            parar = False
            r = [[0.0] * n for _ in range(6)]
            if j != 0:
                r[1] = list(resultados[j - 1][5])
            if self.tipoVinculacao == 1:
                if self.limMb and -md_base * md_topo < 0.0:
                    if abs(md_base) < abs(md_topo):
                        if -abs(md_base) < -0.5 * abs(md_topo):
                            md_base = 0.5 * md_topo
                    elif -abs(md_topo) < -0.5 * abs(md_base):
                        md_topo = 0.5 * md_base
                ry = (md_base + md_topo) / l
                for k in range(n):
                    zk = k * l / (n - 1)
                    mk = -nsd * r[1][k] - md_base + ry * zk
                    r[0][k] = zk
                    r[2][k] = mk
                    r[3][k] = jdiv(-mk, res.get_eisec(comb, mk, eixo)) if mk != 0.0 else 0.0
                    if k == 0:
                        continue
                    r[4][k] = r[4][k - 1] + (r[3][k] + r[3][k - 1]) * (r[0][k] - r[0][k - 1]) / 2.0
                    r[5][k] = r[5][k - 1] + (r[4][k] + r[4][k - 1]) * (r[0][k] - r[0][k - 1]) / 2.0
                const_a = -r[5][n - 1]
                for k in range(n):
                    zk = k * l / (n - 1)
                    r[4][k] = r[4][k] + const_a / l
                    r[5][k] = r[5][k] + const_a * zk / l
            if self.tipoVinculacao == 2:
                for k in range(n):
                    zk = k * l / (n - 1)
                    mk = nsd * (r[1][n - 1] - r[1][k]) + md_topo + (-md_base - md_topo) * (l - zk) / l
                    r[0][k] = zk
                    r[2][k] = mk
                    r[3][k] = jdiv(-mk, res.get_eisec(comb, mk, eixo)) if mk != 0.0 else 0.0
                    if k == 0:
                        continue
                    r[4][k] = r[4][k - 1] + (r[3][k] + r[3][k - 1]) * (r[0][k] - r[0][k - 1]) / 2.0
                    r[5][k] = r[5][k - 1] + (r[4][k] + r[4][k - 1]) * (r[0][k] - r[0][k - 1]) / 2.0
            max1 = max5 = 0.0
            for k in range(11):
                max1 = jmax(max1, abs(r[1][k]))
                max5 = jmax(max5, abs(r[5][k]))
            if abs(max5 - max1) / abs(max5) < 1.0e-4 if max5 != 0.0 else True:
                self._erro_2ord(comb, momento, None)
                parar = True
                md = list(r[2])
            else:
                resultados.append(r)
            if j >= self.nItMax or max5 > l:
                self._erro_2ord(comb, momento, MSG_2ORD)
                parar = True
            j += 1
            if parar:
                break
        return [v * g3 for v in md]

    def _p5(self, nsd, mx_t, mx_b, my_t, my_b, comb, momento, c2x, c2y):
        g3 = self.d.config.gamaF3
        nsd /= g3
        mx_t /= g3
        mx_b /= g3
        my_t /= g3
        my_b /= g3
        n, l = self.n, self.l
        mdx = [0.0] * n
        mdy = [0.0] * n
        j = 0
        res_x, res_y = [], []
        while True:
            parar = False
            rx = [[0.0] * n for _ in range(6)]
            ry_ = [[0.0] * n for _ in range(6)]
            if j != 0:
                rx[1] = list(res_x[j - 1][5])
                ry_[1] = list(res_y[j - 1][5])
            if self.tipoVinculacao == 1:
                if self.limMb and -mx_b * mx_t < 0.0:
                    if abs(mx_b) < abs(mx_t):
                        if -abs(mx_b) < -0.5 * abs(mx_t):
                            mx_b = 0.5 * mx_t
                    elif -abs(mx_t) < -0.5 * abs(mx_b):
                        mx_t = 0.5 * mx_b
                if self.limMb and -my_b * my_t < 0.0:
                    if abs(my_b) < abs(my_t):
                        if -abs(my_b) < -0.5 * abs(my_t):
                            my_b = 0.5 * my_t
                    elif -abs(my_t) < -0.5 * abs(my_b):
                        my_t = 0.5 * my_b
                rbx = (mx_b + mx_t) / l
                rby = (my_b + my_t) / l
                for k in range(n):
                    zk = k * l / (n - 1)
                    dmx = -nsd * rx[1][k] if c2x else 0.0
                    dmy = -nsd * ry_[1][k] if c2y else 0.0
                    mkx = dmx - mx_b + rbx * zk
                    mky = dmy - my_b + rby * zk
                    self._p5_ponto(rx, ry_, k, zk, mkx, mky, nsd)
                cax = -rx[5][n - 1]
                cay = -ry_[5][n - 1]
                for k in range(n):
                    zk = k * l / (n - 1)
                    rx[4][k] = rx[4][k] + cax / l
                    rx[5][k] = rx[5][k] + cax * zk / l
                    ry_[4][k] = ry_[4][k] + cay / l
                    ry_[5][k] = ry_[5][k] + cay * zk / l
            if self.tipoVinculacao == 2:
                for k in range(n):
                    zk = k * l / (n - 1)
                    dmx = nsd * (rx[1][n - 1] - rx[1][k]) if c2x else 0.0
                    dmy = nsd * (ry_[1][n - 1] - ry_[1][k]) if c2y else 0.0
                    mkx = dmx + mx_t + (-mx_b - mx_t) * (l - zk) / l
                    mky = dmy + my_t + (-my_b - my_t) * (l - zk) / l
                    self._p5_ponto(rx, ry_, k, zk, mkx, mky, nsd)
            max1 = max5 = 0.0
            for k in range(11):
                max1 = jmax(max1, abs(rx[1][k]))
                max1 = jmax(max1, abs(ry_[1][k]))
                max5 = jmax(max5, abs(rx[5][k]))
                max5 = jmax(max5, abs(ry_[5][k]))
            if abs(max5 - max1) / abs(max5) < 1.0e-4 if max5 != 0.0 else True:
                self._erro_2ord(comb, momento, None)
                parar = True
                mdx = list(rx[2])
                mdy = list(ry_[2])
            else:
                res_x.append(rx)
                res_y.append(ry_)
            if j >= self.nItMax or max5 > l:
                self._erro_2ord(comb, momento, MSG_2ORD)
                parar = True
            j += 1
            if parar:
                break
        return [[v * g3 for v in mdx], [v * g3 for v in mdy]]

    def _p5_ponto(self, rx, ry_, k, zk, mkx, mky, nsd):
        rx[0][k] = zk
        rx[2][k] = mkx
        ry_[0][k] = zk
        ry_[2][k] = mky
        ei = ELS().calcula(self.d, nsd, mkx, mky, True, 1.1)
        rx[3][k] = jdiv(-mkx, ei[7]) if mkx != 0.0 else 0.0
        ry_[3][k] = jdiv(-mky, ei[8]) if mky != 0.0 else 0.0
        if k == 0:
            return
        rx[4][k] = rx[4][k - 1] + (rx[3][k] + rx[3][k - 1]) * (rx[0][k] - rx[0][k - 1]) / 2.0
        rx[5][k] = rx[5][k - 1] + (rx[4][k] + rx[4][k - 1]) * (rx[0][k] - rx[0][k - 1]) / 2.0
        ry_[4][k] = ry_[4][k - 1] + (ry_[3][k] + ry_[3][k - 1]) * (ry_[0][k] - ry_[0][k - 1]) / 2.0
        ry_[5][k] = ry_[5][k - 1] + (ry_[4][k] + ry_[4][k - 1]) * (ry_[0][k] - ry_[0][k - 1]) / 2.0


# ----------------------------------------------------------------------------------------------------------------
# CalculaFs e CalculaFsMomentoMin
# ----------------------------------------------------------------------------------------------------------------
def _floor2(v):
    return math.floor(v * 100.0) / 100.0 if v == v and abs(v) != INF else v


def calcula_fs(d: Dados):
    r = d.resultados
    esf = r.esforcos
    l_mx2, l_my2 = esf[3], esf[4]
    curvas = r.curvasMr
    nseg = len(curvas[0][0]) - 1
    list_fs, list_teta = [], []
    comb_min = 0
    fs_min = 1.0e10
    for i in range(len(l_mx2)):
        if d.erros.nrd[i] is None:
            mx2, my2 = l_mx2[i], l_my2[i]
            fs_i = [0.0] * len(mx2)
            teta_i = [0.0] * len(mx2)
            cv = curvas[i]
            for j in range(len(mx2)):
                tetaj = 0.0
                x = y = 0.0
                dist = 1.0e10
                teta_max = 0.0
                teta_mom_max = -1.0e11
                x_max = y_max = -1.0e11
                x_min = y_min = 1.0e11
                msxd = mx2[j]
                msyd = my2[j]
                if msxd != 0.0 or msyd != 0.0:
                    if msxd == 0.0:
                        msxd = 1.0e-9
                    if msyd == 0.0:
                        msyd = 1.0e-9
                    m = msxd / msyd
                    for k in range(nseg):
                        t1, t2 = cv[1][k], cv[1][k + 1]
                        x1, x2 = cv[2][k], cv[2][k + 1]
                        y1, y2 = cv[3][k], cv[3][k + 1]
                        xj = jdiv(x2 * y1 - x1 * y2, y1 - y2 + x2 * m - x1 * m)
                        yj = m * xj
                        if not (min(x1, x2) < xj and xj < max(x1, x2) and min(y1, y2) < yj and yj < max(y1, y2)):
                            continue
                        x_max = jmax(x_max, xj)
                        y_max = jmax(y_max, yj)
                        x_min = jmin(x_min, xj)
                        y_min = jmin(y_min, yj)
                        dist_i = math.sqrt(xj * xj + yj * yj)
                        if dist > dist_i and msyd * xj > 0.0 and msxd * yj > 0.0:
                            dist = dist_i
                            x, y = xj, yj
                            tetaj = t1 + (t2 - t1) * math.sqrt((xj - x1) * (xj - x1) + (yj - y1) * (yj - y1)) / \
                                math.sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1))
                        if not (teta_mom_max < math.sqrt(xj * xj + yj * yj)):
                            continue
                        teta_max = t1 + (t2 - t1) * math.sqrt((xj - x1) * (xj - x1) + (yj - y1) * (yj - y1)) / \
                            math.sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1))
                        teta_mom_max = math.sqrt(xj * xj + yj * yj)
                if cv[2][0] != 0.0 or cv[3][0] != 0.0:
                    if msxd != 0.0 or msyd != 0.0:
                        fs_i[j] = math.sqrt(x * x + y * y) / math.sqrt(msyd * msyd + msxd * msxd)
                        teta_i[j] = tetaj
                        if x_max * x_min > 0.0:
                            fs_i[j] = 1.0e10 if (x_min <= msyd and msyd <= x_max and y_min <= msxd and
                                                 msxd <= y_max) else 0.0
                            teta_i[j] = teta_max
                    else:
                        fs_i[j] = 1.0e10
                else:
                    fs_i[j] = 0.0
                fs_i[j] = _floor2(fs_i[j])
                if fs_min > fs_i[j]:
                    fs_min = fs_i[j]
                    comb_min = i
            list_fs.append(fs_i)
            list_teta.append(teta_i)
            continue
        fs_min = 0.0
        comb_min = i
        list_fs.append([0.0])
        list_teta.append([0.0])
    esf[5] = list_fs
    esf[6] = list_teta
    r.combFsMin = comb_min
    r.fsMin = fs_min


def calcula_fs_momento_min(d: Dados):
    r = d.resultados
    mm = r.momentoMin
    curvas = r.curvasMr
    comb_min = r.combFsMin
    fs_min = r.fsMin
    nseg = len(curvas[0][0]) - 1
    for i in range(len(mm)):
        msx_min, msy_min, msx2, msy2 = mm[i][0], mm[i][1], mm[i][2], mm[i][3]
        if msy2 != 0.0:
            lx, ly = [], []
            for j in range(50):
                x1 = -msx2 + (j * 2) * msx2 / 49.0
                lx.append(x1)
                ly.append(math.sqrt(abs(msy2 * msy2 * (1.0 - x1 * x1 / msx2 / msx2))))
            for j in range(1, 49):
                x1 = msx2 - (j * 2) * msx2 / 48.0
                lx.append(x1)
                ly.append(-math.sqrt(abs(msy2 * msy2 * (1.0 - x1 * x1 / msx2 / msx2))))
            fs_i = 1.0e10
            cv = curvas[i]
            for j2 in range(len(lx)):
                x = y = 0.0
                dist = 1.0e10
                msxd = lx[j2]
                msyd = ly[j2]
                if msxd != 0.0 or msyd != 0.0:
                    if msxd == 0.0:
                        msxd = 1.0e-9
                    if msyd == 0.0:
                        msyd = 1.0e-9
                    m = msxd / msyd
                    for k in range(nseg):
                        x12, x2 = cv[2][k], cv[2][k + 1]
                        y12, y2 = cv[3][k], cv[3][k + 1]
                        xj = jdiv(x2 * y12 - x12 * y2, y12 - y2 + x2 * m - x12 * m)
                        yj = m * xj
                        if not (msyd * xj > 0.0 and msxd * yj > 0.0):
                            continue
                        dist_i = jsqrt(xj * xj + yj * yj)
                        if not (dist > dist_i):
                            continue
                        dist = dist_i
                        x, y = xj, yj
                if cv[2][0] != 0.0 or cv[3][0] != 0.0:
                    if msxd != 0.0 or msyd != 0.0:
                        fs_i = min(fs_i, math.sqrt(x * x + y * y) / math.sqrt(msyd * msyd + msxd * msxd))
                        fs_i = _floor2(fs_i)
                    else:
                        fs_i = 1.0e10
                else:
                    fs_i = 0.0
                if fs_min > fs_i:
                    fs_min = fs_i
                    comb_min = i
            mm[i] = [msx_min, msy_min, msx2, msy2, fs_i]
            continue
        if not d.config.limMomentoMin:
            continue
        fs_min = 0.0
        comb_min = i
        mm[i] = [msx_min, msy_min, msx2, msy2, 1.0]
    r.fsMin = fs_min
    r.combFsMin = comb_min
    r.momentoMin = mm


# ----------------------------------------------------------------------------------------------------------------
# fluxos: verificar (JFramePrincipal.verifica) e dimensionar (Dimensiona)
# ----------------------------------------------------------------------------------------------------------------
def verificar(d: Dados) -> Dados:
    d.erros.iniciar(len(d.esforcos))
    discretiza_secao(d)
    CurvaMr(d)
    calcula_mom_curv(d)
    CalculaEsforcos(d)
    calcula_fs(d)
    calcula_fs_momento_min(d)
    return d


def _calcula_fs_dim(d: Dados) -> float:
    discretiza_secao(d)
    d.erros.iniciar(len(d.esforcos))
    CurvaMr(d)
    if d.config.calcular2ord in (1, 2):
        calcula_mom_curv(d)
    CalculaEsforcos(d)
    calcula_fs(d)
    if d.config.limMomentoMin:
        calcula_fs_momento_min(d)
    return d.resultados.fsMin


FI_DIM = (1.0, 1.25, 1.6, 2.0, 2.5, 3.2, 4.0)
FI_EST_LIM = {4: 0.63, 5: 0.8, 6: 1.0}


def dimensionar(d: Dados) -> Dados:
    """Dimensiona (arranjo automático, menor custo). Só retangular."""
    cfg, s = d.config, d.secao
    cob = cfg.cobrimento
    res_as = [[None] * 6 for _ in range(7)]
    as_min = cfg.taxaAs[0] * s.areaAc
    as_max = cfg.taxaAs[1] * s.areaAc
    fi_est = cfg.fiEst
    hmin = min(s.hx, s.hy)

    def vertices(dl):
        hx, hy = s.hx, s.hy
        return [[dl, hx - dl, hx - dl, dl, dl], [dl, dl, hy - dl, hy - dl, dl]]

    def limites(v, fi):
        lim = [[0, 0], [0, 0]]
        esp_min = max(cfg.espMin, max(2.0, fi))
        esp_max = min(2.0 * hmin, 40.0)
        for i in range(2):
            li = math.sqrt(jpow(v[0][i + 1] - v[0][i], 2.0) + jpow(v[1][i + 1] - v[1][i], 2.0))
            lim[0][i] = int(li / esp_max)
            lim[1][i] = int((li - esp_min - fi) / (esp_min + fi))
        return lim

    def monta(v, x, fi):
        asi = PI * jpow(fi, 2.0) / 4.0
        nx_, ny_ = x[0], x[1]
        b = [[v[0][0], v[1][0], asi, fi]]
        for lado, nn in ((0, nx_), (1, ny_), (2, nx_), (3, ny_)):
            for i in range(nn):
                xi = (v[0][lado + 1] - v[0][lado]) * (1 + i) / (nn + 1) + v[0][lado]
                yi = (v[1][lado + 1] - v[1][lado]) * (1 + i) / (nn + 1) + v[1][lado]
                b.append([xi, yi, asi, fi])
            if lado < 3:
                b.append([v[0][lado + 1], v[1][lado + 1], asi, fi])
        return b

    def fs_de(b):
        d.barras = b
        return _calcula_fs_dim(d)

    def esp(x, fi, fe):
        ex = jdiv(s.hx - 2.0 * cob - 2.0 * fe - fi, float(x[0] + 1))
        ey = jdiv(s.hy - 2.0 * cob - 2.0 * fe - fi, float(x[1] + 1))
        return ex, ey

    for i in range(7):
        if not cfg.fiDim[i]:
            continue
        fi = FI_DIM[i]
        if i in FI_EST_LIM and cfg.limFiEst:
            fi_est = FI_EST_LIM[i]
        v = vertices(fi + cob + fi_est)
        lim = limites(v, fi)
        as_lim_min = monta(v, lim[0], fi)
        fs_as_min = fs_de(as_lim_min)
        erro = any(d.erros.nrd[j] is not None or d.erros.ord2[j] is not None or d.erros.ord2_mmin[j] is not None
                   for j in range(len(d.esforcos)))
        if fs_as_min < 1.0 or erro:
            fs_as_max = fs_de(monta(v, lim[1], fi))
            if fs_as_max > 1.0:
                x = lim[0]
                while True:
                    fs_x = 0.0
                    xi = [list(x) for _ in range(len(x))]
                    for j in range(len(x)):
                        if xi[j][j] >= lim[1][j]:
                            continue
                        xi[j][j] = xi[j][j] + 1
                        fs_j = fs_de(monta(v, xi[j], fi))
                        if not (fs_x <= fs_j):
                            continue
                        x = xi[j]
                        fs_x = fs_j
                    if fs_x >= 1.0:
                        break
                ex, ey = esp(x, fi, fi_est)
                e_min = min(ex, ey)
                if ex < ey and x[1] < lim[1][1] and x[0] > lim[0][1]:
                    while True:
                        x2 = [x[0] - 1, x[1] + 1]
                        ex2, ey2 = esp(x2, fi, fi_est)
                        if e_min < min(ex2, ey2):
                            if fs_de(monta(v, x2, fi)) >= 1.0:
                                x = x2
                                continue
                            break
                        break
                if ex > ey and x[0] < lim[1][0] and x[1] > lim[0][1]:
                    while True:
                        x2 = [x[0] + 1, x[1] - 1]
                        ex2, ey2 = esp(x2, fi, fi_est)
                        if e_min < min(ex2, ey2):
                            if fs_de(monta(v, x2, fi)) >= 1.0:
                                x = x2
                                continue
                            break
                        break
                b = monta(v, x, fi)
                area = 0.0
                for bb in b:
                    area += bb[2]
                if area < as_max:
                    res_as[i] = [b, fi, x[0] + 2, x[1] + 2, fi + cob + fi_est, ""]
                else:
                    res_as[i][1] = fi
                    res_as[i][5] = "As > As,max"
            else:
                res_as[i][1] = fi
                res_as[i][5] = "Não passa"
        else:
            res_as[i] = [as_lim_min, fi, lim[0][0] + 2, lim[0][1] + 2, fi + cob + fi_est, "nº min de barras"]
        if res_as[i][0] is None:
            continue
        area = 0.0
        for bb in res_as[i][0]:
            area += bb[2]
        if not (area < as_min):
            continue
        x = [int(res_as[i][2]) - 2, int(res_as[i][3]) - 2]
        ex, ey = esp(x, fi, fi_est)
        while True:
            x_antes = list(x)
            if ex < ey:
                if x[1] < lim[1][1]:
                    x[1] += 1
                elif x[0] < lim[1][0]:
                    x[0] += 1
            elif x[0] < lim[1][0]:
                x[0] += 1
            elif x[1] < lim[1][1]:
                x[1] += 1
            b = monta(v, list(x), fi)
            area_i = 0.0
            for bb in b:
                area_i += bb[2]
            parado = x == x_antes  # os dois lados no máximo: o P-Calc repetiria isto para sempre (PC4)
            if not (area_i > as_min):
                if parado:
                    raise RuntimeError("Dimensiona: As,mín inatingível (laço sem saída do P-Calc — PC4).")
                continue
            if not (fs_de(b) >= 1.0):
                if parado:
                    raise RuntimeError("Dimensiona: As,mín sem FS ≥ 1 (laço sem saída do P-Calc — PC4).")
                continue
            res_as[i] = [b, fi, x[0] + 2, x[1] + 2, fi + cob + fi_est, "As = As,min"]
            break
    i_custo = 0
    custo_min = 1.0e11
    for i in range(7):
        if res_as[i][0] is None:
            continue
        area = 0.0
        for bb in res_as[i][0]:
            area += bb[2]
        custo = area / 100.0 / 100.0 * 7850.0 * cfg.custoAs + len(res_as[i][0]) * cfg.custoArm
        if not (custo < custo_min):
            continue
        custo_min = custo
        i_custo = i
    d.barras = []
    d.limpa_resultados()
    d.resultados.resultadoAs = res_as
    d.resultados.iCustoMin = i_custo
    return d


# ----------------------------------------------------------------------------------------------------------------
# entrada no formato do oráculo (tests/golden/pcalc_casos.json → "entradas")
# ----------------------------------------------------------------------------------------------------------------
def dados_de_entradas(ent: dict) -> Dados:
    cfg = Config()
    for k, v in ent["config"].items():
        if hasattr(cfg, k):
            setattr(cfg, k, v)
    s = ent["secao"]
    sec = Secao(s["vinculacao"], s["tipoSecao"], s["hx"], s["hy"], s["xm"], s["ym"], s["ix"], s["iy"], s["l"],
                s["areaAc"], s["lambdaMax"], s["lambdaX"], s["lambdaY"])
    return Dados(cfg, sec, ent["barras"] or [], ent["esforcos"])
