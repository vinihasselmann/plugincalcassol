# 05 — Pendências e observações

Atualize este arquivo quando a engenharia responder. Marque com ✅ e a data.

## Decididas
| # | Pergunta | Decisão |
|---|---|---|
| P1 | Tetos de taxa | ✅ 2026-11-26 (rev.) — regras do app: passiva ≤ 200 (≤ 160 sem protensão), protendida ≤ **40** kg/m³ |
| P2 | Altura das seções | ✅ 2026-11-26 — formas do catálogo; adequáveis não são usadas; seção modelada fora do catálogo também é testada (regra do app) |
| P3 | Ordem da troca de seção | ✅ 2026-11-26 (rev.) — regra do app: da menor para a maior, pode **reduzir** |
| P4 | Posição das camadas | ✅ 2026-11-26 (rev.) — barras ys 5/12/18 (cam 3 usada); cordoalhas pela fórmula da planilha |
| P5 | Máximo por camada | ✅ 2026-11-26 — **compartilhado** (cordoalhas + barras na mesma camada), regra do app |
| P6 | Ø diferentes entre camadas | ✅ 2026-11-26 — barras: Ø por camada; cordoalha só Ø12,7 |
| P7 | Protensão mínima já acima da faixa | ✅ 2026-11-26 — não aceita (faixa ±10 obrigatória); relata NÃO PASSA com a melhor solução estrutural |
| P8 | Cordoalhas superiores | ✅ 2026-11-26 — sempre 2 Ø9,5 com protensão; barra sup. 2 Ø10 |
| P9 | bf da planilha (15) × catálogo (20) | ✅ 2026-11-26 — catálogo; no Revit bf = SEÇÃO-Largura − ASSENTO-Largura |
| P10 | Origem dos dados no Revit | ✅ 2026-11-26 — config/mapeamento_parametros.json rev. 4, conferido no rvt-exemplo **e em obra real** (V05/V06/V07 L90; todos os parâmetros VP-L encontrados no tipo; TAXA-CA/CP graváveis; LAJE-Sobrecarga 500/1000/2000 kgf/m² e capa 5/7 lidos certo) |
| P11 | Versão do Revit | ✅ 2026-11-26 — **Revit 2025** (.NET 8) |
| — | Faixa C143 × H140, E143/J143 | ✅ 2026-11-26 (rev.) — H140 ± 10 com e sem protensão; E143/J143 fora |
| — | Camada superior | ✅ 2026-11-19 — `BARRA SUP.` e `CABO EQ.` |
| — | Motor × regras | ✅ 2026-11-26 — opção B: cálculo = engine/vpl_engine.py; regras = app existente (docs/03, docs/07 §8) |
| — | Vão da marca | ✅ 2026-11-26 — moda de PEÇA-Comprimento das instâncias |
| — | Sobrecarga do piso | ✅ 2026-11-26 — LAJE-Sobrecarga = revestimento + acidental (janela abre com rev 200, acd = total − 200) |
| — | Marca de tipo vazia | ✅ 2026-11-26 — aviso na janela do plugin |
| P14 | Capa ≠ 5 cm | ✅ 2026-11-26 — usar a capa do modelo: formas do catálogo (bw, bf, hinf) + h = hinf + laje + capa (LP26,5 capa 7 → L74/L84/L94) |
| P15 | Empate na moda dos comprimentos | ✅ 2026-11-26 — usar o maior |
| P13 | Viga que não passa em nenhuma L do catálogo | ✅ 2026-11-26 — **só VP-L**: acima da maior L do catálogo, aumentar a altura de 5 em 5 cm (hinf +5…), com aviso "L estendida — conferir a forma"; não passa até `l_h_max` → avisa |
| P16 | Altura máxima da L estendida | ✅ 2026-11-26 — 120 cm |
| P17 | Limite do catálogo L | ✅ 2026-11-26 — **viga L até L85** (h ≤ 85). L87/L92/L97 do DWG não são catálogo: entram como L estendida (de 5 em 5 cm a partir da maior L ≤ 85 da laje) |
| P18 | Mesma marca apoiando lajes diferentes (obra real V05: LA02 ×10, LA01 ×3) | ✅ 2026-11-26 — opção (a) **pior caso**: cada laje distinta vira um cenário com o vão de cálculo do grupo; vale o cenário mais exigente (não passa > maior h > maior bw > maior taxa CP > maior taxa CA) e a solução é conferida nos outros cenários (Core/Vigas/Leitura/DimensionadorGrupo) |
| P19 | ASSENTO-Altura ≠ laje + capa do piso (V06: 31,5 × 26,5 + 7) | ✅ 2026-11-26 — aviso "conferir a forma"; as candidatas seguem R1 com a capa do modelo. Espessura física = camada estrutural do piso (ou o nome LPxx), não a tabela da planilha (LP26,5 = 27 no cálculo) |
| P20 | VP-L com piso dos dois lados | ✅ 2026-11-26 — vale o lado cujo piso tem Modelo LPxx; o outro só gera aviso; dois LPs diferentes → os dois entram como cenário |
| P21 | Moda do vão com ruído de modelagem (obra real V07: 6 peças entre 947,5 e 953,1 cm perdiam para 3× 307,4) | ✅ 2026-11-26 — comprimentos que diferem até **10 cm** formam uma faixa; vale a faixa com mais peças e, dela, o **maior** comprimento (empate → a faixa maior). V07 → 953,1 cm |
| P22 | Laje mais alta que o assento da peça (V05 assento 25 sob LP26,5) | ✅ 2026-11-26 — cenário **incompatível**: fora do pior caso, aviso "PEÇAS INCOMPATÍVEIS — separar a marca ou corrigir o modelo"; marca só com cenários incompatíveis não fica pronta |

