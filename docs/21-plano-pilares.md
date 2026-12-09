# Plano — Fase 3: pilares (iniciada 2026-12-09)

## Fluxo manual de hoje (usuário, 2026-12-09)
1. Corte no modelo → pórtico replicado no **Ftool**: bases dos pilares **engastadas**, pontas das vigas **rotuladas**.
2. Vento: **70 % no primeiro pilar e 40 % no último** (barlavento / sotavento).
3. Momentos de **base e topo** de cada pilar extraídos do Ftool.
4. Planilha `referencias/PILARES - LEVANTAMENTO DE ESFORÇOS REV.09.xlsx`: uma aba por pilar (P1…P25) com seção, altura, cobertura
   (tipo + área), lajes por pavimento (nº da laje + área), vigas (comprimento, repetição, reação), arrimos, escada, fechamento
   lateral → **Fz máx = total × 1,1** e **Fz mín = permanente + sucção (−(área cob. + alpendre) × 0,08)**; momento topo/base
   e altura do tramo digitados (vindos do Ftool). Aba RESUMO junta tudo.
5. **P-Calc 1.4** com Fz máx / Fz mín + momentos → taxa de armadura **ρ** (As/Ac).
6. ρ volta na coluna PCALC do RESUMO → **TAXA = MROUND(ρ·100·80 + 20; 10)** kg/m³ (≈ 80 kg/m³ por 1 % de aço + 20 de
   estribos, arredondado de 10 em 10) → parâmetro da família do pilar.

## O que é o P-Calc 1.4 (análise do executável, 2026-12-09)
- `referencias/PCalc-1.4.exe` = programa **Java** (jar embrulhado em .exe; `Main-Class: pcalc.Main`). Autor: **Sander David
  Cardoso** (sander@pcalc.com.br); tela "Sobre": *versão educacional, livre para compartilhar, sem responsabilidade do autor*.
- Escopo: **flexão composta oblíqua com não linearidade física e geométrica, NBR 6118** — seções retangular, retangular vazada,
  circular e circular vazada; seção discretizada (`DiscretizaSecao`), diagrama momento-curvatura (`CalculaMomCurv`), curvas
  Nrd × Mrd (`CurvaMr`), **αb** (0,60 + 0,40·Mb/Ma; 0,80 + 0,20·Mc/Ma para pilar em balanço), **λ1** (dispensa da 2ª ordem),
  **5 métodos de 2ª ordem** (`calculaMomento2OrdP1…P5` — curvatura aproximada, rigidez κ aproximada, pilar-padrão com
  M-N-1/r, … — a confirmar), momento mínimo de 1ª ordem, ELS, e **escolha da armadura pelo menor custo** (custo do aço e da
  armação, Ø das barras, espaçamento mín./máx., As,mín/As,máx).
