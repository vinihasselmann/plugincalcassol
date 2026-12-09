"""Motor VP-I — réplica célula a célula da planilha `referencias/VIGA 01 - VPI 50X90.xlsx`
(aba "Viga Protendida I"). Etapa I2. Mapeamento completo em docs/02-planilha-VPI.md.

Regras:
- Cada variável traz a célula de origem; o resultado é um dicionário {célula: valor} (+ checks e apelidos).
- Não corrige fórmulas (suspeitas SI1–SI9 em docs/05 §VP-I).
- Arquivo independente: NÃO importa nada de vpl_engine.py nem de vpt_engine.py (VP-L e VP-T intocáveis).
  Tabelas/funções iguais às da VP-T são copiadas aqui.
- Ordem das operações = a das fórmulas do Excel (paridade bit a bit; ex.: g.3 e q têm a mesma álgebra da T,
  mas outra ordem de operações).
- Unidades da planilha: cm, m, kgf, tf, tf·m, kgf·cm, kgf/cm², MPa.
"""
from __future__ import annotations

import functools
import math
import struct
from dataclasses import dataclass, field
from typing import List

# ----------------------------------------------------------------------------
# Tabelas internas da planilha (iguais às da VP-T — copiadas)
# ----------------------------------------------------------------------------
# N62:Q68 — modelo LP -> (PP kgf/m², espessura cm, apoio cm)
# "0" = sem laje (linha N62:Q62 da planilha; número 0 em C63/C64 — docs/19, SL1).
LAJES_I = {
    "0": (0, 0, 0),
    "LP15": (250, 15, 8),
    "LP20": (290, 20, 10),
    "LP26,5": (370, 27, 14),
    "LP32": (420, 32, 16),
    "LP40": (490, 40, 20),
    "LP50": (650, 50, 25),
}
# M147:N149 (Ø cordoalha mm -> área cm²)
CORDOALHAS_I = {9.5: 0.555, 12.7: 0.99, 15.2: 1.4}
# O242:O248 (Ø barra mm)
BARRAS_I = [0, 10, 12.5, 16, 20, 25, 32]
# O92:O94 — textos da lista de uso (B121) -> (ψ1 E122, ψ2 G122)
USO_TXT_I = {
    "residencial": "Locais em que não há predominancia de pesos de equipamentos que permaneçam fixos por longos periodos de tempo, nem de elevadas concentrações de pessoas.",
    "comercial": "Locais em que há predominancia de pesos de equipamentos que permaneçam fixos por longos periodos de tempo, ou de elevadas concentrações de pessoas.",
    "garagem": "Bibliotecas, arquivos, oficinas e garagens.",
}
PSI_I = {"residencial": (0.4, 0.3), "comercial": (0.6, 0.4), "garagem": (0.7, 0.6)}

# Valor usado no lugar de "0 cordoalhas" para evitar #DIV/0! (mesma convenção da VP-L/VP-T)
CORD_ZERO_I = 0.0001
N_PONTOS = 101   # colunas V…DR dos diagramas (x = 0 … vão, passo vão/100)


def area_barra(phi_mm: float) -> float:
    """P242:P248 = PI()*(Ø/10)^2/4."""
    return math.pi * (phi_mm / 10) ** 2 / 4


# ----------------------------------------------------------------------------
# Entradas (valores padrão = o caso salvo na planilha: VIGA 01, I3-90x50)
# ----------------------------------------------------------------------------
@dataclass
class CamadaCordI:
    n: float = 0.0
    phi: float = 12.7


@dataclass
class CamadaBarraI:
    ys: float = 0.0
    n: float = 0.0
    phi: float = 0.0


