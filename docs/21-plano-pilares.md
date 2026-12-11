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
| PQ17 (2026-12-10) | sem catálogo: formas de 5 em 5 cm (retangular ou quadrada); pode reduzir; bw mín. 20; face mínima = bw da viga apoiada; H fora | **RP14** candidatas b × h (5 em 5, menor face ≥ max(20, bw vigas), ≤ 100), menor área primeiro, 1ª que arma |
| PQ18 (2026-12-10) | menor área primeiro dava TAXA alta (P1: 50x55 com 290 kg/m³) → teto de taxa dos pilares; corrigido pelo usuário: **250 kg/m³, editável como nas vigas** | **RP15** "arma" = FS ≥ 1, sem erro **e TAXA-CA ≤ teto** (padrão **250**; `config/padroes_pilares.json` + arquivo do usuário `limites_taxas_pilares.json`) |
| PQ19 (2026-12-10, teste na obra 30.360) | P03 saiu 25x90 ("pouco esbelto e comprido demais; passa entre 50x50 e 60x60"); vento só nos pilares que recebem vento direto (o P03 está dentro do barracão; só o P02 é de fachada); pilar sem viga recebe a cobertura pela área | **RP16** λ = √12·l/dim ≤ **120** nos 2 sentidos e maior lado ≤ **2 ×** menor (editáveis); **RP3 refinada** vento só nos pilares de fachada, cada um com a faixa própria; cobertura pela área de influência (REV.09 E4/E5) no pilar sem vigas |
| PQ20–PQ24 (2026-12-10, cálculo à mão da 30.360) | PQ21 l do P-Calc = **altura livre**; PQ22 λ máx. **140**; PQ23 cobertura do pilar sem viga = **TEL MET + TER MET**; PQ24 pórtico = **linha inteira** de pilares | **RP16** λ ≤ 140 (padrão; editável); `cobertura.tipo_cob` = TEL MET + TER MET; leitor pega todos os pilares cortados pelo plano (seleção só define a linha; região de corte não limita; `OpcoesLeituraPortico.LinhaInteira`) |
| PQ25 (2026-12-10) | seções de **10 em 10** como na planilha (SEÇÃO_PILAR), seção mínima **30x40** — mais rápido | **RP14 revista**: grade 10 em 10, menor face ≥ 30 (e ≥ bw da viga, arredondado para cima ao múltiplo de 10), lado maior ≥ 40, até 100; `RegraSecoes(face 30, passo 10, lado_maior_min 40)`. O golden do otimizador guarda a regra antiga (5 em 5, face 20, sem lado mínimo) em cada caso → idêntico |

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

## ▶ Onde paramos (2026-12-10 — PI6a + PI4b código ✅, RP16/fachada/cobertura após o 1º teste (30.360) → novo teste do usuário no Revit (30.360 e 30.362 × REV.09); depois PI6b)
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
- ~~PQ17 (proposta: nunca reduz, catálogo da BASES)~~ → **respondida pelo usuário (2026-12-10) → RP14**:
  - **não existe catálogo** de pilares: as formas variam de **5 em 5 cm**, retangulares ou quadradas (20x40, 30x50, 30x30, 40x40…);
  - **pode reduzir** ("às vezes uma seção menor funciona"); **bw mínimo = 20 cm**;
  - a **face mínima** vem do **bw da viga que apoia no pilar** (viga L bw 40 → uma face, provavelmente a menor, ≥ 40);
  - **pilares H ficam fora**.
  Implementação (`RegraSecoes`/`candidatas`): todas as seções b × h de 5 em 5 cm com a **menor face ≥ max(20, bw das vigas
  apoiadas)** (arredondado para cima ao múltiplo de 5) e cada dimensão ≤ **100 cm** (limite do plugin, editável), nas duas
  orientações; da **menor área para a maior** (empate: maior h no plano do pórtico); a 1ª em que o P-Calc acha arranjo (FS ≥ 1,
  ρ ≤ 4 %, sem erro de 2ª ordem/Nrd) vence. Leitura "≥ bw" (não "= bw") — a confirmar se for o caso. Iteração do pórtico: 1ª rodada
  livre; da 2ª em diante só cresce (b ≥ e h ≥ a anterior), para terminar. Peso próprio de seção fora da BASES: área b·h
  (`area_secao` na REV.09 do plugin; a réplica do Excel continua igual). C#: avaliação das candidatas em lotes paralelos
  (mesmo resultado da ordem sequencial).
