"""
Motor de cálculo - Viga R (VP-R) — CÓPIA do motor da L (engine/vpl_engine.py), fase R (2026-12-03).

Decisão do usuário: a R é calculada na planilha da L ('VIGA_00 - VPL_00X00.xlsx', aba VP-L) com bf = bw (retângulo),
laje "0" (sem laje), capa 0, parede digitada; a L NÃO pode ser alterada ("se precisar alterar algo duplique") → este
arquivo é uma duplicata independente. Diferenças em relação à cópia da L (nenhuma fórmula muda):
  • LAJES ganha a linha "0" → (0, 0) que a planilha tem em O37:Q43 (o motor da L não precisava dela);
  • EntradaVPR (= EntradaVPR) com padrões da R (V11: 20x50, vão 5,29, laje "0", capa 0, 2Ø10).
Validação: tests/validar_excel_vpr.py (casos R recalculados na própria planilha da L, no Excel) → tests/golden/vpr_casos.json.

Unidades seguem a planilha: cm, kgf, kgf/cm², tf, tf/m, tfm, MPa.
Cada variável traz a célula de origem no comentário para rastreabilidade.
"""
from __future__ import annotations

import math
from dataclasses import dataclass, field
from typing import List, Optional

# ----------------------------------------------------------------------------
# Tabelas auxiliares da planilha
# ----------------------------------------------------------------------------
# O37:Q43  (tipo de laje -> PP kgf/m², espessura cm)
LAJES = {
    "0": (0, 0),            # O37:P37 — sem laje (usada pela R)
    "LP15": (250, 15),
    "LP20": (290, 20),
    "LP26,5": (340, 27),
    "LP32": (420, 32),
    "LP40": (490, 40),
    "LP50": (650, 50),
}
# M96:N98  (Ø cordoalha mm -> área cm²)
CORDOALHAS = {9.5: 0.555, 12.7: 0.99, 15.2: 1.4}
# O148:O154 (Ø barra mm)
BARRAS = [0, 10, 12.5, 16, 20, 25, 32]
# Q234:R261 (taxa passiva arredondada -> custo R$/m³)
CUSTO_CA = [
    (40, 1659.864), (60, 1804.368), (70, 1876.656), (80, 1948.885),
    (90, 2021.161), (100, 2093.402), (110, 2165.654), (120, 2237.93),
    (130, 2310.206), (140, 2382.424), (150, 2454.7), (160, 2526.975),
    (170, 2599.251), (180, 2671.469), (190, 2743.745), (200, 2816.02),
    (210, 2888.262), (220, 2961.679), (230, 3032.766), (240, 3105.031),
    (250, 3177.294), (260, 3248.464), (270, 3321.824), (280, 3394.064),
    (290, 3466.328), (300, 3538.593), (310, 3610.228), (320, 3683.074),
]
# B81 -> (psi0, psi1, psi2)  (C82, E82, G82)
USOS = {
    "residencial": (0.5, 0.4, 0.3),     # sem predominância de equipamentos/pessoas
    "comercial": (0.7, 0.6, 0.4),       # com predominância (padrão da planilha)
    "garagem": (0.8, 0.7, 0.6),         # bibliotecas, arquivos, oficinas e garagens
}

# Valor que a planilha exige quando não há cordoalhas (evita divisão por zero)
CORD_ZERO = 0.0001


def area_barra(phi_mm: float) -> float:
    return math.pi * (phi_mm / 10.0) ** 2 / 4.0


def vlookup_aprox(tabela, chave):
    """VLOOKUP com correspondência aproximada (último valor <= chave)."""
    res = None
    for k, v in tabela:
        if k <= chave:
            res = v
        else:
            break
    return res


# ----------------------------------------------------------------------------
# Entradas
# ----------------------------------------------------------------------------
@dataclass
class CargaPontual:
    x: float = 0.0     # m  (C44/C45)
    g1: float = 0.0    # tf (D)
    g2: float = 0.0    # tf (E)
    q: float = 0.0     # tf (F)


@dataclass
class CamadaCord:
    n: float = 0.0     # número de cordoalhas
    phi: float = 12.7  # mm


@dataclass
class CamadaBarra:
    ys: float = 0.0    # cm (posição a partir da face inferior)
    n: float = 0.0
    phi: float = 0.0   # mm


