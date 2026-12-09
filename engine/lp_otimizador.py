"""
Otimizador / decisão da laje LP (etapa J5, 2026-12-04) — regras RJ1–RJ7 (docs/03 §Laje LP), sobre o motor
engine/lp_engine.py. Arquivo PRÓPRIO (nada das vigas).

Por Marca de tipo (RJ1):
  1. vão de cálculo = MAIOR vão entre os pisos da marca (RJ2; cada vão já vem medido no modelo — J7);
  2. verifica a LP modelada com as 3 configurações da planilha (RJ4) → passa: número e Ø dos cabos (RJ5);
  3. não passa → motivo (momento / cortante / vão máximo) e SUGESTÃO (RJ6): a próxima LP mais espessa que passa
     + o assento das vigas que a recebem (espessura da LP + capa). Quem decide é o projetista (pergunta na janela);
     alternativas (J15): continuidade simples (JK, todas as LP — lp_continuidade.py, menor P1 que passa ou o digitado) e
     alvéolos preenchidos (JA: planilha de cortante; LP20/LP26,5: calculadora NBR com γM — JC).
"""
from __future__ import annotations

from dataclasses import dataclass, field
from typing import List, Optional, Sequence

from lp_alveolos import SolucaoAlveolos, resolver as resolver_alveolos
from lp_continuidade import SolucaoContinuidade, resolver as resolver_continuidade
from lp_engine import ORDEM_LP, TABELAS, EntradaLP, calcular, mmax_vmax, normalizar_lp
from lp_nbr import G3_PADRAO, SECOES as SECOES_NBR, resolver as resolver_nbr

AVISO_CONTINUIDADE = ("continuidade simples (P1 no apoio, bloco N:V da planilha) não resolve — a continuidade aumenta a "
                      "cortante; só ajuda quando falta momento")
AVISO_NBR = ("NÃO PASSA também pela calculadora NBR 14861 (PREENCHIM+CONT) com alvéolos preenchidos e a continuidade "
             "informada (γM,A/γM,B)")


def espessura(lp: str) -> float:
    """'LP26,5' → 26.5 (espessura do painel, cm)."""
    return float(normalizar_lp(lp)[2:].replace(",", "."))


def assento(lp: str, capa: float) -> float:
    """Altura do assento das vigas que recebem a laje = espessura da LP + capa (P19 das vigas: ASSENTO-Altura = laje + capa)."""
    return espessura(lp) + capa


@dataclass
class ResultadoLP:
    marca: str
    lp: str                          # LP modelada (normalizada)
    vao: float                       # vão de cálculo (m) = maior da marca
    sc: float
    capa: float
    passou: bool
    escolha: str                     # texto da planilha ("7 x 12,7mm" ou "NÃO PASSA")
    n_cabos: Optional[int]
    diametro: Optional[float]
    q: float
    msd: float
    vsd: float
    motivos: List[str] = field(default_factory=list)     # por que não passa (com a MAIOR configuração testada)
    sugestao_lp: Optional[str] = None
    sugestao_escolha: Optional[str] = None
    sugestao_n_cabos: Optional[int] = None
    sugestao_diametro: Optional[float] = None
    assento_atual: float = 0.0       # espessura da LP modelada + capa
    assento_sugerido: Optional[float] = None
    avisos: List[str] = field(default_factory=list)
    vaos: List[float] = field(default_factory=list)      # vãos dos pisos da marca (m)
    alveolos: Optional[SolucaoAlveolos] = None           # JA3: solução com alvéolos preenchidos (só se NÃO PASSA)
    continuidade: Optional[SolucaoContinuidade] = None   # JK: continuidade simples (só se NÃO PASSA)

    @property
    def mensagem(self) -> str:
        if self.passou:
            return f"{self.lp}: {self.escolha}"
        if self.sugestao_lp:
            return (f"{self.lp} NÃO PASSA ({', '.join(self.motivos)}) — sugestão: {self.sugestao_lp} {self.sugestao_escolha}, "
                    f"assento das vigas {self.assento_atual:g} → {self.assento_sugerido:g} cm")
        return f"{self.lp} NÃO PASSA ({', '.join(self.motivos)}) — nenhuma LP mais espessa passa"


