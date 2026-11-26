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
| R9 | **Aprovação:** verificações da planilha (abaixo) + **MRU/Msd ≥ 1,10** + R2 + taxa passiva ≤ **200** kg/m³ (≤ **160** sem protensão) + taxa protendida ≤ **40** kg/m³. Os três tetos são **configuráveis por tipologia de viga** (L, T, I, R): padrão em `config/padroes_projeto.json` → `limites_taxas`; o projetista muda na janela de dimensionamento e pode salvar como padrão do usuário (`%AppData%\Cassol\Dimensionamento\limites_taxas.json`, que vence o da obra). 200/160/40 = valores do app. | `aprovado()` |
| R10 | **Escolha dentro da seção:** menor tupla, em ordem lexicográfica (abaixo), igual à do app. | `pontuacao()` |
| R11 | Capa só **5, 7 ou 10** cm. | `capas_permitidas` |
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
- **Com protensão:** estágio de camadas (1, 2, 3) → nº total de barras → distância à faixa →
  nº de cordoalhas → cordoalhas na camada 3 → taxa passiva → taxa protendida → |MRU/Msd − 1,10| →
  menor Ø de barra usado.
- **Sem protensão:** estágio → nº de cordoalhas (0) → cordoalhas na camada 3 → nº de barras →
  taxa passiva → taxa protendida → |MRU/Msd − 1,10| → menor Ø.
- Empate: vence o primeiro gerado. A ordem de geração é a do app: estágio, depois Ø1/Ø2/Ø3, depois
  quantidades. O espaço de busca é de 18 750 layouts por seção para bw 40.
- Sem protensão e com protensão competem na mesma busca. Não existe mais a regra "sempre tentar
  sem protensão primeiro"; o resultado sem protensão aparece quando é o melhor pela ordem acima.

## Quando nada passa
Só depois de esgotar também as L estendidas (R12).
O resultado é "NÃO PASSA", acompanhado da melhor solução que passou só nas verificações da planilha
(ou, na falta dela, da de maior MRU/Msd). A mensagem lista os critérios que faltaram.

## Pontos de atenção (2026-11-26)
- **Capa do modelo (P14, decidida):** o catálogo foi desenhado com capa 5 (hsup = laje + 5). As formas
  definem bw, bf e hinf; a altura usa a capa lida do piso. Ex.: LP26,5 (27 na planilha) com
  capa 7 → L74/40x40, L84/50x40, L94/60x40 (caso 18 do golden). Aqui o plugin **difere do app**,
  que com capa ≠ 5 só testava a seção modelada.
- Tempo: Python 1–3 s por viga (18 750 cálculos por seção); C# (etapa 3) ≤ 0,5 s no pior caso do golden
  (9 seções), com o cálculo de cada seção em paralelo e a escolha sequencial — sem poda, resultado idêntico.