- Java bytecode descompila praticamente no código-fonte original → dá para **reproduzir o cálculo célula a célula**, como foi
  feito com as planilhas (Python = oráculo → comparação com o P-Calc em N casos → porte C#).

## O que os arquivos de referência responderam (2026-12-09)
**Família de pilares Cassol**: o comprimento total da peça = altura livre + **1,20 m de engastamento** (padrão de cada tamanho da
família). Ex.: térreo → cobertura 6 m ⇒ peça de 7,20 m. O pórtico/P-Calc usam a **altura livre** (tramo), não o comprimento da peça.

**`referencias/PÓRTICO 0X.ftl`** (Ftool, texto): 3 pilares de **15,18 m** nos eixos 0 / 24,46 / 48,92 m, bases engastadas;
vigas entre os topos **rotuladas nas duas pontas**; materiais C40/C50; seções retangulares R-bxh; cargas nodais nos topos
(PP, VIGA 1/2/3, TERÇA, ponte rolante) e **vento distribuído ao longo do pilar**: "VENTO 70% LMAX=9m" = 4,94424 kN/m no 1º,
"VENTO 40% LMÁX=9m" = 2,82528 kN/m no último ⇒ 7,0632 kN/m × coeficiente = **80 kgf/m² × 9 m de faixa** × 0,7 / 0,4.
O formato .ftl é texto simples → o plugin pode **exportar o pórtico para o Ftool** (conferência) além de calcular sozinho.

**`referencias/P1`** (projeto salvo do P-Calc = objeto Java serializado; lido com as próprias classes do P-Calc via `jjs`):
- Configuração: fck 50 MPa, CA-50 (fyk 500, Es 210 GPa), γf 1,4, **γf3 1,1**, γc 1,4, γs 1,15, CAA I? (`cAA`=1), cobrimento 2,5 cm,
  Ø estribo 5 mm, espaçamento mín. 3 cm, ρ entre 0,4 % e 4 %, seção discretizada em 400, fluência (`considerarFluencia`=2), momento
  mínimo e limite de Mb ligados, **2ª ordem = "Pilar-Padrão com curvatura aproximada"** (método 1 de 5),
  **vinculação = "Pilar Biapoiado"** (opções: Única Seção / Biapoiado / Em Balanço), L = 1 518 cm (= altura do tramo).
- Seção 60×60, armação **digitada** 16 Ø25 (5×5 no contorno, As 78,54 cm²) → **verificação**: FS mínimo 1,29 (comb. 1).
- Esforços (2 combinações, tf e tf·m): **N = −155,08 (Fz máx) e −127,43 (Fz mín)**, cada uma com Mx topo 0,01 / Mx base 37,47
  (do Ftool) e **My base 3,74 = 10 % de Mx** na outra direção.
- Planilha REV.09, RESUMO P1: PCALC = 0,0262 = 78,54 / 3 000 ⇒ ρ = As/Ac da armação que passou (seção 50×60 na planilha).

**Descompilação** (2026-12-09, autorizada pelo usuário): CFR 0.152 → 52 classes, ~16 mil linhas, legíveis. Fica **só local** em
`ferramentas/pcalc-local/` (no `.gitignore`; regenerar: extrair o jar do .exe + `java -jar cfr-0.152.jar pcalc.jar --outputdir fonte
--jarfilter '^(pcalc|configDefault|dados)\..*'`). Leitor de projetos `.pcl`: `ferramentas/pcalc/ler_pcl.js` / `ler_esf.js` (jjs; ver `ferramentas/pcalc/README.md`).

**Interface** (pedido do usuário): janela no Revit **praticamente idêntica ao P-Calc** — mesmas telas (seção, materiais,
esforços, armação, 2ª ordem, configurações, resultados), **mesmos gráficos** (seção com barras, Nrd×Mrd, curvas Mr, momento-
curvatura, EI secante, diagrama de esforços) e mesmo design, em WPF.

## Respostas do usuário (2026-12-09) → regras RP
| # | Resposta | Regra |
|---|---|---|
| PQ1/PQ2 | pelo `P1`: fck 50, CA-50, γf 1,4, γf3 1,1, cobrimento 2,5, Pilar Biapoiado, Pilar-Padrão c/ curvatura aproximada; 2 combinações (Fz máx, Fz mín) | **RP1** configuração padrão do P-Calc = a do `P1` (editável na janela, como no P-Calc) |
| PQ13 | My = 10 % de Mx é regra fixa | **RP2** My (topo e base) = 0,10 × Mx em cada combinação |
| PQ3/PQ12 | vento = 80 kgf/m² × faixa (LMAX = maior distância entre pórticos) × 0,7 no 1º pilar e 0,4 no último; testar os **dois sentidos**, vale o pior | **RP3** vento nos 2 sentidos (70/40 e 40/70), envoltória por pilar |
| PQ4 | pórtico plano do corte, bases engastadas, vigas rotuladas | **RP4** solver próprio de pórtico plano; altura = altura livre (o 1,20 m de engastamento da família não entra) |
| PQ5 | usar as reações do plugin **se** chegarem a números parecidos com a planilha; senão seguir a planilha | **RP5** PI3 replica a REV.09; PI4b compara "cargas do plugin" × planilha em obras reais → decide a fonte (registrar o resultado) |
| PQ6 | excentricidade só das **vigas no eixo do corte** | **RP6** momento de excentricidade (carga × distância do apoio ao eixo do pilar) só para vigas do plano do pórtico |
| PQ7 | todos os pilares `CASSOL-PREO*` têm o parâmetro **`TAXA-CA`** | **RP7** grava TAXA-CA = MROUND(ρ·100·80 + 20; 10) kg/m³ |
| PQ8 | calcula a taxa **e troca a seção** do pilar | **RP8** catálogo de seções (planilha BASES: 30x30 … 80x80, H 50x100 …); não passa (ρ > 4 % ou FS < 1) → próxima seção; tipo novo como nas vigas (com aprovação) |
| PQ9 | itens adicionais (condutor, SPDA, canecos, emendas, fundação) **depois** | fora desta fase |
| PQ10 | .exe, `P1`, `.ftl` e REV.09 podem ir para o git (públicos); excluir no fim do desenvolvimento | código descompilado continua só local |
| PQ11 | o plugin **busca o arranjo sozinho** e mantém a edição manual | **RP9** dimensionamento automático (menor custo, como o `Dimensiona` do P-Calc) + edição de barras na janela |
| UI | janela **praticamente idêntica ao P-Calc** (mesmas telas, gráficos e design) | **RP10** WPF espelhando os JFrame do P-Calc |

## Plano de ataque (fases PI)
Mesmo processo das vigas: **código de referência → oráculo → golden → porte C# → Revit**. Aqui o oráculo do dimensionamento é o
**próprio P-Calc** (rodado em Java 8, sem interface, pelas classes do jar), e o da planilha é o Excel.

| Fase | Entrega | Como valida |
|---|---|---|
| **PI1** — mapa do P-Calc | `docs/02-pcalc.md`: entradas, unidades (tf, cm, tf/cm²), fluxo `Dimensiona` → `DiscretizaSecao` → `CurvaMr` → `CalculaEsforcos` (αb, λ1, 2ª ordem método 1–5, momento mínimo) → `CalculaFs` → `ELS`; escolha das barras (limites, espaçamentos, custo); o que cada tela/gráfico mostra (JFrame*, Grafico*) | leitura do código descompilado; nada de fórmula "corrigida" |
| **PI2a** — oráculo P-Calc | script `jjs` que monta um `Dados` (seção, config, esforços, barras), chama o cálculo do P-Calc sem abrir janela e grava JSON → **golden** `tests/golden/pcalc_casos.json` (~40 casos: seções 30x30…80x80, N/M variados, os 2 modos — verificar arranjo e dimensionar) | o `P1` tem que dar FS 1,29 / momentos iguais aos salvos |
| **PI2b** — motor Python | `engine/pcalc_engine.py` (porte fiel do P-Calc: discretização, Nrd×Mrd, 2ª ordem, FS, dimensionamento) | golden PI2a, tolerância 1e-9 (ρ, FS, arranjo idênticos) |
| **PI3** — planilha REV.09 | `engine/pilar_levantamento.py` (aba do pilar + RESUMO: Fz máx = total×1,1, Fz mín = perm. + sucção, TAXA) + `docs/02-planilha-pilares.md` | Excel 16, 40 casos, 0 diferenças |
| **PI4a** — pórtico | `engine/portico.py`: pórtico plano por rigidez (bases engastadas, vigas rotuladas, cargas nodais/excentricidade RP6, vento RP3 nos 2 sentidos) → por pilar: Fz, M topo, M base, altura | `PÓRTICO 0X.ftl` reproduzido (momentos iguais ao Ftool) + 2 pórticos reais do usuário |
| **PI4b** — fonte das cargas (RP5) | comparação "reações do plugin" × REV.09 em 2–3 obras → decisão registrada | relatório em docs/21 |
| **PI5** — porte C# | `Core/Pilares/` (MotorPCalc, Levantamento, Portico, OtimizadorPilar com troca de seção RP8) + testes xUnit | goldens PI2–PI4, 1e-9 |
| **PI6a** — leitura Revit | pilares `CASSOL-PREO*` cortados por uma **vista de corte** escolhida (ou eixo): seção, altura livre (comprimento − 1,20), vigas do plano, cotas; exportar `.ftl` para conferência no Ftool | diagnóstico no modelo real |
| **PI6b** — janela P-Calc no Revit | WPF espelhando o P-Calc (RP10): seção + barras, materiais, esforços, 2ª ordem, configurações, resultados e gráficos (Nrd×Mrd, Mr, momento-curvatura, EI sec, esforços); arranjo automático editável (RP9) | teste do usuário lado a lado com o P-Calc |
| **PI6c** — gravação + memorial | TAXA-CA (RP7), troca de seção (RP8, com aprovação), log CSV; memorial = REV.09 preenchida (aba do pilar + RESUMO/PCALC) | teste no Revit |

Ordem: **PI1 → PI2a → PI2b → PI3 → PI4a → PI4b → PI5 → PI6a → PI6b → PI6c**.

## ▶ Onde paramos (2026-12-09, fim do dia — retomar pela PI6a; confirmar PQ17)
- Feito: análise da planilha REV.09, do `.ftl` e do P-Calc; descompilação local (`ferramentas/pcalc-local/`, regenerar pelo
  `ferramentas/pcalc/README.md` — **no outro PC precisa refazer**: Java 8 + CFR); leitura do `P1` (`ferramentas/pcalc/ler_*.js`);
  respostas PQ1–PQ13 → RP1–RP10.
- **PI1 ✅ (2026-12-09)** — mapa do P-Calc em `docs/02-pcalc.md` (unidades, entradas, cadeia de cálculo, métodos de 2ª ordem 1–5,
  momento mínimo, FS, dimensionamento automático, telas e gráficos; observações PC1–PC7 ficam como no P-Calc).
  PC7 a confirmar na PI3: o `P1` usa vínculo **biapoiado** com l = 1518 cm (não balanço).
- **PI2a ✅ (2026-12-09)** — oráculo `ferramentas/pcalc/oraculo.js` (cálculo do próprio P-Calc via jjs, sem janela) +
  `tests/gerar_golden_pcalc.py` → `tests/golden/pcalc_casos.json`: **56 casos** (49 verificações: P1 do arquivo e do zero,
  10 seções do catálogo 30x30…80x80/50x100, métodos 1–5 × "sempre"/"λ ≥ λ1", sem 2ª ordem, balanço, fluência 1/2/3,
  fck 30…70 MPa, curvatura simples/dupla, momento mínimo, oblíqua, tração, não resiste ao Nd, FS < 1, única seção,
  barras por coordenadas; 7 dimensionamentos automáticos). P1 reproduzido exatamente (FS 1,29); determinístico;
  `tests/test_pcalc_golden.py` (3 testes). Regenerar precisa do jar local (`ferramentas/pcalc/README.md`).
- **PI2b ✅ (2026-12-09)** — `engine/pcalc_engine.py`: réplica Python do P-Calc (só seção retangular), classe por classe e na
  mesma ordem de operações (DiscretizaSecao, CurvaMr com o estado do solver, CurvaMrRotEixos/ELS, CalculaMomCurv, CalculaEsforcos
  métodos 1–5, CalculaFs, CalculaFsMomentoMin, Dimensiona), com divisão por zero no estilo Java. **49/49 verificações** idênticas
  ao golden (erro relativo máx. 1,6e-15) e os **7 dimensionamentos automáticos** iguais (barras, Ø, observação, escolha de menor
  custo). `tests/test_pcalc.py` (106 testes; os 4 dimensionamentos pesados só com `PCALC_LENTO=1`). Desempenho Python: ~1 s por
  verificação (20 s no método 5), 4 s–3 min por dimensionamento — o C# (PI5) é que vai para o plugin.
  Guarda nova (PC4): o laço sem saída do As,mín levanta erro em vez de travar.
- **PC7 ✅ (usuário, 2026-12-09)**: o plugin manda o pilar ao P-Calc como **biapoiado**, l = altura do tramo — como o fluxo manual.
- **PI3 ✅ (2026-12-09)** — `engine/pilar_levantamento.py` (+ catálogo `engine/pilar_bases.json`): aba do pilar, DADOS DA OBRA,
  terças W da BASES e TAXA do RESUMO. **40 casos no Excel 16, 2 152 valores, 0 diferenças** (`tests/validar_excel_pilares.py`;
  golden `tests/golden/pilar_levantamento_casos.json`; `tests/test_pilar_levantamento.py`, 47 testes). Mapa e observações
  SP1–SP6 em `docs/02-planilha-pilares.md`.
- **PI4a ✅ (2026-12-09)** — `engine/portico.py`: (1) solver de pórtico plano (método dos deslocamentos, rótulas por condensação,
  Python puro); (2) `portico_cassol`: pilares engastados (altura livre), vigas rotuladas nas 2 pontas, vento 80 kgf/m² × faixa ×
  0,7/0,4 **nos 2 sentidos** (pior |M base| por pilar), carga e momento de excentricidade no topo. Modelo em kN/m como o Ftool,
  saída em tf com **g = 9,81** (o mesmo do .ftl). **Leitura do `.ftl`**: índices começam em 1 → pilares R-50x50, material C50
  (E = 3,7e7 kN/m²), vigas "GENERICO" (retângulo 1 × 0,01 m, A = 0,01 m²) rotuladas, vento só no 1º (4,94424) e no último
  (2,82528 kN/m); cargas nodais da biblioteca do .ftl não estão aplicadas. **Resultado = planilha: P1 37,47 e P2 22,73 tf·m**
  (topo 0). `tests/test_portico.py` (11: soluções fechadas — balanço, biengastada, engaste+rótula, biela, pórtico PH/4,
  equilíbrio, fórmula 3L/8 com bielas rígidas, PÓRTICO 0X, simetria, excentricidade); golden `tests/golden/portico_casos.json`
  (25 casos, `tests/gerar_golden_portico.py`) para o C#.
- **PQ14–PQ16 respondidas (usuário, 2026-12-09)** → regras:
  - **RP11** (PQ14) momento no topo = o do pórtico do plugin (0 com topo rotulado); o 0,01 manual é irrisório.
  - **RP12** (PQ15) as "vigas" do pórtico transversal são as **telhas W** (bielas entre os topos); critério do plugin:
    manter a biela "GENERICO" do Ftool (A = 0,01 m², I = A/12 — configurável em `EntradaPortico`), que iguala os números de hoje.
  - **RP13** (PQ16) cada pilar entra com a **seção real** (dimensão no plano do corte = altura da seção no pórtico).
  - Validar com **2 pórticos reais** (.ftl + momentos usados) — pedido ao usuário (não bloqueia).
- **PI5 ✅ (2026-12-09)** — porte C# em `src/Cassol.Dimensionamento.Core/Pilares/`:
  - `PCalc/` (P-Calc): **49/49 verificações e 7/7 dimensionamentos** = golden do próprio P-Calc, ~18 s no total
    (`PCalcTests.cs`; detalhes em docs/02-pcalc §12).
  - `LevantamentoPilar.cs` (REV.09 + `FuncoesExcel` SUMIFS/VLOOKUP/MROUND com a semântica do Excel; BASES embutida de
    `engine/pilar_bases.json`): **40/40 casos = Excel** (`LevantamentoPilarTests.cs`).
  - `Portico.cs` (`SolverPortico` + `PorticoCassol`): **25/25 = Python** + soluções fechadas (`PorticoTests.cs`).
  - `OtimizadorPilar.cs` = **`engine/pilar_otimizador.py`** (novo, oráculo): esforços do P-Calc como digitados (N = −Fz máx /
    −Fz mín, Mx do pórtico, My = 10 % Mx, 2 casas HALF_UP), dimensionamento automático (RP9) e troca de seção (RP8);
    `dimensionar_portico` itera pórtico ↔ seções (seção maior muda rigidez e peso próprio) até estabilizar. Golden
    `tests/golden/pilar_otimizador_casos.json` (`tests/gerar_golden_pilar_otimizador.py`, lento em Python);
    `OtimizadorPilarTests.cs`. Casos: P1 50x60 arma 24 Ø20 (ρ 2,51 %, TAXA 220); 30x30 → 30x40; tração 40x40; curvatura
    dupla 40x50; **pórtico 0X partindo de 50x50 → os 3 pilares vão para 50x60 em 2 iterações**.
  - Testes: **1 460 pytest (+4 pesados com PCALC_LENTO=1) + 1 687 xUnit**, tudo passando.
  - Achado: PC9 (divisão do `Dimensiona` no Python; corrigida para a do Java — docs/02-pcalc §11).
- **PQ17 (proposta adotada, a confirmar)** — ordem da troca de seção: **nunca reduz**; candidatas = seções **retangulares**
  da BASES (nome = dimensões; ficam fora as H e a "60x74"), nas duas orientações, com **b ≥ e h ≥ as atuais**, da menor
  área para a maior (empate: maior h no plano do pórtico). A 1ª em que o P-Calc acha arranjo (FS ≥ 1, ρ ≤ 4 %, sem erro de
  2ª ordem) vence. Pilares H ficam de fora porque o P-Calc do plugin só tem seção retangular.
- Observação: My = 10 % de Mx **arredondado** (P1: 37,47 → 3,75; no P1 manual foi digitado 3,74).
- **Próximo: PI6a** (leitura do Revit: pilares cortados por uma vista de corte, seção/orientação, altura livre, faixa de
  vento) → depois PI4b (cargas do plugin × REV.09) e PI6b (janela P-Calc).
- Dúvidas abertas: nenhuma bloqueante. A confirmar durante PI4a: pilares de alturas diferentes / vários níveis de consolo;
  vigas de cobertura (W/J) como bielas; ponte rolante (aparece no `.ftl`).
