# Fase 2 — Lajes alveolares protendidas (LP) — plano de ataque

Planilha: `referencias/LAJE 01 - LP26,5 SC2000 LMÁX=07,80M.xlsx` (recebida 2026-12-03; não versionada, como as outras).
**2026-12-07: J13/J14 saíram do standby → plano próprio em docs/17-plano-lajes-alveolos-continuidade.md (etapas JA/JC).**
Estado: **J0 ✅ 2026-12-03** (plano, leitura da planilha e do modelo; J1–J12 e J15/J16 respondidas; **J13/J14 em standby**
até chegarem as planilhas de alvéolos e continuidade, que estão no PC da empresa). **J1 ✅ 2026-12-04** (`docs/02-planilha-LP.md`). **J2 ✅ 2026-12-04** (`engine/lp_engine.py`, 40 casos no Excel, 0 diferenças). **J3 ✅** (regras RJ1–RJ7 em docs/03). **J5 ✅ 2026-12-04** (`engine/lp_otimizador.py`, golden 20 casos). J4 pendente (PC da empresa). **J6 ✅ 2026-12-04** (`Core/LajeAlveolar/`, 761 xUnit). Próxima: J7 (Revit — começar pelo diagnóstico do vão geométrico).

## Leitura inicial da planilha (aba Plan1 — 130 fórmulas; Plan2/Plan3 parecem não ter relação)
Diferente das vigas: **não é um cálculo de seção**, é uma **verificação por tabela** (por metro de largura).

| Bloco | Células | O que faz |
|---|---|---|
| Entradas | L3 SC (kgf/m²), L4 vão (m), L5 capa (cm), L6 fck capa (MPa), P1 momento de continuidade (kgf·m) | uma só combinação para todas as LP |
| Cargas por LP | B3:I8 (LP15, 20, 26,5, 32, 40, 50) | PP tabelado (C), SC, capa = (capa+1)/100·2500, total q; **M = q·L²/8**, **V = q·L/2** |
| Tabelas de cordoalhas | B12:L32 | por LP: configurações ("10 x 12,7mm"…) com **Mmáx** e **Vmáx** |
| Escolha | J3:J8 | menor configuração que atende M ≤ Mmáx, V ≤ Vmáx e vão ≤ vão máximo (C45:C50) — ou "NÃO PASSA" |
| Continuidade | N:V | com P1 ≠ 0: armadura negativa As- (Q) e taxa (R); **não muda a escolha das cordoalhas** |
| Concretagem de alvéolos | B36:C42 (manual) | quando V > Vmáx da tabela: comprimento a concretar nos alvéolos junto aos apoios |
| Vãos máximos | N18:O26 | tabela informativa (SC 150, capa 5) |
| Frete | N10:O16 | peso por peça para frete (informativo) |

Exemplo da própria planilha (SC 2000, vão 7,80, capa 5): LP15/20/26,5 **NÃO PASSA** (26,5: M ok com 10×12,7, mas
V = 9 828 > 7 879); **LP32 → 11 × 12,7mm**; LP40/50 → 11 × 12,7mm.

### Suspeitas (SJ — a engenharia decide; o motor reproduz como está)
- SJ1 A escolha só testa **3 linhas** de cada tabela (LP32 testa 11/9/7 e pula 10/8/5; LP26,5 pula 4×12,7, 6×9,5,
  4×9,5; LP40 tem fórmulas em M17:M20 não usadas). Configurações menores que passariam nunca são escolhidas.
- SJ2 LP15 (J3): se M < Mmáx da 2ª linha mas V ≥ Vmáx dela, devolve a 1ª **sem conferir V** dela nem o vão máximo.
- SJ3 Continuidade: N/O/P (cortante e momento positivo com continuidade) são calculados, mas a escolha usa M e V
  biapoiados (H/I).
- SJ4 Concretagem de alvéolos: "Vmáx tabela" fixo em H24 (LP32 11×12,7), não no da laje em análise.

## Ideia para identificar a laje no Revit
1. **O que é laje:** elemento da categoria **Piso** cujo tipo tem `Modelo` = LPxx (e `LAJE-Sobrecarga`/`LAJE-Vão`
   preenchidos) — o mesmo critério do Renumerar (D6) e da leitura das vigas. In loco/terreno ficam fora.
