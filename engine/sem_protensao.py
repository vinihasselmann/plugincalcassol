"""Regra "Testar viga sem protensão" (último recurso) — vigas L e T (e futuramente R; a I fica de fora por convenção).

Decisão do usuário 2026-12-03 (caso V08, viga T de rampa: 2,47 m, passa à mão só com 2Ø20 — planilha_mao/VIGA 08):
  • Rodada 1 = otimizador de sempre (vpl_otimizador.dimensionar / vpt_otimizador.dimensionar_t), SEM NENHUMA mudança.
  • Só se a rodada 1 der NÃO PASSA (e a opção estiver ligada) roda a rodada 2: mesmas seções, na mesma ordem, só
    layouts SEM cordoalha (só barras), mesma pontuação. Na rodada 2 deixam de ser exigidos SÓ:
      – σinf na montagem ≥ limite (check "montagem_inf"; na T o limite é 0 — T20);
      – a faixa da tensão inferior (L: H140 ± 10 em C143; T: H223 ± 10 em C228).
    Continuam exigidos: todas as outras verificações da planilha, MRU/Msd ≥ 1,10 e taxa CA ≤ teto sem protensão (160).
  • Solução da rodada 2 → "aprovada só com barras (viga leve)" (aviso na linha da tabela).

Este arquivo NÃO altera os otimizadores: só chama as funções públicas deles. Opção desligada ou rodada 1 passando →
resultado idêntico ao de antes, byte a byte (tests/test_sem_protensao.py).
"""
import math
from dataclasses import replace
from typing import Optional

from vpl_engine import EntradaVPL, calcular as calcular_l
from vpt_engine import EntradaVPT, calcular as calcular_t
import vpl_otimizador as OL
import vpt_otimizador as OT

ROTULO = "aprovada só com barras (viga leve)"
AVISO = ("Testar viga sem protensão: nenhuma solução passou nas regras normais; {sec} aprovada só com barras "
         "(último recurso) — não exigidos: {relax}. Conferir.")


def config_relaxada_l(cfg: OL.Config) -> OL.Config:
    return replace(cfg, checks=tuple(k for k in cfg.checks if k != "montagem_inf"), tol_c143=math.inf)


def config_relaxada_t(cfg: OT.ConfigT) -> OT.ConfigT:
    return replace(cfg, checks=tuple(k for k in cfg.checks if k != "montagem_inf"), tol_faixa=math.inf)


def _relaxados(r: dict, faixa_fora: bool, celula: str, alvo: str) -> str:
    itens = []
    if not r["checks"]["montagem_inf"]:
        itens.append("σinf na montagem (montagem_inf)")
    if faixa_fora:
        itens.append(f"faixa {celula} ± 10 em torno de {alvo}")
    return ", ".join(itens) or "nenhuma regra (passou com folga)"


def _rodada2(base, cfg, cfg2, seq, todos, montar, calcular, aprovado, pontuacao):
    testadas = []
    for sec in seq:
        testadas.append(sec.nome)
        melhor = None
        for L in todos:
            e = montar(base, sec, L, cfg)
            try:
                r = calcular(e)
            except (ZeroDivisionError, ValueError):
                continue
            if aprovado(r, L, cfg2):
                p = pontuacao(r, L, cfg2)
                if melhor is None or p < melhor[0]:
                    melhor = (p, sec, e, r, L)
        if melhor:
            return melhor, testadas
    return None, testadas


def rodada2_l(base: EntradaVPL, r1: OL.Resultado, cfg: Optional[OL.Config] = None, catalogo=None) -> Optional[OL.Resultado]:
    """Rodada 2 da L (só barras, regras relaxadas). None = também não passa."""
    cfg = cfg or OL.Config()
    if not r1.secao_original:          # rodada 1 parou antes das seções (capa/bw inválidos)
        return None
    cfg2 = config_relaxada_l(cfg)
    seq, _ = OL.sequencia_secoes(base, catalogo, cfg)
    original = next(s for s in seq if (s.h, s.bw) == (base.h, base.bw))
    todos = [L for L in OL.layouts(base.bw, cfg) if L.n_cord == 0]
    melhor, testadas = _rodada2(base, cfg, cfg2, seq, todos, OL.montar, calcular_l, OL.aprovado, OL.pontuacao)
    if melhor is None:
        return None
    _, sec, e, r, L = melhor
    troca = OL._mensagem_troca(original, sec)
    res = OL.Resultado(True, modo="CA", secao=sec, entrada=e, calc=r, layout=L, secao_original=r1.secao_original,
                       mensagem=ROTULO + (f"; {troca}" if troca else ""), secoes_testadas=testadas)
    res.avisos = [a for a in r1.avisos if a != r1.mensagem]
    res.avisos.append(AVISO.format(sec=sec.nome, relax=_relaxados(r, OL.distancia_faixa(r, cfg) > 0, "C143", "H140")))
    if sec.tipo == "estendida":
        res.avisos.append(f"{sec.nome} é uma L estendida acima do catálogo (altura de "
                          f"{cfg.l_passo_extra:g} em {cfg.l_passo_extra:g} cm) — conferir a forma")
    return res


def rodada2_t(base: EntradaVPT, r1: OT.ResultadoT, cfg: Optional[OT.ConfigT] = None, catalogo=None) -> Optional[OT.ResultadoT]:
    """Rodada 2 da T (só barras, regras relaxadas). None = também não passa."""
    cfg = cfg or OT.ConfigT()
    if not r1.secao_original:
        return None
    cfg2 = config_relaxada_t(cfg)
    seq, _ = OT.sequencia_secoes_t(base, catalogo)
    original = next(s for s in seq if (s.hinf, s.h3) == (base.h1, base.h3))
    todos = [L for L in OT.layouts_t(base.bw, cfg) if L.n_cord == 0]
    melhor, testadas = _rodada2(base, cfg, cfg2, seq, todos, OT.montar_t, calcular_t, OT.aprovado_t, OT.pontuacao_t)
    if melhor is None:
        return None
    _, sec, e, r, L = melhor
    troca = OT._mensagem_troca(original, sec)
    res = OT.ResultadoT(True, modo="CA", secao=sec, entrada=e, calc=r, layout=L, secao_original=r1.secao_original,
                        mensagem=ROTULO + (f"; {troca}" if troca else ""), secoes_testadas=testadas)
    res.avisos = [a for a in r1.avisos if a != r1.mensagem and not a.startswith("Melhor tentativa reprova")]
    res.avisos.append(AVISO.format(sec=sec.nome, relax=_relaxados(r, OT.distancia_faixa_t(r, cfg) > 0, "C228", "H223")))
    return res


def dimensionar_l(base: EntradaVPL, cfg: Optional[OL.Config] = None, catalogo=None, testar_sem_protensao: bool = True) -> OL.Resultado:
    """Rodada 1 (otimizador L intocado) e, só se não passar e a opção estiver ligada, a rodada 2."""
    r1 = OL.dimensionar(base, cfg, catalogo)
    if r1.passou or not testar_sem_protensao:
        return r1
    return rodada2_l(base, r1, cfg, catalogo) or r1


def dimensionar_t(base: EntradaVPT, cfg: Optional[OT.ConfigT] = None, catalogo=None, testar_sem_protensao: bool = True) -> OT.ResultadoT:
    """Rodada 1 (otimizador T intocado) e, só se não passar e a opção estiver ligada, a rodada 2."""
    r1 = OT.dimensionar_t(base, cfg, catalogo)
    if r1.passou or not testar_sem_protensao:
        return r1
    return rodada2_t(base, r1, cfg, catalogo) or r1