- **PQ18 → RP15 (usuário, 2026-12-10)**: com "menor área primeiro" a taxa subia (P1 50x55 → 290 kg/m³; 40x40 → 25x35 com 310).
  Resposta: teto de taxa dos pilares — primeiro 200, **corrigido no mesmo dia para 250 kg/m³ e editável como os tetos das
  vigas**: padrão em `config/padroes_pilares.json` (`taxa_ca_max`), arquivo do usuário `%AppData%\Cassol\Dimensionamento\
  limites_taxas_pilares.json` vence o padrão (`Core/Pilares/LimitesPilares.cs`; arquivos próprios — `padroes_projeto.json` e
  `LimitesTaxas` são da trava da VP-L). No "Diagnóstico pilares": link "Alterar a taxa máxima dos pilares" → janela (salvar /
  restaurar padrão) → recalcula. Seção com TAXA-CA > teto não serve (motivo "TAXA x > teto y") e passa para a próxima candidata.
  O golden do otimizador foi gerado com teto **200** gravado em cada caso (continua válido; o padrão do código é 250). Golden regenerado (6 casos): P1 → **55x60 TAXA 160** (50x55 com 290 recusada; com teto 300 ficaria
  50x55); 30x30 → 30x40 (120); 40x40 → 25x40 (180, reduziu); bw 32 → 35x40 (160); pórtico 0X (faixa 60…65) → 3 × 60x60 em 2 rodadas.
  Testes: **1 465 pytest (+4 pesados) + 1 705 xUnit**.
- Observação: My = 10 % de Mx **arredondado** (P1: 37,47 → 3,75; no P1 manual foi digitado 3,74).
- **PI6a código ✅ (2026-12-10)** — botão **"Diagnóstico pilares"** (painel Pilares, só leitura):
  - **plano do pórtico** = vista de corte ativa (plano de corte + região de corte ao longo da vista) **ou** 2+ pilares Cassol
    selecionados (linha entre os dois mais distantes);
  - **pilares** = instâncias `CASSOL-PREO-Pilar*` (R e R+PL) cuja seção é atravessada pelo plano, em ordem ao longo do corte;
  - **seção no plano** (RP13) pela `HandOrientation`: SEÇÃO-Largura fica ao longo da "mão", SEÇÃO-Altura ao longo da face
    (modelo 30.362: Largura 50 em X, Altura 60 em Y); seção girada fora de ±1° → aviso;
  - **altura livre** = `PEÇA-Comprimento − PEÇA-Altura Engastamento` (**no modelo 30.362 o engastamento é 140 cm**, não 120 —
    por isso lido do parâmetro); sem o parâmetro → `Comprimento` do Revit (nível base → superior); por último peça − 120 (aviso);
  - **faixa de vento** (RP3) = maior distância aos pilares alinhados (±1 m ao longo do corte) dos pórticos vizinhos; LMAX do
    pórtico = a maior entre os pilares; sem vizinho → aviso (usa 9 m);
  - **vigas apoiadas** = `CASSOL-PREO-Viga-*` (menos a W) com ponta a ≤ 60 cm da seção em planta e fundo entre a base e o topo
    do pilar; bw de apoio: L/R/J/U `SEÇÃO-Largura`, T `ALMA-Largura`, I `MESA INFERIOR-Largura` → face mínima (RP14);
  - mostra os momentos do **vento** no pórtico do plugin (PI4a); **cargas verticais ainda não** (PI4b); pilares lidos ficam
    selecionados; relatório em %TEMP%.
  - Core sem Revit: `Core/Pilares/Leitura/LeituraPortico.cs` (`LeitorPortico`, `PlanoCorte`, `ParaPortico`); testes
    `LeituraPorticoTests.cs`. Revit: `Revit/Pilares/LeitorPilares.cs`, `Comandos/DiagnosticoPilaresCmd.cs`.
  - **Exportar `.ftl` adiado**: o `.ftl` é a estrutura topológica interna do Ftool (half-edge: ids de vértices/arestas/faces
    encadeados), não uma lista simples de nós e barras — gerar um arquivo que o Ftool abra sem erro exige mapear esse formato;
    fica para depois (ou conferência pelo relatório + pórtico desenhado na janela da PI6b).
  - 🔶 **Teste do usuário**: abrir uma vista de corte de pórtico (ex.: o do PÓRTICO 0X) → "Diagnóstico pilares" → conferir
    pilares, h no plano, altura livre, faixa e vigas apoiadas.