@dataclass
class EntradaVPR:
    # Geral
    caa: str = "II"            # C2
    vao: float = 5.29          # C3  m
    fck: float = 50            # C4  MPa
    fckj: float = 35           # C5  MPa
    fck_cp: float = 40         # C6  MPa (capa)
    cob: float = 2.5           # C7  cm
    es: float = 210000         # C10 MPa
    alfa_t: float = 1.5        # C15
    # Seção
    bw: float = 20             # C29 cm
    bf: float = 20             # C30 cm  (R: bf = bw → retângulo)
    b_capa: float = 0          # C31 cm
    h: float = 50              # C32 cm
    capa: float = 0            # C33 cm  (R: capa 0)
    hs: float = 0              # C34 cm
    # Laje apoiada ao longo da viga
    laje: str = "0"            # C39 (R: "0" = sem laje)
    rev: float = 0             # F39 kgf/m²
    acd: float = 0             # G39 kgf/m²
    vao_laje: float = 0        # H39 m
    # Cargas pontuais (2)
    pontuais: List[CargaPontual] = field(default_factory=lambda: [CargaPontual(), CargaPontual()])
    h_par: float = 0           # C47 m (parede sobre a viga)
    uso: str = "residencial"   # B81
    # Cordoalhas inferiores (3 camadas) e superior
    cord: List[CamadaCord] = field(default_factory=lambda: [CamadaCord(0, 12.7), CamadaCord(0.01, 12.7), CamadaCord(0, 12.7)])  # R: 0,01 (nunca tudo zero — quebra a planilha)
    cord_sup: CamadaCord = field(default_factory=lambda: CamadaCord(0, 9.5))
    fat_pi: float = 0.95       # C103
    dpi: float = 0.2           # C109 perda estimada inferior
    dps: float = 0.1           # C112 perda estimada superior
    fck_mt: float = 35         # H128 MPa (montagem)
    # Barras passivas inferiores (3 camadas) e superior
    barras: List[CamadaBarra] = field(default_factory=lambda: [CamadaBarra(8, 2, 10), CamadaBarra(13, 0, 25), CamadaBarra(0, 0, 20)])
    barra_sup: CamadaBarra = field(default_factory=lambda: CamadaBarra(0, 2, 10))  # ys calculado
    frete: float = 0           # C243


# ----------------------------------------------------------------------------
# Cálculo
# ----------------------------------------------------------------------------
def _msd_viga(q, P1, P2, x1, x2, vao):
    """Reações, posição de cortante nula e momento máximo (blocos linhas 77-92)."""
    RE = (P1 * (vao - x1) + P2 * (vao - x2) + q * 0.5 * vao ** 2) / vao
    RD = (P1 * x1 + P2 * x2 + q * 0.5 * vao ** 2) / vao
    S = RE / q
    T = (RE - P1) / q
    U = (RE - P1 - P2) / q
    if S > 0:
        if S <= x1:
            X, Y = S, 1
        elif (RE - q * x1 - P1) <= 0:
            X, Y = x1, 1
        elif T <= x2:
            X, Y = T, 2
        elif (RE - q * x2 - P1 - P2) <= 0:
            X, Y = x2, 2
        elif U < vao:
            X, Y = U, 3
        else:
            raise ValueError("erro posição Xo")
    else:
        raise ValueError("erro posição Xo")
    M = RE * X - q * 0.5 * X ** 2
    if Y >= 2:
        M -= P1 * (X - x1)
    if Y >= 3:
        M -= P2 * (X - x2)
    return RE, RD, X, M


