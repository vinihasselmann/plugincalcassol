# 03 — Regras de dimensionamento (VP-L)

**Decisão de 2026-11-26 (opção B, docs/07 §8):**
- O **cálculo** vem do motor desta pasta (`engine/vpl_engine.py`, réplica da planilha validada contra o Excel).
- As **regras de detalhamento e de troca de seção** vêm do app existente
  (`calcvigas-main/engine/structural_frame.py::_optimize_vpl_case`), confirmado pela engenharia.

Implementação: `engine/vpl_otimizador.py`.

Paridade das regras: `tests/comparar_otimizador_app.py` roda o otimizador do app trocando apenas o
cálculo pelo nosso motor. Em 18/18 casos do golden ele escolhe a mesma seção e a mesma armadura.

As regras anteriores (faixa ±5 unilateral sem protensão, só subir de seção, tabelas independentes,
escolha por custo) foram substituídas. O histórico está em docs/07 §5 (D1–D20).

## Regras
| # | Regra | Implementação |
|---|---|---|
| R1 | **Seções candidatas:** a modelada (mesmo fora do catálogo, com aviso) + todas as L do catálogo da mesma laje e mesmo bw, com **h = hinf + laje + capa do modelo** (decisão 2026-11-26; o app só aceitava capa 5), da **menor para a maior** (h·bw). A primeira seção com solução aprovada vence. Por isso a seção **pode ser reduzida**; a janela mostra "reduzir/aumentar seção para …". | `sequencia_secoes()` |
| R2 | **Faixa** `H140 − 10 ≤ C143 ≤ H140 + 10` kgf/cm², **com ou sem protensão**. E143 e J143 da planilha não são exigidas. Sem cordoalhas, a camada 1 recebe 0,0001 (exigência da planilha). | `distancia_faixa() == 0`, `tol_c143 = 10` |
| R3 | **Camadas compartilhadas:** cordoalhas + barras da mesma camada ≤ limite do bw. A camada 2 só entra com a camada 1 completa (cordoalhas + barras), e a 3 só com a 2 completa. | `layouts()` |
| R4 | Limite por camada: bw 25 → 4/5/4; 30 → 6/7/6; 40 → 8/9/8; 50 → 10/11/10. | `MAX_CAMADA` |
| R5 | **Paridade:** nunca 1 cordoalha nem 1 barra numa camada. Barras **pares** em todas as camadas. Camada 1 com **≥ 2 barras**. Cordoalha na camada 2 exige cordoalha na 1; na camada 3 exige nas camadas 1 e 2. | `layout_valido()` |
| R6 | Cordoalha inferior **só Ø12,7**. Barras inferiores com **Ø independente por camada**, entre 10 / 12,5 / 16 / 20 / 25. | `phi_cord`, `phi_barra_inf` |
| R7 | Superior: com protensão, **2 Ø9,5** no `CABO EQ.`. Sempre **2 Ø10** na `BARRA SUP.` | `n_cord_sup`, `n_barra_sup`, `phi_barra_sup` |
| R8 | **Posições:** barras em ys = **5 / 12 / 18** cm (camadas 1/2/3); cordoalhas pela fórmula da planilha C96:C98 (`cob + 1 + Ø/20`, +4, +8). | `ys_barras` |
| R9 | **Aprovação:** verificações da planilha (abaixo), **exceto a J112** (σsup no ato da protensão — dispensada em L/T/I/R por decisão do usuário 2026-12-07; vira aviso; 2 cord. sup. Ø9,5 continuam fixas) + **MRU/Msd ≥ 1,10** + R2 + taxa passiva ≤ **200** kg/m³ (≤ **160** sem protensão) + taxa protendida ≤ **40** kg/m³. Os três tetos são **configuráveis por tipologia de viga** (L, T, I, R): padrão em `config/padroes_projeto.json` → `limites_taxas`; o projetista muda na janela de dimensionamento e pode salvar como padrão do usuário (`%AppData%\Cassol\Dimensionamento\limites_taxas.json`, que vence o da obra). 200/160/40 = valores do app. | `aprovado()` |
| R10 | **Escolha dentro da seção:** menor tupla, em ordem lexicográfica (abaixo), igual à do app. | `pontuacao()` |
| R11 | ~~Capa só 5, 7 ou 10 cm~~ → **capa livre** (qualquer valor ≥ 0) em L, T e I — trava removida a pedido do usuário em 2026-12-07 (diverge do app). | checagem `capa >= 0` nos otimizadores |
| R12 | **L estendida (P13/P17, só VP-L):** o catálogo L vale só até **L85** (`l_h_catalogo_max`). Acima da maior L ≤ 85 da laje, a altura cresce de **5 em 5 cm** (hinf +5…), mesma bw/bf, até `l_h_max` = **120 cm**. Ex.: LP32 → L77 (catálogo), L82/45, L87/50, L92/55… (estendidas). Só é alcançada quando nenhuma seção do catálogo passa; vem com aviso "conferir a forma". O app não tinha essa regra. | `l_passo_extra`, `l_h_max` |
| R13 | **Lajes diferentes na mesma marca (P18):** cada laje LP distinta apoiada pelas peças da marca é um cenário (mesma seção, vão = moda do grupo); dimensiona pelo **pior caso** (não passa > maior h > maior bw > maior taxa CP > maior taxa CA) e confere a solução nos outros cenários. | `DimensionadorGrupo` |
| R15 | **Vão da marca (P15/P21):** moda de PEÇA-Comprimento por faixas de 10 cm (o maior da faixa vencedora). **Laje que não cabe no assento (P22):** cenário incompatível, fora do pior caso, com aviso. | `AgrupadorVigas.Moda` |
| R14 | **Lado da laje (P20):** vale o piso com Modelo LPxx; piso não LP do outro lado só gera aviso. **P19:** ASSENTO-Altura ≠ espessura da laje + capa → aviso "conferir a forma". | `AgrupadorVigas` |