def _motivos(lp: str, e: EntradaLP, det: dict) -> List[str]:
    """Qual verificação falha com a MAIOR configuração testada (informativo; a escolha é a da planilha)."""
    t = TABELAS[lp]
    maior = t.configs[min(t.testadas)]     # tabela da maior para a menor: menor índice testado = maior configuração
    m_max, v_max = mmax_vmax(t, maior, e)
    m = []
    if det["msd"] > m_max:
        m.append(f"momento {det['msd']:.0f} > {m_max:.0f} kgf·m/m ({maior.texto})")
    if det["vsd"] > v_max:
        m.append(f"cortante {det['vsd']:.0f} > {v_max:.0f} kgf/m ({maior.texto})")
    if lp != "LP15" and e.vao > t.vao_max:
        m.append(f"vão {e.vao:g} > máximo {t.vao_max:g} m")
    return m or ["combinação das verificações"]


def dimensionar_marca(marca: str, modelo: str, sc: float, capa: float, vaos: Sequence[float],
                      gama_a: float = 0.0, gama_b: float = 0.0, g3: Optional[float] = None,
                      fck_capa: Optional[float] = None, auto_continuidade: bool = False,
                      p1: Optional[float] = None) -> ResultadoLP:
    """vaos = vão (m) de cada piso da marca, medido no modelo. Vale o maior (RJ2).
    gama_a/gama_b = engaste parcial nos apoios (continuidade, calculadora NBR — só LP20/LP26,5; padrão 0 = biapoiada).
    g3 (kgf/m², None = 200) e fck_capa (MPa, None = 40 da planilha) — só a calculadora NBR; o usuário pode mudar por marca.
    auto_continuidade: procura o menor γM (= nos dois apoios) que passa, em vez de usar gama_a/gama_b (janela do plugin).
    p1: continuidade simples (JK, kgf·m/m no apoio) — None = automático (menor P1 que passa); fck_capa também vale para ela."""
    lp = normalizar_lp(modelo)
    if lp not in TABELAS:
        raise KeyError(f"{marca}: LP desconhecida {modelo!r}")
    if not vaos:
        raise ValueError(f"{marca}: nenhum vão")
    vao = max(vaos)
    e = EntradaLP(sc=sc, vao=vao, capa=capa, tabela_capa=True)   # JQ10: tabela de esforços na capa real
    r = calcular(e)["lps"]
    det = r[lp]
    res = ResultadoLP(marca=marca, lp=lp, vao=vao, sc=sc, capa=capa, passou=det["passou"], escolha=det["escolha"],
                      n_cabos=det["n_cabos"], diametro=det["diametro"], q=det["q"], msd=det["msd"], vsd=det["vsd"],
                      assento_atual=assento(lp, capa), vaos=sorted(vaos, reverse=True))
    if res.passou:
        return res
    res.motivos = _motivos(lp, e, det)
    for outra in ORDEM_LP[ORDEM_LP.index(lp) + 1:]:
        if r[outra]["passou"]:
            res.sugestao_lp = outra
            res.sugestao_escolha = r[outra]["escolha"]
            res.sugestao_n_cabos = r[outra]["n_cabos"]
            res.sugestao_diametro = r[outra]["diametro"]
            res.assento_sugerido = assento(outra, capa)
            break
    res.continuidade = resolver_continuidade(lp, e, p1, fck_capa)      # JK (J15: antes dos alvéolos)
    if res.continuidade is None:
        res.avisos.append(AVISO_CONTINUIDADE)
    if lp in SECOES_NBR:                                               # JC3: calculadora NBR (alvéolos + continuidade)
        res.alveolos = resolver_nbr(lp, e, det, gama_a, gama_b, G3_PADRAO if g3 is None else g3, fck_capa,
                                    auto_continuidade)
        if res.alveolos is None:
            res.avisos.append(AVISO_NBR)
    else:
        res.alveolos = resolver_alveolos(lp, e, det)                  # JA3 (J15: alternativa a aumentar a LP)
    if res.sugestao_lp is None:
        res.avisos.append("nenhuma LP mais espessa passa com este vão e sobrecarga")
    return res


if __name__ == "__main__":
    for m, lp, sc, capa in [("LA03", "LP20", 500, 5), ("LA02", "LP20", 1000, 5), ("LA01", "LP26.5", 2000, 7)]:
        print(m, dimensionar_marca(m, lp, sc, capa, [7.8, 5.876, 4.737]).mensagem)