| T1–T21 (VP-T) | Respostas do usuário 2026-11-27 — tabela em docs/08, regras RT1–RT10 em docs/03; T9 família lida no Revit | ✅ 2026-11-27 (todas) |

## Em aberto
| I1–I12 (VP-I) | Respostas do usuário 2026-12-03 — tabela em docs/09, regras RI1–RI10 em docs/03. Formas 2, 5 fora; forma 7 fora do automático; I1-80x50 = 0,277 m² (geometria) | ✅ 2026-12-03 |
| M1–M3 (2026-12-03) | b.capa editável (L 0 / T 40 / I 40); pontuais na T e I como extensão (biapoiada com aviso se engaste > 0); cargas distribuídas da I digitadas | ✅ decididos — docs/09 §Melhorias |
| I14 (VP-I) | Teto da taxa protendida da I | ✅ 2026-12-03 — **50 kg/m³ na I** (L/T seguem 40). Python: `ConfigI`. Revit (I7): config própria da I — `padroes_projeto.json` (travado) não foi alterado |
| I3/I13 (VP-I) | Família I lida no modelo real 30.352-01 (docs/09 §Família I no Revit) | ✅ 2026-12-03 |
| I15 (VP-I) | Nome do tipo novo | ✅ 2026-12-03 — como L/T: **nome do tipo da família para a seção + `-{marca}`**. Varredura dos 69 tipos: `I{h}-{b}x{h}cm`, e `_MS{h.5}cm` na forma de mesa superior mais grossa quando 2 formas têm o mesmo h e b (I3-100/105, I4-120/125). Gravado em `catalogo_vpi.json` → `tipo_revit` (38/38 conferidos) |
| I16 (VP-I) | Tipos I com EXTENSÃO DA ALMA ≠ 0 ou SEÇÃO SUPERIOR visível/altura > 0 | ✅ 2026-12-03 — avisa e não dimensiona (nenhum dos 69 tipos usa) |
| T22 | VP-T bw 25 leve pode não fechar a faixa RT2 (degraus de protensão grandes — docs/03 §VP-T, golden `bw25_vao6`). Manter NÃO PASSA (como P7 da L) ou abrir exceção? | ✅ 2026-12-03 — rodada 1 continua NÃO PASSA (P7); com a opção **"Testar viga sem protensão"** (último recurso, L e T) passa só com barras — docs/03 §Último recurso (`bw25_vao6` → T45/25x25 4Ø20; V08 → T45/25x40 2Ø20) |
| # | Pergunta | Valor provisório no código |
|---|---|---|
| P12 | PDF/DWG: "I5-135x60" tem base cotada 40 — rótulo correto? | ✅ 2026-12-09 — **fica conforme o desenho** (usuário) |