2. **Agrupar por Marca de tipo** (LA01, LA02…), como as vigas. Tipo = `{marca}-LP{n} SC={sc}` (Renumerar).
3. **Dados por marca:**
   - LP = `Modelo` do tipo; capa = camada de capeamento do tipo (leitor que as vigas já usam);
   - SC = `LAJE-Sobrecarga` (total, kgf/m²) — a planilha usa um valor só;
   - **vão** = `LAJE-Vão` do tipo como valor inicial **e conferência geométrica**: para cada piso, achar as vigas em
     que ele se apoia (a detecção viga ↔ piso já existe na leitura das vigas, aqui no sentido inverso) e medir a
     distância entre os apoios na direção do vão. **Pior caso da marca = maior vão** (todas as peças do tipo levam a
     mesma armadura). Vão medido ≠ `LAJE-Vão` → aviso.
   - continuidade (P1), fck da capa: janela (padrão 0 / obra).
4. **Ligação com as vigas:** o vão e a SC que as vigas usam para a carga da laje vêm desses mesmos parâmetros — se o
   plugin corrigir o `LAJE-Vão`, as vigas passam a ler o valor certo.

## Fluxo proposto
Ler pisos LP → agrupar por marca → pior caso (maior vão) → escolher cordoalhas na LP modelada → se NÃO PASSA,
sugerir a próxima LP que passa (com aviso: muda o assento das vigas) → gravar (com aprovação) → log/relatório.

## ▶ Onde paramos (fim da sessão 2026-12-04) e próximos passos
**Feito e testado no Revit (30.352-01):** J0–J7b — "Diagnóstico lajes" e "Dimensionar lajes" (vão geométrico, cabos,
troca de LP no próprio tipo — J17 —, SC editada — J19), ícones novos, Renumerar D7 (LP = espessura − capa real).
Commits `8850db7` e `08dca30` (no GitHub). **589 pytest + 775 xUnit.**

**Retomar amanhã (fluxo normal):**
1. 🔶 conferir no Revit: Renumerar da LA01 → "LA01-LP26.5 SC=2000"; ícones dos 6 botões.
2. ⏸ J13/J14 (continuidade e alvéolos preenchidos) — trazer as planilhas do PC da empresa; J4 (comparar com o
   calcvigas-main) no PC da empresa; os ícones `referencias/cassol-dimensionamento-icones-v2/` vêm pelo git (desde 2026-12-04).
3. **Feature nova — "Compatibilizar altura do assento"** — decisões CA1–CA6 e plano em **docs/14-compatibilizar-assento.md** (texto abaixo = ideias originais). J4 resolvido (usuário 2026-12-04); J13/J14 standby. Prefixo **CA**:
   quando a LP de uma laje aumenta ou diminui (troca aceita no "Dimensionar lajes" ou feita à mão), ajustar
   **automaticamente** o assento das vigas que a recebem para **espessura da LP + capa**. Onde entra: um **botão no
   dimensionamento de vigas** e/ou **um passo a mais no "Dimensionar lajes"** (logo após aceitar a troca de LP).
   Ideias para o plano (confirmar com o usuário antes de codificar):
   - achar as vigas de apoio de cada laje: já temos (`LeitorLajes` → vigas de apoio do vão geométrico; e a detecção
     viga ↔ piso da leitura das vigas);
   - o que muda em cada tipologia: **L** → `ASSENTO-Altura` (e o nome `L{h}-{bw}x{h−assento}cm-{marca}`: hinf muda);
     **I** → `SOLIDARIZAÇÃO-Altura`? **T** → mesa/apoio da laje? **R** → nada (sem laje)? — conferir as famílias no modelo;
   - mudar o assento muda a seção → as vigas precisam ser **redimensionadas** (L/T/I) depois — encadear com o
     "Dimensionar vigas"? tipo novo por marca (como a gravação das vigas) ou alterar o tipo atual (como a J17)?
   - vigas com lajes diferentes dos dois lados (T/I) e vigas que recebem lajes de marcas diferentes (pior caso);
   - **regra inviolável:** nada do motor/otimizador/catálogo da L muda — a compatibilização é integração Revit (arquivos
     próprios, ex. `Revit/Compatibilizar/`).