# ----------------------------------------------------------------------------
# Cargas pontuais — EXTENSÃO NOSSA (M2, usuário 2026-12-03; a planilha VP-I tem o bloco quebrado e ele não chega ao
# Msd/Vsd). Convenção da VP-L: ELU 1,3·G1 + 1,4·(G2 + Q); serviço G1 + G2 + ψ·Q. Viga BIAPOIADA (com engaste > 0 o
# efeito das pontuais continua biapoiado — aviso na leitura). Somadas ao M+ dos diagramas de 101 pontos e às reações
# (Vsd). Não entram na montagem. Sem pontuais o cálculo é o mesmo de antes, bit a bit (este código nem é chamado).
# ----------------------------------------------------------------------------
@dataclass
class CargaPontualI:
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
class EntradaVPI:
    caa: str = "II"              # C5
    vao: float = 9.5             # C6  m
    fck: float = 50              # C7  MPa
    fckj: float = 35             # C8  MPa
    fck_cp: float = 40           # C9  MPa (capa / moldado no local)
    cob: float = 2.5             # C10 cm
    es: float = 210000           # C13 MPa
    alfa_sec: float = 1.3        # C19
    bs: float = 50               # C41 cm (mesa superior)
    bw: float = 50               # C42 cm (mesa inferior = b do catálogo)
    ba: float = 20               # C43 cm (alma)
    h1: float = 10               # C44 cm
    h2: float = 8                # C45 cm
    h3: float = 54               # C46 cm
    h4: float = 8                # C47 cm
    h5: float = 10               # C48 cm
    capa: float = 10             # C51 cm
    b_capa: float = 170          # C52 cm
    sc_g1: float = 0             # C56 tf/m
    sc_g2: float = 0             # C57 tf/m
    sc_q: float = 0              # C58 tf/m
    laje_e: str = "LP20"         # C63
    rev_e: float = 200           # F63 kgf/m²
    acd_e: float = 800           # G63 kgf/m²
    vao_laje_e: float = 7.8      # H63 m
    laje_d: str = "LP20"         # C64
    rev_d: float = 200           # F64
    acd_d: float = 800           # G64
    vao_laje_d: float = 7.8      # H64
    eng_e: float = 0             # C67
    eng_d: float = 0             # C68
    h_par: float = 0             # C76 m
    qm: float = 0                # C115 tf/m
    uso: str = "comercial"       # B121
    cord: List[CamadaCordI] = field(default_factory=lambda: [CamadaCordI(8, 12.7), CamadaCordI(3, 12.7), CamadaCordI(0, 12.7)])
    cord_sup: CamadaCordI = field(default_factory=lambda: CamadaCordI(2, 9.5))   # D152:E152
    fat_ps: float = 0.55         # O152 (_fps)
    fat_pi: float = 0.95         # C154 (_fpi)
    pista: float = 100           # N156 m
    acomodacao: float = 6        # N157 mm
    pf: float = 0.21             # C173
    barras: List[CamadaBarraI] = field(default_factory=lambda: [CamadaBarraI(4, 2, 25), CamadaBarraI(8, 0, 25), CamadaBarraI(15, 0, 32)])
    barra_sup: CamadaBarraI = field(default_factory=lambda: CamadaBarraI(0, 2, 10))   # D186:E186 (ys = C186)
    fck_mt: float = 35           # H197 MPa
    sinf_lim_mt: float = 0       # C198 kgf/cm²
    sinf_lim_elsd: float = 0     # C216 kgf/cm²
    n_ram: float = 2             # C329
    pontuais: List[CargaPontualI] = field(default_factory=lambda: [CargaPontualI(), CargaPontualI()])   # M2 (extensão)


# ----------------------------------------------------------------------------
# Diagramas (cópia da VP-T: mesmas fórmulas e discretização)
# ----------------------------------------------------------------------------
def _ulps(x: float) -> int:
    return struct.unpack("<q", struct.pack("<d", x))[0]


def _sub_excel(a: float, b: float) -> float:
    """a − b com a regra do Excel para números quase iguais (≤ 7 ULPs → 0 exato). Medida no Excel 16
    (2026-11-27, VP-T). No apoio (x = vão) o m2 dá 0 exato em vez de ±1e-13."""
    if a != b and (a > 0) == (b > 0) and abs(_ulps(a) - _ulps(b)) <= 7:
        return 0.0
    return a - b


@functools.lru_cache(maxsize=4096)
def _diagrama(vao, m_esq, r_esq2, carga_iso, r_iso, carga_hip, fator_hip):
    """Linhas de diagrama (V…DR). Devolve tuplas (x, m1, m2, M-, M+).
    m1 = r_iso·x − carga_iso·x²/2 ; m2 = −m_esq + r_esq2·x − fator_hip·carga_hip·x².
    (ELS: D·x²/2 = 0,5·D·x² bit a bit — multiplicar/dividir por 2 é exato.)"""
    xs, m1s, m2s, mns, mps = [], [], [], [], []
    x = 0.0                                             # V111 = 0
    for i in range(N_PONTOS):
        if i > 0:
            x = x + vao / 100                           # W111 = V111 + vao/100 (soma acumulada, como no Excel)
        m1 = r_iso * x - carga_iso * x ** 2 / 2
        m2 = _sub_excel(-m_esq + r_esq2 * x, fator_hip * carga_hip * x ** 2)
        mneg = m2 if m2 < 0 else 0
        mpos = m1 if m2 < 0 else m2 + m1
        xs.append(x); m1s.append(m1); m2s.append(m2); mns.append(mneg); mps.append(mpos)
    return tuple(xs), tuple(m1s), tuple(m2s), tuple(mns), tuple(mps)


def _engaste(eng_a, eng_b, carga, vao):
    """N112/N113/N125…: IF(eng=0,0,IF(outro=0,eng·carga·vão²/8,eng·carga·vão²/12))."""
    if eng_a == 0:
        return 0
    return eng_a * carga * vao ** 2 / 8 if eng_b == 0 else eng_a * carga * vao ** 2 / 12