## Fórmulas da planilha que parecem inconsistentes (o motor reproduz como está)
**Decisão do usuário (2026-12-09): todas as fórmulas ficam conforme a planilha** — nada abaixo será "corrigido"; a lista fica
só como registro. Vale para planilhas futuras (pilares etc.): replicar como está.

| Célula | Observação |
|---|---|
| H113 | σinf no ato soma só `G99` (cordoalhas inferiores); H112 soma inferiores + superiores (`C107+C110`). |
| C113, C119 | braço da cordoalha superior usa `hinf − cg + C111`; o Ix (C64) usa `h − cg + C153` para a barra superior. Se a cordoalha superior fica no topo da peça, a excentricidade está ~hsup menor. |
| C171 | `C171 ≤ 10` aceita domínio 4 (não verifica escoamento do aço, εyd ≈ 2,07‰). |
| C18 | 2º ramo do IF testa `fck` em vez de `fck.cp` (sem efeito para fck.cp ≤ 50). |
| C22 | `Eci.j = 5600·fckj` sem raiz (não é usada em nenhuma outra célula). |
| bw.eq, fat.f | nomes definidos com `#REF!` (não usados). |
| C206 | Vsd = maior reação; não considera dente Gerber (texto do C233 avisa). |

## Fórmulas da planilha VP-T que parecem inconsistentes (o motor VP-T vai reproduzir como está)
Detalhes em docs/02-planilha-VPT.md §"Fórmulas que parecem inconsistentes".
| Célula | Observação |
|---|---|
| C21 | 2º ramo do IF testa `fck` em vez de `fck.cp` (igual à VP-L C18). |
| N69:O69 | PP da LP26,5 = 370 kgf/m² (VP-L: 340). Dúvida T18. |
| C35/C36/D67/L67 | VLOOKUP aproximado na tabela de lajes. |
| C122 / C123 | possível sobreposição da capa sobre bf; revestimento com bf/2 por laje. |
| N121/N122 | engaste só com 1,4·(g3+q). |
| C205 | limite σinf de montagem = 0 (VP-L: −fctf·10·fck.mt/fck). Dúvida T20. |
| C271 × C290 | γc 1,4 no domínio 3 × 1,3 no domínio 2. |
| C291 | "ACC − As,eq" não usado. |
| C323 | Vc0 com a área `ac − bw·yp` em vez de bw·d. |
| C337 | estribo da mesa com 3,35 cm²/m fixo. |

## P23 — faixa R2 da tensão inferior × J112 (2026-12-07) ✅ decidida
A faixa "H140 − 10 ≤ C143 ≤ H140 + 10" (R2, herdada do app; P7 a tornou obrigatória) **não é verificação da planilha**
(E143/J143 não são exigidas). Na `VIGA 01 - VPL 40X75` (vão 10,825) é ela que obriga 6 barras (4Ø25 + 2Ø16, 163,9 kg/m³, custo 705):
sem a faixa passariam L70 com 6+3 cord. + 2Ø25 + 2Ø12,5 (134,3 kg/m³, custo 615) ou L75 com 6+2 cord. + 2Ø25 (120,4, custo 620),
todas aprovadas nas verificações da planilha, MRU/Msd ≥ 1,10 e tetos de taxa — **mas com C143 ≈ −80 (tração ~2× o limite de
fissuração H140): fissurariam em serviço**. O limite de baixo da faixa é de segurança (fissuração); o de cima, de economia.
**Decisão do usuário (2026-12-07): faixa mantida; a J112 (σsup no ato da protensão) pode exceder sem problemas, em todas as
vigas (L/T/I/R), sempre com 2 cordoalhas superiores.** Resultado na viga: L75, 6 + 5 cord., 2 Ø9,5 sup., 2 Ø10 — taxa passiva
94,5 kg/m³ (era 163,9), custo 603 (era 705); "seção condizente" (usuário).

## Planilha de laje LP — suspeitas SJ1–SJ6
Detalhes e decisões em docs/02-planilha-LP.md §Suspeitas (etapa J1, 2026-12-04): SJ1 (só 3 configurações) e SJ2 (LP15)
= **regras** (copiar como está); SJ3/SJ4 (continuidade/alvéolos) **standby**; SJ5 (tabelas fixas capa 5/fck 30) e SJ6
(capa + 1 cm) reproduzidas como estão. J13/J14 (alvéolos, continuidade) aguardam as planilhas do PC da empresa.