"Camada superior" = linhas `BARRA SUP.` (D153) e `CABO EQ.` superior (D101).

## Verificações da planilha exigidas
`ato_sup, ato_inf, montagem_sup, montagem_inf, elsd_sup, elsf_sup, elu_flexao, elu_biela, dominio`.
O app antigo não tinha as verificações de montagem nem de domínio. Elas continuam valendo porque
fazem parte do cálculo da planilha. No teste de paridade, essas verificações entram no "PASSA" dos
dois lados.

## Ordem de escolha (R10)
**2026-12-07 (usuário): MENOS BARRAS primeiro, depois MENOS CORDOALHAS** — "não encher a viga de barras e cordoalhas;
sempre o menor número com maior bitola". Vale para L, T, I e R (Python e C#), com e sem protensão (uma ordem só):
**nº total de barras** → **nº de cordoalhas** → estágio de camadas (1, 2, 3) → distância à faixa → cordoalhas na camada 3 →
taxa passiva (entre as de mesma quantidade, a mais leve) → taxa protendida → |MRU/Msd − 1,10| → menor Ø de barra usado.
- Histórico: ordem do app (estágio → nº de barras → faixa → cordoalhas → … → taxa passiva em 6º) até 2026-12-07; no mesmo
  dia, uma tentativa com a taxa passiva em 1º foi **rejeitada** pelo usuário (trocava 2Ø25 por 6Ø10 + 4Ø10).
- Caso `referencias/teste/VIGA 01 - VPL 40X75` (L75, vão 10,825): o mínimo de barras que passa é 6 (4Ø25 + 2Ø16) por causa da
  **faixa R2** (C143 em H140 ± 10) somada à J112 — sem a faixa, passariam L70 com 2Ø25 + 2Ø12,5 ou L75 com 2Ø25 (P23, docs/05).