def calcular(e: EntradaVPR) -> dict:
    r = {}
    fck, fckj = e.fck, e.fckj
    # --- Materiais
    eci = 5600 * fck ** 0.5 if fck <= 50 else (21500 * (fck / 10 + 1.25) ** (1 / 3) if fck <= 90 else 0)  # C8
    ecs = eci * (0.8 + 0.2 * fck / 80)                         # C9
    fat_i = e.es / eci                                         # C11
    fctm = 0.3 * fck ** (2 / 3)                                # C12
    fcti = fctm * 0.7                                          # C13
    fctf = fcti * e.alfa_t                                     # C16
    if e.fck_cp <= 50:                                         # C18 (replica: 2º ramo testa fck)
        eci_cp = 5600 * e.fck_cp ** 0.5
    elif fck <= 90:
        eci_cp = 21500 * (e.fck_cp / 10 + 1.25) ** (1 / 3)
    else:
        eci_cp = 0
    ecs_cp = eci_cp * (0.8 + 0.2 * e.fck_cp / 80)              # C19
    fat_cp = ecs_cp / ecs                                      # C20
    fctmj = 0.3 * fckj ** (2 / 3)                              # C23
    fptd = 1900 / 1.15                                         # C26
    fpyd = 1710 / 1.15                                         # C27

    # --- Geometria
    bw, bf, bc, h, capa, hs = e.bw, e.bf, e.b_capa, e.h, e.capa, e.hs
    pp_laje, lp = LAJES[e.laje]                                # D39, C40
    hinf = h - capa - lp                                       # C51
    hsup = h - hinf - hs                                       # C50
    ac = bw * hinf + bf * hsup                                 # C35
    bf_eq = (bf + 2) * fat_cp                                  # C54
    bc_eq = bc * fat_cp                                        # C55
    A1, y1 = bw * hinf, hinf / 2                               # C57/E57
    A2, y2 = bf * hsup, hinf + hsup / 2                        # C58/E58
    Asup, ysup = bf_eq * hs, hinf + hsup + hs / 2              # C59/E59
    Acapa, ycapa = bc_eq * capa, h - capa / 2                  # C60/E60
    ac_f = A1 + A2 + Asup + Acapa                              # C61
    cg = (A1 * y1 + A2 * y2) / ac                              # C63

    # --- Armaduras
    cord = list(e.cord)
    C96 = e.cob + 1 + cord[0].phi / 20
    yc = [C96, C96 + 4, C96 + 8]                               # C96:C98
    Fp = [CORDOALHAS[c.phi] * c.n for c in cord]               # F96:F98
    Gp = [f * 15.2 * e.fat_pi for f in Fp]                     # G96:G98
    asp = sum(Fp)                                              # F99
    yp = sum(f * y for f, y in zip(Fp, yc)) / asp              # C99
    G99 = sum(Gp)
    C101 = -(e.cob + 1 + e.cord_sup.phi / 20)
    F101 = CORDOALHAS[e.cord_sup.phi] * e.cord_sup.n
    G101 = F101 * 15.2 * e.fat_pi

    Fs = [area_barra(b.phi) * b.n for b in e.barras]           # F148:F150
    ys = [b.ys for b in e.barras]                              # C148:C150
    F151 = sum(Fs)
    C151 = (sum(f * y for f, y in zip(Fs, ys)) / F151) if F151 > 0 else 0
    C153 = -(e.cob + 0.8 + e.barra_sup.phi / 20)
    F153 = area_barra(e.barra_sup.phi) * e.barra_sup.n

    ix = (bw * hinf ** 3 / 12 + A1 * (cg - y1) ** 2 + bf * hsup ** 3 / 12 + A2 * (y2 - cg) ** 2
          + sum(f * (fat_i - 1) * (cg - y) ** 2 for f, y in zip(Fs, ys))
          + F153 * (fat_i - 1) * (h - cg + C153) ** 2)         # C64
    ws = ix / (h - cg)                                         # C66
    wi = ix / cg                                               # C67
    cg_f = (A1 * y1 + A2 * y2 + Asup * ysup + Acapa * ycapa) / ac_f   # C69
    ix_f = (ix + ac * (cg_f - cg) ** 2 + bf_eq * hs ** 3 / 12 + Asup * (ysup - cg_f) ** 2
            + bc_eq * capa ** 3 / 12 + Acapa * (ycapa - cg_f) ** 2)  # C70
    ws_f = ix_f / (h - cg_f)                                   # C72
    wi_f = ix_f / cg_f                                         # C73

    # --- Cargas
    vao = e.vao
    pp_viga = 2.5 * ac / 100 ** 2                              # C75
    M_pp = (pp_viga * vao ** 2 / 8) * 1000 * 100               # C76 kgfcm
    C48 = 1200 * 0.2 * e.h_par / 1000
    g1 = pp_laje * e.vao_laje / 2000 + pp_viga                 # C77
    cap = (capa + 1) * 25                                      # E39
    g2 = (cap + e.rev) * e.vao_laje / 2000 + C48 + 2.5 * Asup / 100 ** 2   # C78
    E78 = cap * e.vao_laje / 2000 + 2.5 * Asup / 100 ** 2
    q = e.acd * e.vao_laje / 2000                              # C79
    psi0, psi1, psi2 = USOS[e.uso]
    p1, p2 = e.pontuais[0], e.pontuais[1]
    x1, x2 = p1.x, p2.x

    # ELU
    qd = 1.3 * g1 + 1.4 * (g2 + q)                             # M77
    P1d = 1.3 * p1.g1 + 1.4 * (p1.g2 + p1.q)                   # I78
    P2d = 1.3 * p2.g1 + 1.4 * (p2.g2 + p2.q)                   # I79
    RE, RD, Xd, Msd = _msd_viga(qd, P1d, P2d, x1, x2, vao)     # P78, P79, X78, M78
    # Serviço
    _, _, _, M_cqp = _msd_viga(g1 + g2 + q * psi2, p1.g1 + p1.g2 + p1.q * psi2,
                               p2.g1 + p2.g2 + p2.q * psi2, x1, x2, vao)       # C86
    _, _, _, M_cf = _msd_viga(g1 + g2 + q * psi1, p1.g1 + p1.g2 + p1.q * psi1,
                              p2.g1 + p2.g2 + p2.q * psi1, x1, x2, vao)        # C89
    _, _, _, M_cr = _msd_viga(g1 + g2 + q, p1.g1 + p1.g2 + p1.q,
                              p2.g1 + p2.g2 + p2.q, x1, x2, vao)               # C92

    # --- Protensão
    TXp = (asp + F101) * 0.782 * 10 ** 4 / ac                  # C104
    C107 = G99
    C108 = yp
    C110 = G101
    C111 = C101
    H109 = -12 * fctmj
    H110 = 7 * fckj
    C113 = (C107 * (cg - C108) - C110 * (hinf - cg + C111)) / 100
    C114 = C113 * 1000 * 100
    H112 = (C107 + C110) * 1000 / ac - C114 / ws + M_pp / ws
    H113 = G99 * 1000 / ac + C114 / wi - M_pp / wi
    C115 = (C107 + C110) * 1000 / ac - C114 / ws
    C116 = (C107 + C110) * 1000 / ac + C114 / wi
    C117 = C107 * (1 - e.dpi) * 1000
    C118 = C110 * (1 - e.dps) * 1000
    C119 = C117 * (cg_f - C108) - C118 * (hinf - cg_f + C111)
    C121 = (C117 + C118) / ac_f - C119 / ws_f
    C122 = (C117 + C118) / ac_f + C119 / wi_f

    # --- ELS-F montagem
    C126 = (g1 + E78) * vao ** 2 / 8 * 1000 * 100
    C128 = 7 * e.fck_mt
    C129 = -fctf * 10 * (e.fck_mt / fck)
    C131 = C115 + C126 / ws
    C132 = C116 - C126 / wi

    # --- ELS-D / ELS-F serviço
    if e.caa in ("I", "II"):
        C137, H137 = M_cqp * 1e5, M_cf * 1e5
    elif e.caa in ("III", "IV"):
        C137, H137 = M_cf * 1e5, M_cr * 1e5
    else:
        raise ValueError("CAA inválida")
    C139 = H139 = 5 * fck
    C140 = 0
    H140 = -fctf * 10
    C142 = C121 + C137 / ws_f
    C143 = C122 - C137 / wi_f
    H142 = C121 + H137 / ws_f
    H143 = C122 - H137 / wi_f

    # --- Taxa passiva longitudinal
    TXs = (F151 + F153 + h / 10) * 0.785 * 10 ** 4 / ac        # C155

    # --- ELU flexão
    fcd_kgf = 8.5 * fck / 1.3
    G164 = (bc_eq + bf_eq) * capa
    G165 = bf_eq * (h - hinf - capa)

    def _bloco(Rp):
        Rs = F151 * 4347
        yeq = (Rp * yp + Rs * C151) / (Rp + Rs)
        acc = (Rp + Rs) / fcd_kgf
        if acc <= G164:
            y = acc / (bc_eq + bf_eq)
        elif acc <= G164 + G165:
            y = (acc - G164) / bf_eq
        else:
            y = (acc - G164 - G165) / bw
        x = y / 0.8
        if y <= hsup:
            M = acc * fcd_kgf * (h - yeq - y / 2)
        else:
            M = (hsup * bf * fcd_kgf * (h - yeq - hsup / 2)
                 + (acc - hsup * bf) * fcd_kgf * (h - yeq - y + (y - hsup) / 2))
        return yeq, acc, y, x, M

    C163 = asp * fpyd * 10
    C165, C166, C168, C169, C173 = _bloco(C163)
    C171 = 3.5 * (h - C169 - C165) / C169
    C174 = C173 / 1e5
    C179 = 0.9 * G99 * (1 - e.dpi) / (asp * 2)
    C181 = fpyd + (fptd - fpyd) * C179 / 25
    C182 = C181 * asp * 10
    C184, C185, C187, C188, C192 = _bloco(C182)
    C190 = 10 * C188 / (h - C184 - C188)
    C193 = C192 / 1e5
    if C171 <= 10:
        dominio, MRU = 3, C174
    elif C190 <= 3.5:
        dominio, MRU = 2, C193
    else:
        dominio, MRU = None, C174   # "ERRO de domínio"

    # --- ELU cisalhamento
    Vsd = max(RE, RD)                                          # C206
    av2 = 1 - fck / 250
    area_v = bf * hsup + bw * (hinf - yp)
    VRd2 = 0.27 * av2 * (fck * 10 / 1.3) * area_v / 1000       # C210
    Vc0 = 0.6 * (fcti * 10 / 1.3) * area_v / 1000              # C215
    Vsw = Vsd - Vc0
    Asw_calc = (Vsw * 100) / (0.9 * (h - yp) * 5 / 1.15) if Vsw > 0 else 0
    Asw_min = 0.2 * fctm / 500 * bw * 100
    Asw = max(Asw_calc, Asw_min)
    c_est = (2 * (h + bw) + bf + hinf) / 100
    peso_est = Asw * c_est * 0.782
    TXasw = peso_est / (ac / 1e4)                              # C228

    # --- Resumo / custo
    TX_passiva = TXs + TXasw                                   # C233
    TX_prot = TXp                                              # C235
    P230 = TX_passiva / 10
    Q230 = math.floor(P230)
    T230 = (Q230 + (1 if abs(P230 - Q230) > 0.4 else 0)) * 10
    T231 = vlookup_aprox(CUSTO_CA, T230)
    AC_m2 = ac / 1e4
    custo = AC_m2 * (T231 + TX_prot * 8.5) + 1.3 * AC_m2 * e.frete / 10 if T231 is not None else None

    checks = {
        "ato_sup": H112 >= H109,          # J112
        "ato_inf": H113 <= H110,          # J113
        "montagem_sup": C131 <= C128,     # E131
        "montagem_inf": C132 >= C129,     # E132
        "elsd_sup": C142 <= C139,         # E142
        "elsd_inf": C143 >= C140,         # E143
        "elsf_sup": H142 <= H139,         # J142
        "elsf_inf": H143 >= H140,         # J143
        "elu_flexao": MRU > Msd,          # B203
        "elu_biela": VRd2 > Vsd,          # B212
        "dominio": dominio is not None,   # B195
    }

    r.update(dict(
        eci=eci, ecs=ecs, fat_i=fat_i, fctm=fctm, fcti=fcti, fctf=fctf, fat_cp=fat_cp,
        hinf=hinf, hsup=hsup, ac=ac, cg=cg, ix=ix, ws=ws, wi=wi, cg_f=cg_f, ix_f=ix_f,
        pp_viga=pp_viga, g1=g1, g2=g2, q=q, Msd=Msd, RE=RE, RD=RD,
        M_cqp=M_cqp, M_cf=M_cf, M_cr=M_cr, asp=asp, yp=yp, Fpi=G99, TXp=TXp,
        H109=H109, H110=H110, H112=H112, H113=H113, C115=C115, C116=C116,
        C121=C121, C122=C122, C128=C128, C129=C129, C131=C131, C132=C132,
        C139=C139, C140=C140, H140=H140, C142=C142, C143=C143, H142=H142, H143=H143,
        TXs=TXs, C171=C171, C190=C190, dominio=dominio, MRU=MRU,
        Vsd=Vsd, VRd2=VRd2, Vc0=Vc0, Asw=Asw, TXasw=TXasw,
        TX_passiva=TX_passiva, TX_prot=TX_prot, custo=custo,
        checks=checks,
    ))
    return r
