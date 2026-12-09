# Fase 2b — Lajes LP: alvéolos preenchidos e continuidade — plano de ataque

Retoma J13/J14 (standby em docs/12). Planilhas recebidas em 2026-12-07 (`referencias/`, não versionadas, como as outras):
| Arquivo | O que é |
|---|---|
| `LAJES DIMENSIONAMENTO A CORTANTE.xlsx` | cortante resistente pela NBR 14861 §7.3, **sem / com alvéolos preenchidos** — uma aba por LP (6) |
| `LAJE - LP20 PREENCHIM+CONT.xlsx` · `LAJE - LP26,5 PREENCHIM+CONT.xlsx` | calculadora NBR 14861 completa (kN): cortante, MRd, fissuração, flechas, fendilhamento; **continuidade + preenchimento** |
| `TABELA DE ESFORCOS LAJES CASSOL.xls` | tabela Mmáx/Vmáx por LP × configuração × **capa (sem, 5, 6, 7 cm)**, fck 30 — sem fórmulas |

Prefixos: **JA** = alvéolos preenchidos (planilha de cortante) · **JC** = preenchimento + continuidade (calculadora).
Estado: **JA0/JC0 ✅ 2026-12-07** (este plano + respostas JQ1–JQ9, JQ11) · **JA1 ✅ 2026-12-07** (docs/02-planilha-LP-cortante.md).
**JA2 ✅ 2026-12-07** (motor da cortante, 0 diferenças no Excel). **JT ✅ 2026-12-07** (JQ10: tabela de esforços na capa real). **JA3 ✅ 2026-12-07** (otimizador dos alvéolos). **JA4 ✅ 2026-12-07** (porte C#). **JA5 código ✅ 2026-12-08** (janela + gravação `ALVEOLO-*`) → 🔶 teste no Revit. **JC1–JC4 ✅ 2026-12-08** (calculadora NBR traduzida automaticamente, 0 diferenças no Excel; otimizador; porte C#). **JC5 código ✅ 2026-12-08** (γM,A/γM,B na janela) → 🔶 teste no Revit. Prefixo **JK** = continuidade simples (bloco N:V). **JK1 ✅ / JK2 código ✅ 2026-12-08** → 🔶 teste no Revit.

## ▶ Onde paramos (2026-12-08, noite) — continuidade simples (JK1–JK2)
Pedido do usuário: "resolva a continuidade simples para todas as LP". Feito do mesmo jeito do γM automático:
- **JK1 ✅** `engine/lp_continuidade.py` (arquivo próprio; réplica J3:J8 intocada): bloco N:V da Plan1 (N cortante, O, P momento
  positivo, T d, U Σbw/1,25, V linha neutra, Q As⁻, R taxa) com P1 (célula P1) e fck capa (L6). `tests/validar_excel_lp_continuidade.py`:
  **40 casos × 48 células no Excel 16 → 0 diferenças, erro 0** (74 células #NUM! = SJ14 → None no motor); golden
  `tests/golden/lp_continuidade_casos.json`; `tests/test_lp_continuidade.py`.
- **Regra do plugin (a planilha só pinta de vermelho):** com P1, a configuração testada (menor → maior) passa se **P ≤ Mmáx e N ≤ Vmáx**
  (tabela na capa real, JQ10), vão ≤ vão máximo (não na LP15, SJ2) e As⁻ calculável (SJ14). **Automático = menor P1 que passa**
  (passos de 100 kgf·m/m, P1 no laço de fora); digitado → vale o digitado; apagar → automático. Continuidade aumenta a cortante
  (SJ15): só resolve falta de momento (LA01, que falha por cortante, continua nos alvéolos).
- **Ordem J15:** aumentar LP → **continuidade simples (todas as LP)** → alvéolos (cortante; LP20/LP26,5 pela calculadora NBR com γM).
  A calculadora NBR continua como está (independente do P1). O aviso "continuidade em standby" saiu; no lugar, quando a continuidade
  não resolve: `AVISO_CONTINUIDADE`.
- **TAXA-CA** = R da planilha (0,2 × As⁻, kg/m², 2 casas — um apoio, "1 CONTINUIDADE" da planilha), gravada no tipo ao aceitar.
- **JK2 código ✅** `Core/LajeAlveolar/ContinuidadeLP.cs` (= Python, 40/40 Excel); `OtimizadorLP.DimensionarMarca(..., p1)`,
  `ResultadoMarcaLP.Continuidade`; janela: coluna **P1 (kgf·m/m)** (preenchida com o menor que passa) e **"Ou: continuidade?"**
  (exclusiva com "Aumentar LP?" e alvéolos); fck capa liberado para todas as LP; `PlanoGravacaoLP` (cabos + TAXA-CA, tipo normal);
  memorial = planilha simples com **P1 e L6** preenchidos. Golden do otimizador 33 → 43 casos. 1 013 pytest + 1 238 xUnit.
- **Próximo:** build com o Revit fechado → testar numa laje que falha por momento (ex.: LP32 SC 800 vão 13 → 11 × 12,7 + P1 1 600,
  TAXA-CA 0,31), aceitar, Aplicar (TAXA-CA no tipo) e "Exportar memorial" (P1 na planilha).

## Sessão 2026-12-08, tarde — calculadora NBR (JC1–JC5)
**Continuidade automática (usuário 2026-12-08):** "o plugin deveria encontrar o valor mínimo de continuidade pra passar e inserir
esses valores; editável para o usuário aumentar". Busca: γM = γM,A = γM,B ∈ {0; 0,05; …; 0,80} (laço de fora, menor primeiro),
dentro configurações menor → maior e 0, 2, … alvéolos. Janela: campos preenchidos com o γ achado; digitado → vale o digitado;
apagar → automático. Continuidade simétrica nos dois apoios (o plugin não sabe se há laje vizinha em cada lado — o usuário ajusta).
**Motivo:** o usuário testou no 30.352-01 e a LA01 (LP26,5, vão 7,80, capa 8) só passava baixando a SC para 2000, mas a planilha
do Marcelo (`referencias/teste/LAJE 01 - LP26,5 SC2500 LMÁX=07,80M_PLANILHA MARCELO.xlsx`, no git desde 2026-12-08) passa a LA01 com **SC 2500**
pela calculadora PREENCHIM+CONT (10 × 12,7 + 2 alvéolos). Pedido: "implementar o motor de cálculo de lajes de forma que passe conforme
essa planilha".
- **JC1/JC2 ✅** `tests/planilha_formulas.py` (leitor de fórmulas do Excel → Python/C#: nomes definidos com escopo de aba, fecho das
  saídas, precedência do Excel, propagação de erros) + `tests/gerar_lp_nbr.py` (gera `engine/lp_nbr_engine.py` e
  `src/.../LajeAlveolar/MotorNbrLP.cs` dos dois arquivos PREENCHIM+CONT; 268 células vivas; LP20 × LP26,5 diferem só em C!D25 (SJ8),
  G!D65 (SJ9), G!F64 e constantes da seção). `tests/validar_excel_lp_nbr.py`: **80 casos (40 por LP, incl. variantes do Marcelo) ×
  268 células no Excel 16 → 0 diferenças** (rel ≤ 1,5e-14); golden `tests/golden/lp_nbr_casos.json`.
- **JC3 ✅** `engine/lp_nbr.py` (`verificar`, `resolver`) — usado por `lp_otimizador.dimensionar_marca(..., gama_a, gama_b)` para
  LP20/LP26,5 quando NÃO PASSA na tabela (as outras LP seguem com a planilha de cortante, JA3). Procura: configurações da planilha
  menor → maior; em cada uma, sem alvéolos, depois 2 … n máx. (LP20 6, LP26,5 5). Comprimento = W7 da planilha de cortante (RA3).
  Golden do otimizador: 27 casos (+7 JC3).
- **Regra de decisão (difere da caixa E34 da planilha — SJ7):** `crítica = MIN(D94 se há alvéolos senão D93; D32 MRd; D33 Mr) ≥
  0,98·(q + g3)` **e** E97 (fendilhamento), E103 (tração no topo), E142–E144 (contraflechas), E147 (flecha final) = "OK"; vibração
  (E149–E151) só aviso. A E34 da planilha usa D93 (sem preenchimento) e diz "não atende" no arquivo do Marcelo; com D94 a LA01 passa
  (crítica 27,83 ≥ 0,98·25). **Confirmar com a engenharia** (é a leitura que reproduz a aprovação do Marcelo).
- **Unidades:** SC kgf/m² × 0,01 → kN/m² (2500 → 25, como o Marcelo digitou). Padrões: g3 = 200 kgf/m² (RC2), q = SC − g3,
  fck capa = o da planilha (40). O Marcelo usou q 20 / g3 5 e fck capa 35 — o resultado da LA01 (10 × 12,7 + 2 alv.) é o mesmo.
- **JC4 ✅** `Core/LajeAlveolar/ValorPlanilha.cs` (valor de célula com erro), `MotorNbrLP.cs` (gerado), `NbrLP.cs`; `NbrLPTests` 80 casos
  bit a bit; `OtimizadorLP.DimensionarMarca(..., gamaA, gamaB)`; `SolucaoAlveolosLP.Metodo/Nbr`.
- **JC5 código ✅** janela: colunas **γM,A / γM,B** por marca (0 a < 0,85, RC3), detalhes com crítica/VRd/MRd/Mr/As⁻; a coluna "Ou:
  alvéolos preenchidos?" passa a mostrar a solução NBR; solução NBR com 0 alvéolos (só continuidade) grava só os cabos no tipo normal.
- **Respostas do usuário (2026-12-08):** (1) regra de decisão acima **aceita**; (2) g3 padrão **200**, mas vale o valor que o
  usuário digitar (coluna "g3" por marca); (3) fck capa padrão **40**, idem (coluna "fck capa"); (4) **gravar `TAXA-CA`** —
  `VerificacaoNbrLP.TaxaCa` = 0,2 × (As⁻A + As⁻B) (mm²/m ÷ 100) kg/m², somando os dois apoios (fórmula da coluna R da planilha simples
  é por apoio), 2 casas; gravada no tipo (ou nos pisos, se o tipo não tiver o parâmetro) quando a solução NBR é aceita; (5) memorial:
  **planilha simples** quando passa sem a calculadora; quando precisa da calculadora, **a planilha PREENCHIM+CONT preenchida**
  (`Memoriais.GerarNbr` — entradas C!D23/D26–D29/D37/D40/D57/D73/D74; conferido no Excel: D32/D33/D93/D94 = motor). As duas
  planilhas são embutidas **só se existirem** (`Condition="Exists"` no csproj — no git desde 2026-12-08 a pedido do usuário; sem elas, memorial simples + aviso).
  A caixa E34 da planilha continua dizendo "Solução não atende" (usa D93) — a aba Plugin explica.
- **Próximo:** `.\build.ps1` com o Revit fechado → testar LA01 SC 2500 no 30.352-01 (deve sugerir 10 × 12,7 + 2 alvéolos pela NBR);
  testar γM (TAXA-CA gravada), g3/fck editados e "Exportar memorial" (LA01 → planilha PREENCHIM+CONT).

### Sessão 2026-12-08 manhã (JA5)
**JA5 — código ✅** (CHANGELOG 2026-12-08): coluna "Ou: alvéolos preenchidos?" na janela (exclusiva com "Aumentar LP?"),
`PlanoGravacaoLP.AceitarAlveolos`, leitura/gravação dos 3 `ALVEOLO-*`: comprimento em **cm** (W7 arredondado para cima — LA01
0,68 m → 68 ou 69 cm, conferir), quantidade = n, **tipo = espessura da LP** (20 / 26,5 — RA5 corrigida pelo usuário 2026-12-08). 1 077 xUnit.
**Próximo:**
1. `.\build.ps1` e testar no 30.352-01: LA01 → marcar alvéolos → Aplicar → conferir os 3 parâmetros no tipo do piso.
   Família de referência: `CASSOL-PREO-Laje-Alveolar_LPxx`, tipo `LPxx-xxcm-Preenchimento Alvéolo xxcm` (Quadro estrutural).
   ✅ Decidido (usuário 2026-12-08): com alvéolos os pisos passam para um **tipo próprio** `LA01-LP26.5+2AP69cm` (achado ou duplicado);
   sem alvéolos (passa ou LP aumentada) voltam ao tipo normal da marca, com aviso. Testar: (a) aceitar alvéolos na LA01 → tipo novo
   criado e pisos trocados; (b) baixar a SC para passar → Aplicar devolve ao tipo normal; (c) Renumerar mantém o nome com AP.
2. Depois: JK1–JK2 e JC1–JC5 (item 4 abaixo).

### Sessão 2026-12-07 (histórico)
**Feito hoje:** JA0/JC0, JA1, JA2, JT (JQ10), JA3, JA4 — 856 pytest + 1 070 xUnit (só o teste de tempo
`Pior_caso_do_golden_roda_em_menos_de_1_s` falha na suíte cheia; passa sozinho). Add-in **não** reinstalado depois da JT/JA3/JA4.
**Planilhas novas** (fora do git até 2026-12-08; agora no git a pedido do usuário): `referencias/LAJES DIMENSIONAMENTO A CORTANTE.xlsx`,
`referencias/LAJE - LP20 PREENCHIM+CONT.xlsx`, `referencias/LAJE - LP26,5 PREENCHIM+CONT.xlsx`,
`referencias/TABELA DE ESFORCOS LAJES CASSOL.xls`, `referencias/teste/` — copiar à mão para outro PC (os goldens estão no git).

**Retomar (JA5 — Revit):**
1. Conferir no modelo 30.352-01 (ponte `cassol-revit` ou o usuário) o tipo dos parâmetros do tipo do piso
   `ALVEOLO-Quantidade Preenchida`, `ALVEOLO-Comprimento Preenchido` (comprimento? cm/m?) e `ALVEOLO-Tipo de Alveolo Preenchido`.
2. Janela "Dimensionar lajes" (`Revit/LajeAlveolar/JanelaLajes` + `VmLajes`): quando NÃO PASSA e há `ResultadoMarcaLP.Alveolos`,
   mostrar a alternativa ao lado de "Aumentar LP?" (J15: aumentar LP → [continuidade, JK] → alvéolos) com caixa "Resolver com
   alvéolos preenchidos"; as duas opções são exclusivas.
3. `PlanoGravacaoLP` + `GravadorLajes`: com a caixa marcada, gravar cabos da configuração da solução + os 3 parâmetros `ALVEOLO-*`
   (tipo = espessura da LP) em todos os tipos de piso da marca; log CSV; testes `PlanoGravacaoLPTests`.
4. Depois: JK1–JK2 (continuidade simples, bloco N:V, P1 por marca, `TAXA-CA` kg/m²) e JC1–JC5 (PREENCHIM+CONT, LP20/LP26,5).

## Regra geral (não muda)
- **Processo fabril (usuário, 2026-12-07): seguir sempre a planilha** — só as configurações de cabos que ela testa; nunca
  colocar mais cabos do que ela permite. Com alvéolos, pode cair para uma configuração menor da própria planilha (ex.: LP40 11×12,7).
- O motor atual (`engine/lp_engine.py`, tabela da J2) **continua escolhendo os cabos**. Os motores novos só entram depois
  de um **NÃO PASSA** e **não mudam as configurações de cordoalhas** (J4).
- Ordem quando não passa (J15, confirmada 2026-12-07): **1º** perguntar se aumenta a LP (sugestão + assento) → se não:
  **2º continuidade** (JC, só LP20/LP26,5) → **3º alvéolos preenchidos** (JA). Enquanto a JC não existir: aumentar LP? → alvéolos.
- Motores novos em arquivos próprios; nada importado das vigas; cada variável com a célula de origem.

## 1. Planilha de cortante (JA)
Abas `LP15`…`LP50` (A1:W38, ~40 fórmulas cada, mesmas fórmulas — a LP15 tem as linhas H18:H28 deslocadas 1 linha).
Fora: `Plan1` (tabela antiga "armadura máxima", presa a rótulos da LP40), `enchimento` (cálculo avulso), `AUX`.

| Bloco | Células | Conteúdo |
|---|---|---|
| Seção (constantes por aba) | D9 h, H9 Ac, D10 b=125, H10 A alv, D12 nº alvéolos, D13 b alv, D14 d'=3,5, D15 fck, M14 Σbw ext, M15 Σbw int | LP15 8 alv · LP20 6 · LP26,5 5 · LP32/40/50 4 |
| Entradas | D11 h capa, M9/M10/M11 nº fios 7 / cord. 9,5 / 12,7, M12 Fpi por cabo, I11 nº alvéolos concretados, H12 fck preenchimento | |
| Sem preenchimento | Q7 Vc,1 · Q8 Vp,1 · Q9/Q10 VRd1 (peça → /1,25 por m) · **Q11 VRk1 = VRd1/1,4** (kgf/m) | |
| Fábrica (antes da liberação) | Q16 Vc,2 · Q17 Vp,2 (σcp com Ac2 = Ac + n·Aalv) · **Q20 VRk1,a1** | |
| Obra (após a liberação) | Q25 Vc,2 · Q26 Vp,1 (σcp sem alvéolos) · **Q29 VRk1,a2** | |
| Comprimento a preencher | W2 carga (digitada) · W4 L · W5 V = W4·W2/2 · **W7 Lpreenc = L/2 − (L/2)·Q11/W5 + 0,15** (m) | só abas LP26,5 e LP32 |

Exemplo (LA01: LP26,5 SC 2000 capa 7 vão 7,90; V = 10 152 kgf/m): VRk sem = 8 658 · obra 2 alv = 10 910 · **fábrica 2 alv
= 11 674 ✔** · Lpreenc ≈ 0,73 m em cada apoio. (Tabela atual: Vmáx 10×12,7 = 7 879 → NÃO PASSA.)

### Regras JA (respostas 2026-12-07)
- **RA1** Decisão "passa / não passa" continua pela **tabela** (motor J2). A planilha de cortante só entra para **calcular
  os alvéolos** quando o motivo do NÃO PASSA é a cortante (JQ1).
- **RA2** Preenchimento **na fábrica** (Q20). Mínimo **2 alvéolos**; máximo = nº de alvéolos da LP (D12). Procura do menor n
  (2, 3, …) com **VRk1,a1(n) ≥ V** (JQ3).
- **RA3** Comprimento = fórmula W7 da planilha (com VRk1 **sem** preenchimento e + 0,15 m), aplicada a **todas** as LP com
  V do motor (JQ4).
- **RA4** Nenhum n resolve, ou o momento/vão máximo também não passa → continua NÃO PASSA (sugestão de LP fica).
- **RA5** Gravação (com aprovação, no tipo do piso): `ALVEOLO-Quantidade Preenchida` = n, `ALVEOLO-Comprimento Preenchido`
  = Lpreenc (cada apoio, **cm**), `ALVEOLO-Tipo de Alveolo Preenchido` = **espessura da LP** (20 / 26,5 — usuário 2026-12-08; não "Fábrica").

## 2. Calculadora PREENCHIM+CONT (JC)
Os dois arquivos são **o mesmo modelo**: diferem nas constantes da seção (D70 h, D75–D77 nervuras, D80 Ac, D82 Ic, D83 ycg,
D84 b alv) e em 2 fórmulas (SJ8, SJ9). Abas vivas: `Calculadora …` (entradas e resultados), `Geral` (cálculo), `Calculo de
Flechas`; `OBS` = coeficientes (constantes). ~280 células vivas (fecho de dependências das saídas); funções só IF/MIN/MAX/
SUM/PI; sem iteração. **Fora:** `Geral!H271:H280`/`D274:F280` (`#REF!`, não alimentam nada), H126/H128 (vibração, `#REF!`),
nomes definidos com vínculo externo (`[1]`, `[2]` — não usados nas células vivas; conferir na JC1).

| Bloco | Células (Calculadora) | Conteúdo |
|---|---|---|
| Entradas | D23 L, D24 L apoio, **D26/D27 γM,A / γM,B** (engaste parcial < 85%), **D28 q (variável)**, **D29 g3 (permanente)** (kN/m²), D37/D40 nº cordoalhas 9,5/12,7, D38/D41 Pi, D44/D45 perdas, D55–D57 fck/fcj/fck capa, D73 h capa, **D74 nº alvéolos preenchidos** | |
| Continuidade | G26:H36 (momentos de engaste, redistribuição), **F13/F17 MSd negativo A/B**, **F14/F18 As,neg (mm²/m)**, F16/F20 espaçamento | |
| Sobrecargas críticas | D31 = D93 (cortante **sem** preenchimento), D94 (com preenchimento), D32 = D124 (MRd), D33 = D115 (fissuração Mr) | |
| Decisão | **D34 = MIN(D31, D32, D33)** · **E34 = "Solução Atende" se D34 ≥ 0,98·(q + g3)** | |
| Avisos | E97 fendilhamento, E103 tração no topo, E142:E147 contraflecha/flecha, E149:E151 vibração | |

### Regras JC (respostas 2026-12-07)
- **RC1** Só **LP20 e LP26,5** (JQ5). Um motor com a seção como parâmetro; as duas variantes de fórmula (SJ8, SJ9) ficam
  como estão, por LP (JQ8).
- **RC2** Sobrecarga: **g3 = revestimento = 200 kgf/m²** e **q = LAJE-Sobrecarga − 200** (mesma convenção das vigas,
  docs/05), editáveis por marca na janela; conversão kgf/m² → kN/m² na borda (÷ 101,97…, a definir na JC1 com o fator da
  planilha). Proposta do Claude (JQ6) — usuário pode trocar o padrão em `padroes_projeto.json`.
- **RC3** γM,A / γM,B: entrada por marca na janela (padrão 0 = biapoiada); limite < 0,85 (texto da planilha).
- **RC4** Saída da continuidade: **só `TAXA-CA`** no tipo do piso (JQ7; parâmetro já existe, "número sem unidade"),
  em **kg/m²** = 0,2 × As⁻ (cm²/m) — fórmula da coluna R da planilha simples (JQ9, §4).
- **RC5** Reproduzir como está: decisão E34 sem o preenchimento (SJ7), Lef da LP20 = L − 2·apoio e da LP26,5 = L − apoio
  (SJ8), Ialv (SJ9), 2 alvéolos fixos no desconto de peso (SJ11) (JQ8).

## 3. Tabela de esforços (nova, 2026-12-07)
`TABELA DE ESFORCOS LAJES CASSOL.xls` (só valores). A coluna **capa 5 cm** é idêntica à tabela do motor J2 (exceto LP32,
onde a planilha LP usa a coluna **capa 7**, como já registrado em SJ5). Diferenças com o motor atual:
- capacidades **crescem com a capa** (LA01 10×12,7: Vmáx 7 879 com capa 5 → **8 299 com capa 7**);
- PP no título difere do motor: LP15 240 (motor 245), LP20 260 (285), LP26,5 360 (370), LP32 400 (410), LP40 520 (470),
  LP50 635 (650);
- não há coluna para capa 10.

## 4. Continuidade na planilha simples (bloco N:V da `LAJE 01 - LP26,5 SC2000…`, conferido no Excel 2026-12-07)
Até aqui tratado como "morto" (docs/02-planilha-LP.md). Com **P1 = momento negativo no apoio (kgf·m/m)** ≠ 0:
| Col. | Fórmula (linha 3 = LP15 … 8 = LP50) | Significado |
|---|---|---|
| N | `(C+E)·G/2 + (0,5·D·G² + P1)/G` | cortante máxima com continuidade (kgf/m) — **aumenta** |
| O | `N/F` | posição do momento máximo (m) |
| P | `N·O − 0,5·F·O² − P1` | momento positivo máximo com continuidade — **diminui** |
| T | `B + capa − 3` | d (cm) |
| U | Σbw da LP / 1,25 (constantes por linha) | cm/m |
| V | `1,25·T·(1 − √(1 − 1,4·P1·100 / (0,425·fcd·U·T²)))`, fcd = 10·L6/1,4 | linha neutra x (cm) |
| Q | `0,68·fcd·U·V / (10·500/1,15)` | **As⁻ (cm²/m)** |
| R | `Q·0,8·(G/4)/G` | **taxa (kg/m²)** |

Formatação condicional (vermelho): **N > Vmáx** e **P > Mmáx da maior configuração** da LP (LP15 D13/C13 · LP20 D21/C21 ·
LP26,5 H13/G13 · LP32 H24/G24 · LP40 L13/K13 · LP50 L25/K25), e **G > vão máximo** (O3:O8). A escolha J3:J8 não muda (SJ3).
Exemplo (SC 2000, vão 7,80, capa 5, fck capa 40) — LP26,5: P1 = 3 000 → N 10 213 (era 9 828), P 17 694 (era 19 165),
As⁻ 3,57, taxa **0,71 kg/m²**; P1 = 8 000 → As⁻ 10,60, taxa 2,12.
- **SJ14** Momento acima da capacidade da capa → raiz negativa (`#NUM!`) em V/Q; R cai no `IFERROR` e mostra **"-" (taxa 0)**
  sem aviso (LP15 com P1 = 8 000). O motor deve tratar como **NÃO PASSA na continuidade**, não como taxa 0.
- **SJ15** Continuidade piora a cortante: para lajes que falham por cortante (LA01) não resolve — só alvéolos.

## Dúvidas
| # | Pergunta | Resposta |
|---|---|---|
| JQ1 | Decidir pela tabela ou pela NBR? | ✅ tabela decide; planilha de cortante só calcula os alvéolos |
| JQ2 | Ordem quando não passa | ✅ J15 mantida: aumentar LP → continuidade → alvéolos |
| JQ3 | Fábrica ou obra; limite de alvéolos | ✅ fábrica; a partir de 2 alvéolos (máx. = nº de alvéolos da LP) |
| JQ4 | Fórmula do Lpreenc para todas as LP | ✅ sim |
| JQ5 | PREENCHIM+CONT para quais LP | ✅ só LP20 e LP26,5 por enquanto |
| JQ6 | Separar q e g3 | ✅ proposta RC2 (g3 = 200, q = total − 200, editáveis) — confirmar no teste |
| JQ7 | Onde gravar a armadura negativa | ✅ só a taxa, em `TAXA-CA` |
| JQ8 | SJ7/SJ8 (e SJ9–SJ13) | ✅ reproduzir como está |
| JQ9 | Fórmula da `TAXA-CA` da laje | ✅ 2026-12-07 **kg/m²**, fórmula da coluna R da planilha simples (§4): `taxa = As⁻(cm²/m) × 0,8 × (L/4) / L = 0,2 × As⁻`. Na JC: As⁻ = F14 (mm²/m) ÷ 100 |
| JQ11 | Continuidade: usar o bloco N:V da planilha simples (§4, todas as LP, P1 digitado) como passo "continuidade" da J15, e a JC (γM, LP20/LP26,5) como verificação completa? De onde vem o P1 por marca (digitado na janela)? | ✅ 2026-12-07 sim: **N:V = passo de continuidade para todas as LP** (P1 digitado por marca na janela, padrão 0); **JC = verificação completa** só LP20/LP26,5 (→ etapas JK abaixo) |
| JQ12 | Planilha de cortante, valores "salvos" por aba: Fpi (12,7 → valor da aba; 9,5 → 6 327?) e fck do preenchimento na fábrica (valor da aba: LP20/LP50 = 30, demais 40 — ou o fck da laje?) | ✅ 2026-12-07 propostas aceitas: Fpi = valor da aba (12,7) e 6 327 só com 9,5; fck do preenchimento = valor da aba (`entrada_padrao`) |
| JQ10 | Tabela de esforços: usar a coluna da **capa real** (sem/5/6/7) em vez de capa 5 fixa (muda a escolha dos cabos — reabre SJ5)? Capa 10 → usar a de 7? E o PP: manter o da planilha LP ou o da tabela? | ✅ 2026-12-07 (1) **capa real do piso**; (2) fora das colunas: interpolação linear, e **acima de 7 cm regra de três** com a variação entre 5 e 7 (capa 10 = col. 7 + 1,5 × (col. 7 − col. 5)); (3) **PP da planilha, sempre**. Feito na etapa JT |

## Suspeitas (SJ7–SJ13 — reproduzir como está, JQ8)
- **SJ7** CONT: a decisão (D34/E34) usa a cortante **sem** preenchimento (D31 = D93); D94 (com) é só mostrado.
- **SJ8** CONT: Lef = L − 2·apoio (LP20, D25) × L − apoio (LP26,5).
- **SJ9** CONT: Ialv (`Geral!D65`) fixo na LP20 × `= Ic/6` na LP26,5.
- **SJ10** Geometria da LP26,5 diferente entre as planilhas (b alv 18,5 × 18 cm; Σbw 12,7 + 15,6 × 13,2 + 17,6 cm).
- **SJ11** CONT: VRd com preenchimento (`Geral!D83`) desconta o peso de **2** alvéolos fixos (`×2`), qualquer que seja D74.
- **SJ12** Cortante: Lpreenc (W7) usa VRk **sem** preenchimento, soma 0,15 m; só nas abas LP26,5/LP32 (nas outras, `#DIV/0!`).
- **SJ13** Cortante: V15 da aba LP26,5 = 3/5 obra + 2/5 fábrica (avulsa, fora da decisão).

## Etapas
| Etapa | Entrega | Estado |
|---|---|---|
| JA0/JC0 | este plano + respostas | ✅ 2026-12-07 |
| JA1 | `docs/02-planilha-LP-cortante.md` (6 abas, célula → variável; constantes por LP; `mapear_planilha.py --aba`) | ✅ 2026-12-07 |
| JA2 | `engine/lp_cortante_engine.py` (réplica) + 40 casos no Excel (`tests/validar_excel_lp_cortante.py`, recalculando as 6 abas) → golden `tests/golden/lp_cortante_casos.json` + `tests/test_lp_cortante.py` | ✅ 2026-12-07 — 40 casos × 6 abas = 8 640 células no Excel 16: **0 diferenças**, erro máx. 1,7e-16 (1 ULP em fctm com fck 45); 249 testes (838 pytest) |
| JA3 | `engine/lp_alveolos.py`: RA1–RA4 (menor n de alvéolos + Lpreenc) ligado ao `lp_otimizador` (motivo = cortante); golden do otimizador | ✅ 2026-12-07 — `ResultadoLP.alveolos` (`SolucaoAlveolos`: configuração, nº de alvéolos/máx., comprimento, V, VRk sem/fábrica, texto); configurações testadas da menor para a maior que passam no momento e no vão (capa real); comprimento mínimo 0,15 m (SJ17); aviso de standby só para a continuidade. LA01 → 10×12,7 + 2 alvéolos, 0,68 m; LP40 SC 2000 vão 10 → 11×12,7 + 2 alvéolos. `tests/test_lp_alveolos.py` (varredura RA2–RA4); golden `otimizador_lp_casos.json` com o campo `alveolos` (C# lê na JA4) |
| JA4 | porte C# `Core/LajeAlveolar/` (`MotorCortanteLP`, `AlveolosLP`), bit a bit com os goldens | ✅ 2026-12-07 — `MotorCortanteLP.cs` (motor + `AlveolosLP` + `SolucaoAlveolosLP`); `ResultadoMarcaLP.Alveolos`; `CortanteLPTests`: 240 pares caso × aba = golden do Excel (rel ≤ 1e-15) e alvéolos = golden do otimizador; memorial da laje mostra a alternativa com alvéolos |
| JA5 | Revit: janela "Dimensionar lajes" — ao recusar "Aumentar LP?", opção "Resolver com alvéolos preenchidos" (n, comprimento, VRk); gravação RA5 + log; memorial | ✅ testado no Revit (CLAUDE.md, 2026-12-09) |
| JK1 | continuidade simples (JQ11): bloco N:V da planilha simples em `engine/lp_continuidade.py` (arquivo próprio) + 40 casos no Excel → golden `lp_continuidade_casos.json`; SJ14 = NÃO PASSA; não muda J3:J8 | ✅ 2026-12-08 (0 dif.) |
| JK2 | porte C# (`ContinuidadeLP.cs`) + Revit: P1 por marca na janela (automático = menor que passa, editável), passo "continuidade" da J15 (antes dos alvéolos), `TAXA-CA` (kg/m²), memorial com P1 | código ✅ 2026-12-08 → 🔶 teste no Revit |
| JC1 | fecho das saídas e diff LP20 × LP26,5 — feito por `tests/planilha_formulas.py`/`gerar_lp_nbr.py` (no lugar do doc 02) | ✅ 2026-12-08 |
| JC2 | `engine/lp_nbr_engine.py` (gerado) + 40 casos **por arquivo** no Excel → `tests/golden/lp_nbr_casos.json` | ✅ 2026-12-08 (0 dif.) |
| JC3 | `engine/lp_nbr.py` + otimizador (γM → continuidade; preenchimento D74 = 2, 3, …); `TAXA-CA` pendente | ✅ 2026-12-08 |
| JC4 | porte C# (`MotorNbrLP` gerado, `NbrLP`, `ValorPlanilha`) | ✅ 2026-12-08 |
| JC5 | Revit: γM,A/γM,B, g3, fck capa por marca na janela; gravação de `TAXA-CA` (+ alvéolos); memorial com a planilha PREENCHIM+CONT | código ✅ 2026-12-08 → 🔶 teste no Revit |
| JT | tabela de esforços por capa no motor J2: `TABELA_CAPAS` + `capacidade()` em `lp_engine.py` / `MotorLP.TabelaCapas` + `Capacidade()`, ligada só com `EntradaLP.tabela_capa` (otimizador/plugin); réplica da planilha intacta (golden do Excel inalterado); golden do otimizador LP regerado; observação no memorial da laje quando capa ≠ 5 ou LP32 | ✅ 2026-12-07 |

Validação: mesmo processo das outras planilhas — Excel 16 via COM neste PC (`tests/recalcular.py`), LibreOffice no da empresa.