## Fases (mesmo processo das vigas)
| Etapa | Entrega | Estado |
|---|---|---|
| J0 | este plano + leitura dos pisos LP no modelo (ponte `cassol-revit`, Revit aberto): como são modelados (um piso por área), parâmetros, direção do vão | ✅ 2026-12-03 |
| J1 | `docs/02-planilha-LP.md` (célula → variável) + suspeitas SJ1–SJ6 — 57 fórmulas vivas / 73 mortas | ✅ 2026-12-04 |
| J2 | `engine/lp_engine.py` (réplica) + 40 casos no Excel 16 (`tests/validar_excel_lp.py`): **0 diferenças, erro 0** (J3:J8 + q/M/V das 6 LP); golden `tests/golden/lp_casos.json`; `tests/test_lp.py` (53) | ✅ 2026-12-04 |
| J3 | respostas → regras **RJ1–RJ7** em docs/03 §Laje LP | ✅ 2026-12-04 |
| J4 | (opcional) comparar com o calcvigas-main (lajes alveolares) — **só no PC da empresa** | pendente |
| J5 | `engine/lp_otimizador.py`: `dimensionar_marca(marca, modelo, sc, capa, vaos)` — maior vão, escolha da planilha, motivo (momento/cortante/vão máx. com a maior configuração), sugestão da próxima LP que passa + assento das vigas (LP + capa), aviso de standby; golden `tests/golden/otimizador_lp_casos.json` (20 casos, `gerar_golden_otimizador_lp.py`); `tests/test_lp_otimizador.py` | ✅ 2026-12-04 |
| J6 | porte C# `Core/LajeAlveolar/` (`MotorLP`, `OtimizadorLP`; namespace `LajeAlveolar` porque `Lajes` colide com propriedades dos motores T/I): **bit a bit** com o Excel/Python nos 40 casos e igual ao golden do otimizador nos 20; `LajeLPTests` (69) | ✅ 2026-12-04 |
| J7a | Diagnóstico do vão (só leitura): `Core/LajeAlveolar/VaoGeometrico.cs` (algoritmo puro: direção dominante das vigas, varredura a cada 25 cm, trecho livre com viga nas duas pontas, tolerância 2 cm, lascas < 30 cm descartadas; `VaoGeometricoTests` 8 — mercado sintético = 780) + `Revit/LajeAlveolar/LeitorLajes.cs` (pisos LP, contorno do sketch, vigas do Quadro estrutural cortadas por fatia de 1 cm no meio da LP com `BooleanOperationsUtils`, capa/estrutura pelas camadas, OtimizadorLP por marca) + botão **"Diagnóstico lajes"** (painel Lajes; relatório em %TEMP%) | ✅ 2026-12-04 testado no Revit (30.352-01) |

### Teste da J7a no 30.352-01 (2026-12-04)
1ª rodada: vãos gigantes (4780, 5580 cm) em 1–2 linhas = linhas passando onde a viga de apoio é interrompida (pilar/junta)
→ **trecho só vale se o mesmo par de vigas e comprimento se repete em ≥ 3 linhas** (75 cm; peça = 125 cm); piso
inclinado (rampa LA02, z −25…410) → aviso "vão não medido". 2ª rodada (usuário: "funcionou"):
| Marca | Vão medido | Resultado |
|---|---|---|
| LA01 LP26,5 SC2000 | 790 (I–L) | NÃO PASSA (cortante) → sugere LP40 11×12,7 — coerente: passará com continuidade/alvéolos (standby) |
| LA02 LP20 SC1000 | 790 (I–L) | 7 × 12,7 |
| LA03 LP20 SC500 | 800 (L–L, cobertura) | 5 × 12,7 |
Comprimentos por par de vigas (eixos a 800): I–I 780 · I–L 790 · L–L 800 · L–T 780 · T–T 760 · I–T 770 · I–R 775 —
a pegada na altura da laje é I 20 (solidarização, centrada), L 0 a partir do eixo (alma do lado de fora), T 40, R 30.
O `LAJE-Vão` do modelo é 780 em todos; o usuário aceitou o comportamento atual (vão = espaço livre medido).
| J7b | botão **"Dimensionar lajes"** (`Comandos/DimensionarLajesCmd`): janela `LajeAlveolar/JanelaLajes` (uma linha por marca: SC, capa e vão de cálculo editáveis — inicial = maior vão medido —, resultado ao vivo, motivo, caixa "Aumentar LP?" com a sugestão + assento, detalhes por piso com as vigas nas pontas, "Pisos no modelo"); `Core/LajeAlveolar/PlanoGravacaoLP` (só marcas que passam; todos os tipos de piso da marca; `PlanoGravacaoLPTests`); `LajeAlveolar/GravadorLajes` (TransactionGroup "Cassol - Dimensionar lajes", log "… Cassol lajes.csv") | ✅ código 2026-12-04 — 🔶 teste no Revit |