- **PI4b código ✅ (2026-12-10)** — fonte **"plugin"** das cargas verticais, no mesmo "Diagnóstico pilares", que agora roda a
  cadeia inteira (pórtico → P-Calc → troca de seção RP14/RP15 → TAXA), só leitura:
  - **Fz** (`Core/Pilares/Cargas/CargasPilar.cs`) com as regras da REV.09: peso próprio = E2 (A·h_livre − furo do condutor
    Ø da família R+PL·(h − 0,7))·2,5; **+ reação de cada viga apoiada** na ponta que chega ao pilar = `ApoiosVigas.PiorReacao`
    (G1, G2, Q característicos, pior cenário de laje da marca) com as cargas que o plugin usa na viga (**entradas do "Dimensionar vigas"**, salvas no projeto — PI4c; antes padrão da
    leitura — L/T/I/R/J/U; `Revit/Pilares/CargasVigasModelo.cs`); permanente = PP + ΣG1 + ΣG2; Fz máx = total × 1,1;
    Fz mín = permanente − 0,08 × **área de influência** (meio vão para cada pilar vizinho × meia distância para cada pórtico vizinho).
  - **RP6** excentricidade: vigas **paralelas ao corte** (±10°) → e = posição da ponta da viga (eixo da LocationCurve) − eixo do
    pilar, ao longo do corte; M topo = −Σ(G1+G2+Q)·e (anti-horário +) aplicado no pórtico.
  - `OtimizadorPilar.DimensionarPortico` ganhou a sobrecarga com fonte genérica (Fz e M topo por função da seção); a versão
    REV.09 passa por ela (teste: mesmo resultado).
  - **Ainda fora da fonte plugin** (a REV.09 tem): lajes apoiadas direto no pilar, alpendre, escada, arrimos, fechamento
    lateral, condutor/SPDA; vigas apoiadas em outras vigas só entram se a reação estiver nas cargas pontuais da viga de apoio;
    entradas editadas/salvas das vigas (P1) — só as padrão.
  - 🔶 **Comparação (RP5)**: a REV.09 de `referencias/` **é da obra 30.362 (Paletrans)** — P1 50x60 TAXA 230 e P2 50x70 TAXA 200,
    iguais aos tipos do modelo. Rodar o diagnóstico no corte do pórtico da 30.362 e comparar com a REV.09: P1 Fz máx 157,16 /
    mín 129,33 tf; P2 198,61 / 142,33 tf; M base 37,47 / 22,73 tf·m (altura 15,18 na planilha × 14,00 livre no modelo atual).
    O relatório fica em %TEMP% ("Cassol diagnostico pilares - ….txt") — dá para eu ler e comparar.
- **1º teste no Revit (obra 30.360 Farmaco, 2026-12-10) → PQ19/RP16:** o diagnóstico deu **P03 = 25x90**. Causas: (1) o P03
  não tem vigas apoiadas → Fz = só o peso próprio (tração no Fz mín); (2) a faixa de vento saiu 22,5 m (só achou pilares
  alinhados a 22,5 m) e ele recebia vento como se fosse de fachada, mas é **interno**; (3) sem limite de forma, "menor área
  primeiro" escolheu uma seção alongada. Correções (decisões do usuário):
  - **RP16** (forma): λ = √12·l_livre/dim ≤ **120** nos dois sentidos e max(b,h) ≤ **2**·min(b,h) — filtros em `candidatas`
    (`engine/pilar_otimizador.py`, `OtimizadorPilar.cs`; `RegraSecoes.LambdaMax/ProporcaoMax`). Com 12 m livres a menor
    face passa a ser 35 cm. Editáveis como a taxa: `config/padroes_pilares.json` (`lambda_max`, `proporcao_max`) + arquivo do
    usuário + janela "Alterar os limites dos pilares" (TAXA-CA, λ, proporção). Goldens: gerados sem esses limites (None em
    cada caso) → continuam idênticos.
  - **RP3 refinada** (vento): só os **pilares de fachada** recebem vento = ponta do pórtico sem outro pilar depois dele na
    mesma linha do modelo (±100 cm do eixo do corte, mesmo fora da seleção/região de corte); cada pilar de fachada usa a
    **faixa própria** (maior distância aos pilares alinhados dos pórticos vizinhos). `PilarPortico.FaixaVento`,
    `EntradaPortico.VentoInicio/VentoFim` (padrões = comportamento antigo; golden do pórtico + 8 casos `FACHADA-xx`, 33 no total).
    Relatório mostra FACHADA/interno e os vizinhos na linha.
  - **Cobertura pela área** (pilar sem vigas apoiadas): G1 = (peso da cobertura + utilidades)·área, Q = acidental·área — as
    fórmulas E4/E5 da REV.09 (`CoberturaPilares`), com o bloco `cobertura` de `config/padroes_pilares.json` (TELHA W 53E,
    utilidades 80, acidental 25, vão terças 24,45, TELHA FIB 8MM). Área de influência pelos vizinhos **na linha do modelo**.
  - Testes novos: `test_pilar_otimizador.py` (RP16), `test_portico.py` (fachada), `LeituraPorticoTests.Fachada_so_nos_extremos…`,
    `CargasPilarTests.Pilar_sem_viga_recebe_a_cobertura_pela_area`, `LimitesPilaresTests.Lambda_e_proporcao_editaveis`.
    **1 468 pytest (+4 pesados) + 1 721 xUnit**.
