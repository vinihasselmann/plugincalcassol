# Changelog

## 2026-12-11 (PI6d — memorial dos pilares = REV.09 preenchida)
- "Exportar memorial…" na janela "Dimensionar pilares": planilha REV.09 com uma aba por pilar do pórtico, DADOS DA OBRA comum,
  RESUMO!J = ρ do P-Calc, seções fora do catálogo na tabela SEÇÃO_PILAR, aba "Plugin" com o resultado do P-Calc.
  `Core/Memorial/MemorialPilares.cs` (+ `PlanilhaXlsx.Apagar/RedimensionarTabela`), testes `MemorialPilaresTests`;
  aceite no Excel 16 (`tests/validar_memorial_pilares.py`): 108 valores, 0 diferenças.

## 2026-12-11 (pilares — Vsd das vigas pelo dimensionamento das vigas)
- `Revit/Pilares/CargasVigasModelo.cs`: reações/Vsd das vigas apoiadas com as **entradas gravadas no projeto** pelo
  "Dimensionar vigas" (mesmas telas de entrada, `SessoesJanelas.Vigas` + `GrupoAplicado`), não mais as padrão da leitura;
  viga sem entradas salvas marcada "(entr. padrão)" na janela de cargas do pilar.

## 2026-12-11 (PI4c — Fz dos pilares pela REV.09 montada do modelo, RP5 = A)
- `CargasRev09Modelo`: cobertura (chave "considerar" + utilidades em itens), lajes por nível (área de influência recortada
  pelo piso), vigas apoiadas (seção, comprimento, Vsd) → motor da REV.09. Janela "Cargas do pilar (REV.09)…" editável e
  gravada no projeto; Diagnóstico e Dimensionar pilares na mesma fonte. Testes `CargasRev09Tests`.

## 2026-12-11 (pilares — 2º teste na 30.360)
- Mesma marca de tipo = mesma seção no pórtico (`OtimizadorPilar.Unificar`, `grupos:`); cobertura pela área também no pilar
  que chega à cobertura e apoia vigas só abaixo do topo (mezanino). Diferença plugin × REV.09 documentada em docs/21
  (PQ26 fonte das cargas, PQ27 "REAÇÕES VG"/área do P3).

## 2026-12-11 (PI6c — gravar TAXA-CA e seção dos pilares)
- "Aplicar no modelo…" na janela "Dimensionar pilares" (com confirmação; Ctrl+Z desfaz): TAXA-CA no **tipo**; seção nova →
  tipo `R-{Largura}x{Altura}cm[ Ø{d}mm]-{marca}` (duplicado ou reaproveitado), só os pilares do pórtico trocam de tipo;
  tipo com peças fora do pórtico não tem a TAXA-CA reduzida (aviso); manual que não passa grava com aviso; log
  `… - Cassol pilares.csv`.
- Core: `Pilares/Escrita/PlanoGravacaoPilares.cs` (+ 8 testes), `PilarNoPortico.LarguraNoPlano`. Revit: `Pilares/GravadorPilares.cs`.
  Memorial dos pilares (REV.09) fica para a PI6d.

## 2026-12-10 (PI6b — janela P-Calc e "Dimensionar pilares"; AM-P1/AM-P2)
- Botão "Dimensionar pilares": janela do pórtico (resultado por pilar, seção manual de 10 em 10 com o pórtico recalculado,
  limites), "Abrir no P-Calc…" (entradas, Calcular!, dimensionamento automático com escolha da opção, seção, esforços,
  resultados, diagramas FCO/FCN/N-M-1/r, avisos); escolhas manuais gravadas no projeto.
- Core: `DimensionarPortico(..., forcadas:)`, `OtimizadorPilar.Manual`/`AvisosSecaoManual`/`ListaManual` + 2 testes.
  Docs: docs/21 §PI6b, docs/22 §AM-P1/AM-P2.

## 2026-12-10 (AM-V3 — gravação, persistência e memorial da solução manual, docs/22)
- `GravacaoManual`: Aplicar de solução manual (também a que não passa — AM1, com aviso na confirmação); seção no plano/log com
  "[MANUAL]" / "[MANUAL — NÃO PASSA]"; `PlanoGravacao*` intocados.
- Solução manual gravada no .rvt (grupo `manual:<tipologia>` do P1, `RastreadorManual`) e reaplicada ao reabrir e no
  "Gerar memoriais".
- Trava da L: hash de `Revit/UI/VmDimensionamento.cs` atualizado **com aprovação do usuário** (2026-12-10; só UI/integração).
  1 831 xUnit.

## 2026-12-10 (AM-V1/AM-V2 — ajuste manual das vigas na janela, docs/22)
- `Core/Vigas/Manual/GrupoManual.cs`: listas de seção (L/T/I do catálogo, R/J/U livres) e avaliação da solução manual em todos
  os cenários da marca (pior caso = mais exigente).
- `Revit/UI/Manual/` (janela "Ajustar seção / armadura…", recálculo ao vivo, adaptadores por tipologia) + botões "Ajustar…" /
  "Voltar ao automático" nas abas L, T, I, R, J; "MANUAL" na coluna de aviso; Dimensionar reavalia a marca manual sem otimizar.
- Trava da L: `Revit/UI/VmDimensionamento.cs` alterado (só UI) — hash pendente de aprovação. AM-V3 (gravar no .rvt, Aplicar
  de solução que não passa, memorial) a seguir.

## 2026-12-10 (AM-V0 — avaliação manual das vigas, docs/22)
- AM6 (seção manual do pilar: lista de 10 em 10) e AM7 (λ/proporção no manual = aviso) respondidas.
- `Core/Vigas/Manual/` (ArmaduraManual, AvaliacaoManual, RegrasDetalhamento, ManualVPL/VPT/VPI/VPR/VPJ): seção + armadura
  digitadas → motor da tipologia → passa/motivos/taxas; regras R3–R5 obrigatórias (= lista do otimizador). Nenhum arquivo das
  tipologias alterado. `AjusteManualTests` (105; solução de todos os goldens de otimizador digitada = mesmo resultado). 1 828 xUnit.

## 2026-12-10 (plano do ajuste manual — docs/22)
- Respostas AM1–AM5 (grava com aviso; regras de detalhamento obrigatórias; L/T/I do catálogo, R/J/U livres; escolha gravada
  no .rvt + "Voltar ao automático"; pilar: pórtico recalculado). Fases AM-V0…V4 (vigas) e AM-P1/P2 (pilares, na PI6b).
- Laje 30.360: o "920" da análise foi da reprodução com as caixas das vigas; o corte real dá a peça até a face da alma (≈ 960,
  como o usuário espera) — conferir no teste (docs/12 §Vão fora do padrão).

## 2026-12-10 (laje LA01 da 30.360 com vão 1701 → alerta "vão fora do padrão")
- Causa: falta viga na linha central (y −21550) entre x 9,78 e 14,98 m, num dente do piso → trecho da borda de baixo à de cima
  (≈ 1700). Detalhes e ação no modelo: docs/12 §Vão fora do padrão.
- `VaoGeometrico`: `VaoPredominanteCm`, `TrechoMaximo` (com `Meio` no sistema do modelo), `VaoForaDoPadrao` (> 1,3 × predominante
  em < 20 % das linhas) + aviso; leitor/janela das lajes mostram vigas, posição e `⚠`. Vão de cálculo inalterado (RJ2).

## 2026-12-10 (análise do cálculo à mão da obra 30.360)
- Arquivos da 30.360 em `referencias/obra-30360/` (estavam por cima dos da 30.362; originais e os 2 arquivos apagados restaurados).
- Achados (docs/21 §Onde paramos): P-Calc à mão com N positivo (tração) → com compressão P1 FS 0,92 e P3 FS 0,80; l do P-Calc =
  peça inteira; cobertura metálica no pilar sem viga; Ftool com a linha inteira de 11 pilares. Dúvidas PQ20–PQ24.
- Respostas: l = altura livre; **λ máx. 140**; cobertura do pilar sem viga = **TEL MET + TER MET**; pórtico = **linha inteira**
  de pilares (seleção/corte só definem a linha). Código e testes atualizados.
- **PQ25**: seções dos pilares de **10 em 10 cm** (como a SEÇÃO_PILAR da planilha), mínimo **30x40**; golden com a regra antiga gravada.