def calcular(e: EntradaVPI) -> dict:
    R = {}
    fck, fckj, fck_cp = e.fck, e.fckj, e.fck_cp

    # ---------------- materiais (C11–C35)
    eci = (5600 * fck ** 0.5 if fck <= 50 else (21500 * (fck / 10 + 1.25) ** (1 / 3) if fck <= 90 else 0))   # C11
    ecs = eci * (0.8 + 0.2 * fck / 80)                                                                       # C12
    fat_i = e.es / eci                                                                                       # C14
    fcd = fck / 1.4                                                                                          # C15
    fctm = (0.3 * fck ** (2 / 3) if fck <= 50 else (2.12 * math.log(1 + 0.11 * fck) if fck <= 90 else 0))    # C16
    fcti = fctm * 0.7                                                                                        # C17
    fctf = fcti * e.alfa_sec                                                                                 # C20
    fcd_cp = fck_cp / 1.4                                                                                    # C22
    eci_cp = (5600 * fck_cp ** 0.5 if fck_cp <= 50 else
              (21500 * (fck_cp / 10 + 1.25) ** (1 / 3) if fck_cp <= 90 else 0))                              # C23
    ecs_cp = eci_cp * (0.8 + 0.2 * fck_cp / 80)                                                              # C24
    fat_cp = ecs_cp / ecs                                                                                    # C25
    eci_j = (((fckj / fck) ** 0.5) * eci if fck <= 50 else (((fckj / fck) ** 0.3) * eci if fck <= 90 else 0))  # C28
    fctmj = 0.3 * fckj ** (2 / 3)                                                                            # C29
    acs_j = e.es / eci_j                                                                                     # C32
    fptd = 1900 / 1.15                                                                                       # C33
    fpyd = 1710 / 1.15                                                                                       # C34
    fyd = 500 / 1.15                                                                                         # C35
    R.update(C11=eci, C12=ecs, C14=fat_i, C15=fcd, C16=fctm, C17=fcti, C20=fctf, C22=fcd_cp, C23=eci_cp,
             C24=ecs_cp, C25=fat_cp, C28=eci_j, C29=fctmj, C32=acs_j, C33=fptd, C34=fpyd, C35=fyd)

    # ---------------- lajes (D63:L64, C37:C39, C79)
    pp_e, lp1, be = LAJES_I[e.laje_e]          # D63, L63 (lp.1), C38 (be)
    pp_d, lp2, bd = LAJES_I[e.laje_d]          # D64, L64 (lp.2), C39 (bd)
    E63 = E64 = (e.capa + 1) * 25              # capa das lajes kgf/m²
    hs = max(lp1, lp2)                          # C79 = LARGE(L63:L64,1) — a MAIOR laje
    R.update(D63=pp_e, D64=pp_d, L63=lp1, L64=lp2, C38=be, C39=bd, E63=E63, E64=E64, C79=hs)

    # ---------------- geometria (C37, C49, C50)
    bs, bw, ba = e.bs, e.bw, e.ba
    h1, h2, h3, h4, h5, capa = e.h1, e.h2, e.h3, e.h4, e.h5, e.capa
    bf = bs - be - bd                           # C37
    hv = h1 + h2 + h3 + h4 + h5                 # C49 (h.v = h.p)
    h = hv + hs + capa                          # C50
    R.update(C37=bf, C49=hv, C50=h)

    # ---------------- cordoalhas (C147:G152)
    c = e.cord
    C147 = e.cob + 1 + c[0].phi / 20
    C148 = C147 + 4
    C149 = C148 + 4
    F14x = [CORDOALHAS_I[k.phi] * k.n for k in c]                # F147:F149
    G14x = [f * 15.2 * e.fat_pi for f in F14x]                   # G147:G149
    asp = F14x[0] + F14x[1] + F14x[2]                            # F150
    yp = (F14x[0] * C147 + F14x[1] * C148 + F14x[2] * C149) / asp   # C150
    G150 = G14x[0] + G14x[1] + G14x[2]
    C152 = (e.cob + 1 + e.cord_sup.phi / 20) * -1
    F152 = CORDOALHAS_I[e.cord_sup.phi] * e.cord_sup.n
    G152 = F152 * 15.2 * e.fat_ps
    R.update(C147=C147, C148=C148, C149=C149, F147=F14x[0], F148=F14x[1], F149=F14x[2],
             G147=G14x[0], G148=G14x[1], G149=G14x[2], F150=asp, C150=yp, G150=G150,
             C152=C152, F152=F152, G152=G152)

    # ---------------- barras (C181:F186)
    b = e.barras
    F18x = [area_barra(k.phi) * k.n for k in b]                  # F181:F183
    as_i = F18x[0] + F18x[1] + F18x[2]                           # F184
    ys = (F18x[0] * b[0].ys + F18x[1] * b[1].ys + F18x[2] * b[2].ys) / as_i if as_i > 0 else 0   # C184
    ys_s = (e.cob + 0.8 + e.barra_sup.phi / 20) * -1             # C186
    as_s = area_barra(e.barra_sup.phi) * e.barra_sup.n           # F186
    R.update(F181=F18x[0], F182=F18x[1], F183=F18x[2], F184=as_i, C184=ys, C186=ys_s, F186=as_s)

    # ---------------- seção pré-moldada (C83:C94)
    a1 = bw * h1                                                 # C83
    a2 = (ba + bw) * h2 / 2                                      # C84
    a3 = ba * h3                                                 # C85
    a4 = (bs + ba) * h4 / 2                                      # C86
    a5 = bs * h5                                                 # C87
    ac = a1 + a2 + a3 + a4 + a5                                  # C88
    cg1 = h1 / 2                                                 # E83
    cg2 = h1 + h2 * (2 * ba + bw) / (3 * (ba + bw))              # E84
    cg3 = h1 + h2 + h3 / 2                                       # E85
    cg4 = hv - h5 - h4 * (2 * ba + bs) / (3 * (ba + bs))         # E86
    cg5 = hv - h5 / 2                                            # E87
    cg = ((a1 * cg1 + a2 * cg2 + a3 * cg3 + a4 * cg4 + a5 * cg5 + as_i * (fat_i - 1) * ys
           + as_s * (fat_i - 1) * (hv + ys_s)) / (ac + (fat_i - 1) * (as_i + as_s)))   # C90
    G83 = bw * h1 ** 3 / 12 + a1 * (cg - cg1) ** 2
    G84 = h2 ** 3 * (bw ** 2 + 4 * bw * ba + ba ** 2) / (36 * (bw + ba)) + a2 * (cg - cg2) ** 2
    G85 = ba * h3 ** 3 / 12 + a3 * (cg - cg3) ** 2
    G86 = h4 ** 3 * (bs ** 2 + 4 * bs * ba + ba ** 2) / (36 * (bs + ba)) + a4 * (cg - cg4) ** 2
    G87 = bs * h5 ** 3 / 12 + a5 * (cg - cg5) ** 2
    G88 = as_i * (fat_i - 1) * (cg - ys) ** 2 + as_s * (fat_i - 1) * (hv + ys_s - cg) ** 2
    ix = G83 + G84 + G85 + G86 + G87 + G88                       # C91 = SUM(G83:H88)
    ws = ix / (hv - cg)                                          # C93
    wi = ix / cg                                                 # C94
    R.update(C83=a1, C84=a2, C85=a3, C86=a4, C87=a5, C88=ac, E83=cg1, E84=cg2, E85=cg3, E86=cg4, E87=cg5,
             C90=cg, G83=G83, G84=G84, G85=G85, G86=G86, G87=G87, G88=G88, C91=ix, C93=ws, C94=wi)

    # ---------------- seção composta (C96:C108)
    b_capa_eq = e.b_capa * fat_cp                                # C96
    bf_eq = bf * fat_cp                                          # C97
    a_capa = b_capa_eq * capa                                    # C99
    cg_capa = h - capa / 2                                       # E99
    a_sup = bf_eq * hs                                           # C100
    cg_sup = h - capa - hs / 2                                   # E100
    ac_f = ac + a_capa + a_sup                                   # C101
    cg_f = (ac * cg + a_capa * cg_capa + a_sup * cg_sup) / ac_f  # C103
    G99 = b_capa_eq * capa ** 3 / 12 + a_capa * (cg_capa - cg_f) ** 2
    G100 = bf_eq * hs ** 3 / 12 + a_sup * (cg_sup - cg_f) ** 2
    ix_f = ix + ac * (cg_f - cg) ** 2 + G99 + G100               # C104
    ws_f = ix_f / (h - cg_f)                                     # C106
    ws_f1 = ix_f / (hv - cg_f)                                   # C107
    wi_f = ix_f / cg_f                                           # C108
    R.update(C96=b_capa_eq, C97=bf_eq, C99=a_capa, E99=cg_capa, C100=a_sup, E100=cg_sup, C101=ac_f,
             C103=cg_f, G99=G99, G100=G100, C104=ix_f, C106=ws_f, C107=ws_f1, C108=wi_f)

    # ---------------- taxa protendida (C155)
    TXp = (asp + F152) * 0.782 * 10 ** 4 / ac                    # C155 (= C341)
    R["C155"] = TXp

    # ---------------- cargas (C77, C110:C116)
    C77 = 1200 * 0.2 * e.h_par / 1000
    pp_viga = 2.5 * ac / 100 ** 2                                # C110
    C111 = (pp_viga * e.vao ** 2 / 8) * 10 ** 5                  # kgf·cm
    E111 = (pp_viga * e.vao ** 2 / 8) * 100                      # tf·cm
    g1 = (pp_e * e.vao_laje_e + pp_d * e.vao_laje_d) / 2000 + pp_viga + e.sc_g1                          # C112
    g2 = (E63 * e.vao_laje_e + E64 * e.vao_laje_d) / 2000 + (hs + capa) * bf * 2.5 / 10000                # C113
    g3 = (e.rev_e * (e.vao_laje_e + bf / 100) + e.rev_d * (e.vao_laje_d + bf / 100)) / 2000 + C77 + e.sc_g2   # C114
    qm = e.qm                                                    # C115
    q = (e.acd_e * (e.vao_laje_e + bf / 100) + e.acd_d * (e.vao_laje_d + bf / 100)) / 2000 + e.sc_q    # C116
    if e.uso not in PSI_I:
        raise ValueError(f"uso inválido: {e.uso!r} (E122/G122 = \"erro\")")
    psi1, psi2 = PSI_I[e.uso]                                    # E122, G122
    R.update(C77=C77, C110=pp_viga, C111=C111, E111=E111, C112=g1, C113=g2, C114=g3, C115=qm, C116=q,
             E122=psi1, G122=psi2)

    vao = e.vao
    # ---------------- ELU (linhas 109–116, diagrama V111:DR115)
    N109 = (g1 + g2 + qm) * vao ** 2 / 8
    N110 = N109 * 1000 * 100
    m_e = _elu_eng(e.eng_e, e.eng_d, g3 + q, vao)                # N112 (eng·1,4 primeiro, como no Excel)
    m_d = _elu_eng(e.eng_d, e.eng_e, g3 + q, vao)                # N113
    Q112 = (m_e - m_d + 0.7 * (g3 + q) * vao ** 2) / vao        # R.E2
    Q113 = (-m_e + m_d + 0.7 * (g3 + q) * vao ** 2) / vao       # R.D2
    Q114 = vao * (1.3 * g1 + 1.4 * g2) / 2                      # R.E1
    xs, _, _, mneg, mpos = _diagrama(vao, m_e, Q112, 1.3 * g1 + 1.4 * g2, Q114, g3 + q, 0.7)
    pts = _pontuais_ativas(e)                                    # M2 (extensão)
    if pts:
        pd = [(1.3 * p.g1 + 1.4 * (p.g2 + p.q), p.x) for p in pts]
        Msd = max(a + b for a, b in zip(mpos, _m_pontuais(xs, vao, pd)))
    else:
        Msd = max(mpos)                                          # N114
    if pts:
        RpE = sum(P * (vao - a) / vao for P, a in pd)
        RpD = sum(P * a / vao for P, a in pd)
        Q116 = max(Q112 + RpE, Q113 + RpD) + Q114                # Vsd com as pontuais (M2)
        R.update(PONT_RE=RpE, PONT_RD=RpD)
    else:
        Q116 = max(Q112, Q113) + Q114                            # Vsd
    # informativos (fórmulas "mortas" da planilha — não entram em nenhuma saída): largura colaborante máxima da capa
    # DT109 = SUM(V109:DR109)*20 + bf (V109 = vão/100 onde M- = 0); H52 = ROUNDDOWN(DT109); H51 = (H52 − bf)/2
    DT109 = sum(vao / 100 if mn == 0 else 0 for mn in mneg) * 20 + bf
    H52 = math.floor(DT109) if DT109 >= 0 else math.ceil(DT109)
    H51 = (H52 - bf) / 2
    R.update(N109=N109, N110=N110, N112=m_e, N113=m_d, Q112=Q112, Q113=Q113, Q114=Q114, N114=Msd, Q116=Q116,
             DT109=DT109, H52=H52, H51=H51)

    # ---------------- ELS (CQP 124–128, CF 130–134, CR 136–140)
    g12 = g1 + g2                                                # D125/D131/D137

    def _els(carga_hip, psi=1.0):
        n_e = _engaste(e.eng_e, e.eng_d, carga_hip, vao)
        n_d = _engaste(e.eng_d, e.eng_e, carga_hip, vao)
        r_e2 = (n_e - n_d + carga_hip * vao ** 2 / 2) / vao      # Q125
        r_e1 = vao * g12 / 2                                     # Q127
        xs_, _, _, _, mp = _diagrama(vao, n_e, r_e2, g12, r_e1, carga_hip, 0.5)
        if pts:                                                  # M2: G1 + G2 + ψ·Q, biapoiada
            mp = [a + b for a, b in zip(mp, _m_pontuais(xs_, vao, [(p.g1 + p.g2 + p.q * psi, p.x) for p in pts]))]
        return max(mp), n_e, n_d, r_e2, r_e1

    D126 = g3 + q * psi2
    D132 = g3 + q * psi1
    D138 = g3 + q
    N127, N125, N126, Q125, Q127 = _els(D126, psi2)
    N133, N131, N132, Q131, Q133 = _els(D132, psi1)
    N139, N137, N138, Q137, Q139 = _els(D138, 1.0)
    D128, D134, D140 = N127 * 1000 * 100, N133 * 1000 * 100, N139 * 1000 * 100
    R.update(D125=g12, D126=D126, D132=D132, D138=D138, N125=N125, N126=N126, Q125=Q125, Q127=Q127, N127=N127,
             N131=N131, N132=N132, Q131=Q131, Q133=Q133, N133=N133, N137=N137, N138=N138, Q137=Q137, Q139=Q139,
             N139=N139, D127=N127, D128=D128, D133=N133, D134=D134, D139=N139, D140=D140)

    # ---------------- protensão (C158:C176, N158:N162)
    N158 = e.acomodacao / 1000 / e.pista
    N159 = -(15.2 * e.fat_pi) * N158
    # SI1: sem o termo do cabo superior (a VP-T tem (E120 + G158·C167)) — reproduzido como está
    N160 = -acs_j * ((G150 + G152) / ac + G150 * (cg - yp) ** 2 / ix - E111 * (cg - yp) / ix)
    N161 = N159 + N160
    N162 = N161 / -(15.2 * e.fat_pi)
    dpi = N162                                                   # C163
    C158 = (1 - dpi) * G150                                      # Fpi
    C159 = cg - yp                                               # ep.inf
    C160 = (1 - dpi) * G152                                      # Fps
    C161 = hv - cg + C152                                        # ep.sup
    H160 = -12 * fctmj
    H161 = 7 * fckj
    C164 = (C158 * C159 - C160 * C161) / 100                     # Mp.ato tf·m
    mpi = C164 * 1000 * 100                                      # C166
    H163 = (C158 + C160) * 1000 / ac - mpi / ws + C111 / ws      # σsup ato
    H164 = (C158 + C160) * 1000 / ac + mpi / wi - C111 / wi      # σinf ato
    C167 = (C158 + C160) * 1000 / ac - mpi / ws
    C168 = (C158 + C160) * 1000 / ac + mpi / wi
    C169 = e.pf - dpi                                            # perdas diferidas (SI2)
    C170 = C158 * (1 - C169) * 1000
    C171 = C160 * (1 - C169) * 1000
    mpf = C170 * C159 - C171 * C161                              # C172
    C175 = (C170 + C171) / ac - mpf / ws
    C176 = (C170 + C171) / ac + mpf / wi
    R.update(N158=N158, N159=N159, N160=N160, N161=N161, N162=N162, C163=dpi, C158=C158, C159=C159,
             C160=C160, C161=C161, H160=H160, H161=H161, C164=C164, C166=mpi, H163=H163, H164=H164,
             C167=C167, C168=C168, C169=C169, C170=C170, C171=C171, C172=mpf, C175=C175, C176=C176)

    # ---------------- taxa longitudinal (C188) — SI4: h.v/10
    TXs = (as_i + as_s + hv / 10) * 0.785 * 10 ** 4 / ac
    R["C188"] = TXs

    # ---------------- montagem (C193:C201)
    C193 = N110
    C194 = C193 / ws
    C195 = -C193 / wi
    C197 = 7 * e.fck_mt
    C198 = e.sinf_lim_mt
    C200 = C167 + C194
    C201 = C168 + C195
    R.update(C193=C193, C194=C194, C195=C195, C197=C197, C198=C198, C200=C200, C201=C201)

    # ---------------- ELS em serviço (C209:H221)
    if e.caa in ("I", "II"):
        C209, H209 = D128, D134
    elif e.caa in ("III", "IV"):
        C209, H209 = D134, D140
    else:
        raise ValueError(f"CAA inválida: {e.caa!r} (Erro CAA)")
    C210 = _sub_excel(C209, C193)   # sem laje: momento de serviço ≈ da fase pré-moldada → 0 exato como o Excel (SL2)
    H210 = _sub_excel(H209, C193)
    C211, H211 = C210 / ws_f, H210 / ws_f
    C212, H212 = C210 / ws_f1, H210 / ws_f1
    C213, H213 = -C210 / wi_f, -H210 / wi_f
    C215 = H215 = 5 * fck
    C216 = e.sinf_lim_elsd
    H216 = -fctf * 10
    C218, H218 = C211, H211
    C219, H219 = C212, H212
    C220 = C175 + C194 + C212
    H220 = C175 + C194 + H212
    C221 = C176 + C195 + C213
    H221 = C176 + C195 + H213
    R.update(C209=C209, H209=H209, C210=C210, H210=H210, C211=C211, H211=H211, C212=C212, H212=H212,
             C213=C213, H213=H213, C215=C215, H215=H215, C216=C216, H216=H216, C218=C218, H218=H218,
             C219=C219, H219=H219, C220=C220, H220=H220, C221=C221, H221=H221)

    # ---------------- ELU flexão (C241:C302, G259:H276)
    Msd_elu = Msd                                                # C241 = N114
    H259 = capa * e.b_capa
    rcc_cp = H259 * fcd_cp * 8.5                                 # H260
    H261 = bf * hs
    rcc_sup = H261 * fcd_cp * 8.5                                # H262
    H263 = a5
    rcc5 = H263 * fcd * 8.5                                      # H264
    H265 = a4
    rcc4 = H265 * fcd * 8.5                                      # H266
    H270 = (bs - ba) / h4                                        # fat.a.3

    def _y(rt):                                                  # C267 / C287
        if rt <= rcc_cp:
            return (rt / (8.5 * fcd_cp)) / e.b_capa
        if rt <= (rcc_cp + rcc_sup):
            return capa + ((rt - rcc_cp) / (8.5 * fcd_cp)) / bf
        if rt <= (rcc_cp + rcc_sup + rcc5):
            return capa + hs + ((rt - rcc_cp - rcc_sup) / (8.5 * fcd)) / bs
        if rt <= (rcc_cp + rcc_sup + rcc5 + rcc4):
            disc = bs ** 2 - 2 * H270 * ((rt - rcc_cp - rcc_sup - rcc5) / (8.5 * fcd))
            if disc < 0:
                raise ValueError("#NUM! (raiz negativa no bloco de compressão da mísula, C267/C287)")
            return capa + hs + h5 + ((bs - disc ** 0.5) / H270)
        return capa + hs + h5 + h4 + ((rt - rcc_cp - rcc_sup - rcc5 - rcc4) / (8.5 * fcd)) / ba

    def _mru(rt, y, ys_eq, mr):                                  # C272 / C292 (mr.* calculados com ys.3)
        mr1, mr2, mr3, mr4 = mr
        if y <= capa:
            return rt * (h - ys_eq - y / 2)
        if y <= (capa + hs):
            return mr1 + (rt - rcc_cp) * (h - ys_eq - capa - (y - capa) / 2)
        if y <= (capa + hs + h5):
            return mr1 + mr2 + (rt - rcc_cp - rcc_sup) * (hv - ys_eq - (y - capa - hs) / 2)
        if y <= (capa + hs + h5 + h4):
            return mr1 + mr2 + mr3 + (rt - rcc_cp - rcc_sup - rcc5) * (hv - ys_eq - h5 - (y - capa - hs - h5) / 2)
        return (mr1 + mr2 + mr3 + mr4 + (rt - rcc_cp - rcc_sup - rcc5 - rcc4)
                * (hv - ys_eq - h5 - h4 - (y - capa - hs - h5 - h4) / 2))

    # domínio 3
    C261 = asp * fpyd * 10
    C262 = as_i * fyd * 10                                       # SI5 (domínio 2 usa 4347)
    rt3 = C261 + C262                                            # C263
    ys3 = (C261 * yp + C262 * ys) / (C261 + C262)                # C264
    y3 = _y(rt3)                                                 # C267
    x3 = y3 / 0.8                                                # C268
    C270 = 3.5 * (h - x3 - ys3) / x3
    mr = (rcc_cp * (cg_capa - ys3),                              # H273
          rcc_sup * (cg_sup - ys3),                              # H274
          rcc5 * (cg5 - ys3),                                    # H275
          rcc4 * (cg4 - ys3))                                    # H276
    C272 = _mru(rt3, y3, ys3, mr)
    C273 = C272 / 100 / 1000
    # domínio 2 (pré-alongamento) — SI3: usa %pf
    C278 = 0.9 * G150 * (1 - e.pf) / (asp * 2)
    C280 = fpyd + (fptd - fpyd) * C278 / 25
    C281 = C280 * asp * 10
    C282 = as_i * 4347
    rt2 = C281 + C282                                            # C283
    ys2 = (C281 * yp + C282 * ys) / (C281 + C282)                # C284
    y2 = _y(rt2)                                                 # C287
    x2 = y2 / 0.8                                                # C288
    C290 = 10 * x2 / (h - ys2 - x2)
    C292 = _mru(rt2, y2, ys2, mr)
    C293 = C292 / 100 / 1000
    MRU = C273 if C270 <= 10 else (C293 if C290 <= 3.5 else C273)   # C301
    H284 = x3 if C270 <= 10 else x2
    H285 = h - ys3
    H286 = H284 / H285
    R.update(C241=Msd_elu, H259=H259, H260=rcc_cp, H261=H261, H262=rcc_sup, H263=H263, H264=rcc5, H265=H265,
             H266=rcc4, H270=H270, C261=C261, C262=C262, C263=rt3, C264=ys3, C267=y3, C268=x3, C270=C270,
             H273=mr[0], H274=mr[1], H275=mr[2], H276=mr[3], C272=C272, C273=C273, C278=C278, C280=C280,
             C281=C281, C282=C282, C283=rt2, C284=ys2, C287=y2, C288=x2, C290=C290, C292=C292, C293=C293,
             C301=MRU, C302=MRU / Msd_elu, H284=H284, H285=H285, H286=H286)

    if H286 > 0.45:
        txt_dom = "Para a armadura imposta, o x/d é superior a 0,45 apresentando ruptura frágil"
    elif C270 <= 10:
        txt_dom = "Para a armadura imposta a seção da viga se encontra no domínio III de ruptura"
    elif C290 <= 3.5:
        txt_dom = "Para a armadura imposta a seção da viga se encontra no domínio II de ruptura"
    else:
        txt_dom = "ERRO de domínio, verificar situação"
    R["B295"] = txt_dom

    # ---------------- cisalhamento (C309:C334) — SI7: largura ba também no moldado
    vsd = Q116                                                   # C309
    av2 = (1 - fck / 250)                                        # C311
    VRd2 = 0.27 * av2 * ((10 * fcd) * (ba * (hv - yp)) + (10 * fcd_cp) * (ba * (hs + capa))) / 1000   # C313
    Vc0 = 0.6 * ((fcti * 10 / 1.3) * ba * (hv - yp) + (fcti * 10 / 1.4) * ((hs + capa) * ba)) / 1000  # C317
    Vsw = vsd - Vc0                                              # C320
    Asw_calc = (Vsw * 100) / (0.9 * (h - yp) * 5 / 1.15) if Vsw > 0 else 0   # C322
    rsw = 0.2 * fctm / 500                                       # C323
    Asw_min = rsw * ba * 100                                     # C324
    Asw = Asw_calc if Asw_calc > Asw_min else Asw_min            # C327
    c_est = (2 * (h + ba)) / 100                                 # C330
    c_est_abas = 2.3 * (bw + bs + h1 + h5) / 100                 # C331
    peso = ((Asw / e.n_ram) * c_est + 3.35 * c_est_abas) * 0.782   # C332
    TXasw = peso / (ac / 100 / 100)                              # C334
    R.update(C309=vsd, C311=av2, C313=VRd2, C317=Vc0, C320=Vsw, C322=Asw_calc, C323=rsw, C324=Asw_min,
             C327=Asw, C330=c_est, C331=c_est_abas, C332=peso, C334=TXasw)
    R["B304"] = ("A viga está atendendo as condições de segurança para o momento solicitante."
                 if MRU > Msd_elu else "Redimensionar")
    R["B315"] = ("A biela comprimida resiste ao esforço cortente solicitante de cálculo."
                 if VRd2 > vsd else "Redimensionar!")

    # ---------------- resumo (C339:C345)
    TX_passiva = TXs + TXasw                                     # C339
    TX_prot = TXp                                                # C341
    R.update(C339=TX_passiva, C341=TX_prot, C343=ac / 100 / 100, C345=vao)

    ok = "Tensão ok"
    texto = {
        "J163": ok if H163 >= H160 else "Excede",
        "J164": ok if H164 <= H161 else "Excede",
        "E200": ok if C200 <= C197 else "Excede",
        "E201": ok if C201 >= C198 else "Excede",
        "E218": ok if C218 <= C215 else "Excede",
        "E219": ok if C219 <= C215 else "Excede",
        "E220": ok if C220 <= C215 else "Excede",
        "E221": ok if C221 >= C216 else "Excede",
        "J218": ok if H218 <= H215 else "Excede",
        "J219": ok if H219 <= H215 else "Excede",
        "J220": ok if H220 <= H215 else "Excede",
        "J221": ok if H221 >= H216 else "Excede",
    }
    R.update(texto)
    R["checks"] = {
        "ato_sup": texto["J163"] == ok,
        "ato_inf": texto["J164"] == ok,
        "montagem_sup": texto["E200"] == ok,
        "montagem_inf": texto["E201"] == ok,
        "elsd_sup_capa": texto["E218"] == ok,
        "elsd_sup_pre": texto["E219"] == ok,
        "elsd_sup_pre_total": texto["E220"] == ok,
        "elsd_inf": texto["E221"] == ok,          # substituída pela faixa RI2 no otimizador
        "elsf_sup_capa": texto["J218"] == ok,
        "elsf_sup_pre": texto["J219"] == ok,
        "elsf_sup_pre_total": texto["J220"] == ok,
        "elsf_inf": texto["J221"] == ok,          # não exigida no otimizador (SI9)
        "dominio": txt_dom.startswith("Para a armadura imposta a seção"),
        "elu_flexao": MRU > Msd_elu,
        "elu_biela": VRd2 > vsd,
    }
    # apelidos legíveis
    R.update(Msd=Msd_elu, MRU=MRU, MRU_Msd=MRU / Msd_elu, Vsd=vsd, VRd2=VRd2, TX_passiva=TX_passiva,
             TX_prot=TX_prot, sigma_inf_elsd=C221, h=h, hv=hv, b_capa_max=H52)
    return R


def _elu_eng(eng_a, eng_b, g3q, vao):
    """N112/N113: IF(eng=0,0,IF(outro=0,eng*1.4*(g.3+q)*vao^2/8,eng*1.4*(g.3+q)*vao^2/12)) — mesma ordem do Excel."""
    if eng_a == 0:
        return 0
    return eng_a * 1.4 * g3q * vao ** 2 / 8 if eng_b == 0 else eng_a * 1.4 * g3q * vao ** 2 / 12
