# 02 — Planilha de cortante das lajes LP (alvéolos preenchidos) — mapeamento

Fonte: `referencias/LAJES DIMENSIONAMENTO A CORTANTE.xlsx` (não versionada). Etapa **JA1** (2026-12-07). Plano e decisões:
`docs/17-plano-lajes-alveolos-continuidade.md` (regras RA1–RA5). Base normativa: NBR 14861:2011 §7.3 (texto na planilha).
Reproduzir: `python tests/mapear_planilha.py "referencias/LAJES DIMENSIONAMENTO A CORTANTE.xlsx" saida.json --aba LP20 --saidas Q11,Q20,Q29,W7`
(opção `--aba` acrescentada na JA1).
Motor (JA2, a fazer): `engine/lp_cortante_engine.py` — arquivo novo, nada importado das vigas nem do `lp_engine`.

## Números da planilha
| Aba | Estado | Fórmulas | Vivas | Mortas | Entradas |
|---|---|---|---|---|---|
| LP15 | oculta | 40 | 35 | 5 (H21, D28:D30, D38) | 17 |
| LP20 | oculta | 41 | 36 | 5 (H20, D28:D30, D38) | 16 |
| LP26,5 | **visível** | 43 | 37 | 6 (+ V15) | 17 |
| LP32 | oculta | 40 | 35 | 5 | 18 |
| LP40 | oculta | 41 | 36 | 5 | 16 |
| LP50 | oculta | 39 | 34 | 5 | 18 |
| `Plan1`, `enchimento`, `AUX` | ocultas | — | — | — | **fora** (tabela antiga "armadura máxima"; cálculo avulso; constantes repetidas) |

Sem nomes definidos, sem `#REF!`, sem vínculos externos. Saídas: **Q11, Q20, Q29, W7**.
**As 6 abas têm as mesmas fórmulas**; diferem só nas constantes da seção (abaixo). Exceções:
- **LP15**: o bloco H18:H28 está **1 linha abaixo** (k em H19, Ac2 em H23, Σbw,2 em H24, ρ2 em H26, σcp,2 em H28) — mesmas fórmulas.
- **W2/W4/W5** (Lpreenc): LP26,5 tem `W2 = 3500+320+250`, `W4 = 7,3`, `W5 = W4·W2/2`; LP32 tem `W4 = 10` e **W5 = 11 520
  digitado**; nas outras W2/W4 estão vazias → W7 = `#DIV/0!` (SJ12).

## Constantes da seção (por aba)
| Célula | Nome | LP15 | LP20 | LP26,5 | LP32 | LP40 | LP50 | Unid. |
|---|---|---|---|---|---|---|---|---|
| D9 | h | 15 | 20 | 26,5 | 32 | 40 | 50 | cm |
| H9 | Ac | 1 047,11 | 1 289,93 | 1 869,61 | 1 948 | 2 093 | 3 296,86 | cm² |
| D10 | b | 125 | 125 | 125 | 125 | 125 | 125 | cm (só rótulo; Q10 usa 1,25 fixo) |
| H10 | A alv (1 alvéolo) | 95,03 | 188,69 | 268,8 | 482,47 | 696,12 | 738,65 | cm² |
| D12 | nº de alvéolos | 8 | 6 | 5 | 4 | 4 | 4 | un (**não usado** em fórmula — RA2 usa como máximo) |
| D13 | b alv | 11 | 15,5 | 18,5 | 22,9 | 23 | 20,4 | cm |
| D14 | d' | 3,5 | 3,5 | 3,5 | 3,5 | 3,5 | 3,5 | cm |
| D15 | fck da laje | 50 | 50 | 50 | **45** | 50 | **30** | MPa |
| M14 | Σbw,ext | `2·4,48` | `2·5,4` | `6,35·2` | `6,5·2` | `5,87·2` | 23 | cm |
| M15 | Σbw,int | 24,4 | `5·3,4` | `3,9·4` | `5,4·3` | `5,3·3` | 20,4 | cm |
| M12 | Fpi por cabo (valor salvo) | 6 327 | 10 640 | 10 640 | 11 400 | 10 640 | 11 400 | kgf |
| H12 | fck do preenchimento (valor salvo) | 40 | 30 | 40 | 40 | 40 | 30 | MPa |
| E34/E35/E36 | área: fio 7 / cord. 9,5 / cord. 12,7 | 0,385 / 0,548 / 0,987 | | | | | | cm² |