Decisões da J7b:
- **J17 ✅ (usuário, 2026-12-04, após o 1º teste)** "Aumentar LP?" aceito + Aplicar → **altera o próprio tipo do piso**:
  camada Estrutura = espessura da LP sugerida, `Modelo` = LP sugerida, cabos da sugestão (afeta todos os pisos do tipo).
  O nome do tipo fica com a LP antiga até rodar o **Renumerar**; o **assento das vigas não é alterado** (aviso na
  confirmação). (Antes: só registrava no log — 1º teste: LA03 SC 1500 → sugere LP32 9×12,7, nada gravado.)
- **J19 ✅ (usuário, 2026-12-04)** sobrecarga editada na janela é gravada em `LAJE-Sobrecarga` (a capa não — é camada).
- **J18** `LAJE-Vão` só é gravado com a caixa "Gravar também o vão de cálculo em LAJE-Vão" (padrão desligado: as vigas
  leem esse parâmetro).

## Respostas do usuário (2026-12-03) — regras RJ provisórias
| # | Resposta |
|---|---|
| J1 | Plan2/Plan3 ficam fora. |
| J2 | Testar **só as 3 linhas** que a planilha testa (SJ1 = regra). |
| J3 | LP15: **copiar como está** (SJ2 = regra). |
| J4 | **Nunca mudar as configurações de cordoalhas** (padrão Cassol). Quando não passa: calcular a **concretagem de alvéolos** e/ou a **continuidade**, se resolver. |
| J5 | Continuidade é usada quando necessário. |
| J6 | Vão = **comprimento da maior peça entre os apoios de vigas** (ver §Vão de cálculo). |
| J7 | **Um piso por área** (ex.: a área inteira do supermercado = um piso LA02 SC=1000): o plugin precisa achar o **maior vão entre apoios de vigas dentro do perímetro do piso**. É a parte mais importante. |
| J8 | Pior caso = maior vão da marca. |
| J9 | Se não passar: **avisar e sugerir trocar a LP** e, junto, **a altura do assento das vigas**. |
| J10 | Gravar nos parâmetros de tipo **`LAJE-Diâmetro dos Cabos`** e **`LAJE-Número de Cabos`**. |
| J11 | (descobrir) ✅ **Por metro de largura**: q em kgf/m², M = q·L²/8 em kgf·m/m, V = q·L/2 em kgf/m. Prova: com os dados do modelo a planilha dá exatamente os cabos gravados — LA03 LP20 SC500 → 5×12,7 (modelo 5); LA02 LP20 SC1000 → 7×12,7 (modelo 7); LA01 LP26,5 SC2000 capa 7 → NÃO PASSA na cortante (V 10 023 > 7 879; modelo 10 cabos) → concretar alvéolos ≈ 0,83 m em cada apoio. |
| J12 | **Botão próprio "Dimensionar lajes"** (separado das vigas). |

## Achados no modelo 30.352-01 (ponte, só leitura, 2026-12-03)
- 8 pisos: LA01-LP26.5 SC=2000 (1), LA02-LP20 SC=1000 (2 — o do mercado tem 3 780 m²), LA03-LP20 SC=500 (3), in loco e
  terreno. Tipo do piso: `Modelo` (LP20, LP26,5), `Marca de tipo`, `LAJE-Sobrecarga`, `LAJE-Vão` (780 nos três),
  **`LAJE-Diâmetro dos Cabos`** (mm), **`LAJE-Número de Cabos`** (inteiro) e **`ALVEOLO-Comprimento Preenchido`**,
  **`ALVEOLO-Quantidade Preenchida`**, **`ALVEOLO-Tipo de Alveolo Preenchido`** (vazios hoje). Camadas: capeamento
  (Substrate) 5/7 + estrutura (LP).