**2026-12-07:** planilhas de cortante/alvéolos e PREENCHIM+CONT recebidas → plano e decisões em
**docs/17-plano-lajes-alveolos-continuidade.md**. SJ7–SJ13 = reproduzir como está (JQ8). JQ9 ✅ (`TAXA-CA` da laje em
kg/m² = 0,2 × As⁻, coluna R da planilha simples). Abertas: **JQ10** (tabela de esforços por capa — reabre SJ5; PP da tabela
× planilha LP) e **JQ11** (continuidade pelo bloco N:V da planilha simples × calculadora JC; origem do P1). SJ14/SJ15 em docs/17 §4.

## Observação de aritmética (não é pendência de engenharia)
- O Excel zera `a − b` quando a e b distam ≤ 7 ULPs (medido no Excel 16, 2026-11-27). O motor VP-T reproduz isso no
  diagrama de momentos (apoio); só DT118/H47 (informativos) dependem disso — docs/02-planilha-VPT.md §Motor e validação.

## Fórmulas da planilha VP-I que parecem inconsistentes (o motor VP-I vai reproduzir como está)
Detalhes em docs/02-planilha-VPI.md §Fórmulas que parecem inconsistentes (etapa I1, 2026-12-03). Decisão padrão (como na
T21): **manter como está**, salvo indicação da engenharia.
- SI1 N160 — encurtamento elástico sem o momento do cabo superior (a VP-T inclui).
- SI2 C170/C171 — perdas finais (1−%pi)·(1−(%pf−%pi)) em vez de (1−%pf).
- SI3 C278 — pré-alongamento do domínio 2 com %pf (a VP-T usa %pi).
- SI4 C188 — TX.s com h.v/10 (a VP-T usa h/10).
- SI5 C262 × C282 — fyd·10 (4347,83) × 4347.
- SI6 densidade 0,782 × 0,785 (igual à VP-T).
- SI7 VRd2/Vc0 com largura `ba` no trecho moldado no local.
- SI8 lajes de espessuras diferentes: moldado com a altura da maior laje (sem degrau).
- SI9 J221 (σinf ELS-F ≥ −fctf·10): ✅ 2026-12-03 **não exigida** no otimizador (como E228/J228 da T); quem manda é a
  faixa RI2 em C221. SI1–SI8: mantidas como estão.

## Viga sem laje (docs/19, 2026-12-08)
- **SL-d (VP-T, C84):** `hs = MÍN(lp.1, lp.2) − hc`. Com um lado "0" (sem laje) e **hc > 0**, hs fica negativo (−hc) e a área
  moldada no local (C107 = bf.eq·hs) fica negativa. Com hc = 0 (padrão do catálogo) hs = 0, sem problema. O motor replica a
  planilha; a janela vai avisar/bloquear esse caso (SL5) até a engenharia decidir.
- **SL-d — FECHADA (usuário 2026-12-09):** elementos moldados in loco não entram no plugin (hc = 0 sempre).
- **SL-e (VP-T, C109/E109):** sem laje nos dois lados e capa 0 → a.cap = 0 e a planilha dá #DIV/0! na seção composta e nas
  tensões de serviço. Proposta: capa simbólica 0,001 cm (CAPA_ZERO_T), validada no Excel — ✅ aprovada pelo usuário 2026-12-09 (aplicada no otimizador da T, docs/19 §SL3).

## P24 — terças W apoiadas em vigas L/R (2026-12-09) ✅ fechada
- A planilha da L (e a R, que usa o motor da L) não tem carga distribuída extra; o motor da L não pode mudar. Hoje (P2) a reação
  das W apoiadas em L/R **não entra no cálculo** — a janela mostra uma barra vermelha com G1/G2/Q por marca.
- Decidir: (a) deixar assim (W só apoia em I/T/J na prática); (b) SC-G1/G2/Q na **R** (arquivos próprios, revalidar no Excel);
  (c) converter a reação em parede/pontuais na L; (d) outra. Ver docs/20 §P2.
- **Resposta do usuário (2026-12-09): a W não apoia em L nem em R** → opção (a): fica só a barra de aviso (caso de modelagem errada).