Tabela auxiliar (H34:N37, só texto): força por cabo a 0,70/0,75/0,80 — fio 7: 3 773/4 043/4 312; 9,5: 5 905/6 327/6 749;
12,7: **10 640/11 400**/12 160 kgf.

## Entradas por caso
| Célula | Nome | Unid. | Campo `EntradaCortanteLP` (proposto) | Origem no plugin |
|---|---|---|---|---|
| D11 | h capa | cm | `capa` | camada de capeamento do piso (como na J7) |
| M9 / M10 / M11 | nº fios 7 / cord. 9,5 / cord. 12,7 | un | `n_fio7`, `n_95`, `n_127` | configuração escolhida pelo motor J2 (`"n x Ø"`); fio 7 nunca |
| M12 | Fpi por cabo | kgf | `fpi` | **JQ12** (proposta: 12,7 → valor da aba; 9,5 → 6 327) |
| I11 | nº de alvéolos concretados | un | `n_alv` | otimizador (RA2: 2…D12) |
| H12 | fck do preenchimento | MPa | `fck_alv` | **JQ12** (proposta: valor salvo da aba) |
| W2 | carga total ("SCT") | kgf/m² | `q` | q do motor J2 (F = PP + SC + capa) |
| W4 | L | m | `vao` | vão de cálculo da marca |

## Cálculo (fórmulas vivas, endereços da LP20; LP15 = H+1 nas linhas 18–28 da coluna H)
| Célula | Variável | Fórmula | Unid. |
|---|---|---|---|
| D18 | fctm | `0,3·D15^(2/3)` | MPa |
| D19 | fctk,inf | `0,7·D18` | MPa |
| D20 | fctd | `D19/1,4` | MPa |
| D21 | fctd | `D20·10` | kgf/cm² |
| D22 | As | `M9·E34 + M10·E35 + M11·E36` | cm² |
| D23 | Σbw,1 | `M14 + M15` | cm |
| D24 | d | `D9 + D11 − D14` (capa entra no d) | cm |
| H18 | k | `1,6 − D24/100` | — |
| D25 | ρ1 | `D22/(D23·D24)` | — |
| D26 | Np | `0,8·M12·(M9+M10+M11)` (perdas 20%) | kgf/peça |
| D27 | σcp,1 | `D26/H9` | kgf/cm² |
| H14 | Ec (preenchimento) | `0,85·5600·√H12` | MPa |
| H15 | Ep (laje) | `0,85·5600·√D15` | MPa |
| H22 | Ac2 | `H9 + I11·H10` | cm² |
| H23 | Σbw,2 | `M14 + M15 + 0,5·I11·D13·(H14/H15)` | cm |
| H25 | ρ2 | `D22/(H23·D24)` | — |
| H27 | σcp,2 | `D26/H22` | kgf/cm² |
| **Sem preenchimento** | | | |
| Q7 | Vc,1 | `0,25·D21·H18·(1,2 + 40·D25)·D23·D24` | kgf/peça |
| Q8 | Vp,1 | `0,15·D27·D23·D24` | kgf/peça |
| Q9 → Q10 → **Q11** | VRd1 → por m → **VRk1** | `Q7+Q8` → `/1,25` → `/1,4` | kgf/m |
| **Fábrica (preenchido antes da liberação)** | | | |
| Q16 | Vc,2 | `0,25·D21·H18·(1,2 + 40·H25)·H23·D24` | kgf/peça |
| Q17 | Vp,2 | `0,15·H27·H23·D24` | kgf/peça |
| Q18 → Q19 → **Q20** | VRd1,a1 → por m → **VRk1,a1** | `Q16+Q17` → `/1,25` → `/1,4` | kgf/m |
| **Obra (preenchido após a liberação)** | | | |
| Q25 | Vc,2 | = Q16 | kgf/peça |
| Q26 | Vp,1 | `0,15·D27·D23·D24` (= Q8: protensão sem os alvéolos) | kgf/peça |
| Q27 → Q28 → **Q29** | VRd1,a2 → por m → **VRk1,a2** | `Q25+Q26` → `/1,25` → `/1,4` | kgf/m |
| **Comprimento a preencher** | | | |
| W5 | V | `W4·W2/2` (= I do motor J2) | kgf/m |
| **W7** | Lpreenc | `W4/2 − (W4/2)·Q11/W5 + 0,15` | m (em cada apoio) |

