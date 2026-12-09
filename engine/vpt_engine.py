"""Motor VP-T — réplica célula a célula da planilha `referencias/VIGA 00 - VPT 00X00.xlsx`
(aba "Viga T Protendida"). Etapa T2. Mapeamento completo em docs/02-planilha-VPT.md.

Regras:
- Cada variável traz a célula de origem; o resultado é um dicionário {célula: valor} (+ checks e apelidos).
- Não corrige fórmulas (suspeitas em docs/05 §VP-T).
- Arquivo independente: NÃO importa nada de vpl_engine.py (a VP-L é intocável — CLAUDE.md). Tabelas iguais às
  da VP-L são copiadas aqui.
- Unidades da planilha: cm, m, kgf, tf, tf·m, kgf·cm, kgf/cm², MPa.
"""
from __future__ import annotations

import functools
import math
import struct
from dataclasses import dataclass, field
from typing import List

# ----------------------------------------------------------------------------
# Tabelas internas da planilha
# ----------------------------------------------------------------------------
# N66:Q72 — modelo LP -> (PP kgf/m², espessura cm, apoio cm). ATENÇÃO: LP26,5 = 370 (VP-L usa 340).
# "0" = sem laje (linha N66:Q66 da planilha; número 0 em C67/C68 — docs/19, SL1).
LAJES_T = {
    "0": (0, 0, 0),
    "LP15": (250, 15, 8),
    "LP20": (290, 20, 10),
    "LP26,5": (370, 27, 14),
    "LP32": (420, 32, 16),
    "LP40": (490, 40, 20),
    "LP50": (650, 50, 25),
}
# M153:N155 (Ø cordoalha mm -> área cm²)
CORDOALHAS_T = {9.5: 0.555, 12.7: 0.99, 15.2: 1.4}
# O249:O255 (Ø barra mm)
BARRAS_T = [0, 10, 12.5, 16, 20, 25, 32]
# N348:O375 (taxa passiva arredondada -> custo R$/m³)
CUSTO_CA_T = [
    (40, 1659.864), (60, 1804.368), (70, 1876.656), (80, 1948.885), (90, 2021.161), (100, 2093.402),
    (110, 2165.654), (120, 2237.93), (130, 2310.206), (140, 2382.424), (150, 2454.7), (160, 2526.975),
    (170, 2599.251), (180, 2671.469), (190, 2743.745), (200, 2816.02), (210, 2888.262), (220, 2961.679),
    (230, 3032.766), (240, 3105.031), (250, 3177.294), (260, 3248.464), (270, 3321.824), (280, 3394.064),
    (290, 3466.328), (300, 3538.593), (310, 3610.228), (320, 3683.074),
]
# O99:O101 — textos da lista de uso -> (ψ1 E129, ψ2 G129)
USO_TXT_T = {
    "residencial": "Locais em que não há predominancia de pesos de equipamentos que permaneçam fixos por longos periodos de tempo, nem de elevadas concentrações de pessoas.",
    "comercial": "Locais em que há predominancia de pesos de equipamentos que permaneçam fixos por longos periodos de tempo, ou de elevadas concentrações de pessoas.",
    "garagem": "Bibliotecas, arquivos, oficinas e garagens.",
}
PSI_T = {"residencial": (0.4, 0.3), "comercial": (0.6, 0.4), "garagem": (0.7, 0.6)}

# Valor usado no lugar de "0 cordoalhas" para evitar #DIV/0! (mesma convenção da VP-L)
CORD_ZERO_T = 0.0001
# SL-e (usuário 2026-12-09): T sem laje dos dois lados com capa 0 → a planilha divide por a.cap = 0 (C109; #DIV/0!).
# O otimizador usa esta capa simbólica no lugar de 0 (como CORD_ZERO); a janela mostra 0. docs/19.
CAPA_ZERO_T = 0.001
N_PONTOS = 101   # colunas V…DR dos diagramas (x = 0 … vão, passo vão/100)


def area_barra(phi_mm: float) -> float:
    """P249:P255 = PI()*(Ø/10)^2/4."""
    return math.pi * (phi_mm / 10) ** 2 / 4


def _vlookup_aprox(tabela, chave):
    """VLOOKUP com correspondência aproximada (maior chave <= valor). None = #N/D."""
    res = None
    for k, v in tabela:
        if k <= chave:
            res = v
        else:
            break
    return res


# ----------------------------------------------------------------------------
# Entradas (valores padrão = o modelo salvo na planilha)
# ----------------------------------------------------------------------------
@dataclass
class CamadaCordT:
    n: float = 0.0
    phi: float = 12.7


@dataclass
class CamadaBarraT:
    ys: float = 0.0
    n: float = 0.0
    phi: float = 0.0


# ----------------------------------------------------------------------------
# Cargas pontuais — EXTENSÃO NOSSA (M2, usuário 2026-12-03; a planilha VP-T tem o bloco quebrado e ele não chega ao
# Msd/Vsd). Convenção da VP-L: ELU 1,3·G1 + 1,4·(G2 + Q); serviço G1 + G2 + ψ·Q. Viga BIAPOIADA (com engaste > 0 o
# efeito das pontuais continua biapoiado — aviso na leitura). Somadas ao M+ dos diagramas de 101 pontos e às reações
# (Vsd). Não entram na montagem. Sem pontuais o cálculo é o mesmo de antes, bit a bit (este código nem é chamado).
# ----------------------------------------------------------------------------
@dataclass
class CargaPontualT:
    x: float = 0.0     # m (posição a partir do apoio esquerdo)
    g1: float = 0.0    # tf (permanente — ELU ×1,3)
    g2: float = 0.0    # tf (permanente — ELU ×1,4)
    q: float = 0.0     # tf (acidental — ELU ×1,4; serviço ×ψ)