## 2026-12-10 (1º teste do Diagnóstico pilares na 30.360 → RP16, vento só na fachada, cobertura pela área)
- P03 saía 25x90 (sem vigas → Fz só peso próprio; vento de fachada num pilar interno; sem limite de forma).
- **RP16**: λ ≤ 120 nos 2 sentidos e proporção ≤ 2 nas candidatas (Python + C#), editáveis em `config/padroes_pilares.json`,
  arquivo do usuário e na janela "Alterar os limites dos pilares".
- **RP3 refinada**: vento só nos pilares de fachada (ponta sem pilar depois na linha do modelo), faixa própria por pilar
  (`PilarPortico.FaixaVento`, `EntradaPortico.VentoInicio/VentoFim`; golden do pórtico + 8 casos FACHADA, antigos idênticos).
- Pilar sem viga apoiada recebe a cobertura pela área de influência (REV.09 E4/E5, bloco `cobertura` da config).
- Detalhes: docs/21 §Onde paramos. **1 468 pytest (+4 pesados) + 1 721 xUnit**.

## 2026-12-10 (PQ17 respondida → RP14; PI6a — leitura do pórtico no Revit)
- **RP14** (troca de seção): não há catálogo de pilares — formas de 5 em 5 cm, retangulares ou quadradas, menor face ≥ 20 cm e
  ≥ bw das vigas que apoiam no pilar; da menor área para a maior, a 1ª que arma vence (**pode reduzir**). H fora.
  `engine/pilar_otimizador.py` (`RegraSecoes`, `candidatas`), `OtimizadorPilar.cs` (+ avaliação em lotes paralelos, mesmo
  resultado); REV.09 ganha `area_secao`/`AreaSecao` (peso próprio de seção fora da BASES; parity com o Excel intacta).
  Pórtico: 1ª rodada livre, depois só cresce. **RP15**: teto de TAXA-CA dos pilares, padrão **250 kg/m³**, editável como nas vigas (`config/padroes_pilares.json` + arquivo do usuário `limites_taxas_pilares.json`; link no diagnóstico). Golden `pilar_otimizador_casos.json` regenerado; `tests/test_pilar_otimizador.py`.
- **PI6a (código)**: `Core/Pilares/Leitura/LeituraPortico.cs` (pilares cortados pelo plano, seção no plano pela orientação,
  altura livre = PEÇA-Comprimento − PEÇA-Altura Engastamento, faixa de vento até os pórticos vizinhos, vigas apoiadas → bw) +
  `Revit/Pilares/LeitorPilares.cs` + botão **"Diagnóstico pilares"** (painel Pilares; vista de corte ativa ou 2+ pilares
  selecionados; só leitura). `LeituraPorticoTests.cs`. Exportar `.ftl`: adiado (formato topológico do Ftool).
- **PI4b (código)**: fonte "plugin" das cargas verticais — `Core/Pilares/Cargas/CargasPilar.cs` (peso próprio E2, reações das
  vigas apoiadas pelo `ApoiosVigas` + J/U, Fz máx/mín como a REV.09, área de influência para a sucção, excentricidade RP6),
  `Revit/Pilares/CargasVigasModelo.cs`; `DimensionarPortico` com fonte genérica. O diagnóstico roda pórtico → P-Calc → seção →
  TAXA. A REV.09 de `referencias/` é da obra 30.362 — comparação no Revit pendente. `CargasPilarTests.cs`.

## 2026-12-09 (PI5 — pilares em C#)
- `Core/Pilares/PCalc/`: porte do P-Calc (verificação + dimensionamento automático) — 49 verificações e 7 dimensionamentos
  iguais ao golden do próprio P-Calc. `Core/Pilares/LevantamentoPilar.cs` (REV.09, 40 casos = Excel; `pilar_bases.json`
  embutido), `Portico.cs` (25 casos = Python), `OtimizadorPilar.cs` (novo oráculo `engine/pilar_otimizador.py`: esforços do
  P-Calc, arranjo de menor custo, troca de seção PQ17, iteração pórtico ↔ seções; golden `pilar_otimizador_casos.json`).
- PQ14–PQ16 respondidas → RP11 (momento de topo = pórtico), RP12 (biela GENERICO do Ftool = telhas W), RP13 (seção real).
- PC9: divisão por zero no `Dimensiona` do Python (Java dá Infinity) corrigida com `jdiv`.

## 2026-12-09 (PI4a — pórtico plano)
- `engine/portico.py`: solver de pórtico plano (rótulas por condensação) + modelo Cassol do Ftool (pilares engastados, vigas
  rotuladas, vento 80 kgf/m² × faixa × 0,7/0,4 nos dois sentidos, excentricidade). `PÓRTICO 0X.ftl` reproduzido: P1 37,47 e
  P2 22,73 tf·m, iguais à REV.09 (g = 9,81). `tests/test_portico.py` (11) + golden `tests/golden/portico_casos.json` (25).
  Dúvidas PQ14–PQ16 (momento de topo 0 × 0,01; seção das vigas; seção real dos pilares).

## 2026-12-09 (PI3 — planilha REV.09 dos pilares)
- `engine/pilar_levantamento.py` + `engine/pilar_bases.json` (`tests/gerar_pilar_bases.py`): réplica da aba do pilar, DADOS DA OBRA,
  terças W e TAXA (MROUND). Validação no Excel 16 (`tests/validar_excel_pilares.py`): 40 casos, 2 152 valores, 0 diferenças;
  golden `tests/golden/pilar_levantamento_casos.json`; `tests/test_pilar_levantamento.py` (47). Mapa: `docs/02-planilha-pilares.md`.
- PC7 decidido: biapoiado com l = altura do tramo (como o fluxo manual).

## 2026-12-09 (PI2b — P-Calc em Python)
- `engine/pcalc_engine.py`: réplica do P-Calc 1.4 (seção retangular) — verificação (2ª ordem métodos 1–5, momento mínimo, FS) e
  dimensionamento automático (menor custo). 49/49 verificações e 7/7 dimensionamentos iguais ao golden do próprio programa
  (erro relativo máx. 1,6e-15). `tests/test_pcalc.py` (106 testes; `PCALC_LENTO=1` para os dimensionamentos pesados).

## 2026-12-09 (PI2a — oráculo do P-Calc)
- `ferramentas/pcalc/oraculo.js`: roda o cálculo do próprio P-Calc 1.4 (jar local, jjs do Java 8) sem abrir janela —
  verificação (cadeia do `JFramePrincipal.verifica`) e dimensionamento automático (`Dimensiona`).
- `tests/gerar_golden_pcalc.py` → `tests/golden/pcalc_casos.json` (56 casos; P1 = FS 1,29 igual ao arquivo salvo;
  determinístico) + `tests/test_pcalc_golden.py`. 1 300 pytest.

## 2026-12-09 (PI1 — mapa do P-Calc)
- `docs/02-pcalc.md`: unidades (tf, cm, tf/cm²), entradas (`Dados`, padrões e valores do `P1`), cadeia de cálculo
  (DiscretizaSecao → CurvaMr → CalculaMomCurv → CalculaEsforcos → CalculaFs → CalculaFsMomentoMin), métodos de 2ª ordem 1–5,
  αb/λ1/momento mínimo, FS, dimensionamento automático (limites de barras, busca gulosa, menor custo), telas e gráficos para a
  janela idêntica (RP10). Observações PC1–PC7 (ficam como no P-Calc).

## 2026-12-09 (correção — W inclinada não apoiava na viga I)
- Relato do usuário: a I não recebia SC-G1/G2/Q das W (a J recebia). Causa (modelo 30.362): a W é inclinada (eixo de z 1518 a 1558);
  o detector comparava o fundo **mais baixo** da W (1465, ponta da J) com o topo de todas as vigas → na ponta alta (I, topo 1505) a
  diferença de 40 cm passava da tolerância de 30 cm. Agora o fundo é avaliado **em cada ponta** (fundo mais baixo + desnível do eixo)
  em `ApoiosTelhaW.Detectar` (W/T/I) e no `LeitorVigasJ`. Teste `LeituraWTests.W_inclinada_…`. 1 544 xUnit.

## 2026-12-09 (U1 — viga U)
- Viga **U** (`CASSOL-PREO-Viga-U`) entra na aba J do "Dimensionar vigas" com a mesma pilha da J (motor, otimizador, planilha VPJ):
  canal em degrau convertido em trapézio equivalente (mesmo topo, profundidade e área — 24/20/10 → fundo 17,667). Canal **editável**
  (5 medidas do degrau, como a J — pedido do usuário); tipo novo `U{h}-{bw}x{h}cm-{marca}` grava seção + degrau; memorial
  `VIGA XX - VPU …` com observação do canal.
  `config/mapeamento_parametros_vpu.json`. 1 543 xUnit. Detalhes: docs/20 §U1.

## 2026-12-09 (W4 — memorial da telha W)
- Planilha `REAÇÃO - TERÇAS W.xlsx` embutida; memorial por marca W (`TERÇA W XX - W53E VÃO=24,34M.xlsx`), botão "Exportar
  memorial" na janela das W e W no "Gerar memoriais", que agora reaplica as entradas salvas (P1). Validação no Excel 16: 360
  memoriais, 46 160 células, 0 diferenças (5e-15). Detalhes: docs/20 §W4.

## 2026-12-09 (P2 — SC-G1/G2/Q automáticas pelas telhas W)
- Vigas **T** passam a receber SC-G1/SC-G2/SC-Q pela reação das W apoiadas (como a I; J já tinha), editáveis; o valor salvo (P1)
  prevalece. **L e R**: a planilha não tem a carga e o motor da L não muda → barra vermelha na janela com a reação das W que
  NÃO entra no cálculo. Helper `LeitorTelhasW.CargasPorMarca`. 1 538 xUnit. Detalhes: docs/20 §P2.

## 2026-12-09 (P1 — entradas gravadas no projeto)
- O que o usuário digita nas janelas (vigas L/T/I/R/J, padrões da obra, configuração do otimizador de cada aba — faixa σinf da I —,
  telhas W e lajes LP) fica gravado **dentro do .rvt** (Extensible Storage) e volta ao reabrir. Só o que difere do modelo é
  guardado; o resto segue o modelo. Barra amarela nas janelas com o que veio do salvo + "voltar ao modelo" (marca / tudo).
  `Core/Persistencia/EntradasSalvas.cs`, `Revit/Persistencia/*`. 1 536 xUnit. Detalhes: docs/20 §P1.

## 2026-12-09 (calha J — J2: lajes lidas do modelo)
- A J detecta os pisos apoiados dos dois lados (mesmo DetectorPisos da L/T) e preenche modelo LP, vão, revestimento/acidental e capa
  (a maior); pares diferentes na marca → peça de maior carga das lajes; editável na janela. `AgrupadorVigasJ.Lajes/ComLajes`,
  `LeitorVigasJ`. 1 532 xUnit. Detalhes: docs/20 §J2.

## 2026-12-09 (vigas I — SC-G1/G2/Q automáticas pelas terças W)
- Pedido do usuário após testar a W3: as vigas **I** onde apoiam terças W recebem SC-G1/SC-G2/SC-Q pela planilha REAÇÃO (maior
  reação por lado, soma dos lados; pior peça da marca), com aviso "cobertura: …", editáveis. `Core/Telhas/CargasW.cs`,
  `AgrupadorVigasI.Agrupar(..., cargasW)`, `LeitorVigasI`. Demais tipologias no P2. Detalhes: docs/20 §W nas vigas I.

## 2026-12-09 (telha W — W2/W3: leitura e botão "Dimensionar telhas W")
- Botão novo no painel Vigas: telhas W por Marca de tipo (seleção ou modelo inteiro), entradas editáveis (vão, tipo, peso, cargas da
  planilha REAÇÃO), reação 1/2 lados, vão ≤ máximo, apoios detectados em qualquer viga Cassol. Aplicar troca o tipo das peças para
  um tipo W já existente no projeto (RW3, aceita; nada mais é gravado na W). `Core/Telhas/LeituraW.cs` + `Revit/Telhas/*`;
  7 testes novos (1 528 xUnit). Detalhes: docs/20 §W2/W3.

## 2026-12-09 (calha J — J1: J separada da telha W)
- A J perde a cobertura W (telha, lados, vão da terça, peso/largura/espaçamento, telha metálica, sobrecargas, acidental) e ganha
  **lajes dos dois lados** (só carga, modelo LP ou 0), **capa das lajes** e **SC-G1/SC-G2/SC-Q** (convenção da I). Planilha VPJ
  regenerada (linha 41 = laje direita; K43:K46; tabela de lajes da L de volta), motor Python, **Excel 16: 40 casos, 0 dif.**,
  goldens `vpj_casos.json`/`otimizador_vpj_casos.json` regenerados; porte C# (motor/otimizador/leitura/janela/memorial).
- Leitura: terças W detectadas → SC-G1/G2/Q pela planilha REAÇÃO (`MotorTelhaW`), editáveis; lajes da J ainda não lidas (J2).
- Torção (RCL9): aviso quando há laje de um lado só. 1 297 pytest + 1 521 xUnit. Detalhes: docs/20 §J1, docs/02-planilha-VPJ.md.

## 2026-12-09 (telha W — W1: motor)
- Respostas DW1–DW4/DU1 → regras RW1/RW2 (docs/20). `engine/telha_w.py` = planilha "REAÇÃO - TERÇAS W" (reação 1/2 lados) + tipo
  pelo vão máximo (fica se atende; senão o mais leve que atende). Excel 16: 40 casos, 0 dif. Porte C# `Core/Telhas/MotorTelhaW.cs`.

## 2026-12-09 (plano J × W × entradas gravadas)
- `docs/20-plano-J-W-persistencia.md`: separar a J da telha W (J com lajes/cargas distribuídas/pontuais), botão próprio da W
  (reação + vão máximo + memorial), entradas gravadas no projeto e auto-preenchimento pelas W; dúvidas DW1–DW4, DU1 (seção U).
- Registrado: CL6, JA5 e JK2 funcionam no Revit; QC12–QC15 aceitas; SL-d fechada (in loco fora do plugin).

## 2026-12-09 (viga I — faixa RI2 −10…+10)
- Teste do usuário (VIGA 01 - VPI 40X105): o plugin punha 2Ø25+2Ø25+2Ø20 (taxa CA 185) só para levar C221 de −6,6 para −5;
  cada cordoalha move C221 ≈ 15,6 kgf/cm² e a faixa −5…+5 (10 de largura) muitas vezes não tem solução só com cordoalhas.
  Decisão do usuário: faixa configurável, **padrão −10…+10** (já editável na Configuração do otimizador, aba I). Nessa viga: 2Ø12,5,
  taxa CA 107. Golden `otimizador_vpi_casos.json` e `otimizador_vpi_sem_laje.json` regenerados (Python e C# iguais); docs/03 RI2.
- Também regenerado `pontuais_ti.json` (só a parte otimizador_i muda; motor T/I e otimizador T idênticos). `OtimizadorVPITests` e
  `PontuaisTITests` na coleção `ColecaoPesadosR` (o teste de tempo da L falhava com eles em paralelo). Build OK, 1 478 xUnit.

## 2026-12-09 (viga sem laje — SL6 parte 2)
- Memorial da T: SC-G1/G2/Q e capa simbólica 0,001 viram observações na aba Plugin (a planilha T não tem as células).
- Compatibilizar assento / SOLIDARIZAÇÃO / gravação: conferidos, já tratam lado sem laje — sem mudança. +1 teste do memorial.

## 2026-12-09 (viga sem laje — SL6 parte 1: memorial)
- Memorial T/I: laje "0" gravada como número 0 (texto dava #N/D no PROCV — teste do usuário VIGA 01 - VPI 40X100). Excel 16:
  80 memoriais sem laje, 0 diferenças; o memorial do usuário recalculado = resultado do plugin.
- Investigação planilha à mão × plugin: motor idêntico ao Excel; diferença só de entradas (SC-G2/SC-Q ≈ 2×, ba 11 × 10,
  b.capa 170 × 40, ys 4 × 5) — docs/19 §SL6.

## 2026-12-09 (viga sem laje — SL5: janela T/I)
- Combo Modelo com "0" (sem laje); escolher "0" zera vão/rev./acd do lado; os dois lados "0" → capa 0; botão "Sem laje";
  zeros aceitos na validação; avisos de lado sem laje / vão 0; T com cargas distribuídas SC-G1/SC-G2/SC-Q na janela.
- `EditorEntradasT/I.SemLajeNosLadosManuais`; `Core.Tests/JanelaSemLajeTests.cs` (5). 1 477 xUnit. Falta testar no Revit.
- `SemLajeTests`/`JanelaSemLajeTests` na coleção `ColecaoPesadosR` (sem paralelismo): rodando em paralelo derrubavam o teste
  de tempo da L (`Pior_caso…< 1 s`) no build. Build + instalação OK (1 477 xUnit).

## 2026-12-09 (viga sem laje — SL4: porte C#)
- `TabelasVPT/VPI` com a linha "0"; `TabelasVPT.CapaZero`; `MotorVPT` com `ScG1/ScG2/ScQ` (SL-c) e `SubExcel` em C217/H217;
  `MotorVPI` com `SubExcel` em C210/H210; `OtimizadorVPT` com a capa simbólica (SL-e). Combo da janela ainda sem "0" (SL5).
- `Core.Tests/SemLajeTests.cs` (169 testes: Excel, motor Python e otimizadores sem laje). 1 252 pytest + 1 472 xUnit.

## 2026-12-09 (viga sem laje — SL3: otimizadores)
- SL-e aprovada: `CAPA_ZERO_T = 0,001` em `engine/vpt_engine.py`; `dimensionar_t` usa essa capa (com aviso) quando os dois lados
  são "0" e a capa é 0. Regras dos otimizadores T/I não dependem da laje (nada mais muda).
- SL-c no motor Python da T: `sc_g1/sc_g2/sc_q` (extensão, convenção da I → C121/C123/C125; padrão 0 = bit a bit igual).
- Golden próprio `otimizador_vpt_sem_laje.json` / `otimizador_vpi_sem_laje.json` (3 + 3 casos, todos passam;
  `tests/gerar_golden_otimizador_sem_laje.py`); +9 testes em `tests/test_sem_laje.py`. Goldens antigos intocados.

## 2026-12-08 (viga sem laje — SL2: Excel)
- Validadores T/I com `--sem-laje`: 40 + 40 casos no Excel 16, 0 diferenças; goldens `vpt_sem_laje_*` / `vpi_sem_laje_*`;
  `tests/test_sem_laje.py` (167 testes). Motores T/I: `_sub_excel` em C217/H217 (T) e C210/H210 (I) — casos antigos bit a bit iguais.
- T sem laje nos dois lados com capa 0 = #DIV/0! na própria planilha → proposta capa 0,001 cm (SL-e, docs/19 e docs/05).

## 2026-12-08 (viga sem laje — SL0/SL1)
- Plano `docs/19-plano-sem-laje.md` + decisões (L exige laje; capa 0 automática sem laje; T ganha cargas distribuídas).
- SL1: linha "0" (sem laje) nas tabelas de laje de `engine/vpt_engine.py` e `engine/vpi_engine.py` = linha 0 que as planilhas
  já têm (N66:Q66 / N62:Q62). Goldens T/I intocados (validadores sorteiam só entre as LP: 40/40 casos idênticos).
  `tests/test_sem_laje.py` (5). Pendência SL-d (T com hc > 0 e um lado sem laje → hs negativo, como a planilha) em docs/05.

## 2026-12-08 (vigas calha J — memorial)
- Memorial da calha J = planilha `VIGA 00 - VPJ 00X00.xlsx` preenchida (aba VP-J), em "Exportar memorial" e "Gerar memoriais"
  (que agora também lê as J). Peso da W digitado sobrescreve K44 (única fórmula permitida) e o calcChain é removido para o Excel
  abrir. Aceite: 40 casos no Excel 16, 1 160 células, 0 diferenças (docs/15 §Calha J). 1 303 xUnit.

## 2026-12-08 (vigas calha J — CL5: Revit)
- Aba **J** no botão "Dimensionar vigas" (janelas unificadas L | T | I | R | J; Aplicar grava tudo junto). Leitura da família
  `CASSOL-PREO-Viga-J` (canal pela CALHA-Altura do Fundo) e das terças W apoiadas (detecção geométrica: telha, lados, vão,
  largura e espaçamento); entradas editáveis por marca; gravação de TAXA-CA/CP e, se a seção ou o canal mudam, tipo novo
  `J{h}-{bw}x{menor}cm-{marca}`. Config `config/mapeamento_parametros_vpj.json`. Regras em docs/18 §7. L intocada (trava ok).
  7 xUnit novos (`LeituraVPJTests`): 1 302 xUnit + 1 076 pytest. Falta: teste no Revit (CL6) e memorial J.

## 2026-12-08 (vigas calha J — CL4: porte C#)
- `src/Cassol.Dimensionamento.Core/Vigas/VPJ/` (Entrada/Tabelas/Motor/Resultado = cópias da L com as linhas "J:"; OtimizadorVPJ = porte
  de engine/vpj_otimizador.py). 57 xUnit novos (40 casos do Excel + 13 do golden do otimizador): 1 295 xUnit (o teste de tempo da L
  só falha na suíte inteira por disputa de CPU; sozinho passa).

## 2026-12-08 (vigas calha J — CL3: otimizador)
- `engine/vpj_otimizador.py` (arquivo próprio; layouts/aprovação/pontuação = cópias das regras da L): seções de 5 em 5 com o
  canal fixo, ordem largura → altura (QC15), geometria mínima parede 8 / maciço 25 (QC14), camadas até bw 70 (14/15/14),
  aviso de torção (1 lado). Golden `tests/golden/otimizador_vpj_casos.json` (13 casos) + `tests/test_vpj_otimizador.py`.

## 2026-12-08 (vigas calha J — CL2: motor Python)
- `engine/vpj_engine.py` = cópia do motor da L (L intocada) com as linhas "J:" da planilha VP-J (canal → bf/lp, bf.eq = bf,
  terça W × lados, parede do lado maior, água no canal). `tests/validar_excel_vpj.py`: 40 casos no Excel 16, 0 diferenças (7e-14);
  golden `tests/golden/vpj_casos.json`; `tests/test_vpj.py` (44 testes, inclui a trava "só difere da L nas linhas J:"). 1 057 pytest.

## 2026-12-08 (vigas calha J — CL1: planilha VPJ)
- Respostas QC1–QC11 (docs/18 §5b, regras RCL1–RCL9). Planilhas novas `REAÇÃO - TERÇAS W.xlsx` e `VIGA 00 - DIMENSIONAMENTO DE CALHAS.xlsx`.
- `referencias/VIGA 00 - VPJ 00X00.xlsx` gerada pelo Excel (`tests/gerar_planilha_vpj.py`) de uma cópia da planilha da L (L intocada):
  canal → bf/hsup, terça W apoiada (1 ou 2 lados) + água no canal, J assimétrica (h = lado menor + peso da parede maior),
  tabela W37/W53/W53E; diferenças e conferência à mão em `docs/02-planilha-VPJ.md`. Protegida sem senha (a da L é desconhecida).

## 2026-12-08 (vigas calha J/U — plano CL0)
- `docs/18-plano-VPJ.md`: calha = duas faixas do motor da L (maciço bw × hinf + paredes como bf equivalente × profundidade,
  linha "CALHA" na tabela de lajes como a "0" da R); planilha nova VPJ = cópia da L; fases CL0–CL7; dúvidas QC1–QC11 abertas.

## 2026-12-08 (lajes LP — JK1/JK2: continuidade simples para todas as LP)
- Pedido do usuário: "resolva a continuidade simples para todas as LP". `engine/lp_continuidade.py` = bloco N:V da planilha simples
  (P1 no apoio, fck capa L6) — 40 casos × 48 células no Excel 16, 0 diferenças (golden `lp_continuidade_casos.json`).
- Plugin: quando NÃO PASSA, procura o **menor P1** (passos de 100 kgf·m/m) com P ≤ Mmáx e N ≤ Vmáx na capa real (configurações da
  planilha, menor → maior); P1 digitado vale o digitado. Janela: colunas "P1 (kgf·m/m)" e "Ou: continuidade?"; Aplicar grava cabos +
  TAXA-CA (R da planilha); memorial pela planilha simples com P1/L6. C#: `ContinuidadeLP.cs`. Golden do otimizador 33 → 43 casos.
- Aviso "continuidade em standby (JK)" removido; novo aviso quando a continuidade não resolve (só ajuda em falta de momento).
- 1 013 pytest + 1 238 xUnit.

## 2026-12-08 (Renumerar — viga J/U e pilar com condutor pluvial)
- Pedido do usuário: o Renumerar trata também `CASSOL-PREO-Viga-J` (J{h}-{b}x{lado menor}cm), `CASSOL-PREO-Viga-U`
  (U{h}-{b}x{h}cm) e `CASSOL-PREO-Pilar-R+PL` (R-{b}x{h}cm Ø{mm}mm) — docs/11 D9–D11. Telha W (cobertura) e domo ficam de fora.
  Golden da rotina (108 casos) inalterado; + teste `Viga_J_U_e_pilar_com_condutor_pluvial`.

## 2026-12-08 (instalação — ponte MCP junto)
- A ponte própria `cassol-revit` não estava instalada no PC da empresa (add-in ausente e SDK `mcp` fora do `.venv` → "Connection closed").
  Instalada; e o `build.ps1` agora instala também a ponte (`ferramentas/revit-mcp/instalar.ps1`) — `-SemPonte` pula.

## 2026-12-08 (lajes LP — continuidade automática)
- Pedido do usuário: o plugin acha sozinho o **menor γM que passa** e preenche γM,A/γM,B; o usuário pode editar e então vale o
  valor digitado (apagar um campo volta ao automático). `lp_nbr.resolver(..., auto_continuidade)` / `NbrLP.Resolver(...,
  autoContinuidade)`: γM = γM,A = γM,B de 0 a 0,80 em passos de 0,05 no laço de fora (γ = 0 primeiro → sem continuidade o
  resultado não muda: LA01 SC 2500 = Marcelo); dentro, configurações menor → maior e 0, 2, … alvéolos. Ex.: LA01 vão 7,90 capa 7
  SC 3000 → 10 × 12,7 + 2 alvéolos + γ 0,15.
- Texto da solução mostra "+ continuidade γM,A x / γM,B y". Golden do otimizador 27 → 33 casos (+6 automáticos).
- Corrigido o tooltip de γM na janela (um `sed` tinha trocado o `&lt;`).

## 2026-12-08 (lajes LP — JC1–JC5: calculadora NBR 14861 PREENCHIM+CONT)
- Motivo: a planilha do Marcelo passa a LA01 do 30.352-01 com SC 2500 (10 × 12,7 + 2 alvéolos) pela calculadora; o plugin só passava
  com SC 2000. Detalhes e pendências em docs/17 §Onde paramos.
- Tradutor de fórmulas do Excel → Python/C# (`tests/planilha_formulas.py`, `tests/gerar_lp_nbr.py`): `engine/lp_nbr_engine.py` e
  `MotorNbrLP.cs` gerados dos dois arquivos PREENCHIM+CONT (LP20, LP26,5). 80 casos no Excel 16: 0 diferenças (rel ≤ 1,5e-14).
- `engine/lp_nbr.py` / `NbrLP.cs`: verificação e procura (configurações menor → maior, 0 e 2 … n alvéolos). Decisão do plugin:
  MIN(D94 com alvéolos / D93; D32; D33) ≥ 0,98·(q+g3) + fendilhamento, tração no topo, contraflechas e flecha final OK (a E34 da
  planilha usa D93 — SJ7). SC × 0,01 → kN/m²; g3 = 200, q = SC − 200.
- Otimizador LP (Python e C#): LP20/LP26,5 que não passam na tabela usam a calculadora (`metodo`, `nbr`); demais LP seguem a planilha
  de cortante. Golden do otimizador 20 → 27 casos.
- Janela "Dimensionar lajes": colunas γM,A/γM,B (continuidade, 0 a < 0,85), detalhes da verificação NBR. `PlanoGravacaoLP`: solução
  sem alvéolos (n = 0) grava só os cabos no tipo normal.
- Respostas do usuário (mesmo dia): regra de decisão aceita; g3 (200) e fck capa (40) são padrões editáveis por marca na janela
  (`DimensionarMarca(..., g3, fckCapa)`, Python e C#); **TAXA-CA gravada** = 0,2 × (As⁻A + As⁻B) kg/m² quando a solução NBR é aceita;
  **memorial**: planilha simples quando passa pela tabela, **planilha PREENCHIM+CONT preenchida** quando precisa da calculadora
  (`Memoriais.GerarNbr`; recursos embutidos só se os arquivos existirem — fora do git). Memorial da LA01 recalculado no Excel = motor.
- 950 pytest + 1 176 xUnit (só o teste de tempo conhecido da VP-L falha na suíte cheia).

## 2026-12-08 (lajes LP — JA5: alvéolos na janela e gravação `ALVEOLO-*`, código)
- Janela "Dimensionar lajes": coluna **"Ou: alvéolos preenchidos?"** ao lado de "Aumentar LP?" (as duas são exclusivas — marcar
  uma desmarca a outra); habilitada só quando NÃO PASSA e há `ResultadoMarcaLP.Alveolos`. Detalhes mostram V, VRk sem/com e o
  comprimento gravado. "Cabos atuais" mostra os alvéolos já gravados.
- **Parâmetros (usuário, 2026-12-08, família `…Preenchimento Alvéolo`):** `ALVEOLO-Comprimento Preenchido` em **cm** (ex.: 10),
  `ALVEOLO-Quantidade Preenchida` = nº de alvéolos (ex.: 3), `ALVEOLO-Tipo de Alveolo Preenchido` = **espessura da LP**
  (20,00 na LP20; 26,5 na LP26,5) — não é "Fábrica" (RA5 corrigida). Lidos no modelo aberto pelo RevitClaudeConnector (exceção pedida
  pelo usuário; a ponte `cassol-revit` não está instalada no PC da empresa).
- `PlanoGravacaoLP`: `MarcaParaGravar.AceitarAlveolos` → cabos da solução + quantidade = n, comprimento = Lpreenc (W7) em cada apoio
  em **cm, arredondado para cima**, tipo = espessura da LP, em todos os tipos de piso da marca (troca e alvéolos juntos → vale a
  troca — J15). `PlanoGravacaoLPTests` +7.
- `LeitorLajes` lê os 3 parâmetros atuais; `GravadorLajes` grava conforme o armazenamento encontrado (Comprimento → convertido de cm;
  Número/Inteiro/Texto → valor em cm). Log CSV ganhou a coluna `alveolos_aceitos`.
- **Tipo próprio para alvéolos (decisão do usuário, 2026-12-08):** aceitar alvéolos troca os pisos da marca para o tipo de piso
  `LA01-LP26.5+2AP69cm` (`Renumerador.NomeLajeAlveolos`; achado pelo nome ou duplicado do tipo atual; o tipo antigo fica no modelo),
  e é nele que vão cabos + `ALVEOLO-*`. Se os pisos estão num tipo com alvéolos e a marca passa sem eles (ou a LP é aumentada),
  a janela **avisa** e o Aplicar os devolve ao tipo normal da marca (pelo nome `LA01-LP26.5 SC=2000`; senão outro tipo da mesma
  marca e LP sem alvéolos; senão duplica), com os `ALVEOLO-*` zerados. `GravacaoTipoLP.NomeDestino/VoltarSemAlveolos/Pisos`.
- **Renumerar:** tipo de piso com `ALVEOLO-Quantidade Preenchida` inteiro ≥ 1 e comprimento > 0 recebe o nome
  `{marca}-LP{lp}+{n}AP{comp}cm` (LP com ponto, como os demais nomes); golden da rotina (108 casos) inalterado.
- 1 081 xUnit (só o teste de tempo conhecido falha na suíte cheia; passa sozinho). Add-in instalado; **não** testado no Revit ainda.

## 2026-12-07 (lajes LP — JA4: porte C# da cortante e dos alvéolos)
- `Core/LajeAlveolar/MotorCortanteLP.cs`: `MotorCortanteLP` (réplica das 6 abas da planilha de cortante), `AlveolosLP.Resolver` e
  `SolucaoAlveolosLP`; `OtimizadorLP` preenche `ResultadoMarcaLP.Alveolos`. `CortanteLPTests`: 240 pares caso × aba iguais ao
  golden do Excel (rel ≤ 1e-15) e alvéolos iguais ao golden do otimizador Python.
- Memorial da laje: mostra a alternativa com alvéolos quando NÃO PASSA; só a continuidade fica como não considerada.
- Regra de processo fabril registrada (usuário): seguir sempre a planilha — só as configurações de cabos que ela testa.

## 2026-12-07 (lajes LP — JA3: alvéolos preenchidos no otimizador)
- `engine/lp_alveolos.py` (RA1–RA4, docs/17): quando a laje NÃO PASSA pela tabela, procura entre as configurações da planilha
  (menor → maior) que passam no momento e no vão o menor nº de alvéolos preenchidos na fábrica (2 … nº da LP) com
  VRk1,a1 ≥ V, e o comprimento a preencher (W7, mínimo 0,15 m). `lp_otimizador.ResultadoLP.alveolos`; a decisão e a sugestão de
  LP continuam as da tabela. LA01 → 10 × 12,7mm + 2 alvéolos, 0,68 m em cada apoio.
- Aviso de standby agora só para a continuidade (etapa JK) — Python e C#. Golden do otimizador LP com o campo `alveolos`.

## 2026-12-07 (lajes LP — JQ10/JT: tabela de esforços na capa real)
- **Decisão do usuário:** usar a capa real do piso; capa fora da tabela (ex.: 10) por regra de três; peso próprio sempre o da planilha.
- `lp_engine.TABELA_CAPAS` / `MotorLP.TabelaCapas` (de "TABELA DE ESFORCOS LAJES CASSOL.xls": sem capa, 5, 6, 7 cm) e
  `capacidade()`: coluna exata, interpolação linear entre colunas, acima de 7 cm regra de três com a variação 5→7. Ligada só
  com `tabela_capa`/`TabelaCapa` (otimizador da laje = plugin); a réplica da planilha não muda (golden do Excel inalterado).
- LA01 (LP26,5 capa 7): Vmáx 7 879 → 8 299 (continua NÃO PASSA por cortante — alvéolos, JA3). LP32 com capa 5 passa a usar a
  coluna de capa 5 (a planilha usa a de capa 7). Memorial da laje avisa quando a escolha usa outra coluna.

## 2026-12-07 (J112 dispensada — L, T, I e R)
- **Decisão do usuário:** "J112 pode exceder sem problemas, mas sempre manter 2 cordoalhas superiores; vale para todas as vigas".
  `ato_sup` (σsup no ato da protensão: J112 na L/R, célula equivalente na T/I) saiu das verificações obrigatórias dos otimizadores
  (Python e C#); quando excede, o resultado traz o aviso "σsup no ato da protensão excede (J112) — verificação dispensada".
  Faixa R2 (C143 em H140 ± 10) **mantida** (limite de fissuração). P23 ✅ (docs/05), CLAUDE.md R6/R8.
- Caso `referencias/teste/VIGA 01 - VPL 40X75`: L75, 6 + 5 cord. + 2 Ø9,5 sup. + 2 Ø10 → taxa passiva 94,5 (era 163,9), custo 603 (era 705).
- Goldens dos otimizadores regerados; hashes da VP-L atualizados com esta decisão.

## 2026-12-07 (ordem de escolha: menos barras → menos cordoalhas — L, T, I e R)
- **Pedido do usuário:** "sempre priorizar o menor número [de barras] com maior bitola; não encher a viga de barras e cordoalhas".
  A pontuação dos otimizadores (Python e C#) passa a ser: nº de barras → nº de cordoalhas → estágio → faixa → cordoalhas na
  camada 3 → taxa passiva → … (uma ordem só, com e sem protensão). Substitui, no mesmo dia, a versão "taxa passiva primeiro",
  rejeitada pelo usuário. docs/03 R10, CLAUDE.md R9.
- Análise de `referencias/teste/VIGA 01 - VPL 40X75`: o que obriga 6 barras é a faixa R2 (C143 em H140 ± 10) + J112; a solução à
  mão (2Ø16) reprova na J112. Pendência P23 (docs/05): manter a faixa R2 como obrigatória?
- Goldens dos otimizadores regerados; hashes da VP-L atualizados em `tests/test_vpl_intocavel.py` com esta aprovação.

## 2026-12-07 (vigas apoiadas em vigas — só informativo)
- Pedido do usuário: ao lado das cargas pontuais (janela de entradas L/T/I/R) e numa coluna nova do "Resumo memoriais", listar
  as vigas que se apoiam na viga: "V01: X=4,50 m; G1=… tf; G2=… tf; Q=… tf" (reação característica da apoiada naquele apoio;
  x a partir do início da viga de apoio no Revit). Nada é digitado automaticamente; motores/otimizadores não mudam.
- Core `Vigas/Apoios/ApoiosVigas.cs`: detecção geométrica (ponta da viga sobre o eixo de outra, longe dos extremos — nó de pilar
  fica de fora —, ± meia largura + 30 cm, cota ± 30 cm, não paralelas), reação G1/G2/Q (L/R: C77/C78/C79; T: C121, C122+C123,
  C125; I: C112, C113+C114, C116; + pontuais da apoiada), pior cenário de laje. Conferência: 1,3·G1 + 1,4·(G2+Q) = Vsd de
  cada motor (L, T, I, R). Revit `Apoios/LeitorApoios.cs` (modelo inteiro: com seleção, relê sem ela e restaura).
- Janela: cargas da apoiada = leitura do modelo (seção modelada, padrões da obra). Resumo: solução final da apoiada se ela
  estiver na janela. `ApoiosVigasTests` (21 com Memoriais). 823 xUnit.

## 2026-12-07 (capa livre nas vigas L, T e I)
- **Pedido explícito do usuário:** "tire essa trava [capa 5/7/10], elas podem ser qualquer número, tanto para laje encostando
  em vigas L, T ou I". Otimizadores Python e C# (L/T/I) aceitam qualquer capa ≥ 0 (só a negativa é inválida); saíram os avisos
  "fora de 5/7/10" da leitura (L/T/I), o erro das entradas T/I e o aviso do "Conferir parâmetros". Regra R11 (docs/03) e CLAUDE.md.
- Hashes da VP-L atualizados (`tests/test_vpl_intocavel.py`) para `vpl_otimizador.py`, `ConfigOtimizador.cs`, `OtimizadorVPL.cs`,
  `AgrupadorVigas.cs` e `ConferirParametrosCmd.cs`, com esta aprovação. Goldens da L **inalterados** (capas 5/7/10 = mesmo resultado).
- Goldens T/I: caso `capa_invalida` (capa 6) → `capa_6` (passa) + `capa_negativa`. Testes `capa livre` em Python e xUnit.

## 2026-12-04 (instalador .exe)
- `gerar-instalador.ps1` também gera `dist\InstalarCassolDimensionamento-<versão>-<data>.exe` (arquivo único, duplo clique;
  instalar/atualizar/desinstalar; sem admin; `/s`, `/desinstalar`). Fonte `ferramentas/instalador/exe/` (csc do .NET Framework
  4.8 do Windows). Testado: instalação idêntica ao build. docs/16-instalador.md.

## 2026-12-04 (ícones no git)
- `referencias/cassol-dimensionamento-icones-v2/` saiu do `.gitignore` (pedido do usuário): o build em qualquer PC já embute os ícones.

## 2026-12-04 (etapa 10 — instalador para outros PCs)
- `ferramentas/instalador/gerar-instalador.ps1` → `dist\CassolDimensionamento-<versão>-<data>.zip` (build Release + testes);
  no PC de destino: descompactar e duplo clique em `Instalar.bat` (por usuário, sem admin; recusa com o Revit aberto;
  `Desinstalar.bat`). Testado: instalação idêntica ao build (hash) e desinstalação. docs/16-instalador.md.

## 2026-12-04 (memoriais — nomes ME6)
- Arquivos: `VIGA XX - VPX YYXZZ.xlsx` (ex. `VIGA 01 - VPI 50X90.xlsx`) e `LAJE XX - LPXX SCXXXX LMÁX=XX,XXM.xlsx`
  (ex. `LAJE 01 - LP26,5 SC2000 LMÁX=07,80M.xlsx`). `Memoriais.NomeArquivoViga/NomeArquivoLaje`. 799 xUnit.

## 2026-12-04 (Etapa 8 — memoriais, ME0–ME4 código)
- Decisões ME1–ME4 (docs/15-memoriais.md): memorial = planilha Cassol preenchida; botão nas janelas + botão próprio; L/T/I/R/LP;
  resumo geral.
- Core `Memorial/PlanilhaXlsx.cs` (xlsx sem biblioteca: troca células, aba nova, fullCalcOnLoad, xlsx do zero) e
  `Memorial/Memoriais.cs` (células = as dos validadores; aba "Plugin"; resumo); planilhas de `referencias/` embutidas.
  Validação `tests/validar_memorial.py` no Excel 16: 200 memoriais, 23.520 células, 0 diferenças (5e-15).
- Revit: "Exportar memorial" nas janelas de vigas e lajes; botão "Gerar memoriais" (painel Memoriais). 589 pytest + 799 xUnit.
  🔶 testar no Revit/Excel (ME5).

## 2026-12-04 (CA4 ✅ + CA7 — largura da solidarização = alma)
- Compatibilizar assento testado no Revit pelo usuário ("funcionou").
- CA7: `SOLIDARIZAÇÃO-Largura` = bw (T) / ba (I) sempre. Leitura T/I lê o campo novo `solidarizacao_largura`
  (mapeamentos da T e da I) e avisa nas entradas; `GravadorResultadosT/I` ajustam a largura nos tipos gravados
  (`Revit/Leitura/SolidarizacaoLargura.cs`); a compatibilização confere/grava a largura junto (colunas novas, log com
  `solid_largura_antes/depois`). L/R e motores intocados. 589 pytest + 792 xUnit. ✅ testada no Revit (usuário).
- Observação: `OtimizadorVPLTests.Pior_caso_do_golden_roda_em_menos_de_1_s` (tempo de relógio) falha às vezes logo após o
  build, por carga da máquina; passa ao repetir. Não é regressão.

## 2026-12-04 (Compatibilizar altura do assento — CA0–CA3, código)
- Decisões CA1–CA6 e CA-a…c (docs/14-compatibilizar-assento.md); D4 do Renumerar confirmado; J4 resolvido; J13/J14 standby.
- Core `Core/Compatibilizar/Compatibilizador.cs` (altura = estrutura da LP + capa; maior lado; pior peça do tipo; L mantém
  h total e valida o hinf; ajusta nos dois sentidos) + `CompatibilizadorTests` (13).
- Revit `Revit/Compatibilizar/` (leitor com o DetectorPisos inalterado, janela, gravador no próprio tipo, log
  "… Cassol assento.csv") + botão **"Compatibilizar assento"** no painel Vigas (`CompatibilizarAssentoCmd`). Depois de
  aplicar, opção de abrir o "Dimensionar vigas" com as peças alteradas. Gancho no "Dimensionar lajes": troca de LP gravada
  → pergunta e abre a compatibilização só das vigas que apoiam esses pisos. Nenhum motor/leitor/gravador existente alterado
  (só App.cs e DimensionarLajesCmd ganharam o botão/gancho). 589 pytest + 788 xUnit. 🔶 testar no Revit (CA4).

## 2026-12-04 (fim da sessão)
- J7b testada no Revit. Registro do ponto de parada e da próxima feature ("Compatibilizar altura do assento") em
  docs/12-plano-lajes.md §Onde paramos; CLAUDE.md e PROMPTS.md atualizados.

## 2026-12-04 (Renumerar D7 — LP com a capa real)
- Nome das lajes: LP = Espessura-padrão − camada de capeamento do tipo (a rotina usava 5 fixo: LA01 capa 7 → "LP28.5",
  agora "LP26.5"). Sem capa lida → 5 (golden da rotina inalterado). Teste em RenumeradorTests. 775 xUnit.

## 2026-12-04 (ícones dos botões)
- 6 ícones do Claude Design (`referencias/cassol-dimensionamento-icones-v2/`, fora do git) embutidos no add-in se a pasta
  existir; `Icones.Para` com fallback para o ícone de letras. docs/13-icones-prompt.md.

## 2026-12-04 (J7b — decisões J17/J19 após o 1º teste)
- "Aumentar LP?" aceito altera o próprio tipo do piso (camada Estrutura + Modelo + cabos da sugestão); assento das vigas
  só aviso; nome refeito pelo Renumerar. SC editada grava `LAJE-Sobrecarga`. `PlanoGravacaoLP` com `MarcaParaGravar`;
  log mais claro ("caixa Gravar desmarcada", "troca de LP não aceita"). 775 xUnit.

## 2026-12-04 (J7b — botão Dimensionar lajes)
- `Comandos/DimensionarLajesCmd`, `LajeAlveolar/JanelaLajes`, `VmLajes`, `GravadorLajes` + `Core/LajeAlveolar/PlanoGravacaoLP`
  (`PlanoGravacaoLPTests`): janela por marca (vão/SC/capa editáveis, resultado ao vivo, sugestão de LP + assento),
  gravação de LAJE-Número/Diâmetro dos Cabos (e LAJE-Vão opcional) numa TransactionGroup, log CSV. 772 xUnit.
- `docs/13-icones-prompt.md`: prompt para o Claude Design criar os ícones dos 6 botões.

## 2026-12-04 (J7a testada no Revit)
- Vão geométrico: trecho só vale com ≥ 3 linhas (descarta linhas que passam em pilar/junta); piso inclinado → aviso;
  relatório mostra os tipos de viga nas pontas de cada comprimento. Testado no 30.352-01: LA01 790 (NÃO PASSA, coerente),
  LA02 790 → 7×12,7, LA03 800 → 5×12,7. 770 xUnit.

## 2026-12-04 (Fase 2 — lajes LP: J7a, diagnóstico do vão)
- `Core/LajeAlveolar/VaoGeometrico.cs`: vão = maior trecho livre entre duas vigas de apoio (direção dominante), varredura
  a cada 25 cm; `VaoGeometricoTests` (8: mercado sintético 780/588/474, girado 30°, piso até a face, borda sem viga,
  furo, vão maior em parte do piso, viga de outra direção, sem vigas).
- `Revit/LajeAlveolar/LeitorLajes.cs` + `Comandos/DiagnosticoLajesCmd.cs`: botão "Diagnóstico lajes" (novo painel Lajes):
  contorno do sketch, vigas cortadas no meio da LP, vão por piso e por marca + OtimizadorLP. Só leitura. 769 xUnit.

## 2026-12-04 (Fase 2 — lajes LP: J6)
- `src/Cassol.Dimensionamento.Core/LajeAlveolar/` (`MotorLP`, `OtimizadorLP`): porte C# do motor e do otimizador da laje —
  bit a bit com o Excel/Python (40 casos) e igual ao golden do otimizador (20 casos, mensagens idênticas: formatação
  `:g`/`:.0f` do Python). `LajeLPTests` (69). Namespace `LajeAlveolar` (`Lajes` colidiria com os motores T/I, intocados).
  589 pytest + 761 xUnit.

## 2026-12-04 (Fase 2 — lajes LP: J3 e J5)
- docs/03 §Laje LP: regras RJ1–RJ7 (marca, maior vão, só 3 configurações, gravação, sugestão de LP + assento, standby).
- `engine/lp_otimizador.py` (`dimensionar_marca`): maior vão, escolha da planilha, motivo da reprovação, sugestão da
  próxima LP que passa + assento das vigas; golden `tests/golden/otimizador_lp_casos.json` (20 casos);
  `tests/test_lp_otimizador.py`. 589 pytest.

## 2026-12-04 (Fase 2 — lajes LP: J2)
- `engine/lp_engine.py` (motor próprio, réplica da Plan1: q/M/V e escolha J3:J8, LP15 como está) + `verificar()` com
  sugestão de LP. `tests/validar_excel_lp.py`: 40 casos no Excel 16 → 0 diferenças, erro 0; golden
  `tests/golden/lp_casos.json`; `tests/test_lp.py` (53). 561 pytest.

## 2026-12-04 (Fase 2 — lajes LP: J0 e J1)
- `docs/12-plano-lajes.md`: plano, respostas J1–J16 (J13/J14 em standby), achados no 30.352-01 (pisos por área; vão 780 =
  800 entre eixos − 20 da solidarização; parâmetros `LAJE-Número/Diâmetro dos Cabos`, `ALVEOLO-*`), algoritmo do vão
  geométrico. Tabelas por metro de largura (prova: LA02/LA03 dão os cabos do modelo).
- `docs/02-planilha-LP.md` (J1): entradas L3/L4/L5, tabelas de PP/vão máximo/cordoalhas, cálculo q/M/V, escolha J3:J8
  (LP15 com lógica própria, copiada), 57 fórmulas vivas / 73 mortas, suspeitas SJ1–SJ6 (também em docs/05).

## 2026-12-03 (viga R: largura refeita na altura da maior L)
- RR5: ao igualar a altura à da maior L, a largura é refeita do bw mínimo (antes ficava a estrutural) — Python e C#.
  Golden regenerado: pontual R35x70 → R20x70; parede30_vao10_alvo90 R25x90 → R20x90; laje_ligada_LP20 R25x75 → R20x75.
  508 pytest + 692 xUnit.

## 2026-12-03 (viga R: bw mínimo 20)
- RR1: bw mínimo da R passa de 15 para **20** (pedido do usuário) — `engine/vpr_otimizador.py` (`ConfigR.bw_min`),
  `OtimizadorVPR.cs` (`BwMin`), validação da janela (20–50). Golden `otimizador_vpr_casos.json` regenerado: casos que davam
  R15xNN agora dão R20xNN; os de bw ≥ 25 ficaram iguais. Testes ajustados. L intocada (trava 41/41).

## 2026-12-03 (R5 — desenhos na aba R)
- `Revit/VPR/UI/DesenhosR.cs` (DesenhoSecaoR, DesenhoElevacaoR) e `PainelEntradasR.xaml` com os dois desenhos, como L/T/I.
  Seção = retângulo do modelo (aviso: a final é escolhida pelo plugin); laje/capa e parede só quando as caixas estão ligadas.
  Só interface da R; nada da L mudou (trava 41/41).

## 2026-12-03 (fechamentos)
- R4c ✅ (aba R testada no Revit pelo usuário), T4 ✅ (comparação com o app antigo feita pelo usuário),
  Renumerar D6 ✅ confirmado (pisos com LAJE-Sobrecarga vazia escondidos por padrão; caixa os mostra).

## 2026-12-03 (Renumerar elementos — N3: janela e botão)
- `Revit/Renumerar/`: leitor (tipos usados, get_double da rotina), gravador (Marca de tipo + nome numa TransactionGroup;
  nomes em 2 passadas para trocas A↔B; log CSV), janela (filtros, marca editável, nome novo ao vivo, repetidos/erros em
  vermelho, preencher marcas vazias / renumerar todas, Peças no modelo). `Comandos/RenumerarCmd` + botão "Renumerar
  elementos" no painel "Modelo" da aba Cassol. D6 provisório: pisos com LAJE-Sobrecarga vazia escondidos (caixa mostra).

## 2026-12-03 (Renumerar elementos — N2: prova contra a rotina)
- `tests/gerar_golden_renumerar.py` executa o código ORIGINAL do nó Python do .dyn sobre os 18 tipos usados do 30.352-01
  (lidos pela ponte, só leitura) + 5 variações cada → `tests/golden/renumerar_modelo.json` (108 casos);
  `RenumeradorRotinaTests`: nome e erro do plugin idênticos 108/108. Parâmetro sem valor = 0 (como o AsDouble da rotina).

## 2026-12-03 (Renumerar elementos — N0/N1)
- `docs/11-renumerar.md`: regras da rotina Dynamo `RenomearElementos.dyn` (nome do tipo por família + Marca de tipo; lajes
  `{marca}-LP{esp−5} SC={sobrecarga}`), decisões D1 (I mantém `_MS`), D2 (pilares = rotina), D3/D4 (marca automática V/P/LA),
  D5 (nomes repetidos marcados antes de gravar).
- `Core/Renumerar/Renumerador.cs` + `RenumeradorTests` (13): nomes, `Fmt` = round() do Python, conflitos, marca automática.

## 2026-12-03 (fase R — R4a/R4b: viga R no Revit, aba R)
- Core `Vigas/VPR/Leitura|Escrita`: agrupamento por marca, entradas com caixas **Laje** e **Parede** desligadas por padrão
  (parede digitada; laje pré-preenchida com a detectada), dimensionamento da marca com a altura da maior L, linha da tabela,
  plano de gravação (`R{h}-{bw}x{h}cm-{marca}`). `LeituraVPRTests`.
- Revit `VPR/`: leitor (família CASSOL-PREO-Viga-R, Modelo "R"; altura de todas as L do modelo), gravador (duplica o tipo,
  SEÇÃO-Largura/Altura, TAXA-CA/CP, log próprio), aba **R** nas janelas de entradas e de dimensionamento, R dimensionada
  depois da L, Aplicar grava L+T+I+R numa TransactionGroup só. `config/mapeamento_parametros_vpr.json`. Nada da L alterado.

## 2026-12-03 (fase R — R3: porte C#)
- `Core/Vigas/VPR/`: `TabelasVPR`, `EntradaVPR`, `ResultadoVPR`, `MotorVPR` = cópias dos arquivos C# da L (renomeados;
  linha "0" das lajes; padrões da R) e `OtimizadorVPR` (porte de `engine/vpr_otimizador.py`). Arquivos da L intocados (hash).
- `MotorVPRTests` (40 casos do Excel + todas as saídas do Python + V11), `OtimizadorVPRTests` (12/12 com o golden),
  teste de integridade das cópias C# em `tests/test_vpr.py`. 508 pytest + 564 xUnit.

## 2026-12-03 (fase R — R2: otimizador da R)
- `engine/vpr_otimizador.py` (arquivo próprio; layouts/pontuação copiados da L): seções 15–50 × 30–120 de 5 em 5 por
  área; só barras primeiro (sem montagem_inf/faixa), protensão só com bw ≥ 25; altura igualada à maior L (h_alvo);
  limites por camada RR8 confirmados. `tests/test_vpr_otimizador.py` + golden `otimizador_vpr_casos.json` (12 casos).

## 2026-12-03 (fase R — R1: motor da R)
- `engine/vpr_engine.py`: **cópia independente** do motor da L (a L não pode mudar — usuário) com a linha "0" (sem laje)
  da tabela O37:Q43 e padrões da R (20x50, laje "0", capa 0, 0,01 cord. na camada 2). Fórmulas idênticas (teste).
- `tests/validar_excel_vpr.py`: 40 casos R na planilha da L recalculados no Excel 16 → 0 diferenças (1,9e-15);
  golden `tests/golden/vpr_casos.json`; `tests/test_vpr.py` (inclui a V11 à mão). Motor e planilha da L intocados.

## 2026-12-03 (fase R — R0: plano da viga R)
- `docs/10-plano-VPR.md`: R calculada pelo **motor da L** (decisão do usuário; motor intocado — bw = bf, sem laje e sem
  parede por padrão, testado); planilha VAR (concreto armado) analisada e não usada; regras RR1–RR8 (seções de 5 em 5,
  bw ≥ 15, h ≥ 30, só barras antes de protensão, protensão só com bw ≥ 25, altura = maior L dimensionada); família
  `CASSOL-PREO-Viga-R` lida no Revit (SEÇÃO-Largura/Altura no tipo, TAXA-CA/CP, nome R{h}-{bw}x{h}cm-{marca}).

## 2026-12-03 ("Peças no modelo" — clicar seleciona as peças da marca no Revit, abas L, T e I)
- Barra acima do detalhe da marca (`UI/Unificada/BarraPecas.cs`): "todas da marca ×N" e, quando a marca tem tipos
  diferentes (aviso "marca com N tipos diferentes"), um link por tipo. Clique (opção B): seleciona as peças, esconde a janela,
  enquadra a vista (`ShowElements`) e espera Esc (ou Fechar) para voltar; a seleção fica no Revit ao fechar. Só seleção — não grava.
- Ação definida em `DimensionarTodasCmd` (`PecasNoModelo.Mostrar`); painéis `PainelDimensionamentoL/T/I`. Nenhum arquivo travado.

## 2026-12-03 (opção "Testar viga sem protensão" — último recurso, L e T)
- Caso V08 (viga T de rampa, 2,47 m): NÃO PASSA no plugin, passa à mão com 2Ø20. Regra nova (docs/03 §Último recurso):
  rodada 1 = otimizador de sempre; só se não passar, rodada 2 só com barras, sem exigir σinf de montagem nem a faixa
  C143/C228; resto exigido. Resultado "aprovada só com barras (viga leve)". Não vale para a I (convenção).
- Código novo e separado: `engine/sem_protensao.py`, `Core/Vigas/SemProtensao/SemProtensao.cs`. Otimizadores/motores/
  goldens L e T **intocados**. Telas: caixa geral (Configuração do otimizador, L e T) + caixa por marca (entradas L e T).
  L: só `Revit/UI/VmEntradas.cs` e `VmDimensionamento.cs` (integração; hashes atualizados em `test_vpl_intocavel.py`).
- Golden `tests/golden/sem_protensao.json` (+ `gerar_golden_sem_protensao.py`): 41 casos; quem passa hoje fica idêntico;
  mudam só T `bw25_vao6` e `V08_rampa`. `tests/test_sem_protensao.py` + `SemProtensaoTests`. Fecha T22.

## 2026-12-03 (M2 — cargas pontuais nas vigas T e I, extensão do plugin)
- `vpt_engine.py`/`vpi_engine.py` + `MotorVPT.cs`/`MotorVPI.cs`: até 2 pontuais (convenção da L: ELU 1,3·G1 + 1,4·(G2+Q),
  serviço G1+G2+ψ·Q, biapoiada, fora da montagem) somadas aos diagramas de 101 pontos e ao Vsd; sem pontuais o caminho é o
  antigo (goldens T/I idênticos). `CargaPontualT/I`, `Pontuais` nas entradas (Python e C#).
- Testes `tests/test_pontuais_ti.py` (fórmulas fechadas), golden `tests/golden/pontuais_ti.json` + `gerar_golden_pontuais.py`,
  `PontuaisTITests` e `EntradasPontuaisTITests`. Janela: tabela de pontuais nas abas T e I, setas na elevação, avisos.
- 348 pytest + 462 xUnit; trava da L intacta.

## 2026-12-03 (M3 e M1 — cargas distribuídas da I e b.capa digitável)
- M3: aba I com rótulos/tooltips das cargas distribuídas (SC-G1/G2/Q, ex.: telhado) e coluna na tabela.
- M1: campo b.capa por marca nas abas L (padrão 0), T (40) e I (40), com referência do máximo da norma (T H47, I H52).
  L: **alterados com aprovação do usuário** `Core/Vigas/Leitura/EntradasMarca.cs` e `Revit/UI/VmEntradas.cs` (só o campo;
  motor/otimizador/goldens da L intocados; padrão 0 = resultado idêntico) — hashes atualizados em `tests/test_vpl_intocavel.py`.
  I: otimizador usa o b.capa da marca (não força mais 40); motor I ganhou DT109/H52/H51 (informativos, conferidos no Excel);
  goldens vpi_* regravados (0 diferenças). `BCapaEditavelTests`. 340 pytest + 433 xUnit.

## 2026-12-03 (etapa I7b — viga I no Revit, aba I)
- `config/mapeamento_parametros_vpi.json`, `Revit/VPI/` (LeitorVigasI, GravadorResultadosI, UI: VmEntradasI, VmDimensionamentoI,
  DesenhosI), `UI/Unificada/PainelEntradasI|PainelDimensionamentoI`; aba I em VmTodas e nas janelas unificadas;
  `DimensionarTodasCmd` lê e grava L + T + I juntas. I16 ✅: EXTENSÃO DA ALMA/SEÇÃO SUPERIOR → avisa e não dimensiona.
- Build sem avisos; 340 pytest + 430 xUnit; arquivos travados da L intactos. Falta I7c (instalar e testar no Revit).

## 2026-12-03 (família I lida no Revit)
- Ponte `cassol-revit` no modelo real 30.352-01: família `CASSOL-PREO-Viga-I` (69 tipos, 104 peças I), parâmetros →
  planilha VP-I, padrão de nome `I{h}-{b}x{h}cm[_BA|_MS][-marca]`, lajes LP20/LP26,5 — docs/09 §Família I no Revit.
  Dúvidas novas I15 (nome do tipo novo) e I16 (bloqueio de tipos com extensão/seção superior).
- **I15 ✅** varredura dos 69 tipos: tipo novo = nome da família para a seção + `-{marca}` (ex.: I1-80x50 →
  `I80-50x80cm-V01`; I3-100x50 → `I100-50x100cm_MS20cm-V01`). `catalogo_vpi.json` ganhou `tipo_revit` (38/38
  conferidos com a geometria da família); `PlanoGravacaoI.NomeTipo` usa esse campo. 340 pytest + 430 xUnit.

## 2026-12-03 (etapa I7a — VP-I no Core, sem Revit)
- `Core/Vigas/VPI/Leitura/` (LeituraI, EntradasMarcaI, ResultadoGrupoI) e `Escrita/PlanoGravacaoI.cs`: agrupamento por
  marca, pares de lajes → pior caso, I de borda, forma 7 bloqueada, cargas extras SC-G1/G2/Q na janela, resumo da linha
  (C221, forma), plano de gravação e log CSV próprio. Nome do tipo novo provisório `{seção}-{marca}` (I13 pendente).
- `config/padroes_vpi.json` (novo): fixos da planilha I + tetos da I (CP 50); `PadroesVPI.LimitesEfetivos` respeita o
  arquivo do usuário. `padroes_projeto.json` (travado) intocado.
- `LeituraVPITests` (10). **339 pytest + 422 xUnit.** Próximo: I7b (Revit — ler a família I).

## 2026-12-03 (I14 + etapa I6 — porte C# da VP-I)
- **I14:** teto da taxa protendida da viga I = **50 kg/m³** (L/T seguem 40). Golden do otimizador regenerado: 12 de 21
  casos válidos passam; VIGA 01 → reduz para I1-80x50 (6+9 Ø12,7, 4Ø25 + 2Ø20, C221 −3,9, CP 45,1).
- **I6:** `Core/Vigas/VPI/` (TabelasVPI, EntradaVPI, ResultadoVPI, MotorVPI, OtimizadorVPI) — porte fiel do Python;
  `engine/catalogo_vpi.json` embutido no Core (recurso novo no `.csproj`). Motor = Python bit a bit, × Excel ~6e-16;
  otimizador 23/23; 0,6–2,8 s por viga. `MotorVPITests` + `OtimizadorVPITests` (112). **339 pytest + 412 xUnit.**

## 2026-12-03 (etapa I5 — otimizador Python VP-I)
- `engine/vpi_otimizador.py` (arquivo novo; RI1–RI9): candidatas do `catalogo_vpi.json` de mesmo b, qualquer forma, por
  (h, área, nome); faixa −5 ≤ C221 ≤ +5; camadas 40 → 8/9/8, 50/55 → 10/11/10; b.capa 40; barra sup. 2Ø10.
- Golden `tests/golden/otimizador_vpi_casos.json` (23 casos; gerador `tests/gerar_golden_otimizador_vpi.py`) e
  `tests/test_vpi_otimizador.py`. **339 pytest.** VIGA 01 → aumenta para I3-95x50 (8+5 Ø12,7, 2Ø20, C221 +2,0).
- Dúvida I14 (teto CP 40 na I) em docs/09 e docs/05.

## 2026-12-03 (etapa I2 — motor Python VP-I)
- `engine/vpi_engine.py`: réplica célula a célula da planilha VP-I (arquivo novo; nada importado da L/T).
- Caso real VIGA 01: 242 células idênticas aos valores gravados pelo Excel (4e-16). 40 casos aleatórios recalculados no
  Excel 16 (`tests/validar_excel_vpi.py`): 9680 valores, 0 diferenças, 6,4e-16.
- Goldens `tests/golden/vpi_casos.json` e `vpi_motor_completo.json`; `tests/test_vpi.py` (85 testes). SI9 aceita pelo
  usuário (J221 não exigida); SI1–SI8 mantidas (I3 ✅). **326 pytest**; trava da L intacta.

## 2026-12-03 (T7c ✅; início da fase I)
- T7c confirmada pelo usuário: botão único com abas L | T funcionando no Revit.
- Planilha VP-I recebida: `referencias/VIGA 01 - VPI 50X90.xlsx` (caso real VIGA 01, I3-90x50; cópia idêntica em
  `planilha_mao/`). Novo `docs/09-plano-VPI.md`: leitura inicial (1 aba, 2541 fórmulas, 122 nomes; seção em 5 trechos
  bw/ba/bs × h.1…h.5; lajes dos dois lados sobre a mesa superior; vão único; cargas extras SC-G1/G2/Q; estribo na taxa
  passiva C339), geometria paramétrica das formas I1–I6 (59/63 áreas do catálogo conferidas; divergências I1-80x50,
  I5-120x50, I5-135x60), dúvidas I1–I13 e fases I0–I7. Nenhum código alterado.
- Respostas I1–I12 (docs/09; regras **RI1–RI10** em docs/03 §VP-I): faixa σinf ELS-D **−5 ≤ C221 ≤ +5**; formas 2 e 5
  fora, forma 7 fora do automático, candidatas = formas 1/3/4/6 de mesmo b (pode trocar de forma e reduzir); camadas como
  L/T (b55 = b50); barras ys 5/12/18, Ø ≤ 25; b.capa 40; tetos 200/160/40; I1-80x50 = 0,277 m². Pendente: I3/I13 (Revit).
- **I0** `engine/catalogo_vpi.json` (arquivo novo; 38 seções das formas 1/3/4/6 com bw/ba/bs/h1…h5) gerado por
  `tests/gerar_catalogo_vpi.py`; `tests/test_vpi_catalogo.py` (41 testes). `catalogo_secoes.json` intocado. 241 pytest.
- **I1** `docs/02-planilha-VPI.md` (mapeamento + diff com a VP-T); fórmulas suspeitas SI1–SI9 em docs/05.

## 2026-11-27 (um botão dimensiona L e T juntas — abas)
- Regra esclarecida pelo usuário: intocáveis são os **motores de cálculo** da L; interface/integração podem ser unificadas
  sem mudar o resultado da L (CLAUDE.md, memória, docstring de `tests/test_vpl_intocavel.py`).
- "Dimensionar vigas" → `DimensionarTodasCmd`: seleção ou **modelo inteiro**; janelas unificadas com abas L | T
  (`UI/Unificada/`: VmTodas, JanelaEntradasTodas, JanelaDimensionamentoTodas, painéis gerados como cópia das janelas
  existentes); "Dimensionar tudo"; Aplicar grava L e T numa TransactionGroup só.
- Integração alterada: `LeitorVigas.Ler(…, modeloInteiro = false)` (hash atualizado na trava com o motivo), `LeitorVigasT`,
  `VmConfigT` (tetos compartilhados), `App.cs`. Roteador removido. Motores da L inalterados. 200 pytest + 300 xUnit.

## 2026-11-27 (etapa T7a/T7b — VP-T no Revit)
- Decisões do usuário (docs/06): opção C (L congelada, pilha nova para a T), **um botão só** via roteador, T de borda →
  projetista informa a laje do outro lado, log CSV separado ("… - Cassol dimensionamento VPT.csv").
- Conferido no modelo pela ponte MCP: lajes apoiam 20 cm sobre a mesa; sonda dos pisos na borda da mesa ((bw+40)/2 + 5).
- Core: `Vigas/VPT/Leitura/*` (agrupamento por marca com cenário = par de lajes, entradas, pior caso, linha da tabela),
  `Vigas/VPT/Escrita/PlanoGravacaoT.cs` (tipo `T{h}-{bw}x{hinf}cm-{marca}`, taxas arredondadas como na L);
  `config/padroes_vpt.json` (cob 3, b.capa 40, hc 0, engaste 0, perdas…). 8 testes novos.
- Revit: `config/mapeamento_parametros_vpt.json`; `Revit/VPT/*` (leitor, gravador com TransactionGroup própria, janelas de
  entradas e de dimensionamento da T com desenho da seção T e das duas lajes); `DimensionarVigasRoteadorCmd` (só L → comando
  da L inalterado; só T → T; ambas → pergunta). `App.cs`: botão aponta para o roteador. `.csproj`: copia os JSON da T.
- Trava `tests/test_vpl_intocavel.py` ampliada para 41 arquivos (leitura, janelas, gravação e mapeamento da L).
- 200 pytest + 300 xUnit. Falta T7c (instalar com o Revit fechado e testar).

## 2026-11-27 (etapa T6 — porte C# da VP-T)
- `Core/Vigas/VPT/`: `TabelasVPT`, `EntradaVPT` (records, JSON snake_case), `ResultadoVPT` (propriedades + `Celulas`
  completas sob demanda), `MotorVPT` (porte linha a linha; regra de subtração do Excel; cache dos diagramas;
  divisão por zero lança exceção como no Python), `OtimizadorVPT` (+ `ConfigOtimizadorT`, `SecaoT`, `LayoutVPT`;
  catálogo T lido do JSON bruto do `CatalogoSecoes` — arquivo travado não foi alterado; cálculo paralelo, escolha
  sequencial). Nenhum arquivo da VP-L alterado (trava de hashes ok).
- Testes `MotorVPTTests` (golden do motor Python: erro 0; golden do Excel: 7e-14) e `OtimizadorVPTTests` (20/20, regras
  de camada, ordem das seções, montagem). Tempo: 0,02–0,7 s por viga que passa; pior caso 1,2–1,8 s.
- **292 xUnit** + 174 pytest.

## 2026-11-27 (etapa T5 — otimizador Python VP-T)
- `engine/vpt_otimizador.py` (independente de vpl_otimizador.py): candidatas do catálogo T de mesmo bw por (h, área,
  hinf); layouts/paridade/pontuação iguais à L; faixa RT2 em C228 × H223 ± 10; cabo sup. 2Ø9,5 com protensão, barra
  sup. 2Ø12,5, cordoalha só Ø12,7; tetos 200/160/40; motivos de reprovação quando nada passa.
- `engine/vpt_engine.py`: cache (lru_cache) dos diagramas — função pura, goldens idênticos; 0,6 → 0,08 ms/cálculo.
- Golden `tests/golden/otimizador_vpt_casos.json` (20 casos) + `tests/test_vpt_otimizador.py` (regras de camada,
  ordem das seções, montagem, faixa, paridade dos casos rápidos). Nova pendência T22 (bw 25 leve × faixa RT2).
- T3 registrada (dúvidas já respondidas); T4 adiada para o PC da empresa (calcvigas-main). **174 pytest** + 182 xUnit.

## 2026-11-27 (etapa T2 — motor Python VP-T)
- `engine/vpt_engine.py`: réplica célula a célula da planilha VP-T (materiais, geometria T + seção composta, cargas
  das duas lajes, diagramas de 101 pontos com engaste, protensão com perdas calculadas, montagem, ELS, ELU por zonas,
  cisalhamento, taxas, custo). Arquivo independente — não importa nada da VP-L.
- Exemplo da planilha: 253/253 células (4e-16). `tests/validar_excel_vpt.py`: 40 casos no Excel 16 → 10 040 valores,
  0 diferenças, erro máx. 7e-14. Goldens `tests/golden/vpt_casos.json` e `vpt_motor_completo.json`.
- Regra de aritmética do Excel medida (a − b = 0 até 7 ULPs) e reproduzida só no teste de sinal do diagrama;
  DT118/H47 (informativos) comparados com tolerância de 1 ponto.
- **Trava da VP-L:** `tests/test_vpl_intocavel.py` confere o hash (CRLF→LF) de 15 arquivos que definem o resultado da L
  (motor/otimizador Python, catálogo, goldens L, config, Core/Vigas/VPL/*.cs, CatalogoSecoes.cs). Mudar qualquer um
  exige aprovação explícita do usuário. Consequência: dados da T (mapeamento Revit, limites etc.) vão em arquivos próprios.
- `tests/test_vpt.py` (84 testes). Total: **154 pytest** + 182 xUnit (VP-L inalterada).

## 2026-11-27 (T7b, T9 e 1º uso da ponte MCP própria)
- T7b: cabo superior da T = 2Ø9,5 obrigatório com protensão (RT6, como na L).
- T9: família `CASSOL-PREO-Viga-T` lida no Revit pela ponte `cassol-revit` (primeiro uso real, ok): 45 tipos
  `T{h}-{bw}x{hinf}cm`; parâmetros SEÇÃO-Altura, ALMA-Largura, MESA SUPERIOR-Altura/Largura, ABA SUPERIOR-Altura,
  EXTENSÃO DA ALMA-Altura, SOLIDARIZAÇÃO-Altura/Largura, TAXA-CA/CP (docs/08 §Família T). Mapeamento da L intocado.
- Todas as dúvidas T1–T21 fechadas. Próxima etapa: T2.

## 2026-11-27 (respostas VP-T + ponte MCP própria para o Revit)
- Respostas do usuário T1–T21 (docs/08) → regras **RT1–RT10** da VP-T em docs/03 (só T; VP-L intocada).
  Em aberto: T7b (cabo superior 0 × 2Ø9,5) e T9 (família T no Revit).
- **Regra: nunca usar o Fluxor** (desinstalado pelo usuário) nem portas de plugins de terceiros.
- `ferramentas/revit-mcp/`: ponte MCP própria — add-in `Cassol.RevitMcp` (TCP só em 127.0.0.1 + token, ExternalEvent),
  servidor MCP `servidor_mcp.py` (SDK `mcp` 2.x), `.mcp.json` (servidor `cassol-revit`), `instalar.ps1`.
  10 ferramentas: 8 de leitura/seleção + `definir_parametro` e `trocar_tipo` com confirmação Sim/Não no Revit
  (Transaction desfazível). Projeto separado de `src/` — não afeta o dimensionamento. Instalado no PC de casa.

## 2026-11-26 (etapa T1 — mapeamento da planilha VP-T)
- **Regra do usuário: a VP-L é intocável** — nenhuma linha que mude resultado da viga L (CLAUDE.md, decisões).
- `docs/02-planilha-VPT.md`: entradas (células PREENCHER), tabelas, geometria da T (alma, mísula, mesa, degrau,
  pescoço, moldado no local, capa), cadeia de cálculo em 12 blocos, 15 verificações com o equivalente VP-L,
  saídas (C344 TAXA-CA, C346 TAXA-CP), fórmulas mortas, diff com a VP-L, fórmulas suspeitas.
- `tests/mapear_planilha.py`: grafo de dependências (fórmulas + nomes definidos) → entradas, fórmulas vivas/mortas,
  nomes #REF!. VP-T: 2551 fórmulas, 2092 vivas, 459 mortas; bloco de cargas pontuais morto (T14 respondida).
- Achados: H47 = largura colaborante máx. da NBR (informativo); faixa R2 da T = C228 × H223 (a confirmar);
  **PP LP26,5 = 370 na VP-T × 340 na VP-L** (T18). Novas dúvidas T18–T21 em docs/08 e docs/05.
- Nenhum código de motor alterado; 55 pytest + 182 xUnit inalterados.

## 2026-11-26 (etapa T0 — validação pelo Excel)
- `tests/recalcular.py`: recalculador plugável — Excel via COM (pywin32, instância separada com DispatchEx,
  invisível, sempre fecha) ou LibreOffice (soffice); `auto` = Excel se houver, senão LibreOffice.
- `tests/validar_excel.py`: argparse, `--recalculador auto|excel|libreoffice`; compara também a planilha
  recalculada com o golden atual; **só regrava o golden com `--gravar-golden`** (antes regravava sempre).
- Resultado VP-L no Excel 16 (PC de casa): motor × Excel 0 diferenças, erro máx. **3,8e-15**; Excel × golden
  (LibreOffice, PC da empresa) 0 diferenças, erro máx. **5,0e-15** (40 casos × 18 grandezas). Golden inalterado.
- requirements.txt: `pywin32` (só Windows). 55 pytest + 182 xUnit OK.

## 2026-11-26 (PC de casa — ambiente e plano da VP-T)
- Ambiente montado no PC de casa: `.venv` (Python 3.14), .NET SDK 10 (compila net8.0); 55 pytest + 182 xUnit OK;
  add-in instalado no Revit 2025 via `build.ps1`. LibreOffice ausente, Excel 16 presente.
- `git init` (branch main) para sincronizar empresa ↔ casa. README com setup de ambiente novo.
- Decisão: etapa 8 (memorial) adiada; próximos motores T → I → R → lajes. Plano da VP-T, dúvidas T1–T10 e
  arquivos necessários em `docs/08-plano-VPT.md`. Aguardando a planilha VP-T em `referencias/`.
- Planilha VP-T recebida (`referencias/VIGA 00 - VPT 00X00.xlsx`: 1 aba, 2551 fórmulas, 110 nomes). Leitura
  inicial em docs/08: T pré-moldada com mesa em cima, lajes LP dos dois lados apoiadas na mesa (vãos e cargas
  próprios), seção composta com capa colaborante, engaste opcional nas pontas, diagramas em 100 pontos.
  T1–T3 respondidas pela planilha (a confirmar); novas dúvidas T11–T17.
- PROMPTS.md: quadro "Onde estamos", "Mudança de rota", Fase 1b VP-T com prompts detalhados T0–T7
  (T0 = validação pelo Excel via COM), roteiro das fases I/R/U/lajes; etapa 8 marcada como adiada.

## 2026-11-26 (etapa 7 — gravação no modelo)
- Decisões do usuário: tipo novo "L{h}-{bw}x{hinf}cm-{marca}" (ex.: L75-40x50cm-V05) com a mesma Marca
  de tipo; tipo antigo fica no modelo; todas as peças da marca são trocadas, inclusive as incompatíveis
  (P22), com aviso e ids no log.
- Core/Vigas/Escrita/PlanoGravacao: arredondamento CA múltiplo de 5 / CP inteiro (meio para cima), nome
  do tipo, ASSENTO-Altura = h − hinf (hinf da planilha, C51: LP26,5 conta 27 → L84 com assento 34),
  ASSENTO-Largura = bw − bf, peças incompatíveis, log CSV. 182 testes.
- Revit/Escrita/GravadorResultados: TransactionGroup "Cassol - Dimensionamento de vigas" (Ctrl+Z desfaz
  tudo; qualquer erro desfaz tudo), uma Transaction por marca; reaproveita o tipo se já existe, senão
  duplica o atual; grava SEÇÃO-Altura/Largura, ASSENTO-Altura/Largura, Marca de tipo, TAXA-CA/CP;
  avisa peças do mesmo tipo fora da seleção/vista; avisos do Revit vão para o log.
  Log "<modelo> - Cassol dimensionamento.csv" ao lado do .rvt (antes/depois, acumulativo).
- Janela: botão "Aplicar (n)" com confirmação detalhada; só linhas PASSA marcadas; linhas gravadas
  ficam "✓ gravado no modelo" e saem do dimensionamento até reabrir o comando.

## 2026-11-26 (etapa 6, conferência da V05 L75 contra planilha à mão)
- planilha_mao/VIGA 05 - VPL 40X75.xlsx: com as MESMAS entradas o motor reproduz a planilha (Msd 96,08,
  MRU 189,66 tf·m, TX CA 221,6, TX CP 28,2, C143 −32,3). A diferença para a sugestão do plugin
  (TX CA 120,4, MRU 113,64 → MRU/Msd 1,18) era só das barras digitadas na planilha (2Ø25 ys 8 +
  4Ø25 ys 13 + 4Ø20 ys 0, contra 2Ø25 ys 5 sugeridos).
- Janela de dimensionamento: barras por camada ("2Ø25 / — / —", ys 5/12/18), colunas Msd e MRU em tf·m
  além da razão, e no detalhe a solução célula a célula da aba VP-L (D96:E98, D101, C148:E150, D153)
  para conferência manual. 169 testes.

## 2026-11-26 (etapa 6, retorno do primeiro uso no Revit)
- Taxas máximas por tipologia também na janela de entradas (mesma configuração da janela de
  dimensionamento; editar numa reflete na outra).
- "NÃO PASSA" agora explica: motivos de reprovação da tentativa exibida (verificações da planilha com a
  célula, taxas acima do teto, MRU/Msd, faixa C143) e, quando a tentativa exibida é sem protensão, a
  melhor tentativa COM protensão e por que ela também reprova (`OtimizadorVPL.MotivosReprovacao`,
  `ResultadoOtimizacao.MelhorComProtensao` — só relatório, a escolha não muda; golden 20/20).
- Painel de detalhe mostra as entradas usadas no cálculo de cada cenário. 169 testes.

## 2026-11-26 (etapa 6, tetos de taxa por tipologia)
- Pedido do usuário: taxas máximas (passiva, passiva sem protensão, protendida) definidas à mão por
  tipologia de viga (L, T, I, R) em vez de fixas.
- Core: `LimitesTaxas`/`LimitesTaxa` — padrão em config/padroes_projeto.json (`limites_taxas`, 200/160/40
  para todas), sobrescrito pelo arquivo do usuário %AppData%\Cassol\Dimensionamento\limites_taxas.json
  (sobrevive à reinstalação). Tipologia sem entrada → padrão do otimizador. 168 testes.
- Janela de dimensionamento: tabela de tetos por tipologia no painel de configuração, com "Salvar como
  padrão" e "Restaurar padrão da obra"; a VP-L usa a linha L (T/I/R ficam guardadas para as próximas
  tipologias). Mudar a configuração avisa que é preciso recalcular.

## 2026-11-26 (etapa 6)
- Core (sem WPF): EditorEntradas/EntradasMarca (valores iniciais do modelo + padrões da obra,
  sobrescrita por marca, validação, aplicação em todos os cenários de laje; laje manual sem modelo
  quando a marca não tem laje LP; vão a informar quando falta PEÇA-Comprimento) e ResumoResultado
  (linha da tabela: status PASSA/NÃO PASSA/ERRO, destaque vermelho/laranja, seção, cordoalhas,
  barras, C143×H140, taxas, MRU/Msd, custo, avisos — informativos não pintam a linha). 164 testes.
- Revit/UI (WPF, MVVM sem framework): JanelaEntradas (padrões da obra, lista de marcas, desenho da
  seção L cotada e da elevação com lajes, cargas pontuais e parede; lajes e cargas editáveis) e
  JanelaDimensionamento (contadores, filtros por status/laje, painel do ConfigOtimizador, otimizador
  em background com progresso e cancelamento, vão/parede editáveis na linha, detalhe dos cenários).
  "Aplicar" e "Exportar memorial" ficam desabilitados até as etapas 7 e 8.
- Comando "Dimensionar vigas" agora lê o modelo e abre as duas janelas (não grava nada ainda).

## 2026-11-26 (etapa 5, ajustes após a obra real)
- Diagnóstico na obra real: V05/V06/V07 lidas (40 vigas VP-L, 206 de outras famílias ignoradas).
- V05 conferida contra a planilha preenchida à mão (planilha_mao/): motor idêntico (Msd, C143, H140,
  MRU, taxas 124,2/17,8, custo 763,0). Otimizador propõe L75/50x40 para a LA02 (custo 619).
- P21: moda do vão por faixas de 10 cm (V07 passava de 307,4 para 953,1 cm).
- P22: laje mais alta que o assento → cenário incompatível, fora do pior caso, com aviso. 157 testes.

## 2026-11-26 (etapa 5)
- Etapa 4 fechada com o CSV de obra real (V05/V06/V07 L90): mapeamento sem RASCUNHO; P10 decidida.
- Core/Vigas/Leitura (sem Revit): VigaLida/LajeLida, PadroesProjeto (config/padroes_projeto.json),
  AgrupadorVigas (marca → moda do vão com empate no maior, histograma a 0,1 cm, bf = bw − assento,
  capa do piso, acd = LAJE-Sobrecarga − rev 200, cenários de laje P18, lado LP P20, aviso P19,
  marca vazia/"0", tipos diferentes na marca) e DimensionadorGrupo (pior caso entre cenários +
  conferência cruzada). 154 testes.
- Revit: Leitura/LeitorVigas (seleção → vista ativa; só VP-L) e botão "Diagnóstico leitura"
  (TaskDialog por marca + .txt em %TEMP%); padroes_projeto.json copiado junto da DLL.

## 2026-11-26 (etapa 4, parte 2)
- Rodado no rvt-exemplo: todos os parâmetros do mapeamento encontrados; detecção de pisos correta
  (V01 em x=0 → LA01 à direita; V01 em x=73,5 ft → LA00 à esquerda; 5/5 amostras).
- Correções: leitura procura primeiro no nível esperado (Modelo/Nome do tipo existem vazios na
  instância); LAJE-Sobrecarga (força/área) convertida para kgf/m²; Ø dos cabos em mm; vigas não VP-L
  sem avisos de parâmetros da L.
- config/mapeamento_parametros.json rev. 4 (storage/unidades conferidos); config/padroes_projeto.json
  criado; docs/02 com a coluna "Origem no Revit" conferida.

## 2026-11-26 (etapa 4, parte 1)
- Comando "Conferir parâmetros" (aba Cassol > Vigas), só leitura: confere cada parâmetro de
  mapeamento_parametros.json nas vigas Cassol (seleção → vista ativa → modelo) e nos pisos apoiados
  (existe? instância/tipo? storage, spec, somente leitura, compartilhado, valor texto/interno/convertido),
  lista parâmetros não mapeados com LAJE/PEÇA/VÃO/TAXA/SEÇÃO/ASSENTO no nome, detecta os pisos por
  geometria (lógica do Dynamo do app anterior, sobre Pisos) e lê capa/estrutura das camadas do piso.
  Gera %TEMP%\Cassol_ConferirParametros_<data>_vigas.csv e _parametros.csv (';', UTF-8 BOM).
- Core: MapeamentoParametros (leitura do JSON) e Votacao (maioria; empate = AMBÍGUO); 142 testes.

## 2026-11-26 (etapa 3)
- OtimizadorVPL + ConfigOtimizador + CatalogoSecoes em C# (catálogo = engine/catalogo_secoes.json embutido).
  Mesma ordem de geração (18 750 layouts) e mesma pontuação lexicográfica do Python; o cálculo de cada seção
  roda em paralelo e a escolha é sequencial (empates = primeiro gerado) → paralelo = sequencial.
- Golden do otimizador: +1 caso que não passa nem nas L estendidas (20 casos). Paridade C# 20/20
  (passou, modo, seção/tipo, seções testadas, mensagem, avisos, layout, solução, C143/H140/taxas).
- Desempenho: ResultadoVPL leve (vetor + dicionários sob demanda), MotorVPL sem alocações, layouts em
  cache → pior caso 0,47 s (era 2,3 s). 137 testes xUnit.

## 2026-11-26 (etapa 2)
- MotorVPL em C# (Core/Vigas/VPL: TabelasVPL, EntradaVPL, ResultadoVPL, MotorVPL), tradução fiel
  com a célula de origem em cada variável; divisão por zero lança exceção como no Python.
- Golden novo tests/golden/vpl_motor_completo.json (59 casos × 62 grandezas + checks/domínio/custo).
- 105 testes xUnit: 40/40 casos do Excel e 59/59 do Python; erro máx. 5e-15 (Excel) e 1e-15 (Python).

## 2026-11-26 (etapa 1)
- Solução C# em src/: Core (net8.0), Core.Tests (xUnit, 2 testes), Revit (net8.0-windows, WPF,
  Nice3point RevitAPI 2025.4.60 só para compilar). Aba "Cassol" > painel "Vigas" > "Dimensionar vigas" (TaskDialog "Olá").
- build.ps1: build + testes + instalação em %AppData%\Autodesk\Revit\Addins\2025. Build sem avisos.

## 2026-11-26 (tarde)
- Análise do app anterior (CassolPreCalc + fonte calcvigas-main) em docs/07; mapeamento de
  parâmetros conferido no rvt-exemplo (config/mapeamento_parametros.json).
- **Opção B**: cálculo continua em engine/vpl_engine.py; regras do otimizador passam a ser as do app
  existente (seções da menor para a maior, faixa H140 ± 10, camadas compartilhadas, barras pares
  ys 5/12/18, Ø por camada, cordoalha Ø12,7, 2 Ø10 sup., MRU/Msd ≥ 1,10, tetos 200/160/40,
  escolha lexicográfica). Paridade com o otimizador do app: 18/18 (tests/comparar_otimizador_app.py).
- Capa do modelo define a altura das seções do catálogo (h = hinf + laje + capa); empate na moda
  do comprimento → o maior. Golden do otimizador regenerado (19 casos).
- P13/P16/P17: catálogo L só até L85; acima, L estendida de 5 em 5 cm até 120 cm, só VP-L; 55 testes.
- Etapa 0: git (main), .venv (Python 3.14), .NET 8 SDK 8.0.428 instalado. PROMPTS: etapas 0, 3–7 ajustadas.

## 2026-11-26
- Revit alvo definido: **2025** (.NET 8) — PROMPTS/CLAUDE/arquitetura atualizados.
- Tetos de taxa: passiva ≤ 200 kg/m³, protendida ≤ 60 kg/m³.
- Catálogo conferido com o PDF da prancha S01-B: +3 seções T (T55/25x30, T50/25x30, T45/25x30);
  geometria das T conferida pela área. Seções "adequáveis" desativadas (`usar: false`).
- Otimizador: só formas do catálogo; seção modelada fora do catálogo → vai para o catálogo;
  barras passivas só nas camadas 1 (y=8) e 2 (y=13), conforme a planilha; diagnóstico quando
  nenhuma seção passa.
- Golden do otimizador regenerado; 46 testes.

## 2026-11-19
- Motor VP-L replicado e validado contra o Excel (40 casos, erro máx. 5e-15).
- Otimizador inicial, catálogo do DWG, documentação e roteiro de prompts.