Com I11 = 0: Σbw,2 = Σbw,1, Ac2 = Ac → Q20 = Q29 = Q11 (conferido nas abas LP20 e LP50 salvas).
Comparação é com o **valor característico** VRk (= VRd/1,4), como o Vmáx da tabela: ambos contra V de serviço (q·L/2).

## Mortas
H20 `lpt2 = 85·(f cabo)` (comprimento de transferência — **não entra** no cálculo; SJ16), D28:D30 (Ø do cabo, só para lpt2),
D38 (π), V15 (LP26,5: `Q29/5·3 + Q20/5·2`, SJ13).

## Conferência com a tabela atual (motor J2, capa 5)
VRk1 sem preenchimento (mesmas configurações, capa 5) ÷ Vmáx da tabela: LP15 0,94–0,95 · LP20 1,05–1,11 · LP26,5 1,05–1,08 ·
LP32 0,97–0,99 · LP40 0,98–0,99 · LP50 1,00. As duas fontes são coerentes (±11%); a decisão continua pela tabela (RA1).
LA01 (LP26,5 10×12,7, capa 7, vão 7,90, V = 10 152): VRk1 = 8 658 · fábrica 2 alv = **11 674 ✔** · Lpreenc ≈ 0,73 m.

## Suspeitas (reproduzir como está — JQ8)
- **SJ12** W7 usa VRk1 **sem** preenchimento (Q11) e soma 0,15 m; W2/W4 só preenchidos nas abas LP26,5/LP32 (LP32 com W5
  digitado). Validação (JA2): escrever W2 e W4 em todas as abas e `W5 = W4·W2/2` na LP32 (só na cópia recalculada).
- **SJ13** V15 (LP26,5) — morta.
- **SJ16** lpt2 (H20) calculado e não usado: a cortante não é reduzida na zona de transferência da protensão.
- **SJ17** Se a tabela dá NÃO PASSA mas VRk1 sem preenchimento ≥ V (ex.: LP20, onde a NBR dá até +11%), W7 ≤ 0,15 m.
  Proposta para a JA3: mínimo de 2 alvéolos (RA2) e comprimento = W7 (≥ 0,15 m, o próprio + 0,15).
- **SJ18** fck do preenchimento (H12) só entra na razão Ec/Ep da largura equivalente (H23); Fpi (M12) por aba não depende
  do Ø — com cordoalha 9,5 em LP20/LP26,5 a aba usaria 10 640 (JQ12).

## JQ12 ✅ (2026-12-07)
Valores que a planilha deixa "salvos" por aba: **Fpi** = valor da aba para 12,7 (10 640 / 11 400) e **6 327** quando só há
cordoalhas 9,5; **fck do preenchimento** = valor salvo da aba (LP20 e LP50 = 30; demais = 40). → `entrada_padrao()`.

## Motor e validação (JA2 ✅ 2026-12-07)
- `engine/lp_cortante_engine.py`: `SECOES` (constantes por aba), `EntradaCortanteLP` (células de entrada), `entrada_padrao()`
  (JQ12), `calcular()` → as 37 variáveis da aba (chaves = `CELULAS`; `celulas("LP15")` com o bloco H deslocado),
  `com_alveolos()`. Operações na ordem do Excel.
- `tests/validar_excel_lp_cortante.py`: 40 casos, cada um com entradas nas **6 abas** (13 fixos: valores salvos, LA01 com
  0/2 alvéolos, todos os alvéolos, capa 0/6/10, menor configuração, fio 7 + 9,5 + 12,7, sem cabos, fck do preenchimento
  25/50, Fpi 11 400; 27 aleatórios, semente 29) → Excel 16: **8 640 células, 0 diferenças, erro máx. 1,7e-16**.
  O único resíduo é 1 ULP em `fctm` com fck 45 (LP32): o `^(2/3)` do Excel ≠ `pow` do C/Python. Mantido `**`, como nos
  outros motores (equivale ao `Math.Pow` do porte). Cargas aleatórias com 2 casas (com 16 algarismos o Excel lê 15 e o W5
  difere em 1 ULP). Golden `tests/golden/lp_cortante_casos.json`.
- `tests/test_lp_cortante.py` (249): golden (rel 1e-15), cobertura (6 abas × todos os nº de alvéolos × capas), I11 = 0 →
  Q20 = Q29 = Q11, alvéolos aumentam a cortante e fábrica > obra, LA01 (8 658 → 11 674 com 2 alvéolos; Lpreenc 0,731 m),
  padrões JQ12, deslocamento da LP15, motor sem imports das vigas/lp_engine.