def _pontuais_ativas(e):
    return [p for p in e.pontuais if p.g1 != 0 or p.g2 != 0 or p.q != 0]


def _m_pontuais(xs, vao, cargas):
    """Momento de viga biapoiada das cargas [(P, a)] em cada x do diagrama."""
    out = []
    for x in xs:
        m = 0.0
        for P, a in cargas:
            m += P * (vao - a) * x / vao if x <= a else P * a * (vao - x) / vao
        out.append(m)
    return out


@dataclass
class EntradaVPT:
    caa: str = "II"              # C5
    vao: float = 9.1             # C6  m
    fck: float = 50              # C7  MPa
    fckj: float = 35             # C8  MPa
    fck_cp: float = 40           # C9  MPa (capa / moldado no local)
    cob: float = 3               # C10 cm
    es: float = 210000           # C13 MPa
    alfa_t: float = 1.5          # C18
    bw: float = 40               # C38 cm
    h1: float = 25               # C39 cm (alma = hinf)
    h2: float = 10               # C40 cm (mísula)
    h3: float = 15               # C41 cm (mesa)
    hc: float = 0                # C42 cm
    capa: float = 5              # C46 cm
    b_capa: float = 40           # C47 cm
    laje_e: str = "LP26,5"       # C67
    rev_e: float = 200           # F67 kgf/m²
    acd_e: float = 300           # G67 kgf/m²
    vao_laje_e: float = 9.6      # H67 m
    laje_d: str = "LP26,5"       # C68
    rev_d: float = 200           # F68
    acd_d: float = 300           # G68
    vao_laje_d: float = 6.6      # H68
    eng_e: float = 0             # C71
    eng_d: float = 0             # C72
    h_par: float = 0             # C81 m
    qm: float = 0                # C124 tf/m
    uso: str = "garagem"         # B128
    cord: List[CamadaCordT] = field(default_factory=lambda: [CamadaCordT(6, 12.7), CamadaCordT(3, 12.7), CamadaCordT(0, 15.2)])
    cord_sup: CamadaCordT = field(default_factory=lambda: CamadaCordT(0, 9.5))   # D158:E158
    fat_ps: float = 0.3          # N158
    fat_pi: float = 0.95         # C160
    pista: float = 100           # M162 m
    acomodacao: float = 6        # M163 mm
    pf: float = 0.21             # C180
    barras: List[CamadaBarraT] = field(default_factory=lambda: [CamadaBarraT(5, 2, 25), CamadaBarraT(12, 2, 20), CamadaBarraT(18, 0, 32)])
    barra_sup: CamadaBarraT = field(default_factory=lambda: CamadaBarraT(0, 2, 12.5))   # D193:E193 (ys = C193)
    fck_mt: float = 35           # H204 MPa
    sinf_lim_mt: float = 0       # C205 kgf/cm²
    sinf_lim_elsd: float = 0     # C223 kgf/cm²
    n_ram: float = 2             # C334
    frete: float = 0             # C354
    pontuais: List[CargaPontualT] = field(default_factory=lambda: [CargaPontualT(), CargaPontualT()])   # M2 (extensão)
    # SL-c (usuário 2026-12-08) — cargas distribuídas digitadas, EXTENSÃO NOSSA (a planilha T não tem as células; a I tem
    # C56:C58). Mesma convenção da I: g1 → C121, g2 → C123, q → C125. Padrão 0 = cálculo de antes, bit a bit (x + 0 = x).
    sc_g1: float = 0             # tf/m
    sc_g2: float = 0             # tf/m
    sc_q: float = 0              # tf/m


def _ulps(x: float) -> int:
    return struct.unpack("<q", struct.pack("<d", x))[0]


def _sub_excel(a: float, b: float) -> float:
    """a − b com a regra do Excel para subtração de números quase iguais: se a e b (mesmo sinal) distam
    até 7 ULPs, o Excel devolve 0 exato; a partir de 8 ULPs, a diferença normal. Regra medida no Excel 16
    em 1459 pares (0 exceções) — 2026-11-27. Sem isso, no apoio (x = vão) o m2 dá ±1e-13 em vez de 0 e o
    teste "m2 < 0" (linhas 123/118) muda — só afeta DT118/H47 (informativos)."""
    if a != b and (a > 0) == (b > 0) and abs(_ulps(a) - _ulps(b)) <= 7:
        return 0.0
    return a - b