- Mercado (LA02): vigas de apoio no sentido y, **800 cm entre eixos** (I90-50x90 V01, I90-40x90 V03…), depois 607,6 e
  493,7 nas bordas. Cota do usuário = **780** = 800 − 20: a I tem **`SOLIDARIZAÇÃO-Largura` 20** (× 25 de altura) acima da
  mesa superior, na altura da laje; a L tem a alma de 20 ao lado do assento. → **vão = espaço livre, na altura da laje,
  entre as partes das vigas que atravessam a laje.**

## Vão de cálculo — algoritmo proposto (J7)
1. Contorno do piso (sketch / face superior) em planta, com furos.
2. Vigas Cassol (`CASSOL-PREO-Viga-*`) cujo sólido **corta a faixa de altura da laje** e cuja projeção toca o contorno.
3. **Fatia horizontal dos sólidos das vigas no meio da espessura da LP** → em planta, a "pegada" de cada viga na altura da
   laje (I: solidarização 20; L: alma bf; T/R conforme a forma). Genérico: não depende de parâmetro de família.
4. **Direção do vão** = perpendicular às vigas de apoio (a direção com mais comprimento de viga dentro do piso).
5. **Varredura:** linhas na direção do vão a cada ~25 cm, cobrindo o piso; em cada linha, os trechos dentro do piso são
   cortados pelas pegadas das vigas → cada trecho livre entre duas vigas = **comprimento de peça**.
6. **Vão de cálculo do piso = maior trecho livre** com viga nas duas pontas; trechos que terminam no contorno sem viga
   (parede, furo, borda) → aviso. Janela mostra a lista (ex.: 780 ×9, 588 ×1, 474 ×1) e permite editar.
7. Marca = maior vão entre os pisos dela. Diferente de `LAJE-Vão` → aviso e (com aprovação) gravar o novo valor.
Esperado no mercado: 780 (bate com a cota e com o `LAJE-Vão`).

### Vão fora do padrão (2026-12-10, obra 30.360 — LA01 deu vão 1701)
- **Causa (modelo):** o piso LA01-LP20 é a faixa de baixo (eixos y −22510 / −21550 → peça ≈ 960, apoiada 20 cm no assento de cada L) + um dente de 7,41 m só na ponta
  esquerda (x ≈ 9,78–19,53 m) até a borda y −20809. Na linha central (y −21550) **não há viga entre x = 978 e 1498**
  (peças 6661848 termina em 978, 6661899 começa em 1498). Nessa faixa de ~5 m o piso só tem apoio na L85 V05 da borda de baixo
  (6662610) e na R85 V03 da borda de cima (6742251) → trecho de ≈ 1700 cm (largura inteira do piso). As vigas transversais
  L75 V01 6663291 (x 978) e L65 V04 (x 1498) só cobrem a metade de cima e estão na outra direção (não contam como apoio — o
  algoritmo usa uma direção por piso). Reproduzido com o `VaoGeometrico` (1674 com as **caixas** das vigas; 1701 no corte real).
- **Atenção (usuário, 2026-12-10: "o vão é 9,60 = 9,20 + 20 de apoio na mesa de cada lado"):** o 920 foi da reprodução com as
  caixas (L com 40 cm inteiros), **não do plugin**. No corte real (meio da LP) a L aparece só com a alma, do eixo para fora
  (como no 30.352: L–L = 800 entre eixos) — provado pelo próprio 1701: ele começa exatamente na borda do piso (−22510); com a
  pegada de 40 seria 1681. Logo o plugin já mede peça = até a face da alma = **960** (940 só se a L central estivesse com o
  assento virado para o outro lado). Sugestão do usuário para o caso geral: tirar a cota de apoio do **perímetro real do
  piso** (quanto o piso avança sobre a viga da borda) — fica para se o 960 não aparecer no teste (somaria em dobro se já está).
- **Regra mantida (RJ2):** vão = maior trecho. **Novo alerta:** se o máximo > **1,3 ×** o vão predominante (comprimento com
  mais linhas) **e** aparece em < **20 %** das linhas → `MedicaoVao.VaoForaDoPadrao`, com o trecho (`TrechoMaximo`, linha do
  meio da faixa, `Meio` em coordenadas do modelo), vigas das pontas (nome + id) e largura da faixa. Aparece no detalhe da marca
  ("provável viga de apoio faltando… corrija o modelo ou digite o vão") e na coluna do vão medido (`⚠ (predominante 920)`).
  Testes `VaoGeometricoTests` (caso 30.360 sintético + mercado sem alerta).