- A seção continua sendo a 1ª que passa (R1); a ordem acima vale dentro da seção.
- Empate: vence o primeiro gerado. A ordem de geração é a do app: estágio, depois Ø1/Ø2/Ø3, depois
  quantidades. O espaço de busca é de 18 750 layouts por seção para bw 40.
- Sem protensão e com protensão competem na mesma busca. Não existe mais a regra "sempre tentar
  sem protensão primeiro"; o resultado sem protensão aparece quando é o melhor pela ordem acima.

## Quando nada passa
Só depois de esgotar também as L estendidas (R12).
O resultado é "NÃO PASSA", acompanhado da melhor solução que passou só nas verificações da planilha
(ou, na falta dela, da de maior MRU/Msd). A mensagem lista os critérios que faltaram.

### Último recurso: "Testar viga sem protensão" (L e T — decisão do usuário 2026-12-03)
Caso real: V08 (obra 30.352-01), viga T de rampa, vão 2,47 m, 1000 kgf/m² — à mão passa só com 2Ø20
(`planilha_mao/VIGA 08 - VPT (teste de viga sem protensão)`), mas o otimizador dava NÃO PASSA: todo layout CA reprovava
na σinf de montagem ≥ 0 (T20) e os com protensão ficavam acima da faixa RT2.
- **Rodada 1 = otimizador de sempre, sem nenhuma mudança.** Só se ela der NÃO PASSA **e** a opção estiver ligada roda a
  **rodada 2**: mesmas seções e ordem, só layouts **sem cordoalha**, mesma pontuação. Na rodada 2 deixam de ser exigidos
  **só** `montagem_inf` (σinf na montagem) e a faixa da tensão inferior (L: C143 em H140 ± 10; T: C228 em H223 ± 10).
  Continuam exigidas as outras verificações da planilha, MRU/Msd ≥ 1,10 e taxa CA ≤ teto sem protensão (160).
- Solução da rodada 2 → mensagem **"aprovada só com barras (viga leve)"** + aviso dizendo o que não foi exigido.
- Opção **C**: caixa geral na Configuração do otimizador de cada aba (padrão **ligada**; trocar vale para todas as marcas)
  + caixa por marca na janela de entradas (vem da geral, pode ser trocada só naquela viga).
- **Não vale para a I** (convenção: I sempre protendida; R futuramente sim).
- Código **separado** dos otimizadores: `engine/sem_protensao.py` e `Core/Vigas/SemProtensao/SemProtensao.cs` (só chamam
  as funções públicas; otimizadores, motores e goldens antigos da L e da T intocados). Na L mudaram só as telas
  (`VmEntradas.cs`, `VmDimensionamento.cs` — hashes da trava atualizados com o motivo).
- Garantia (golden `tests/golden/sem_protensao.json`, 20 casos L + 20 T + V08): todo caso que passa na rodada 1 fica
  idêntico; mudam só `bw25_vao6` (T45/25x25 4Ø20) e V08 (T45/25x40 2Ø20) — `tests/test_sem_protensao.py`, `SemProtensaoTests`.

## Pontos de atenção (2026-11-26)
- **Capa do modelo (P14, decidida):** o catálogo foi desenhado com capa 5 (hsup = laje + 5). As formas
  definem bw, bf e hinf; a altura usa a capa lida do piso. Ex.: LP26,5 (27 na planilha) com
  capa 7 → L74/40x40, L84/50x40, L94/60x40 (caso 18 do golden). Aqui o plugin **difere do app**,
  que com capa ≠ 5 só testava a seção modelada.
- Tempo: Python 1–3 s por viga (18 750 cálculos por seção); C# (etapa 3) ≤ 0,5 s no pior caso do golden
  (9 seções), com o cálculo de cada seção em paralelo e a escolha sequencial — sem poda, resultado idêntico.

---

# VP-T — regras do otimizador (respostas do usuário 2026-11-27, docs/08)
Valem **só para a viga T**. As regras da VP-L acima **não mudam** (CLAUDE.md, regra inviolável).
Células da planilha T: docs/02-planilha-VPT.md.