- **Cálculo à mão da obra 30.360 (Farmaco) recebido (2026-12-10)** — `referencias/obra-30360/` (P-Calc `P1` e `P3`, `PÓRTICO 0X.ftl`,
  REV.09). Os arquivos tinham sido salvos por cima dos da 30.362 em `referencias/` (base dos goldens): foram copiados para a
  subpasta e os originais restaurados pelo git (idem `REAÇÃO - TERÇAS W.xlsx`, recurso do memorial W, e `RenomearElementos.dyn`,
  que tinham sido apagados). Análise:
  - **Equivalência**: "P1" da planilha = tipo **P02** do modelo (R-40x60, fachada, PEÇA-Comprimento 1470, Comprimento 1330);
    "P3" = **P03** (R-40x40, interno, 1320 / 1200). Esses pilares **não têm** `PEÇA-Altura Engastamento` (o leitor cai no
    `Comprimento` do Revit = altura livre da REV.09).
  - **REV.09**: P1 = cobertura TEL MET + TER MET 53,43 m² + laje LP20 CP5 SC500 53,43 m² + viga (0,25 m², 11,25 m × 2, reação
    37,66) + arrimo 11,25 m → Fz máx 132,54 / mín 88,17, M base 7,66. P3 = só cobertura **TEL MET + TER MET 625 m²** (25 kgf/m²
    + utilidades 80) → Fz máx 94,66 / mín 20,42 (sucção −50), M base 4,01. ⇒ a cobertura padrão do plugin (TELHA W 53E, 196) **não
    serve** para pilar sem viga Cassol: aí a cobertura é metálica.
  - **Ftool**: pórtico de **11 pilares a cada 22,5 m** (x 0…225), topo 13,30; pontas R-40x60 (base 0), internos **R-50x50**
    (base 1,30); mezanino R-40x50 (1,30–8,05) ligado ao P1 por biela a 8,05; vigas de topo metálicas rotuladas; vento **num
    sentido só, faixa 9 m** (70 % em x = 0 de 1,30 a 13,30; 40 % no P1 em toda a altura). Nosso solver com esse modelo: internos
    3,91 (P3 à mão 4,01); P1 8,97 (à mão 7,66; entre 5,3 e 10 conforme orientação/mezanino — apoios dos nós do .ftl não
    decodificados). Sem o mezanino, com faixa 11,25: internos 4,02, P1 27. ⇒ o vento das fachadas se divide por **todos** os
    pilares da linha (bielas): o pórtico do plugin precisa da linha inteira, não só dos pilares selecionados.
  - 🔴 **P-Calc à mão com N positivo** (+132,54 e +95,66): no P-Calc compressão é **negativa** (a 30.362 usa −155,08) → os dois
    foram verificados à **tração**, sem 2ª ordem (FS 1,67 / 1,60). Nosso motor reproduz o arquivo (1,67) e, com compressão:
    P1 40x60 12Ø25 **FS 0,92** (l 14,70) / 1,11 (l 13,30); P3 40x40 14Ø20 **FS 0,80** (l 13,20) / 0,95 (l 12,00).
  - **l do P-Calc**: na 30.360 = PEÇA-Comprimento inteiro (1470 / 1320 → λ 127 / 114); na 30.362 = altura da REV.09 (15,18).
    O plugin usa a altura livre. Com l = peça, o λ ≤ 120 (RP16) recusaria o 40x60 do P1 (λ 127).
  - **Otimizador do plugin** com os esforços à mão (compressão, teto 250, P1 face ≥ 40 pela viga): P1 l 13,30 → **40x55** 20Ø20
    TAXA 250; P1 l 14,70 → 45x55 (λ ≤ 120) ou **40x60 22Ø20 TAXA 250** (λ ≤ 140); P3 l 12,00 → **35x50** 20Ø16 TAXA 200 (40x40
    daria TAXA 270 > 250); P3 l 13,20 → **40x45** 16Ø20 TAXA 240.
  - **Respostas (usuário, 2026-12-10)**: PQ21 l = **altura livre** (o plugin já usava); PQ22 λ máx. **140** (era 120);
    PQ23 cobertura padrão do pilar sem viga = **TEL MET + TER MET**; PQ24 pórtico = **linha inteira** de pilares (seleção ou
    corte só definem a linha). PQ20 (sinal de N nos P-Calc à mão) = alerta à engenharia, sem mudança no plugin (usa compressão
    negativa). Implementado: `LAMBDA_MAX`/`LambdaMax` 140, `config/padroes_pilares.json`, `CoberturaPilares`, `LinhaInteira`
    (teste `Linha_inteira_por_padrao_PQ24`). Com λ ≤ 140, 12 m livres → menor candidata 30x30.
  - **PQ25 (2026-12-10)**: seções de 10 em 10, mínimo 30x40 (51 candidatas com proporção ≤ 2, eram 205). Otimizador com os
    esforços à mão (altura livre, λ 140, teto 250): P1 (P02) → **40x60** 22Ø16 TAXA 170 (= à mão); P3 (P03) → **30x60** 26Ø16
    TAXA 250 (40x40 daria TAXA 270; 30x60 tem área menor que 40x50).