@functools.lru_cache(maxsize=4096)
def _diagrama(vao, m_esq, r_esq2, carga_iso, r_iso, carga_hip, fator_hip):
    """Linhas de diagrama (V…DR). Devolve tuplas (x, m1, m2, M-, M+).
    Cache: os diagramas só dependem de cargas/vão/engaste (não da armadura) — o otimizador repete os mesmos
    argumentos milhares de vezes; função pura, resultado idêntico com ou sem cache.
    m1 = r_iso·x − carga_iso·x²/2 ; m2 = −m_esq + r_esq2·x − fator_hip·carga_hip·x²."""
    xs, m1s, m2s, mns, mps = [], [], [], [], []
    x = 0.0                                             # V120 = 0
    for i in range(N_PONTOS):
        if i > 0:
            x = x + vao / 100                           # W120 = V120 + vao/100 (soma acumulada, como no Excel)
        m1 = r_iso * x - carga_iso * x ** 2 / 2
        m2 = _sub_excel(-m_esq + r_esq2 * x, fator_hip * carga_hip * x ** 2)
        mneg = m2 if m2 < 0 else 0
        mpos = m1 if m2 < 0 else m2 + m1
        xs.append(x); m1s.append(m1); m2s.append(m2); mns.append(mneg); mps.append(mpos)
    return tuple(xs), tuple(m1s), tuple(m2s), tuple(mns), tuple(mps)