| # | Regra |
|---|---|
| RT1 | **Candidatas:** seção modelada + T do catálogo (`catalogo_secoes.json["T"]`) com o **mesmo bw**, da menor para a maior; a primeira aprovada vence (**pode reduzir**). **Sem T estendida**: se nenhuma passa → NÃO PASSA com a melhor tentativa. |
| RT2 | **Faixa** `H223 − 10 ≤ C228 ≤ H223 + 10` kgf/cm² (σinf ELS-D × −fctf·10), com e sem protensão. E228 e J228 não exigidas. |
| RT3 | Camadas compartilhadas e limites por bw iguais a R3/R4 (25 → 4/5/4; 30 → 6/7/6; 40 → 8/9/8; 50 → 10/11/10). |
| RT4 | Paridade igual a R5. |
| RT5 | Cordoalha inferior **só Ø12,7** (inclusive camada 3); barras Ø por camada ∈ {10; 12,5; 16; 20; 25}. |
| RT6 | Dados da planilha T: barras em ys **5 / 12 / 18**; cordoalhas pela fórmula C153:C155 (`cob+1+Ø/20`, +4, +8); **barra superior 2Ø12,5**; **cabo superior 2Ø9,5 obrigatório com protensão** (0 sem protensão) — T7b, como na L. |
| RT7 | **Aprovação:** verificações da planilha T (J169, J170, E207, E208, E225:E227, J225:J227, B300, B310, B321) + **MRU/Msd ≥ 1,10** + RT2 + tetos `limites_taxas.T` (200 / 160 sem protensão / 40). |
| RT8 | Escolha: mesma ordem lexicográfica da L (R10); custo fora. |
| RT9 | Entradas fixas da T: `b.capa` = 40, `hc` = 0, engaste esq./dir. = 0 (editável na janela), σinf montagem ≥ 0 (C205), PP LP26,5 = 370 (tabela da planilha T). Sem cargas pontuais. |
| RT10 | Revit: tipo novo `T{h}-{bw}x{hinf}cm-{marca}`, mesma Marca de tipo (como a L). |
| RT11 | (M1/M2, 2026-12-03) `b.capa` digitável por marca (padrão 40); até 2 **cargas pontuais** como extensão do plugin (convenção da L, biapoiada — docs/02-planilha-VPT.md §Extensão). |

## VP-T — como o otimizador aplica (engine/vpt_otimizador.py, etapa T5, 2026-11-27)
- **Ordem das candidatas (RT1):** mesmo bw, por **(h, área do pré-moldado, hinf)** — com h igual vem primeiro a de
  menos concreto (ex.: bw 40: T45/25 → T50/25 → T55/35 → T55/25 → T60/35 …, 15 seções). A modelada fora do catálogo
  entra na mesma ordem, com aviso. Seção trocada: "reduzir/aumentar seção para T…".
- Seção montada a partir do catálogo: bw, h.1 = hinf, h.2 = 10, h.3 = mesa, hc = 0 (RT9).
- Espaço de busca idêntico ao da VP-L (18 750 layouts para bw 40; 725 para bw 25), mesma pontuação lexicográfica.
- Quando nada passa: relata a melhor tentativa que passa nas verificações da planilha (senão a de maior MRU/Msd)
  e lista **os motivos** (verificações, taxas, MRU/Msd, faixa C228).
- Desempenho (Python): 2–25 s por viga que passa; até ~45 s quando nenhuma das 9 seções bw 50 passa. Os
  diagramas do motor ficam em cache (dependem só de cargas/vão/engaste — resultado idêntico).
- **Observação (para a engenharia):** em T bw 25 leve (ex.: vão 6 m, LP15) a faixa RT2 pode não fechar: com 4 por
  camada e cordoalhas em pares, a protensão anda em degraus grandes (4 cordoalhas → C228 −27,7, acima de −32,8;
  menos não passa nas verificações). Mesmo comportamento decidido para a L (P7: não aceita) — relatado como NÃO PASSA.