- **Ação no modelo:** conferir/criar a viga na linha y −21550 entre x 9,78 e 14,98 m (ou o vão real desse trecho) e redimensionar;
  enquanto isso, digitar o vão na janela.

## Dúvidas abertas (J0, rodada 2)
- J13 Concretagem de alvéolos (bloco B36:C42): a planilha usa 5 alvéolos (E42 = ×5) e área 0,0965 m² (E39). O número de
  alvéolos e a área dependem da LP? O que vai em `ALVEOLO-Quantidade` e `ALVEOLO-Tipo de Alveolo Preenchido`? Há limite de
  comprimento acima do qual não resolve (aí sugerir trocar a LP)?
- J14 Continuidade: o valor P1 (momento negativo no apoio) é digitado pelo projetista ou calculado (ex.: q·L²/12)? Com
  continuidade, a escolha usa o momento positivo reduzido (P) e a cortante N em vez de H/I (a planilha hoje não usa)?
- J15 Ordem quando não passa: 1º alvéolos (cortante), 2º continuidade (momento), 3º sugerir a próxima LP + assento?
- J16 Trecho livre que termina numa parede/borda sem viga: ignorar, ou também é vão (apoio em parede/alvenaria)?

### Respostas da rodada 2 (2026-12-03)
- J13/J14 ⏸ **standby**: a Cassol tem outras planilhas de cálculo para alvéolos e continuidade (ficaram no PC da empresa).
  Até chegarem, o plugin **não** calcula alvéolos nem continuidade (os parâmetros `ALVEOLO-*` não são gravados).
- J15 ✅ Quando não passa: **1º perguntar ao projetista se quer aumentar a LP** (sugere a próxima LP que passa + o novo
  assento das vigas); se não quiser → continuidade → alvéolos preenchidos (⏸ esses dois aguardam as planilhas novas; por
  ora fica "NÃO PASSA" com o aviso).
- J16 ✅ Trecho livre que termina sem viga (parede, borda, furo): **ignorar** (não entra no vão de cálculo).

### O que dá para fazer já (sem as planilhas novas)
J1 (mapeamento) → J2 (motor = planilha atual, 40 casos no Excel) → J5 (escolha das 3 configurações + sugestão de LP) →
J6 (C#) → J7 (botão "Dimensionar lajes": vão geométrico, janela, gravação de `LAJE-Diâmetro dos Cabos` / `LAJE-Número de
Cabos` / `LAJE-Vão`). O vão geométrico pode ser prototipado antes (diagnóstico só leitura) por ser a parte de maior risco.

## Dúvidas para o usuário (J0, rodada 1 — respondidas acima)
- J1 Plan2 e Plan3 ficam fora (parecem orçamento e lista "não fabrica")?
- J2 SJ1: testar **todas** as linhas da tabela (a menor que passa) ou só as 3 que a planilha testa?
- J3 SJ2: corrigir a LP15 (conferir V e vão máximo) ou reproduzir como está?
- J4 Quando só a cortante não passa: considerar a **concretagem de alvéolos** (calcular o comprimento) ou trocar de LP/cordoalha?
- J5 Continuidade (P1): existe no uso normal? De onde vem o valor (janela por marca)?
- J6 O vão da planilha é **entre eixos dos apoios**, vão livre ou comprimento da peça?
- J7 Como as LP são modeladas: um piso por vão inteiro ou um por painel (1,25 m)? (confiro no modelo)
- J8 Pior caso = maior vão da marca — de acordo? Vãos muito diferentes na mesma marca → aviso para separar?
- J9 Se a LP modelada não passa: só avisar, ou sugerir/trocar a LP (afeta o assento das vigas L)?
- J10 O que gravar no tipo do piso: texto das cordoalhas ("11 x 12,7mm")? TAXA-CP (kg/m³ — com qual largura de painel e massa linear)? Novo tipo/nome?
- J11 A tabela Mmáx/Vmáx é por metro de largura? (conferir com M = q·L²/8 em kgf·m/m)
- J12 Botão: aba **LP** dentro de "Dimensionar vigas" ou botão próprio "Dimensionar lajes"?