def calcular(e: EntradaVPT) -> dict:
    R = {}
    fck, fckj, fck_cp = e.fck, e.fckj, e.fck_cp

    # ---------------- materiais (C11–C32)
    eci = (5600 * fck ** 0.5 if fck <= 50 else (21500 * (fck / 10 + 1.25) ** (1 / 3) if fck <= 90 else 0))   # C11
    ecs = eci * (0.8 + 0.2 * fck / 80)                                                                       # C12
    fat_i = e.es / eci                                                                                       # C14
    fctm = 0.3 * fck ** (2 / 3)                                                                              # C15
    fcti = fctm * 0.7                                                                                        # C16
    fctf = fcti * e.alfa_t                                                                                   # C19
    # C21: o 2º ramo testa fck (não fck.cp) — reproduzido como está (docs/05)
    eci_cp = (5600 * fck_cp ** 0.5 if fck_cp <= 50 else (21500 * (fck_cp / 10 + 1.25) ** (1 / 3) if fck <= 90 else 0))
    ecs_cp = eci_cp * (0.8 + 0.2 * fck_cp / 80)                                                              # C22
    fat_cp = ecs_cp / ecs                                                                                    # C23
    eci_j = (((fckj / fck) ** 0.5) * eci if fck <= 50 else (((fckj / fck) ** 0.3) * eci if fck <= 90 else 0))  # C26
    fctmj = 0.3 * fckj ** (2 / 3)                                                                            # C27
    acs_j = e.es / eci_j                                                                                     # C30
    fptd = 1900 / 1.15                                                                                       # C31
    fpyd = 1710 / 1.15                                                                                       # C32
    R.update(C11=eci, C12=ecs, C14=fat_i, C15=fctm, C16=fcti, C19=fctf, C21=eci_cp, C22=ecs_cp, C23=fat_cp,
             C26=eci_j, C27=fctmj, C30=acs_j, C31=fptd, C32=fpyd)

    # ---------------- lajes (C67:L70)
    pp_e, lp1, be = LAJES_T[e.laje_e]          # D67, L67 (lp.1), C35 (be)
    pp_d, lp2, bd = LAJES_T[e.laje_d]          # D68, L68 (lp.2), C36 (bd)
    E67 = E68 = (e.capa + 1) * 25              # E67/E68 capa das lajes kgf/m²
    L70 = max(lp1, lp2)                         # LARGE(L67:L68,1)
    R.update(D67=pp_e, D68=pp_d, L67=lp1, L68=lp2, C35=be, C36=bd, E67=E67, E68=E68, L70=L70)

    # ---------------- geometria (C34–C47, C84–C88)
    bw, h1, h2, h3, hc, capa = e.bw, e.h1, e.h2, e.h3, e.hc, e.capa
    bf = bw + 40 - be - bd                      # C34
    bf_m = bf / 100                             # F34 (bf.)
    h4 = abs(lp1 - lp2)                         # C43
    hv = h1 + h2 + h3 + h4 + hc                 # C44 (h.v = h.p = hsup)
    h = h1 + h2 + h3 + L70 + capa               # C45
    hs = min(lp1, lp2) - hc                     # C84
    h_e = h3 + h4 if lp1 < lp2 else h3          # C85
    h_d = h3 + h4 if lp2 < lp1 else h3          # C86
    bs1 = bw + 20                               # C87
    bs = bw + 40                                # C88
    R.update(C34=bf, F34=bf_m, C43=h4, C44=hv, C45=h, C84=hs, C85=h_e, C86=h_d, C87=bs1, C88=bs)

    # ---------------- cordoalhas (C153:G158)
    c = e.cord
    C153 = e.cob + 1 + c[0].phi / 20
    C154 = C153 + 4
    C155 = C154 + 4
    yc = [C153, C154, C155]
    F15x = [CORDOALHAS_T[k.phi] * k.n for k in c]                # F153:F155
    G15x = [f * 15.2 * e.fat_pi for f in F15x]                   # G153:G155
    asp = F15x[0] + F15x[1] + F15x[2]                            # F156
    yp = (F15x[0] * C153 + F15x[1] * C154 + F15x[2] * C155) / asp   # C156
    G156 = G15x[0] + G15x[1] + G15x[2]
    C158 = (e.cob + 1 + e.cord_sup.phi / 20) * -1
    F158 = CORDOALHAS_T[e.cord_sup.phi] * e.cord_sup.n
    G158 = F158 * 15.2 * e.fat_ps
    TXp = (asp + F158) * 0.782 * 10 ** 4                         # numerador de C161 (ac vem depois)
    R.update(C153=C153, C154=C154, C155=C155, F153=F15x[0], F154=F15x[1], F155=F15x[2],
             G153=G15x[0], G154=G15x[1], G155=G15x[2], F156=asp, C156=yp, G156=G156,
             C158=C158, F158=F158, G158=G158)

    # ---------------- barras (C188:F193)
    b = e.barras
    F18x = [area_barra(k.phi) * k.n for k in b]                  # F188:F190 (VLOOKUP exato na lista)
    as_i = F18x[0] + F18x[1] + F18x[2]                           # F191
    ys = (F18x[0] * b[0].ys + F18x[1] * b[1].ys + F18x[2] * b[2].ys) / as_i if as_i > 0 else 0   # C191
    ys_s = (e.cob + 0.8 + e.barra_sup.phi / 20) * -1             # C193
    as_s = area_barra(e.barra_sup.phi) * e.barra_sup.n           # F193
    R.update(F188=F18x[0], F189=F18x[1], F190=F18x[2], F191=as_i, C191=ys, C193=ys_s, F193=as_s)

    # ---------------- seção pré-moldada (C90:C101)
    a0 = hc * bw                                                 # C90
    a1 = bs1 * h4                                                # C91
    a2 = bs * h3                                                 # C92
    a3 = 0.5 * (bw + bs) * h2                                    # C93
    a4 = bw * h1                                                 # C94
    ac = a0 + a1 + a2 + a3 + a4                                  # C95
    cg0 = hv - 0.5 * hc                                          # E90
    cg1 = hv - hc - 0.5 * h4                                     # E91
    cg2 = h1 + h2 + 0.5 * h3                                     # E92
    cg3 = h1 + h2 * (2 * bs + bw) / (3 * (bs + bw))              # E93
    cg4 = 0.5 * h1                                               # E94
    cg = ((a0 * cg0 + a1 * cg1 + a2 * cg2 + a3 * cg3 + a4 * cg4 + as_i * (fat_i - 1) * ys
           + as_s * (fat_i - 1) * (hv + ys_s)) / (ac + (fat_i - 1) * (as_i + as_s)))   # C97
    G90 = bw * hc ** 3 + a0 * (cg0 - cg) ** 2                    # sem /12 — como na planilha
    G91 = bs1 * h4 ** 3 / 12 + a1 * (cg - cg1) ** 2
    G92 = bs * h3 ** 3 / 12 + a2 * (cg - cg2) ** 2
    G93 = h2 ** 3 * (bw ** 2 + 4 * bw * bs + bs ** 2) / (36 * (bw + bs)) + a3 * (cg - cg3) ** 2
    G94 = bw * h1 ** 3 / 12 + a4 * (cg - cg4) ** 2
    G95 = as_i * (fat_i - 1) * (cg - ys) ** 2 + as_s * (fat_i - 1) * (hv + ys_s - cg) ** 2
    ix = G90 + G91 + G92 + G93 + G94 + G95                       # C98 = SUM(G90:H95)
    ws = ix / (hv - cg)                                          # C100
    wi = ix / cg                                                 # C101
    R.update(C90=a0, C91=a1, C92=a2, C93=a3, C94=a4, C95=ac, E90=cg0, E91=cg1, E92=cg2, E93=cg3, E94=cg4,
             C97=cg, G90=G90, G91=G91, G92=G92, G93=G93, G94=G94, G95=G95, C98=ix, C100=ws, C101=wi)

    # ---------------- seção composta (C103:C117)
    b_capa_eq = e.b_capa * fat_cp                                # C103
    bf_eq = bf * fat_cp                                          # C104
    a_capa = b_capa_eq * capa                                    # C106
    a_sup = bf_eq * hs                                           # C107
    cg_capa = h - capa / 2                                       # E106
    cg_sup = h - capa - hs / 2                                   # E107
    a_cap = a_capa + a_sup - a0                                  # C109
    cg_cap = (a_capa * cg_capa + a_sup * cg_sup - a0 * cg0) / a_cap   # E109
    ac_f = ac + a_cap                                            # C111
    cg_f = (ac * cg + a_cap * cg_cap) / ac_f                     # C112
    G106 = b_capa_eq * capa ** 3 / 12 + a_capa * (cg_capa - cg_f) ** 2
    G107 = bf_eq * hs ** 3 / 12 + a_sup * (cg_sup - cg_f) ** 2
    G108 = bw * hc ** 3 + a0 * (cg0 - cg_f) ** 2
    ix_cap = G106 + G107 - G108                                  # G109
    ix_f = ix + ac * (cg_f - cg) ** 2 + ix_cap                   # C113
    ws_f = ix_f / (h - cg_f)                                     # C115
    ws_f1 = ix_f / (hv - cg_f)                                   # C116
    wi_f = ix_f / cg_f                                           # C117
    R.update(C103=b_capa_eq, C104=bf_eq, C106=a_capa, C107=a_sup, E106=cg_capa, E107=cg_sup, C109=a_cap,
             E109=cg_cap, C111=ac_f, C112=cg_f, G106=G106, G107=G107, G108=G108, G109=ix_cap, C113=ix_f,
             C115=ws_f, C116=ws_f1, C117=wi_f)

    TXp = TXp / ac                                               # C161
    R["C161"] = TXp

    # ---------------- cargas (C82, C119:C125)
    C82 = 1200 * 0.2 * e.h_par / 1000
    pp_viga = 2.5 * ac / 100 ** 2                                # C119
    C120 = (pp_viga * e.vao ** 2 / 8) * 10 ** 5                  # kgf·cm
    E120 = C120 / 1000                                           # tf·cm
    g1 = (pp_e * e.vao_laje_e + pp_d * e.vao_laje_d) / 2000 + pp_viga + e.sc_g1       # C121 (+ SL-c)
    g2 = (E67 * e.vao_laje_e + E68 * e.vao_laje_d) / 2000 + (bf * (capa + hs) - a0) * 2.5 / 10000   # C122
    g3 = (e.rev_e * 0.5 * (e.vao_laje_e + bf_m) + e.rev_d * 0.5 * (e.vao_laje_d + bf_m)) / 1000 + C82 + e.sc_g2   # C123 (+ SL-c)
    qm = e.qm                                                    # C124
    q = (e.acd_e * e.vao_laje_e + e.acd_d * e.vao_laje_d) / 2000 + bf_m * (e.acd_e + e.acd_d) / 2000 + e.sc_q   # C125 (+ SL-c)
    psi1, psi2 = PSI_T[e.uso]                                    # E129, G129
    R.update(C82=C82, C119=pp_viga, C120=C120, E120=E120, C121=g1, C122=g2, C123=g3, C124=qm, C125=q,
             E129=psi1, G129=psi2)

    vao = e.vao
    # ---------------- ELU (linhas 118–125)
    N118 = (g1 + g2 + qm) * vao ** 2 / 8
    N119 = N118 * 1000 * 100
    m_e = (0 if e.eng_e == 0 else (e.eng_e * 1.4 * (g3 + q) * vao ** 2 / 8 if e.eng_d == 0
                                   else e.eng_e * 1.4 * (g3 + q) * vao ** 2 / 12))           # N121
    m_d = (0 if e.eng_d == 0 else (e.eng_d * 1.4 * (g3 + q) * vao ** 2 / 8 if e.eng_e == 0
                                   else e.eng_d * 1.4 * (g3 + q) * vao ** 2 / 12))           # N122
    Q121 = (m_e - m_d + 0.7 * (g3 + q) * vao ** 2) / vao        # R.E2
    Q122 = (-m_e + m_d + 0.7 * (g3 + q) * vao ** 2) / vao       # R.D2
    Q123 = vao * (1.3 * g1 + 1.4 * g2) / 2                      # R.E1
    Q124 = vao * (1.3 * g1 + 1.4 * g2) / 2                      # R.D1
    xs, _, _, mneg, mpos = _diagrama(vao, m_e, Q121, 1.3 * g1 + 1.4 * g2, Q123, g3 + q, 0.7)
    pts = _pontuais_ativas(e)                                    # M2 (extensão)
    if pts:
        pd = [(1.3 * p.g1 + 1.4 * (p.g2 + p.q), p.x) for p in pts]
        Msd = max(a + b for a, b in zip(mpos, _m_pontuais(xs, vao, pd)))
    else:
        Msd = max(mpos)                                          # N123
    if pts:
        RpE = sum(P * (vao - a) / vao for P, a in pd)
        RpD = sum(P * a / vao for P, a in pd)
        Q125 = max(Q121 + RpE, Q122 + RpD) + Q123                # Vsd com as pontuais (M2)
        R.update(PONT_RE=RpE, PONT_RD=RpD)
    else:
        Q125 = max(Q121, Q122) + Q123                            # Vsd
    DT118 = sum(vao / 100 if mn == 0 else 0 for mn in mneg) * 20 + bf
    H47 = math.floor(DT118) if DT118 >= 0 else math.ceil(DT118)  # ROUNDDOWN(…,0)
    R.update(N118=N118, N119=N119, N121=m_e, N122=m_d, Q121=Q121, Q122=Q122, Q123=Q123, Q124=Q124,
             N123=Msd, Q125=Q125, DT118=DT118, H47=H47, C75=-m_e, C76=-m_d, C77=Msd,
             G75=Q121 + Q123, G76=Q122 + Q124)

    # ---------------- ELS (CQP 131–135, CF 137–141, CR 143–147)
    def _els(carga_hip, psi=1.0):
        g12 = g1 + g2                                            # D132/D138/D144
        n_e = (0 if e.eng_e == 0 else (e.eng_e * carga_hip * vao ** 2 / 8 if e.eng_d == 0
                                       else e.eng_e * carga_hip * vao ** 2 / 12))
        n_d = (0 if e.eng_d == 0 else (e.eng_d * carga_hip * vao ** 2 / 8 if e.eng_e == 0
                                       else e.eng_d * carga_hip * vao ** 2 / 12))
        r_e2 = (n_e - n_d + carga_hip * vao ** 2 / 2) / vao      # Q132
        r_e1 = vao * g12 / 2                                     # Q134
        xs_, _, _, _, mp = _diagrama(vao, n_e, r_e2, g12, r_e1, carga_hip, 0.5)
        if pts:                                                  # M2: G1 + G2 + ψ·Q, biapoiada
            mp = [a + b for a, b in zip(mp, _m_pontuais(xs_, vao, [(p.g1 + p.g2 + p.q * psi, p.x) for p in pts]))]
        return max(mp), n_e, n_d, r_e2, r_e1

    D133 = g3 + q * psi2
    D139 = g3 + q * psi1
    D145 = g3 + q
    N134, N132, N133, Q132, Q134 = _els(D133, psi2)
    N140, N138, N139, Q138, Q140 = _els(D139, psi1)
    N146, N144, N145, Q144, Q146 = _els(D145, 1.0)
    D135, D141, D147 = N134 * 1000 * 100, N140 * 1000 * 100, N146 * 1000 * 100
    R.update(D132=g1 + g2, D133=D133, D139=D139, D145=D145, N132=N132, N133=N133, Q132=Q132, Q134=Q134,
             N134=N134, N138=N138, N139=N139, Q138=Q138, Q140=Q140, N140=N140, N144=N144, N145=N145,
             Q144=Q144, Q146=Q146, N146=N146, D134=N134, D135=D135, D140=N140, D141=D141, D146=N146, D147=D147)

    # ---------------- protensão (C160:C183, M162:M168)
    M164 = e.acomodacao / 1000 / e.pista
    M165 = -(15.2 * e.fat_pi) * M164
    C167 = hv - cg + C158                                        # ep.sup
    M166 = -acs_j * ((G156 + G158) / ac + G156 * (cg - yp) ** 2 / ix - (E120 + G158 * C167) * (cg - yp) / ix)
    M167 = M166 + M165
    M168 = M167 / -(15.2 * e.fat_pi)
    dpi = M168                                                   # C169
    C164 = (1 - dpi) * G156                                      # Fpi
    C165 = cg - yp                                               # ep.inf
    C166 = (1 - dpi) * G158                                      # Fps
    H166 = -12 * fctmj
    H167 = 7 * fckj
    C170 = (C164 * C165 - C166 * C167) / 100                     # Mp.ato tf·m
    C172 = C170 * 1000 * 100
    H169 = (C164 + C166) * 1000 / ac - C172 / ws + C120 / ws    # σsup ato
    H170 = (C164 + C166) * 1000 / ac + C172 / wi - C120 / wi    # σinf ato
    C173 = (C164 + C166) * 1000
    C174 = C173 / ac - C172 / ws
    C175 = C173 / ac + C172 / wi
    C177 = G156 * (1 - e.pf) * 1000
    C178 = G158 * (1 - e.pf) * 1000
    mpf = C177 * C165 - C178 * C167                              # C179
    C182 = (C177 + C178) / ac - mpf / ws
    C183 = (C177 + C178) / ac + mpf / wi
    R.update(M164=M164, M165=M165, M166=M166, M167=M167, M168=M168, C169=dpi, C164=C164, C165=C165,
             C166=C166, C167=C167, H166=H166, H167=H167, C170=C170, C172=C172, H169=H169, H170=H170,
             C173=C173, C174=C174, C175=C175, C177=C177, C178=C178, C179=mpf, C182=C182, C183=C183)

    # ---------------- taxa longitudinal (C195)
    TXs = (as_i + as_s + h / 10) * 0.785 * 10 ** 4 / ac
    R["C195"] = TXs

    # ---------------- montagem ELS-F (C200:C208)
    C200 = N119
    C201 = C200 / ws
    C202 = -C200 / wi
    C204 = 7 * e.fck_mt
    C205 = e.sinf_lim_mt
    C207 = C174 + C201
    C208 = C175 + C202
    R.update(C200=C200, C201=C201, C202=C202, C204=C204, C205=C205, C207=C207, C208=C208)

    # ---------------- ELS em serviço (C216:H228)
    if e.caa in ("I", "II"):
        C216, H216 = D135, D141
    elif e.caa in ("III", "IV"):
        C216, H216 = D141, D147
    else:
        raise ValueError(f"CAA inválida: {e.caa!r} (Erro CAA)")
    C217 = _sub_excel(C216, C200)   # sem laje: momento de serviço ≈ da fase pré-moldada → 0 exato como o Excel (SL2)
    H217 = _sub_excel(H216, C200)
    C218, H218 = C217 / ws_f, H217 / ws_f
    C219, H219 = C217 / ws_f1, H217 / ws_f1
    C220, H220 = -C217 / wi_f, -H217 / wi_f
    C222 = H222 = 5 * fck
    C223 = e.sinf_lim_elsd
    H223 = -fctf * 10
    C225, H225 = C218, H218
    C226, H226 = C219, H219
    C227 = C182 + C201 + C219
    H227 = C182 + C201 + H219
    C228 = C183 + C202 + C220
    H228 = C183 + C202 + H220
    R.update(C216=C216, H216=H216, C217=C217, H217=H217, C218=C218, H218=H218, C219=C219, H219=H219,
             C220=C220, H220=H220, C222=C222, H222=H222, C223=C223, H223=H223, C225=C225, H225=H225,
             C226=C226, H226=H226, C227=C227, H227=H227, C228=C228, H228=H228)

    # ---------------- ELU flexão (C248:C310)
    fat_a3 = (bs - bw) / h2                                      # J270
    sig3 = 8.5 * fck / 1.4
    sig2 = 8.5 * fck / 1.3

    def _y(acc):                                                 # C273 / C292
        if acc <= a_capa:
            return acc / b_capa_eq
        if acc <= a_capa + a_sup:
            return capa + (acc - a_capa) / bf_eq
        if acc <= a_capa + a_sup + a1:
            return capa + hs + (acc - a_capa - a_sup) / bs1
        if acc <= a_capa + a_sup + a1 + a2:
            return capa + hs + h4 + (acc - a_capa - a_sup - a1) / bs
        if acc <= a_capa + a_sup + a1 + a2 + a3:
            disc = bs ** 2 - 2 * fat_a3 * (acc - a_capa - a_sup - a1 - a2)
            if disc < 0:
                raise ValueError("#NUM! (raiz negativa no bloco de compressão da mísula, C273/C292)")
            return capa + hs + h4 + h3 + (-bs + disc ** 0.5) / -fat_a3
        return capa + hs + h4 + h3 + h2 + (acc - a_capa - a_sup - a1 - a2 - a3) / bw

    def _mru(acc, y, ys_eq, mr):                                 # C278 / C297 (mr.* calculados com ys.3)
        mr1, mr2, mr3, mr4, mr5 = mr
        if y <= capa:
            return acc * sig3 * (h - ys_eq - y / 2)
        if y <= capa + hs:
            return mr1 + (acc - a_capa) * sig3 * (h - ys_eq - capa - (y - capa) / 2)
        if y <= capa + hs + h4:
            return mr1 + mr2 + (acc - a_capa - a_sup) * sig2 * (hv - ys_eq - (y - capa - hs) / 2)
        if y <= capa + hs + h4 + h3:
            return mr1 + mr2 + mr3 + (acc - a_capa - a_sup - a1) * sig2 * (hv - ys_eq - h4 - (y - capa - hs - h4) / 2)
        if y <= capa + hs + h4 + h3 + h2:
            return (mr1 + mr2 + mr3 + mr4 + (acc - a_capa - a_sup - a1 - a2) * sig2
                    * (hv - ys_eq - h4 - h3 - (y - capa - hs - h4 - h3) / 2))
        return (mr1 + mr2 + mr3 + mr4 + mr5 + (acc - a_capa - a_sup - a1 - a2 - a3) * sig2
                * (h1 - ys_eq - (y - capa - hs - h4 - h3 - h2) / 2))

    # domínio 3
    C268 = asp * fpyd * 10
    C269 = as_i * 4347
    ys3 = (C268 * yp + C269 * ys) / (C268 + C269)                # C270
    acc3 = (C268 + C269) / sig3                                  # C271
    y3 = _y(acc3)                                                # C273
    x3 = y3 / 0.8                                                # C274
    C276 = 3.5 * (h - x3 - ys3) / x3
    mr = (a_capa * sig3 * (cg_capa - ys3),                       # H279
          a_sup * sig3 * (cg_sup - ys3),                         # H280
          a1 * sig2 * (cg1 - ys3),                               # H281
          a2 * sig2 * (cg2 - ys3),                               # H282
          a3 * sig2 * (cg3 - ys3))                               # H283
    C278 = _mru(acc3, y3, ys3, mr)
    C279 = C278 / 100 / 1000
    # domínio 2 (pré-alongamento)
    C284 = 0.9 * G156 * (1 - dpi) / (asp * 2)
    C286 = fpyd + (fptd - fpyd) * C284 / 25
    C287 = C286 * asp * 10
    C288 = as_i * 4347
    ys2 = (C287 * yp + C288 * ys) / (C287 + C288)                # C289
    acc2 = (C287 + C288) / sig2                                  # C290
    y2 = _y(acc2)                                                # C292
    x2 = y2 / 0.8                                                # C293
    C295 = 10 * x2 / (h - ys2 - x2)
    C297 = _mru(acc2, y2, ys2, mr)
    C298 = C297 / 100 / 1000
    MRU = C279 if C276 <= 10 else (C298 if C295 <= 3.5 else C279)   # C307
    Msd_elu = Msd                                                # C248 = N123
    H289 = x3 if C276 <= 10 else x2
    H290 = h - ys3
    H291 = H289 / H290
    R.update(J270=fat_a3, C268=C268, C269=C269, C270=ys3, C271=acc3, C273=y3, C274=x3, C276=C276,
             H279=mr[0], H280=mr[1], H281=mr[2], H282=mr[3], H283=mr[4], C278=C278, C279=C279,
             C284=C284, C286=C286, C287=C287, C288=C288, C289=ys2, C290=acc2, C292=y2, C293=x2, C295=C295,
             C297=C297, C298=C298, C307=MRU, C248=Msd_elu, C308=MRU / Msd_elu, H289=H289, H290=H290, H291=H291)

    if H291 > 0.45:
        txt_dom = "Para a armadura imposta, o x/d é superior a 0,45 apresentando ruptura frágil"
    elif C276 <= 10:
        txt_dom = "Para a armadura imposta a seção da viga se encontra no domínio III de ruptura"
    elif C295 <= 3.5:
        txt_dom = "Para a armadura imposta a seção da viga se encontra no domínio II de ruptura"
    else:
        txt_dom = "ERRO de domínio, verificar situação"
    R["B300"] = txt_dom

    # ---------------- cisalhamento (C315:C339)
    vsd = Q125                                                   # C315
    av2 = 1 - fck / 250                                          # C317
    VRd2 = 0.27 * av2 * ((fck * 10 / 1.3) * (bw * hv - bw * yp) / 1000 + (fck_cp * 10 / 1.4) * (bf_eq * hs) / 1000)  # C319
    Vc0 = 0.6 * ((fcti * 10 / 1.3) * (ac - bw * yp) + (fcti * 10 / 1.4) * ((hs + capa) * bf_eq)) / 1000             # C323
    Vsw = vsd - Vc0                                              # C326
    Asw_calc = (Vsw * 100) / (0.9 * (h - yp) * 5 / 1.15) if Vsw > 0 else 0   # C328
    rsw = 0.2 * fctm / 500                                       # C329
    Asw_min = rsw * bw * 100                                     # C330
    Asw = Asw_calc if Asw_calc > Asw_min else Asw_min            # C332
    c_est = (2 * (h + bw)) / 100                                 # C335
    c_est_aba = (2 * bs + h_e + h_d) / 100                       # C336
    peso = ((Asw / e.n_ram) * c_est + 3.35 * c_est_aba) * 0.782  # C337
    TXasw = peso / (ac / 100 / 100)                              # C339
    R.update(C315=vsd, C317=av2, C319=VRd2, C323=Vc0, C326=Vsw, C328=Asw_calc, C329=rsw, C330=Asw_min,
             C332=Asw, C335=c_est, C336=c_est_aba, C337=peso, C339=TXasw)
    R["B310"] = ("A viga está atendendo as condições de segurança para o momento solicitante."
                 if MRU > Msd_elu else "Redimensionar")
    R["B321"] = ("A biela comprimida resiste ao esforço cortente solicitante de cálculo."
                 if VRd2 > vsd else "Redimensionar!")

    # ---------------- resumo / custo (C344:C352)
    TX_passiva = TXs + TXasw                                     # C344
    TX_prot = TXp                                                # C346
    M344 = TX_passiva / 10
    N344 = math.floor(M344) if M344 >= 0 else math.ceil(M344)    # ROUNDDOWN
    O344 = ((M344 - N344) ** 2) ** 0.5
    P344 = 1 if O344 > 0.4 else 0
    Q344 = (N344 + P344) * 10
    Q345 = _vlookup_aprox(CUSTO_CA_T, Q344)                       # None = #N/D
    ac_m2 = ac / 100 / 100                                       # C348
    custo = ac_m2 * (Q345 + TX_prot * 8.5) + 1.3 * ac_m2 * e.frete / 10 if Q345 is not None else None   # C352
    R.update(C344=TX_passiva, C346=TX_prot, Q344=Q344, Q345=Q345, C348=ac_m2, C352=custo)

    ok = "Tensão ok"
    texto = {
        "J169": ok if H169 >= H166 else "Excede",
        "J170": ok if H170 <= H167 else "Excede",
        "E207": ok if C207 <= C204 else "Excede",
        "E208": ok if C208 >= C205 else "Excede",
        "E225": ok if C225 <= C222 else "Excede",
        "E226": ok if C226 <= C222 else "Excede",
        "E227": ok if C227 <= C222 else "Excede",
        "E228": ok if C228 >= C223 else "Excede",
        "J225": ok if H225 <= H222 else "Excede",
        "J226": ok if H226 <= H222 else "Excede",
        "J227": ok if H227 <= H222 else "Excede",
        "J228": ok if H228 >= H223 else "Excede",
    }
    R.update(texto)
    R["checks"] = {
        "ato_sup": texto["J169"] == ok,
        "ato_inf": texto["J170"] == ok,
        "montagem_sup": texto["E207"] == ok,
        "montagem_inf": texto["E208"] == ok,
        "elsd_sup_capa": texto["E225"] == ok,
        "elsd_sup_pre": texto["E226"] == ok,
        "elsd_sup_pre_total": texto["E227"] == ok,
        "elsd_inf": texto["E228"] == ok,          # substituída pela faixa RT2 no otimizador
        "elsf_sup_capa": texto["J225"] == ok,
        "elsf_sup_pre": texto["J226"] == ok,
        "elsf_sup_pre_total": texto["J227"] == ok,
        "elsf_inf": texto["J228"] == ok,          # substituída pela faixa RT2 no otimizador
        "dominio": txt_dom.startswith("Para a armadura imposta a seção"),
        "elu_flexao": MRU > Msd_elu,
        "elu_biela": VRd2 > vsd,
    }
    # apelidos legíveis
    R.update(Msd=Msd_elu, MRU=MRU, MRU_Msd=MRU / Msd_elu, Vsd=vsd, VRd2=VRd2, TX_passiva=TX_passiva,
             TX_prot=TX_prot, custo=custo, sigma_inf_elsd=C228, lim_faixa=H223, h=h, hv=hv)
    return R