- **Próximo:** novo teste do "Diagnóstico pilares" na 30.360 (P03 deve começar em 35x35, sem vento) e na 30.362 (× REV.09) +
  decisão da fonte (RP5) → **PI6b** (janela P-Calc) → PI6c (gravação TAXA-CA/seção).
## PI6b código ✅ (2026-12-10) — janela P-Calc + "Dimensionar pilares" (com AM-P1/AM-P2) → 🔶 teste do usuário no Revit
- **Botão novo "Dimensionar pilares"** (painel Pilares; `Comandos/DimensionarPilaresCmd.cs`): mesma leitura do Diagnóstico
  (vista de corte ativa ou 2+ pilares selecionados, cargas fonte "plugin") → **janela do pórtico** (`Pilares/JanelaPilares.cs`):
  tabela por pilar (modelo, seção, origem auto/MANUAL, Fz máx/mín, M base, arranjo, ρ, TAXA-CA, FS, status, avisos), detalhe
  (cargas, casos de vento, tentativas do P-Calc), "Dimensionar pórtico" (segundo plano, cancelável), "Limites…".
- **Seção manual (AM-P1, AM6, AM7)**: lista de 10 em 10 cm (20…100, as duas faces) → "Aplicar seção e recalcular o pórtico".
  Core: `OtimizadorPilar.DimensionarPortico(..., forcadas:)` + `OtimizadorPilar.Manual` (P-Calc arma na seção escolhida;
  λ, proporção, face mínima e teto da TAXA = **aviso**; `AvisosSecaoManual`, `ListaManual`). Testes `AM_P1_…` e `AM7_…`.
- **"Abrir no P-Calc…"** (duplo clique na linha; `Pilares/JanelaPCalc.cs`, RP10): entradas Geometria (hx = b fora do plano,
  hy = h no plano, vínculo, l), Materiais, Esforços (tabela editável), Armação (nº de barras por lado + Ø + d′ → "Gerar
  arranjo"; tabela por coordenadas; **Dimensionar (automático)** lista as opções por Ø com a de menor custo — escolha =
  JFrameSelecAs, RP9), Critérios (todos os do `ConfigPCalc`), 2ª Ordem local (quando calcular, métodos 1–5); **Calcular!** =
  `MotorPCalc.Verificar`. Saídas: Seção Transversal (desenho), Esforços (Nsd, Msd,x, Msd,y ao longo do pilar, 1ª e 2ª ordem),
  Resultados (FS por ponto, momento mínimo, ρ, TAXA), N, Mx, My (FCO: curva Mr + pontos Msd + elipse do momento mínimo + FS),
  N, Mx e N, My (FCN), N, M, 1/r (8 curvas, com e sem γf3) e Avisos. Gráficos próprios em WPF (`Pilares/Graficos.cs`).
  **"Usar no pilar"**: arranjo escolhido (e, se hx/hy mudaram, a seção — vira seção manual e o pórtico é recalculado). O arranjo
  manual é verificado com os esforços do pórtico (os editados na janela são só para estudo — aviso) e descartado com aviso se a
  seção do pilar mudar depois.
- **AM-P2 — gravado no projeto**: seção manual + arranjo (+ seção do arranjo) por pilar (id do elemento), grupo `pilar:manual`
  do armazenamento do P1, ao fechar a janela; reaplicado ao abrir.
- Conferido fora do Revit (programa de teste): caso `P1` (60×60, 16 Ø25) calcula em 0,1 s, todas as abas desenham;
  dimensionamento automático lista as opções; pórtico sintético de 3 pilares com 1 seção manual restaurada → recalculado e
  regravado. Faltou: deformação/tensão na seção (GraficoResultadosSec), memória em PDF e unidades kN — fora por ora.
- **Próximo: PI6c** — gravar TAXA-CA (e a seção, com aprovação — RP8) nos pilares do modelo + log + memorial (REV.09).
## PI6c código ✅ (2026-12-11) — gravar TAXA-CA e seção nos pilares → 🔶 teste do usuário no Revit
- **"Aplicar no modelo…"** na janela "Dimensionar pilares" (confirmação com a lista do que muda; TransactionGroup
  "Cassol - Dimensionamento de pilares" — um Ctrl+Z desfaz; qualquer erro desfaz tudo). Uma gravação por abertura da janela
  (depois de gravar, os tipos lidos ficam velhos → fechar e rodar de novo).
