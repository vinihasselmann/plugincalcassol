# Plugin de Dimensionamento de Pré-Moldados — Cassol (Revit)

Leia este arquivo inteiro antes de qualquer tarefa. Ele é o contexto permanente do projeto.

## Objetivo
Add-in para Revit que dimensiona os elementos pré-moldados Cassol direto do modelo, substituindo as
planilhas Excel usadas hoje. Ordem de implementação: **1) vigas** → 2) lajes → 3) pilares.
A primeira tipologia é a **viga protendida L (VP-L)**.

## Fluxo atual (manual) que o plugin substitui
1. Cliente envia DWG; projetista modela o esqueleto no Revit com as famílias Cassol.
2. Para cada **Marca de Tipo** (ex.: `V01-L 40x65`, `V02-T 40x45`, `V05-R 30x60`) o projetista copia
   os dados para a planilha Excel e testa por tentativa e erro combinações de cordoalhas e barras
   passivas até passar.
3. Grava **taxa de armadura protendida** e **taxa de armadura passiva** em parâmetros do elemento.

## Fluxo do plugin
Ler vigas do modelo → agrupar por Marca de Tipo → pior caso por marca → otimizar armadura na seção
atual → se não passar, trocar para a próxima seção **do catálogo Cassol** → gravar taxas e (com
aprovação do projetista) o novo tipo → relatório/memorial.

## Estado atual (2026-11-26)
- `engine/vpl_engine.py` — motor Python que replica **célula a célula** a planilha
  `referencias/VIGA_00 - VPL_00X00.xlsx` (aba VP-L). Cada variável traz a célula de origem.
  **Validado**: 40 casos recalculados no próprio Excel (LibreOffice) → erro máx. 5e-15.
- `engine/vpl_otimizador.py` — busca de armadura + troca de seção com as regras do app existente
  (opção B), sobre o nosso motor. Paridade com o otimizador do app (`tests/comparar_otimizador_app.py`).
- `engine/catalogo_secoes.json` — catálogo de seções (DWG + PDF da prancha S01-B), áreas conferidas.
- `tests/` — `pytest` (55 testes passando). `tests/golden/vpl_casos.json` = verdade do Excel;
  `tests/golden/otimizador_casos.json` = saída de referência do otimizador (20 casos, 1 não passa).
- `src/` — solução C# (etapas 1–3): add-in Revit 2025 com a aba "Cassol" (botão ainda só "Olá");
  `Core/Vigas/VPL/MotorVPL.cs` = porte do motor (erro máx. 1e-15 × Python, 5e-15 × Excel);
  `OtimizadorVPL.cs` + `Catalogo/CatalogoSecoes.cs` (catálogo embutido de engine/) = porte do otimizador,
  paridade 20/20 com o golden, pior caso 0,47 s. **137 testes xUnit**.
  `tests/golden/vpl_motor_completo.json` = todas as 62 saídas do motor Python (59 casos) para o porte.
- Etapa 4 fechada (mapeamento conferido em obra real). Etapa 5: `Core/Vigas/Leitura` (agrupamento por marca,
  moda do vão, cenários de laje, pior caso) + `Revit/Leitura/LeitorVigas.cs` + botão "Diagnóstico leitura". 157 testes xUnit.
  V05 conferida contra planilha à mão (planilha_mao/): motor idêntico.
- Etapa 6: `Core/Vigas/Leitura/EntradasMarca.cs` (EditorEntradas) + `ResumoResultado.cs`; `Revit/UI/`
  (JanelaEntradas com desenhos, JanelaDimensionamento, MVVM simples). "Dimensionar vigas" abre as
  janelas; Memorial desabilitado (etapa 8). Tetos de taxa por tipologia (`LimitesTaxas.cs`).
- Etapa 7: `Core/Vigas/Escrita/PlanoGravacao.cs` + `Revit/Escrita/GravadorResultados.cs` ("Aplicar"):
  tipo novo L{h}-{bw}x{hinf}cm-{marca}, mesma marca, tipo antigo mantido, todas as peças trocadas;
  log CSV ao lado do .rvt. 182 testes xUnit.