---

# VP-I — regras do otimizador (respostas do usuário 2026-12-03, docs/09)
Valem **só para a viga I**. As regras da VP-L e da VP-T acima **não mudam**.
Células da planilha I (`referencias/VIGA 01 - VPI 50X90.xlsx`): docs/02-planilha-VPI.md (etapa I1).

| # | Regra |
|---|---|
| RI1 | **Candidatas:** seção modelada + I do catálogo (`engine/catalogo_vpi.json`, só **formas 1, 3, 4 e 6**) com o **mesmo b** (mesa inferior), **qualquer forma**, da menor para a maior; a primeira aprovada vence (**pode reduzir**). Formas 2 e 5 (topo mais largo que a base) **não são usadas**; forma 7 (cavidade na mesa) fica **fora do automático** — se a modelada for forma 7, avisa e não dimensiona. Sem "I estendida". |
| RI2 | **Faixa da tensão inferior perto de zero:** `−10 ≤ C221 ≤ +10` kgf/cm² (σinf ELS-D), com e sem protensão — **padrão −10…+10 desde 2026-12-09** (era −5…+5; editável na Configuração do otimizador, aba I). Motivo: cada cordoalha move C221 ≈ 15,6 kgf/cm², a faixa de 10 muitas vezes não tinha nenhuma quantidade de cordoalhas dentro e o otimizador enchia de barras só para corrigir 1–2 kgf/cm² (VIGA 01 - VPI 40X105: taxa CA 185 → 107). E221 e J221 não exigidas (SI9, 2026-12-03). (L/T usam −fctf·10 ± 10 — não muda.) |
| RI3 | Camadas compartilhadas cordoalhas + barras, limite pela largura da mesa inferior: 40 → 8/9/8; 50 → 10/11/10; **55 → 10/11/10**. |
| RI4 | Paridade igual a R4/R5 (nunca 1 por camada; barras pares; cam 1 ≥ 2 barras). |
| RI5 | Cordoalha inferior só Ø12,7; barras Ø por camada ∈ {10; 12,5; 16; 20; 25}. |
| RI6 | Barras em ys **5 / 12 / 18** (como L/T, não os 4/8/15 do caso real); cordoalhas pela fórmula C147:C149; cabo superior 2Ø9,5 obrigatório com protensão (0 sem); barra superior 2Ø10. |
| RI7 | **Aprovação:** verificações da planilha I (docs/02-planilha-VPI.md §Verificações) + MRU/Msd ≥ 1,10 + RI2 + tetos da I **200 / 160 sem protensão / 50** (I14, 2026-12-03 — L e T continuam 40). A taxa passiva da planilha I (C339) **inclui o estribo**. |
| RI8 | Escolha: mesma ordem lexicográfica da L/T; custo fora. |
| RI9 | Entradas padrão da I: `b.capa` = 40 (digitável por marca desde M1, 2026-12-03 — vale para L/T/I: L 0, T 40, I 40); fck 50 / fckj 35 / fck.cp 40 / cob 2,5; SC-G1/G2/Q, parede e engaste = 0 (editáveis); PP das lajes = tabela da planilha I. Sem cargas pontuais. |
| RI10 | Revit: tipo novo = nome do tipo da família para a seção (`tipo_revit`) + `-{marca}` (I15). |
| RI11 | (M1/M2/M3, 2026-12-03) `b.capa` digitável por marca (padrão 40); cargas distribuídas SC-G1/G2/Q digitadas; até 2 **cargas pontuais** como extensão do plugin (convenção da L, biapoiada — docs/02-planilha-VPI.md §Extensão). |