- Conferido no modelo 30.360: **TAXA-CA é parâmetro de TIPO** (compartilhado, kg/m³), como SEÇÃO-Largura/SEÇÃO-Altura; tipos
  `R-50x60cm-P02` (Marca de tipo P02).
- Regras (`Core/Pilares/Escrita/PlanoGravacaoPilares.cs`, testes `PlanoGravacaoPilaresTests`):
  - pilares agrupados pelo **tipo atual** e pela **seção final** (volta de b × h para SEÇÃO-Largura × SEÇÃO-Altura pela
    orientação lida — `PilarNoPortico.LarguraNoPlano`); TAXA-CA do tipo = a **maior** dos pilares dele;
  - seção igual → só a TAXA-CA no tipo atual; seção diferente (RP8) → tipo **`R-{Largura}x{Altura}cm[ Ø{d}mm]-{marca}`**
    (padrão do Renumerar, D2/D11), duplicado do atual ou reaproveitado se já existe, mesma Marca de tipo; **só os pilares do
    pórtico** trocam de tipo (os outros ficam no tipo antigo — aviso; renumerar depois);
  - **proposta PI6c-a (a confirmar):** o tipo de destino tem peças **fora do pórtico** (não verificadas agora) → a TAXA-CA
    **não diminui** (grava max(atual, calculada), com aviso "rode os outros pórticos"); só reduz quando todas as peças do tipo
    estão no pórtico;
  - só pilares que **PASSAM**; seção/arranjo **MANUAL** que não passa = gravado com aviso (AM1); automático que não passa / não
    arma = fora, listado na confirmação.
- Log CSV ao lado do .rvt: **`… - Cassol pilares.csv`** (pórtico, pilares, ids, tipo antes/depois, criado, seção antes/depois,
  TAXA-CA antes/gravada/calculada, origem automático/MANUAL, avisos).
- Revit: `Pilares/GravadorPilares.cs` (`TiposModelo` = nº de peças e TAXA-CA por tipo), ligado em `DimensionarPilaresCmd`.
- **PI6d — memorial dos pilares**: feito em 2026-12-11 pela opção (a) — ver §PI6d abaixo. (Texto original:) a REV.09 preenchida pede as entradas da planilha (áreas de cobertura/laje,
  vigas por pavimento, arrimos…), que a fonte "plugin" não tem na mesma forma (cargas = reações das vigas). A definir com o
  usuário: (a) REV.09 preenchida só com o que o plugin tem (peso próprio + vigas na tabela de vigas + cobertura pela área) ou
  (b) memória própria (texto/Excel) do pórtico + P-Calc por pilar. Junto com a decisão da fonte (RP5).
## 2º teste na 30.360 (2026-12-11) — Fz subdimensionado → correções + decisão RP5 pendente (PQ26/PQ27)
- Usuário (tabela à mão): P01 50x60 Fz mín 90,2 / máx 134,7 · P02 40x50 79,2 / 116,5 · P03 40x40 20,4 / 94,7. Plugin:
  50x60 → 40x40 com 64,1/34,3; mesma marca com seções diferentes (50x60 e 40x40); 40x40 78,0/17,5.