- **Próximo (decisão 2026-11-26):** etapa 8 (memorial) adiada; antes, motores das outras tipologias na ordem
  **T → I → R → lajes**. Planilha VP-T recebida (`referencias/VIGA 00 - VPT 00X00.xlsx`); plano, leitura inicial,
  dúvidas (T1–T17) em `docs/08-plano-VPT.md`; roteiro T0–T7 no PROMPTS.md ("Fase 1b"). T0 ✅ (recalculador
  Excel/LibreOffice em `tests/recalcular.py`). T1 ✅ (`docs/02-planilha-VPT.md`; análise de planilha em
  `tests/mapear_planilha.py`). Próxima: revisão do usuário → **T2** (motor Python VP-T).
  Respostas T1–T21 recebidas 2026-11-27 (regras RT1–RT10 em docs/03 §VP-T), todas fechadas; família T no Revit
  (`CASSOL-PREO-Viga-T`, tipos `T{h}-{bw}x{hinf}cm`) em docs/08 §Família T.
  **T2 ✅** `engine/vpt_engine.py` (40 casos no Excel 16: 0 diferenças, 7e-14; goldens `tests/golden/vpt_*.json`).
  **T5 ✅** `engine/vpt_otimizador.py` (regras RT1–RT10; golden `tests/golden/otimizador_vpt_casos.json`, 20 casos).
  **T6 ✅** `src/Cassol.Dimensionamento.Core/Vigas/VPT/` (MotorVPT = Python bit a bit; OtimizadorVPT 20/20 com o golden).
  Testes: **174 pytest** (inclui `test_vpt*.py` e a trava `test_vpl_intocavel.py`) + **292 xUnit** (182 L + 110 T).
  **T7a/T7b ✅** (opção C aprovada — docs/06 §T7): pilha nova `Core/Vigas/VPT/Leitura|Escrita` + `Revit/VPT/*`. **Botão único
  "Dimensionar vigas" = `DimensionarTodasCmd`: TODAS as vigas L e T (seleção ou modelo inteiro), janelas com abas L | T
  (`UI/Unificada/`), Aplicar grava as duas juntas** (docs/06 §Revisão 2026-11-27); config `mapeamento_parametros_vpt.json`
  e `padroes_vpt.json`. 200 pytest + 300 xUnit. **T7c ✅** (testada no Revit pelo usuário 2026-12-03).
  **Fase I (VP-I) iniciada 2026-12-03:** planilha `referencias/VIGA 01 - VPI 50X90.xlsx` (caso real I3-90x50; mesma cópia em
  `planilha_mao/`). Plano, leitura inicial, geometria do catálogo I (formas 1–6 paramétricas, 59/63 áreas ok; forma 7 fora
  dos 5 trechos da planilha) e dúvidas **I1–I13** em `docs/09-plano-VPI.md`. Respostas I1–I12 ✅ (regras **RI1–RI10** em docs/03:
  faixa σinf −5…+5 → **−10…+10 desde 2026-12-09** (editável); só formas 1/3/4/6; b.capa 40; ys 5/12/18). **I0 ✅** `engine/catalogo_vpi.json` (38 seções) · **I1 ✅** `docs/02-planilha-VPI.md`
  (diff com a T: motor próprio; suspeitas SI1–SI9 em docs/05). **I2 ✅** `engine/vpi_engine.py` (VIGA 01 idêntica ao Excel;
  40 casos no Excel 16: 0 diferenças, 6e-16; goldens `tests/golden/vpi_*.json`). **I5 ✅** `engine/vpi_otimizador.py` (golden
  `otimizador_vpi_casos.json`, 23 casos; VIGA 01 → I3-95x50). **I14 ✅** teto CP da I = 50 (L/T 40).
  **I6 ✅** `Core/Vigas/VPI/` (MotorVPI = Python bit a bit; OtimizadorVPI 23/23; catálogo I embutido). **339 pytest + 412 xUnit.**
  **I7a ✅** pilha Core da I (`Core/Vigas/VPI/Leitura|Escrita`, `config/padroes_vpi.json` — teto CP 50). **339 pytest + 422 xUnit.**
  Família I lida no modelo real 30.352-01 (docs/09); I15 (nome = tipo da família + marca) e I16 (bloqueio) ✅.
  **I7b ✅** botão único com **abas L | T | I** (`Revit/VPI/*`, `config/mapeamento_parametros_vpi.json`). 340 pytest + 430 xUnit.
  **I7c ✅** testada no Revit (V01 conferida contra planilha à mão 50X75 — diferenças só de capa/b.capa/ys).
  **Fase R (VP-R) iniciada 2026-12-03:** R = **motor da L** (bw = bf, sem laje por padrão; planilha VAR de concreto armado
  não usada). Regras RR1–RR8, família `CASSOL-PREO-Viga-R` (seção paramétrica SEÇÃO-Largura/Altura) em `docs/10-plano-VPR.md`.
  **R0 ✅**. **R1 ✅** `engine/vpr_engine.py` = **cópia** do motor da L (L intocada; + linha "0" sem laje; capa 0; sem protensão = 0,01
  cord. na camada 2) — 40 casos no Excel (planilha da L), 0 diferenças; V11 à mão idêntica. **R2 ✅** `engine/vpr_otimizador.py`
  (RR1–RR8, golden 12 casos). **R3 ✅** `Core/Vigas/VPR/` (cópias C# da L +
  OtimizadorVPR; 40/40 Excel, 12/12 golden). **508 pytest + 564 xUnit.** **R4a/R4b ✅** (pilha Core +
  Revit, aba **R** nas janelas; 570 xUnit). **R4c ✅** testada no Revit (2026-12-03). RR8 confirmada.
  **Renumerar elementos (2026-12-03):** botão novo que substitui a rotina Dynamo `referencias/RenomearElementos.dyn` —
  plano/decisões D1–D5 em `docs/11-renumerar.md`; N0/N1/N2 ✅ (`Core/Renumerar/Renumerador.cs`;
  nomes = código original do .dyn em 108/108 casos do modelo real). **N3 ✅** (botão "Renumerar elementos", painel Modelo).
  **N4 ✅** testado no Revit. 692 xUnit. **D9–D11 (2026-12-08):** + viga J, viga U e pilar R+PL (tubo de drenagem); telha W fora.
  **Opção "Testar viga sem protensão" ✅ (2026-12-03, L e T, não I):** último recurso só quando a rodada 1 dá NÃO PASSA
  (só barras; sem exigir σinf montagem nem faixa) — código separado `engine/sem_protensao.py` + `Core/Vigas/SemProtensao/`;
  otimizadores/goldens antigos intocados; caixa geral + por marca (docs/03 §Último recurso). Fecha T22 (V08 da rampa).
  **Melhorias M1–M3 ✅ (2026-12-03):** b.capa digitável em L/T/I (L com aprovação: EntradasMarca/VmEntradas, hashes
  atualizados); cargas distribuídas da I na janela; **cargas pontuais na T e I = extensão do plugin** (convenção da L,
  biapoiada; docs/02-planilha-VPT/VPI §Extensão). 348 pytest + 462 xUnit. Próxima: build + teste no Revit das melhorias.
  **T4 ✅** (comparação com o app antigo, feita pelo usuário 2026-12-03). Renumerar **D6 ✅** confirmado.
  **Fase 2 (lajes LP) iniciada 2026-12-03:** planilha `referencias/LAJE 01 - LP26,5 SC2000 LMÁX=07,80M.xlsx` (verificação por
  tabela, por metro de largura). J0 ✅ plano/decisões em `docs/12-plano-lajes.md` (vão = maior trecho livre entre vigas
  na altura da laje, um piso por área; botão próprio "Dimensionar lajes"; grava `LAJE-Número de Cabos`/`LAJE-Diâmetro dos
  Cabos`; alvéolos e continuidade em **standby**). **J1 ✅** `docs/02-planilha-LP.md`. **J2 ✅** `engine/lp_engine.py` (40 casos no Excel 16: 0 diferenças, erro 0;
  golden `tests/golden/lp_casos.json`). **J3 ✅** regras RJ1–RJ7 (docs/03 §Laje LP). **J5 ✅** `engine/lp_otimizador.py` (maior vão da marca, escolha, sugestão de LP +
  assento; golden `otimizador_lp_casos.json`, 20 casos). J4 (calcvigas) no PC da empresa. **J6 ✅** `Core/LajeAlveolar/` (MotorLP/OtimizadorLP bit a bit; namespace
  `LajeAlveolar` — `Lajes` colide com os motores T/I). **589 pytest + 761 xUnit.**
  **J7a (código ✅)** vão geométrico: `Core/LajeAlveolar/VaoGeometrico.cs` + `Revit/LajeAlveolar/LeitorLajes.cs` + botão
  "Diagnóstico lajes" (painel Lajes, só leitura). 769 xUnit. J7a testada no Revit 2026-12-04 (trechos isolados
  descartados; piso inclinado avisado). **J7b (código ✅)** botão "Dimensionar lajes" (janela + gravação dos cabos;
  J17 troca de LP aceita altera o próprio tipo, J18 LAJE-Vão opcional,
  J19 SC editada grava LAJE-Sobrecarga). 772 xUnit. Ícones: `referencias/cassol-dimensionamento-icones-v2/` (no git desde 2026-12-04; embutidos se a pasta
  existir, senão letras); prompt em `docs/13-icones-prompt.md`.
  **J7b ✅ testada no Revit.** Renumerar D7 (LP = espessura − capa real). Commits 8850db7, 08dca30.
  **▶ Onde paramos (2026-12-04): docs/12-plano-lajes.md §Onde paramos** — próxima feature: **"Compatibilizar altura do
  assento"** das vigas quando a LP muda (botão nas vigas e/ou passo no Dimensionar lajes), docs/14 (CA1–CA6 + CA-a…c decididas: L mantém h total, nome via Renumerar, ajusta nos dois sentidos); **CA0–CA3 código ✅** (`Core/Compatibilizar/`, `Revit/Compatibilizar/`, botão "Compatibilizar assento", gancho no Dimensionar lajes; 788 xUnit) · CA4 ✅ testada · **CA7** (SOLIDARIZAÇÃO-Largura = bw da T / ba da I, no Dimensionar vigas e no Compatibilizar) ✅ testada no Revit (2026-12-04); J13/J14 em standby; J4 resolvido.
  **Etapa 8 — memoriais (2026-12-04): docs/15-memoriais.md.** ME0–ME4 código ✅ (planilha Cassol preenchida por marca, L/T/I/R/LP,
  "Exportar memorial" nas janelas + botão "Gerar memoriais"; validação no Excel 200/200, 0 dif.) → 🔶 ME5 teste do usuário.
  A planilha LP de `referencias/` é recurso embutido (precisa estar no git). 589 pytest + 799 xUnit.
  Pendentes de vigas: conferência à mão com planilhas reais de T; P12 (rótulo I5-135x60).  D4 do Renumerar ✅ confirmado (2026-12-04).
  **Fase 2b (alvéolos/continuidade das lajes, 2026-12-07/08): docs/17 §Onde paramos** — JA0–JA4 ✅ (motor da cortante, alvéolos
  preenchidos, tabela de esforços na capa real); **JA5 código ✅** (coluna "Ou: alvéolos preenchidos?"; pisos passam para o tipo próprio `LAxx-LPxx+nAPccm` com `ALVEOLO-*`
  — comprimento cm, tipo = espessura da LP; voltam ao tipo normal quando passam sem alvéolos)
  → 🔶 teste no Revit. **JC1–JC4 ✅ / JC5 código ✅ (2026-12-08)**: calculadora NBR PREENCHIM+CONT (LP20/LP26,5) gerada das planilhas
  (`tests/gerar_lp_nbr.py` → `engine/lp_nbr_engine.py` + `MotorNbrLP.cs`, 0 dif. no Excel), LA01 SC 2500 passa como na planilha do
  Marcelo; γM,A/γM,B na janela; g3/fck capa editáveis, TAXA-CA gravada, memorial pela planilha PREENCHIM+CONT quando precisa dela (no git desde 2026-12-08;
  sem ela o memorial cai na simples); regra de decisão (≠ E34) aceita — docs/17 §Onde paramos. Depois JK. Planilhas de lajes (PREENCHIM+CONT, cortante, tabela de esforços, referencias/teste/) no git desde 2026-12-08 (usuário). γM automático (menor que passa, editável). **JK1 ✅ / JK2 código ✅ (2026-12-08): continuidade simples (bloco N:V) para todas as LP** — `engine/lp_continuidade.py` + `ContinuidadeLP.cs`, P1 automático (menor que passa) editável, coluna "Ou: continuidade?", TAXA-CA → 🔶 teste no Revit. 1 013 pytest + 1 238 xUnit.
  **Viga sem laje (2026-12-08): docs/19-plano-sem-laje.md** — laje "0" em T e I (as planilhas já têm a linha 0); L exige laje;
  capa 0 automática com os dois lados "0"; T ganha cargas distribuídas. **SL1 ✅** (motores Python T/I). **SL2 ✅** (Excel: 40 T + 40 I sem laje, 0 dif.; goldens `vpt/vpi_sem_laje_*`;
  `_sub_excel` em C217/C210; T capa 0 sem laje quebra a planilha → CAPA_ZERO_T 0,001, SL-e aprovada 2026-12-09). **SL3 ✅** (otimizadores: capa
  simbólica na T, SL-c `sc_g1/g2/q` no motor Python da T, goldens `otimizador_vpt/vpi_sem_laje.json`). **SL4 ✅** (porte C#, `SemLajeTests.cs`; 1 252 pytest + 1 472 xUnit).
  **SL5 código ✅** (janela T/I: combo "0", zeros, botão "Sem laje", capa 0 auto, SC-G1/G2/Q na T; 1 477 xUnit) → 🔶 teste no Revit.
  **SL6 ✅** (memorial: laje "0" = número 0, 80 memoriais no Excel 0 dif.; SC da T e capa 0,001 = observação na aba Plugin;
  Compatibilizar/SOLIDARIZAÇÃO/gravação já tratavam). Próxima: SL8 (teste do usuário: T sem laje com SC-G1/G2/Q).
  **Vigas calha J/U (2026-12-08): docs/18-plano-VPJ.md** — respostas QC1–QC11 (regras RCL1–RCL9); **CL1 ✅** planilha nova
  `referencias/VIGA 00 - VPJ 00X00.xlsx` (cópia da L pelo Excel, `tests/gerar_planilha_vpj.py`; docs/02-planilha-VPJ.md);
  **CL2 ✅** `engine/vpj_engine.py` (cópia da L + linhas "J:"; 40 casos no Excel: 0 dif.; golden `vpj_casos.json`). QC12 (bf.eq = bf)
  e QC13 (hidráulica) abertas; seção da U pendente. **CL3 ✅** `engine/vpj_otimizador.py` (golden `otimizador_vpj_casos.json`;
  propostas QC14 geometria mínima / QC15 ordem largura→altura). **CL4 ✅** `Core/Vigas/VPJ/` (MotorVPJ 40/40, OtimizadorVPJ
  13/13). **CL5 código ✅** (aba **J** no "Dimensionar vigas": leitura do canal e das terças W apoiadas, entradas editáveis, gravação
  com tipo novo; docs/18 §7) + **memorial J ✅** (planilha VPJ, 40 casos no Excel: 0 dif.) → 🔶 teste no Revit (CL6). 1 076 pytest + 1 303 xUnit.
  **▶ Para o PC da empresa (2026-12-04, fim do dia no PC de casa):** (1) `git pull` (os ícones
  `referencias/cassol-dimensionamento-icones-v2/` agora vêm pelo git); `.\build.ps1`.
  (2) **ME5** — testar memoriais: "Exportar memorial" (vigas e lajes) e "Gerar memoriais"; abrir 2 de cada tipologia no
  Excel, conferir aba "Plugin" e `Resumo memoriais.xlsx`; nomes ME6 (laje já no formato `LAJE XX - LPXX SCXXXX LMÁX=XX,XXM`).
  (3) **Instalador** (etapa 10, docs/16-instalador.md): `.\ferramentas\instalador\gerar-instalador.ps1` gera
  `dist\InstalarCassolDimensionamento-<versão>-<data>.exe` (mandar esse; duplo clique) + ZIP alternativo com `Instalar.bat`.
  (4) J13/J14 (continuidade/alvéolos) seguem em standby — trazer as planilhas da empresa quando for retomar.
- **▶ Próximo (2026-12-09): docs/20-plano-J-W-persistencia.md** — separar J × telha W, botão da W, entradas gravadas no projeto
  (+ auto-preenchimento pelas W), viga U. DW1–DW4/DU1 respondidas (RW1/RW2). **W1 ✅** (motor da W, Excel 0 dif., porte C#).
  **J1 ✅** (J sem a W: lajes dos 2 lados só como carga + capa + SC-G1/G2/Q; planilha VPJ regenerada, Excel 40 casos 0 dif.; W detectada
  → SC pela planilha REAÇÃO; 1 297 pytest + 1 521 xUnit). **W2/W3 ✅** (testada no Revit; + SC-G1/G2/Q automáticas pelas W nas vigas **I** — `Core/Telhas/CargasW.cs`, docs/20 §W nas vigas I). **J2 código ✅** (lajes da J lidas do modelo, pior caso da marca; 1 532 xUnit) → 🔶 teste no Revit (botão "Dimensionar telhas W": leitura por marca,
  apoios em qualquer viga, reação 1/2 lados, troca para tipo W existente — RW3; `Core/Telhas/LeituraW.cs`, `Revit/Telhas/`; 1 528 xUnit)
  → 🔶 teste no Revit (J2). **P1 código ✅** (entradas gravadas no .rvt — Extensible Storage, só o que difere do modelo; docs/20 §P1; 1 536 xUnit) → 🔶 teste no Revit. **P2 código ✅** (SC pelas W na T/I/J; L/R só aviso — a carga não entra; docs/20 §P2; 1 538 xUnit). **W4 código ✅** (memorial da W, planilha REAÇÃO; "Gerar memoriais" reaplica as entradas salvas). **U1 código ✅** (viga U na aba J: canal em degrau editável → trapézio equivalente, `mapeamento_parametros_vpu.json`, tipo `U{h}-{bw}x{h}cm-{marca}`, memorial VPU; docs/20 §U1; 1 543 xUnit) — **J2, P1, P2, W4, U1, SL8 e ME5 testados no Revit pelo usuário (2026-12-09) ✅.** Próximos: docs/20 §Próximos passos. P12 e fórmulas suspeitas: **ficam conforme desenho/planilha** (2026-12-09).
- **▶ Fase 3 — pilares (2026-12-09): docs/21-plano-pilares.md** — fluxo manual (Ftool → planilha REV.09 → P-Calc 1.4 → TAXA = MROUND(ρ·8000+20;10)); P-Calc = Java (reproduzível); proposta: solver de pórtico próprio + planilha REV.09 replicada + P-Calc reimplementado; PQ1–PQ13 respondidas (RP1–RP10: config do `P1`, My = 10 % Mx, vento 80 kgf/m² × faixa × 0,7/0,4 nos 2 sentidos, TAXA-CA, troca de seção, arranjo automático editável, **janela idêntica ao P-Calc**). Plano de ataque PI1–PI6 e **▶ Onde paramos** em docs/21. P-Calc descompilado só local (`ferramentas/pcalc-local/`, gitignored; `ferramentas/pcalc/README.md`). **PI1 ✅** (mapa do P-Calc: `docs/02-pcalc.md`). **PI2a ✅** (oráculo `ferramentas/pcalc/oraculo.js` → golden
  `tests/golden/pcalc_casos.json`, 56 casos, P1 = FS 1,29). **PI2b ✅** (`engine/pcalc_engine.py`: 49/49 verificações e 7/7 dimensionamentos = P-Calc, erro ≤ 1,6e-15;
  `tests/test_pcalc.py`). **PC7 ✅** (biapoiado, l = tramo).
  **PI3 ✅** (`engine/pilar_levantamento.py` = REV.09: 40 casos no Excel, 0 dif.; `docs/02-planilha-pilares.md`).
  **PI4a ✅** (`engine/portico.py`: pórtico plano + vento 2 sentidos; PÓRTICO 0X = planilha, P1 37,47 / P2 22,73; dúvidas
  PQ14–PQ16 em docs/21 → RP11–RP13). **PI5 ✅** `Core/Pilares/` (P-Calc 49+7/56 = golden do P-Calc; REV.09 40/40 = Excel;
  pórtico 25/25; `OtimizadorPilar` = `engine/pilar_otimizador.py`). **PQ17 → RP14 (2026-12-10)**: sem catálogo, seções de 5 em 5 cm, menor face ≥ 20 e ≥ bw
  das vigas apoiadas, menor área primeiro (pode reduzir), H fora; **RP15 teto TAXA-CA pilar = 250 kg/m³, editável** (`config/padroes_pilares.json` + `%AppData%…\limites_taxas_pilares.json`). **PI6a código ✅** (botão "Diagnóstico pilares": vista de corte ou
  pilares selecionados → pilares do pórtico, h no plano, altura livre = PEÇA-Comprimento − PEÇA-Altura Engastamento, faixa de vento,
  vigas apoiadas; `Core/Pilares/Leitura/`, `Revit/Pilares/`) → 🔶 teste no Revit. `.ftl` adiado. **PI4b código ✅** (Fz pela fonte "plugin":
  reações das vigas apoiadas + PP, regras da REV.09; o diagnóstico roda pórtico → P-Calc → seção → TAXA; `Core/Pilares/Cargas/`) → 🔶 comparar
  na obra 30.362 (a REV.09 de referencias/ é dela). **1º teste na 30.360 (P03 25x90) → RP16** (λ ≤ **140** — PQ22 — e proporção ≤ 2, editáveis); cálculo à mão da 30.360 em `referencias/obra-30360/` (PQ20–PQ24: N positivo nos P-Calc à mão = tração, l = altura livre, cobertura sem viga = TEL MET + TER MET, pórtico = linha inteira); **PQ25** seções de 10 em 10, mínimo 30x40, vento só nos pilares de fachada (faixa própria), pilar sem viga = cobertura pela área (REV.09 E4/E5) → 🔶 novo teste. **1 468 pytest + 1 721 xUnit.** **PI6b código ✅** (botão "Dimensionar pilares": janela do pórtico + janela P-Calc, `Revit/Pilares/JanelaPilares|JanelaPCalc|Graficos.cs`; AM-P1/P2 seção manual e arranjo gravados no projeto) → 🔶 teste no Revit; **PI6c código ✅** ("Aplicar no modelo…": TAXA-CA no tipo, seção nova = tipo `R-{L}x{A}cm-{marca}` só para os pilares do pórtico, TAXA não reduz se o tipo tem peças fora; `Core/Pilares/Escrita/`, `Revit/Pilares/GravadorPilares.cs`; docs/21 §PI6c) → 🔶 teste no Revit; **PI4c código ✅ (2026-12-11, RP5 = A)**: Fz = REV.09 montada do modelo (cobertura com chave + utilidades em itens, lajes pela área de influência recortada pelo piso, vigas com peso + Vsd), janela "Cargas do pilar" editável/gravada; mesma marca = mesma seção → 🔶 teste na 30.360; **PI6d código ✅** (memorial = REV.09 preenchida por pórtico, "Exportar memorial…" na janela; Excel 0 dif.; Vsd das vigas = entradas salvas do "Dimensionar vigas") → 🔶 teste no Revit. 1 853 xUnit. CL6, JA5, JK2 ✅ no Revit; QC12–QC15 aceitas; SL-d fechada.
- **▶ Ajuste manual (2026-12-10): docs/22-ajuste-manual.md** — vigas (todas): seção + armadura digitadas, taxas ao vivo; pilares:
  só a seção (pórtico recalculado, P-Calc arma). Decisões AM1–AM5 (grava com aviso; R3–R7 obrigatórias; L/T/I do catálogo,
  R/J/U livres; gravado no .rvt + "Voltar ao automático"); fases AM-V0…V4, AM-P1/P2. **AM-V0 ✅** (`Core/Vigas/Manual/`, 1 828 xUnit). **AM-V1/V2 código ✅** (`GrupoManual`, janela "Ajustar seção / armadura…" + "Voltar ao automático" nas 5 abas, `Revit/UI/Manual/`) · **AM-V3 código ✅** (`GravacaoManual`: Aplicar com aviso, "[MANUAL]" no log; solução no .rvt via `RastreadorManual`; memorial) → 🔶 **AM-V4** teste no Revit; hash da trava L atualizado (aprovado). 1 831 xUnit. Depois AM-P1/P2 (pilares, na PI6b). Laje LA01 da 30.360 (vão 1701 = viga
  faltando no modelo) → alerta "vão fora do padrão" (docs/12).
- Trabalho em **dois computadores** (empresa e casa), sincronizados por git: registrar TUDO que for feito/decidido
  nos docs (CHANGELOG, docs/0x, CLAUDE.md) — nada pode ficar só na conversa. PC de casa: Excel 16 sim,
  LibreOffice não; `rvt-exemplo/`, `calcvigas-main/`, `CassolPreCalc/` existem só no PC da empresa.

## Decisões de arquitetura
- **REGRA (usuário, 2026-11-27): NUNCA usar o Fluxor** (nem nenhuma porta de plugin de terceiro) para acessar o
  Revit. Acesso ao Revit só pela ponte MCP própria `ferramentas/revit-mcp` (servidor `cassol-revit` no `.mcp.json`;
  leitura livre, escrita com confirmação Sim/Não no Revit). Instalada junto pelo `.\build.ps1` (desde 2026-12-08; só ela: `ferramentas\revit-mcp\instalar.ps1`).
- **REGRA INVIOLÁVEL (usuário, 2026-11-26): a VP-L funciona e NÃO pode mudar.** *Esclarecido em 2026-11-27: a regra vale para os
  **motores de cálculo** (motor, otimizador, catálogo, goldens, config da L). Interface e integração Revit (janelas, comandos,
  leitura/gravação) podem ser alteradas/unificadas — ex.: um botão dimensiona L e T juntas, com abas — desde que o resultado
  da L continue idêntico e nada que a L usa quebre.* Ao desenvolver T, I, R, lajes,
  nunca alterar nenhuma linha que possa mudar qualquer resultado da viga L: `engine/vpl_engine.py`,
  `engine/vpl_otimizador.py`, `Core/Vigas/VPL/*`, entradas L do catálogo, goldens VP-L, limites da L, leitura/gravação
  da L no Revit. Tipologia nova = arquivos próprios (na dúvida, duplicar em vez de compartilhar). Qualquer refatoração
  de código comum (ex.: generalização da T7) só com aprovação prévia do usuário **e** com todos os goldens VP-L
  (pytest + xUnit) idênticos antes/depois. **Trava automática:** `tests/test_vpl_intocavel.py` (hash de 15 arquivos da L,
  incl. `engine/catalogo_secoes.json`, `config/*.json`) — dados novos da T/I/R vão em arquivos próprios.
- **Núcleo de cálculo separado do Revit** (biblioteca pura, testável sem Revit).
- O motor Python em `engine/` é a **implementação de referência (oráculo)**. Qualquer porte (C#)
  precisa reproduzir `tests/golden/*.json` com tolerância relativa 1e-9.
- Plugin final: **C# add-in para Revit 2025 (.NET 8, `net8.0-windows`)**, solução em `src/`.
  Núcleo `Cassol.Dimensionamento.Core` sem dependência do Revit.
- Planilha nova (lajes, pilares, outras vigas) = mesmo processo: replicar em Python → validar contra
  o Excel (Excel via COM ou LibreOffice — `tests/recalcular.py`) → gerar golden → portar para C#.

## Regras de dimensionamento (VP-L) — ver docs/03
Decisão 2026-11-26 ("opção B"): **cálculo = engine/vpl_engine.py** (réplica da planilha);
**regras de detalhamento/troca de seção = app existente** (`calcvigas-main`, somente leitura).
Paridade das regras: `tests/comparar_otimizador_app.py` (15/15 + 4 divergências esperadas: capa ≠ 5 e L estendida).
- R1 Candidatas: seção modelada + L do catálogo da mesma laje, com h = hinf + laje + **capa do modelo**,
  da menor para a maior; a 1ª que passa vence (pode **reduzir**).
- R2 Faixa `H140 − 10 ≤ C143 ≤ H140 + 10`, com e sem protensão (sem cordoalha: 0,0001 na cam 1).
  E143/J143 não exigidas.
- R3 Limite por camada **compartilhado** (cordoalhas + barras): bw 25 → 4/5/4; 30 → 6/7/6;
  40 → 8/9/8; 50 → 10/11/10. Próxima camada só com a anterior completa.
- R4 Nunca 1 cordoalha nem 1 barra numa camada; barras pares; cam 1 com ≥ 2 barras.
- R5 Cordoalha só Ø12,7; barras Ø por camada ∈ {10, 12,5, 16, 20, 25}.
- R6 Superior: **sempre 2 Ø9,5** (CABO EQ.) com protensão (reconfirmado 2026-12-07); sempre 2 Ø10 (BARRA SUP.).
- R7 Barras em ys 5/12/18; cordoalhas pela fórmula C96:C98 da planilha.
- R8 Aprovação: checks da planilha (**exceto J112** — σsup no ato, dispensada em L/T/I/R em 2026-12-07, vira aviso) + MRU/Msd ≥ 1,10 + R2 + taxa passiva ≤ 200 (≤ 160 sem
  protensão) + taxa protendida ≤ 40 kg/m³ — tetos **configuráveis por tipologia** (L/T/I/R) em
  padroes_projeto.json `limites_taxas` + arquivo do usuário (%AppData%\Cassol\Dimensionamento\limites_taxas.json).
- R9 Escolha: **menos barras → menos cordoalhas** → estágio → … → taxa passiva (2026-12-07; docs/03 §Ordem de escolha).
- R10 Só VP-L: catálogo L só até **L85**; acima, altura de 5 em 5 cm até 120 cm ("L estendida", com aviso).
  Não confundir **L** (viga) com **LP** (laje protendida).
- Revit: agrupa por **Marca de tipo** (aviso se vazia); vão = **moda de PEÇA-Comprimento** por faixas de 10 cm (maior da faixa; empate → a maior — P21); capa = a do piso no modelo;
  laje = Piso apoiado (detecção geométrica; vale o lado LPxx — P20); lajes diferentes na marca → pior caso (P18);
  ASSENTO-Altura ≠ laje + capa → aviso (P19); laje mais alta que o assento → cenário incompatível (P22); dados faltantes na janela de entradas (docs/07 §8).

## Convenções
- Idioma do código: nomes de domínio em português (como na planilha); comentários em português.
- Unidades internas = unidades da planilha (cm, kgf, kgf/cm², tf, tfm, MPa). Converter na borda (Revit usa pés).
- Não "corrigir" fórmulas da planilha por conta própria: divergências suspeitas ficam listadas em
  `docs/05-pendencias.md` até a engenharia decidir.
- Toda mudança no motor roda `.venv\Scripts\python -m pytest tests -q` **e** `dotnet test src -c Release`
  (ou `.\build.ps1 -SemInstalar`). Mudou regra/motor Python → `python tests/gerar_golden_otimizador.py`
  (regenera também o golden completo do motor).

## Mapa de documentos
- `docs/01-contexto-e-fluxo.md` — contexto de negócio
- `docs/02-planilha-VPL.md` — mapeamento célula → variável, entradas, verificações
- `docs/02-planilha-VPT.md` — idem para a viga T (etapa T1)
- `docs/02-planilha-VPI.md` — idem para a viga I (etapa I1)
- `docs/03-regras-de-dimensionamento.md` — regras + como o otimizador as aplica
- `docs/04-catalogo-secoes.md` — catálogo e lógica de troca de seção
- `docs/05-pendencias.md` — perguntas em aberto e fórmulas suspeitas
- `docs/06-arquitetura-revit.md` — desenho do add-in
- `docs/07-app-existente.md` — análise do app anterior (CassolPreCalc / calcvigas-main), respostas e decisões
- `docs/08-plano-VPT.md` — plano de ataque da viga T (fases T0–T7, dúvidas, arquivos, andamento)
- `docs/09-plano-VPI.md` — plano de ataque da viga I (fases I0–I7, geometria do catálogo I, dúvidas I1–I13)
- `docs/11-renumerar.md` — botão "Renumerar elementos" (regras da rotina Dynamo, decisões D1–D5, fases N0–N4)
- `docs/02-planilha-LP.md` — mapeamento da planilha de laje LP (etapa J1: J3:J8, tabelas, LP15 como está)
- `docs/12-plano-lajes.md` — plano das lajes LP (fase 2: leitura da planilha, identificação no Revit, dúvidas J1–J12)
- `docs/15-memoriais.md` — etapa 8, memoriais (decisões ME1–ME4, células por tipologia, validação no Excel, fases ME0–ME5)
- `docs/14-compatibilizar-assento.md` — feature "Compatibilizar altura do assento" (decisões CA1–CA6, fases CA0–CA4)
- `docs/16-instalador.md` — etapa 10, pacote de instalação para outros PCs (`ferramentas/instalador/`)
- `docs/02-planilha-VPJ.md` — planilha nova da viga calha J (cópia da L; diferenças célula a célula)
- `docs/18-plano-VPJ.md` — plano das vigas calha J/U (planilha nova = cópia da L, motor = cópia da L como a R; dúvidas QC1–QC11)
- `docs/02-pcalc.md` — mapa do P-Calc 1.4 (fórmulas, fluxo, 2ª ordem, FS, dimensionamento automático, telas/gráficos)
- `docs/02-planilha-pilares.md` — mapa da planilha REV.09 (Fz máx/mín, TAXA; observações SP1–SP6)
- `docs/21-plano-pilares.md` — fase 3, pilares (fluxo manual, análise do P-Calc, regras RP1–RP13, dúvidas PQ, fases PI)
- `docs/10-plano-VPR.md` — plano da viga R (motor da L, regras RR1–RR8, família R no Revit, fases R0–R4)
- `config/mapeamento_parametros.json` — parâmetros Revit ↔ EntradaVPL (conferidos no rvt-exemplo)
- `PROMPTS.md` — roteiro de implementação passo a passo
- `ferramentas/revit-mcp/README.md` — ponte MCP própria Claude ↔ Revit (instalação, ferramentas, segurança)