## VP-I — como o otimizador aplica (engine/vpi_otimizador.py, etapa I5, 2026-12-03)
- **Candidatas (RI1):** catálogo `engine/catalogo_vpi.json` com o mesmo b, qualquer forma (1/3/4/6), por **(h, área,
  nome)** — com h igual vem a de menos concreto (ex.: b 50: I1-65 … I1-80, I3-90, I3-95, **I4-100 antes de I3-100**, …,
  19 seções; b 40: 19; b 55: 5). A modelada é reconhecida pela geometria (bs, bw, ba, h.1…h.5); fora do catálogo entra
  na mesma ordem com aviso. Mensagem de troca: "reduzir/aumentar seção para I…".
- Montagem: geometria da seção, **b.capa = 40** (a planilha VIGA 01 usa 170), cordoalhas Ø12,7, cabo sup. 2Ø9,5 com
  protensão, barras ys 5/12/18, barra sup. 2Ø10.
- Espaço de busca: b 40 → 18 750 layouts (= L/T); b 50 e 55 → 50 780. Pontuação lexicográfica igual à L/T, com a
  distância à faixa −5…+5 no lugar da RT2.
- Desempenho (Python): 5–40 s por viga que passa; ~21 s (b 40/55) a ~80 s (b 50, 19 seções) quando nada passa.
- **VIGA 01 (caso real):** a armadura à mão (8+3 cordoalhas, 2Ø25) dá C221 = −18,6 (fora da faixa). Com teto CP 40 o
  otimizador subia para I3-95x50; **com o teto 50 (I14)** ele **reduz para I1-80x50**: 6+9 cordoalhas Ø12,7, barras
  4Ø25 + 2Ø20; C221 −3,9; MRU/Msd 1,35; CA 184,8; CP 45,1.
- **I14 (2026-12-03):** com teto CP 40, 8 de 21 casos válidos do golden passavam; vários moderados reprovavam só pela taxa
  CP (43–49). O usuário fixou **50 kg/m³ só na I** → 12 de 21 passam. Os que seguem reprovando (vãos 14–22 m com
  LP32–LP50) estouram a capacidade do catálogo (MRU/Msd, σinf). Desempenho C# (I6): 0,6–2,8 s por viga.

## Laje LP — regras RJ (etapa J3, 2026-12-04; respostas do usuário em docs/12-plano-lajes.md)
Cálculo = `engine/lp_engine.py` (réplica da planilha de laje, docs/02-planilha-LP.md); escolha/sugestão =
`engine/lp_otimizador.py` (J5).
| # | Regra |
|---|---|
| RJ1 | **Grupo = Marca de tipo** do piso (LAxx). Laje = Piso cujo tipo tem `Modelo` LPxx e `LAJE-Sobrecarga`/`LAJE-Vão` preenchidos (como o Renumerar, D6). |
| RJ2 | **Vão de cálculo = maior comprimento de peça** entre apoios de vigas, medido no modelo (docs/12 §Vão de cálculo); trechos que terminam sem viga são **ignorados**. Marca = maior vão entre os pisos dela. |
| RJ3 | Entradas: SC = `LAJE-Sobrecarga` (total), capa = camada de capeamento do tipo, LP = `Modelo`. Por metro de largura. |
| RJ4 | **Configurações de cordoalhas = só as 3 da planilha por LP** (padrão Cassol; nunca outras). LP15 com a lógica da planilha (copiada). |
| RJ5 | Passa → grava `LAJE-Número de Cabos` e `LAJE-Diâmetro dos Cabos` (e o `LAJE-Vão` medido, com aprovação). |
| RJ6 | **Não passa → 1º perguntar** se quer aumentar a LP: sugere a **próxima LP mais espessa que passa** + o **assento das vigas** que a recebem (espessura da LP nova + capa). Se recusar → continuidade → alvéolos preenchidos (**standby**, J13/J14 — planilhas da Cassol no PC da empresa); por ora fica NÃO PASSA com aviso. |
| RJ7 | Botão próprio **"Dimensionar lajes"** (separado das vigas). |