- **Corrigido (código ✅)**:
  - **mesma marca de tipo = mesma seção** no pórtico (regra do usuário): `OtimizadorPilar.Unificar` + `DimensionarPortico(...,
    grupos:)` — Largura = a maior do grupo, Altura = a maior (em termos do modelo), a rodada seguinte parte dela até todos
    armarem; manual entra no máximo e não muda. Grupo = família + Marca de tipo (`PorticoPilares.Grupos`). Testes
    `Mesma_marca_mesma_secao_*`. (Só no C#; o oráculo Python não tem grupos — goldens sem grupo, idênticos.)
  - **cobertura pela área também no pilar que apoia vigas abaixo do topo** (mezanino): vale para todo pilar que chega à
    cobertura (topo a ≤ 150 cm do mais alto do pórtico) sem viga apoiada no topo (fundo a ≤ 150 cm do topo). Antes só pilar sem
    viga. Teste `Cobertura_tambem_no_pilar_com_viga_de_mezanino`.
- **O que ainda separa o plugin da REV.09** (comparado com a REV.09 da 30.360 em referencias/obra-30360, P1 = 132,5/88,2):
  | parcela | REV.09 (P1) | plugin (P02#2) |
  |---|---|---|
  | peso próprio | 7,98 (40x60) | 6,65 (40x50) |
  | cobertura | 53,43 m² → 5,61 + 1,34 | 41,8 m² → 4,39 + 1,05 (agora) |
  | laje | **por área** 53,43 m² LP20 SC500 → 23,51 + 26,72 | dentro das reações das vigas |
  | vigas | **peso inteiro** 0,25·11,25·2,5 × 2 = 14,06 **+ "REAÇÕES VG" 37,66** = 51,72 | reações V05 + V01 (G1+G2+Q) = 59,3 (laje incluída) |
  | arrimo | 3,62 | — (não modelado) |
  | **total** | 120,5 → Fz máx 132,5 | 65,9 + 5,4 → Fz máx ≈ 78 |
  Diferença principal: REV.09 = laje pela área + peso inteiro das vigas + "REAÇÕES VG"; plugin = reação de cálculo das vigas
  com as **entradas padrão** (SC da laje padrão, não a real). P03: área 505 m² (22,5 × 22,45 pelo modelo) × 625 m² na REV.09.
- **PQ26 → RP5 decidida (usuário, 2026-12-11): opção A** — o plugin monta a REV.09 a partir do modelo.
- **PQ27 respondida**: "REAÇÕES VG" = **Vsd** da tabela da viga dimensionada que apoia no pilar; P3: **505 m² do modelo está
  certo** (625 era erro da tabela à mão); a tabela do usuário ainda tinha a área de cobertura errada (não corrigida).
- **Pedido novo (usuário, 2026-12-11)**: chave **"considerar cobertura"** por pilar, com as cargas editáveis (fiação, rede de
  sprinkler, forro…), marcando/desmarcando caso a caso.

## PI4c código ✅ (2026-12-11) — REV.09 de cada pilar montada do modelo (RP5 = A) → 🔶 teste do usuário (30.360)
- `Core/Pilares/Cargas/CargasRev09.cs` (`CargasRev09Modelo`; testes `CargasRev09Tests`):
  - **cobertura**: `Considerar` (padrão = chega à cobertura e não tem viga apoiada no topo), tipo (TIPO_COB), **área de
    influência = metade da distância aos pilares vizinhos que chegam à cobertura** (mesma linha × pórticos vizinhos),
    **utilidades em itens** (soma → DADOS DA OBRA P2), acidental; desmarcada → a carga sai, a **sucção da área continua** no
    Fz mín (pilar que chega à cobertura; a REV.09 liga a sucção a D4 — ajuste fora do motor, `FzRev09.SuccaoExtra`);
  - **lajes por nível**: pisos LP (mesmo filtro do "Dimensionar lajes") com fundo entre base + 50 cm e topo do pilar; área =
    retângulo de influência no nível (vizinhos que chegam ao nível) **recortado pelo contorno do piso** (Sutherland–Hodgman;
    maior laço do esboço); agrupadas por nível/LP/capa/SC; LP → chave DADOS_LAJE ("LP20" → "LP 20 "), capa arredondada
    (aviso); até 6 linhas (acima junta as iguais);
  - **vigas apoiadas**: uma linha por viga — seção (m²) = volume ÷ PEÇA-Comprimento, comprimento, repetição 1, **reação = Vsd**
    = maior reação de cálculo 1,3·G1 + 1,4·(G2+Q) entre pontas e cenários (`CargasRev09Modelo.Vsd`); acima de 10 vigas, as
    excedentes numa linha;
  - peso próprio pela área b·h e altura livre, condutor Ø da família R+PL; tudo pelo motor da REV.09 (`LevantamentoPilar`).
    Teste: entradas do P1 da 30.360 (sem o arrimo) = H2/H3 da planilha.
- Momento de excentricidade no topo (RP6) continua pelas reações das vigas (`CargasPortico.Excentricidade`).
- Revit: `Pilares/LajesPilares.cs` (pisos LP + contorno), `Pilares/CargasPorticoModelo.cs`, `LeitorPilares.Vigas` (seção e
  comprimento), **janela "Cargas do pilar (REV.09)…"** (`Pilares/JanelaCargasPilar.cs`: chave da cobertura, tipo, área,
  utilidades em itens, acidental, área da sucção; lajes e vigas editáveis; prévia do Fz; "Voltar ao automático"); coluna
  "Cargas" (auto / EDITADAS); cargas editadas gravadas no projeto (grupo `pilar:cargas`); "Diagnóstico pilares" também na
  REV.09 (com as editadas salvas).
- **Vsd = dimensionamento das vigas (usuário 2026-12-11)**: `CargasVigasModelo` monta as mesmas telas de entrada do
  "Dimensionar vigas" (L/T/I/R/J/U, sem mostrar), **reaplica as entradas gravadas no projeto (P1)** e usa o grupo com as
  entradas aplicadas de cada marca (`GrupoAplicado`) → Vsd = 1,3·G1 + 1,4·(G2+Q), pior ponta/cenário. Viga sem entradas
  salvas aparece na janela de cargas como "(entr. padrão)". A seção é a **modelada** (seção manual/otimizada só depois do
  Aplicar das vigas). Também vale para as reações da excentricidade (RP6).
- **Limites conhecidos**: arrimo, escada, alpendre e fechamento lateral da REV.09 ainda não lidos do modelo (podem entrar como
  viga/laje editada); pilares vizinhos não alinhados (±100 cm) não contam para a área.
- Dúvidas abertas: nenhuma bloqueante. A confirmar durante PI4a: pilares de alturas diferentes / vários níveis de consolo;
  vigas de cobertura (W/J) como bielas; ponte rolante (aparece no `.ftl`).

## PI6d código ✅ (2026-12-11) — memorial dos pilares = REV.09 preenchida → 🔶 teste do usuário no Revit
- Decisão (usuário mandou rodar a PI6d com a recomendação): **opção (a)** — com a PI4c o Fz já sai da REV.09 montada do modelo,
  então o memorial é a **própria planilha `PILARES - LEVANTAMENTO DE ESFORÇOS REV.09`** preenchida (modelo embutido no Core,
  `modelo_pilares.xlsx` = `referencias/…REV.09.xlsx`; todas as entradas são reescritas/apagadas, nada da obra de referência sobra).
- **Um arquivo por pórtico**: abas P1…Pn = pilares do pórtico, na ordem da janela (C1 = nome do pilar); abas que sobram ficam
  vazias (RESUMO!J = 0). Mais de 25 pilares, ou mais de 26 lajes/seções de viga distintas → `… (1 de 2).xlsx`, `(2 de 2)`.
- **DADOS DA OBRA** comum: tabela LAJES = uma linha por (LP, capa, SC) distinta; tabela VIGAS = uma linha por seção distinta
  (as abas apontam para o nº da linha); P2/P8/P11/P12 = a cobertura do 1º pilar que a considera; utilidades em itens em O3:P7
  (informativo — a soma está em P2; mais de 5 itens → o 5º junta os demais). Arrimos vazios.
- **Utilidades/acidental diferentes por pilar** → valor digitado em **B5/D5** da aba (no lugar da fórmula que aponta para a
  obra; calcChain removida — o Excel refaz). **Cobertura não considerada com sucção mantida** → B4 vazio, D4 = área da sucção,
  D5 = 0: E4 = E5 = 0 e H5 = −D4·0,08 = a sucção extra do plugin (Fz mín idêntico).
- **Seção fora do catálogo** (RP14: grade de 5/10 cm) → linha nova na tabela **SEÇÃO_PILAR** (aba BASES, oculta) a partir da
  linha 44, tabela esticada (`PlanilhaXlsx.RedimensionarTabela`) — o PROCV de B2 acha a seção.
- RESUMO!J = ρ do P-Calc (arranjo aprovado; 0 = não arma) → RESUMO!D = TAXA. H11 = altura livre, H12/H13 = Mk topo/base do pórtico.
- Aba **"Plugin"**: tabela por pilar (aba, pilar, id, seção modelo/final, origem auto/MANUAL, altura, cargas auto/EDITADAS,
  Fz máx/mín, Mk, arranjo, As, ρ, TAXA-CA, FS, resultado, avisos) + ATENÇÃO (B5/D5 digitados, sucção, seções novas, diferença
  planilha × plugin se houver) + o detalhe de cada pilar (texto da janela: cargas REV.09, P-Calc, tentativas de seção).
- **Conferência no próprio plugin**: `MemorialPilares.Montar` recalcula cada aba com o motor da REV.09 (entradas escritas, volume
  pelo PROCV) e compara com o Fz do plugin — diferença vira observação na aba Plugin.
- **Aceite no Excel 16**: `tests/validar_memorial_pilares.py` (gerar com `CASSOL_MEMORIAL_PILARES=<pasta>` +
  `dotnet test --filter MemorialPilaresTests`) — 8 arquivos (pórtico de teste + 7 sorteados, até 8 pilares, seções fora do
  catálogo, condutores, sucção, utilidades/acidental diferentes) → **108 valores (H7, H8, TAXA), 0 diferenças**.
- Revit: botão **"Exportar memorial…"** na janela "Dimensionar pilares" (salvar como; padrão
  `PILARES - LEVANTAMENTO DE ESFORÇOS - {pórtico}.xlsx` na pasta do .rvt; pilar sem seção fica fora, listado). Não entra no
  "Gerar memoriais" (precisa do pórtico/corte e do dimensionamento da janela).
- Core: `Memorial/MemorialPilares.cs`, `PlanilhaXlsx.Apagar/RedimensionarTabela`; testes `MemorialPilaresTests` (4).
- Pendente PI6c-a (pergunta ao usuário, sem bloqueio): TAXA-CA de tipo com peças fora do pórtico nunca reduz — mantido.
