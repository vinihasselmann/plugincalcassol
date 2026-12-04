# 08 — Plano de ataque: viga protendida T (VP-T)

Criado em 2026-11-26 (computador de casa). Decisão do usuário: **antes da etapa 8 (memorial)**,
desenvolver os motores das demais tipologias na ordem **T → I → R → lajes**; memoriais depois.
Processo = o mesmo da VP-L (bloco "Próximas tipologias" no fim do PROMPTS.md).

## O que já existe para a T
- Catálogo: `engine/catalogo_secoes.json` chave `"T"` — 39 seções `T{h}/{hinf}x{bw}`, áreas conferidas
  com o PDF (docs/04). bw 25/30/40/50; hinf 25–65; 3 alturas por (bw, hinf); mesa = bw + 2×20,
  mísula 10, h_mesa = h − hinf − 10 (10/15/20). No desenho a **mesa fica em cima** (ver
  `referencias/render/03_T_1.png` e `04_T_2.png`).

  | bw \ hinf | 25 | 35 | 45 | 55 | 65 |
  |---|---|---|---|---|---|
  | 25 | 45/50/55 | | | | |
  | 30 | 45/50/55 | 55/60/65 | 65/70/75 | 75/80/85 | |
  | 40 | 45/50/55 | 55/60/65 | 65/70/75 | 75/80/85 | 85/90/95 |
  | 50 | | | 65/70/75 | 75/80/85 | 85/90/95 |

- Tetos de taxa da T: `config/padroes_projeto.json` → `limites_taxas.T` (200/160/40), ainda não usados.
- Limite por camada bw 25 = 4/5/4 (vinha do app, docs/07 D20).
- App antigo (`calcvigas-main`, só no PC da empresa) tem motor VP-T e `VPT_SECTION_CATALOG` (h1/h2/h3/hp)
  — referência **secundária**, nunca oráculo (docs/07 §6).
- `rvt-exemplo` (só no PC da empresa) tem 3 peças T45.

## Arquivos necessários
| # | Arquivo | Onde colocar | Status |
|---|---|---|---|
| 1 | Planilha VP-T modelo | `referencias/VIGA 00 - VPT 00X00.xlsx` | ✅ recebida 2026-11-26 (leitura inicial abaixo) |
| 2 | 2–3 planilhas VP-T preenchidas à mão de obras reais | `planilha_mao/` | pendente |
| 3 | `calcvigas-main/` e `CassolPreCalc/` | raiz do projeto (já no .gitignore) | só no PC da empresa |
| 4 | Modelo Revit com vigas T (ou a família .rfa da T) | `rvt-exemplo/` (no .gitignore) | só no PC da empresa |
| 5 | Detalhe típico de armação da T, se diferente da L | `referencias/` | se existir |

## Leitura inicial da planilha (2026-11-26, antes do mapeamento completo da T1)
Arquivo `referencias/VIGA 00 - VPT 00X00.xlsx` (2,7 MB, data do arquivo 29/04/2025).
- **Uma aba**, "Viga T Protendida": 375 linhas × 129 colunas, **2551 fórmulas** (VP-L ≈ 600),
  **110 nomes definidos** (VP-L 53); 4 com `#REF!` (`b.l`, `bw.eq`, `fat.f`, `x.v2`); 4 gráficos
  (diagramas — não entram no motor); 41 mesclagens; 5 validações de lista (CAA, LP de cada lado, Ø
  cordoalha, Ø barra, uso/ψ).
- **Geometria do pré-moldado** (de baixo para cima): alma `bw × h.1` (C38/C39 = hinf do catálogo),
  mísula `h.2` = 10 (C40, trapézio bw → b.s), **mesa em cima** `b.s × h.3` (C41, b.s = bw + 40), mais
  `hc` (C42, entrada, 0 no modelo) e degrau `h.4 = |lp.1 − lp.2|` com `b.s1 = bw + 20` quando as lajes
  têm espessuras diferentes. `h.p` (C44) = altura pré-moldada = o `h` do nome do catálogo `T{h}/{hinf}x{bw}`.
- **Lajes dos dois lados, apoiadas em cima da mesa**: LP.e (linha 67) e LP.d (linha 68), cada uma com
  modelo LP, PP (tabela N66:Q72), capa, REV, ACD e **vão próprio**. Apoio de cada laje (`be`, `bd` —
  coluna Q da tabela: LP15 8, LP20 10, LP26,5 14, LP32 16, LP40 20, LP50 25 cm).
  `bf = bw + 40 − be − bd` = concreto moldado no local entre as pontas das lajes, altura `hs` = menor laje − hc.
- **Seção composta**: h total `C45 = h.1 + h.2 + h.3 + maior laje + capa`; capa com largura colaborante
  `b.capa` (C47, **entrada** = 40 no modelo; H47 calcula um máximo de 235 a partir do diagrama — DT118).
- **Vínculos**: `eng.e`/`eng.d` (C71/C72, 0 = apoiado) → momentos de engastamento; diagramas de momento em
  **100 pontos ao longo do vão** (colunas V…DR, linhas 118–147) para ELU, ELS-CQP, CF e CR; `Msd` = máximo
  do diagrama (N123). Parede sobre a viga C81. Bloco "CARGAS PONTUAIS" (AK85:BB93) parece desligado do
  cálculo (usa `x.v2` = #REF!) — confirmar na T1.
- **Protensão** (linhas 151–183): mesma estrutura da VP-L (3 camadas inferiores pela fórmula
  `cob+1+Ø/20`, +4, +8; cabo superior; Fat.Pi 0,95; perdas imediatas com pista 100 m e acomodação 6 mm;
  perdas finais 21 %).
- **Barras** (186–195): ys 5/12/18 no modelo, Ø até **32**, barra superior 2Ø12,5 no modelo.
- **Verificações**: ato da protensão (J169/J170), montagem ELS-F (E207/E208), ELS-D (E225:E228) e ELS-F
  (J225:J228), ELU flexão domínios 2/3 (C307, C308 = MRU/Msd, B310), cisalhamento (VRd2 B321, Vc0, Asw,
  estribo **com a aba** C336).
- **Saídas**: taxa passiva **C344**, taxa protendida **C346**, área C348, custo C352 (tabela CA M347:O375).
- Análogo da faixa R2 da VP-L (C143 × H140): provavelmente **C228 (σinf ELS-D) × H223 (−fctf·10)** — confirmar.
- O exemplo salvo no modelo **não passa** (MRU/Msd 0,999 "Redimensionar"; σinf de montagem E208 "Excede") — normal para um template.

## Respostas do usuário (2026-11-27)
| # | Resposta |
|---|---|
| T1 | ✅ T pré-moldada, mesa em cima, lajes LP dos dois lados apoiadas na mesa |
| T2 | ✅ `h` do nome do catálogo = altura do pré-moldado (h.1 + 10 + h.3) |
| T3 | ✅ duas lajes independentes (modelo, vão, REV, ACD por lado) |
| T4 | ✅ igual à L: seção modelada + T do catálogo de **mesmo bw**, da menor para a maior, a 1ª que passa vence (pode reduzir); **sem T estendida** |
| T5 / T15 | ✅ faixa `H223 − 10 ≤ C228 ≤ H223 + 10`, com e sem protensão; E228/J228 não exigidas |
| T6 | ✅ limite por camada compartilhado: bw 25 → 4/5/4; 30 → 6/7/6; 40 → 8/9/8; 50 → 10/11/10 |
| T7 | ✅ **manter os dados da planilha T** (só para a T): barras ys 5/12/18, cordoalhas pela fórmula C153:C155, **barra superior 2Ø12,5** — cabo superior: ver T7b |
| T8 | ✅ tetos 200 / 160 sem protensão / 40 kg/m³ (`limites_taxas.T`, configuráveis) |
| T9 | ✅ conferido 2026-11-27 pela ponte MCP própria no `rvt-exemplo` (cópia em `Documents\projetobase`) — ver §Família T no Revit |
| T10 | ✅ tipo novo `T{h}-{bw}x{hinf}cm-{marca}`, mesma Marca de tipo |
| T11 | ✅ `b.capa` = **40 fixo** (como a planilha) |
| T12 | ✅ `hc` = 0 |
| T14 | ✅ sem cargas pontuais |
| T16 | ✅ igual à L: barras 10/12,5/16/20/25 (sem 32); cordoalha **só Ø12,7** (inclusive camada 3) |
| T17 | ✅ custo fora da escolha |
| T18 | ✅ VP-T usa PP **370** da LP26,5 (planilha T); **VP-L continua 340, intocada** |
| T19 | ✅ engaste padrão 0 (apoiado), editável na janela de entradas |
| T20 | ✅ σinf de montagem ≥ 0 (planilha T) — **só na T; nada muda na L** |
| T21 | ✅ fórmulas suspeitas mantidas como estão |
| T7b | ✅ cabo superior **obrigatório 2Ø9,5 quando há protensão** (como na L); sem protensão, 0 |

## Família T no Revit (T9, lida 2026-11-27 com a ponte `cassol-revit`)
Modelo `XX.XXX-XX - MODELO - ORC.rvt`: 18 vigas — 6 L60-40x40cm, **3 `CASSOL-PREO-Viga-T : T45-40x25cm`
(Marca de tipo V02)**, 3 I70-40x70cm, 6 R50-20x50cm.
- Família **`CASSOL-PREO-Viga-T`**, 45 tipos. Nome do tipo = **`T{h}-{bw}x{hinf}cm`** (mesmo padrão da L): T45-40x25cm
  = catálogo `T45/25x40`. Há variantes `…_SL40x25cm`, `…_SL40x38+SS20x12cm` e um `T50+70-25x25cm` (fora do catálogo).
- Parâmetros de **tipo** (cm) → planilha:

  | Parâmetro | Valor (T45-40x25) | Planilha | Obs. |
  |---|---|---|---|
  | `SEÇÃO-Altura` | 45 | h.p (C44) | editável |
  | `ALMA-Largura` | 40 | bw (C38) | editável |
  | `MESA SUPERIOR-Altura` | 10 | h.3 (C41) | editável |
  | `MESA SUPERIOR-Largura` | 80 | b.s = bw + 40 (C88) | somente leitura (fórmula) |
  | `ABA SUPERIOR-Altura` / `-Largura` | 10 / 20 | mísula h.2 (C40) / (b.s − bw)/2 | somente leitura |
  | `EXTENSÃO DA ALMA-Altura` | 0 | hc (C42)? | provável; RT9 usa 0 |
  | `SOLIDARIZAÇÃO-Altura` / `-Largura` | 25 / 40 | moldado no local: hs + capa? / bf? | conferir na T7 contra o piso apoiado |
  | `SEÇÃO SUPERIOR-*` | 0 / 20 (invisível) | — | sem uso aparente |
  | `Modelo` | "T" | tipologia | |
  | `Marca de tipo` | V02 | agrupamento | |
  | `TAXA-CA`, `TAXA-CP` | 0 kg/m³ | saídas C344, C346 | compartilhados, graváveis (como na L) |
  | `Material estrutural` | Concreto Pré-moldado 40MPa | fck (só informativo) | |
- **hinf = SEÇÃO-Altura − ABA SUPERIOR-Altura − MESA SUPERIOR-Altura** (45 − 10 − 10 = 25 ✓ nome do tipo).
- Instância: `PEÇA-Comprimento` 622,46 (vão, como na L), `PEÇA-Altura Total` 70 (= 45 + 25 de solidarização),
  `PEÇA-Largura Total` 80, `Comprimento` 670.
- `config/mapeamento_parametros.json` **não foi alterado** (a leitura da L depende dele); o mapeamento da T entra na T7.

## Dúvidas (respostas da engenharia vão para docs/05 e docs/03)
Sobre a peça (T1–T3 respondidas pela planilha — só confirmar)
- **T1** ~~Uso da T~~ → planilha: lajes LP dos dois lados apoiadas em cima da mesa. Confirmar.
- **T2** ~~h_mesa~~ → `h.3` é a mesa do pré-moldado (10/15/20 do catálogo); laje + capa ficam por cima.
  Confirmar que o `h` do nome `T{h}/{hinf}x{bw}` é a altura pré-moldada (h.1 + 10 + h.3).
- **T3** ~~Cargas~~ → duas lajes independentes (modelo, vão, REV, ACD). Confirmar.
- **T11** `b.capa` (C47, largura colaborante da capa): qual valor usar? Modelo tem 40. A T1 mostrou que H47
  (informativo) = `bf + 20·a` (a = trecho de M+ em m) = limite da NBR 6118 (0,10·a de cada lado); na viga do
  modelo, 235 cm. Usar 40 fixo, o máximo da norma, ou outro critério?
- **T12** `hc` (C42): pela geometria é um "pescoço" de largura bw acima da mesa (reduz hs). Confirmar e dizer
  quando ≠ 0 (o catálogo não tem).
- **T13** Engastamento `eng.e`/`eng.d`: usado na prática? De onde vem (padrão 0)?
- **T14** ~~Cargas pontuais~~ → **respondida pela T1**: o bloco AK85:BB93 não influencia nenhuma saída (e está
  quebrado com #REF!). A VP-T não tem cargas pontuais. Confirmar que não precisa.
- **T15** Faixa da regra R2 na T = `H223 − 10 ≤ C228 ≤ H223 + 10`? A T1 confirmou que C228/H223 são as mesmas
  grandezas da VP-L (σinf ELS-D e −fctf·10), e que E228 (≥ 0) e J228 (≥ H223) são as verificações substituídas.
- **T16** Ø permitidos: barra até 32? cam 3 de cordoalha Ø15,2 (o modelo traz)? barra superior 2Ø12,5 ou 2Ø10?
- **T17** Custo (C352, tabela CA, frete C354): ignorar na escolha, como na L?
- **T18** **PP da LP26,5: 370 kgf/m² na VP-T × 340 na VP-L.** Qual vale? (cada motor segue a sua planilha;
  a VP-L não será mexida sem decisão explícita.)
- **T19** Engaste C71/C72: é 0/1 ou um grau (0–1)? Momento de engaste só com 1,4·(g3+q), /8 ou /12.
- **T20** Montagem: limite σinf C205 = 0 (VP-L usa −fctf·10·fck.mt/fck). Intencional?
- **T21** Outras fórmulas suspeitas da T1 (C122, C123, C271×C290, C291, C323, C337) — lista em docs/02-planilha-VPT.md.

Regras (vale igual à VP-L?)
- **T4** R1/R10 troca de seção: sobe só hinf mantendo bw e mesa? Pode trocar bw? Pode reduzir? Há "T estendida"?
- **T5** R2 faixa `C143 = H140 ± 10` — mesmas células de verificação?
- **T6** R3 limite por camada (bw 25 → 4/5/4; 30 → 6/7/6; 40 → 8/9/8; 50 → 10/11/10)?
- **T7** R5/R6/R7: só cordoalha Ø12,7? barras ys 5/12/18? superior 2Ø9,5 + 2Ø10 ou armadura própria da mesa?
- **T8** R8 tetos 200/160/40 kg/m³?

Revit
- **T9** Nome da família T e parâmetros (há parâmetro de altura da mesa?).
- **T10** Nome do tipo novo gravado — `T{h}-{bw}x{hinf}cm-{marca}`?

## Fases
| Fase | Entrega | Depende de |
|---|---|---|
| T0 Preparação ✅ | `tests/recalcular.py` + `validar_excel.py --recalculador` (Excel COM ou LibreOffice) | — |
| T1 Mapeamento ✅ | `docs/02-planilha-VPT.md` (entradas, fórmulas, verificações, nomes definidos) + **diff com a VP-L** | arquivo 1 |
| T2 Motor Python ✅ | `engine/vpt_engine.py` célula a célula; 40 casos recalculados → `tests/golden/vpt_casos.json` (erro ~1e-12) | T1 |
| T3 Pendências ✅ (respondidas pelo usuário) | fórmulas suspeitas + perguntas de detalhamento em docs/05 | T2 |
| T4 Comparação app | motor VP-T do app × golden → docs/07 | arquivo 3 |
| T5 Otimizador Python ✅ | `engine/vpt_otimizador.py` + golden | respostas T4–T8 |
| T6 Porte C# ✅ | `MotorVPT.cs` + `OtimizadorVPT.cs`, paridade 1e-9 | T5 |
| T7 Revit | leitura, janelas, gravação | arquivo 4, T1–T3, T9, T10 |

## Arquitetura (proposta)
Leitura, UI e gravação no Revit hoje são específicas da L (assento, laje de um lado, desenho da L).
Generalizar **na T7**, com duas tipologias reais em mãos — não antes. I e R já entram no formato
genérico. Cada motor continua separado e fiel à sua planilha.

## Ambiente (PC de casa, 2026-11-26)
- .NET SDK 10.0.302 (compila net8.0), Python 3.14.4 (`.venv` criado), Revit 2025 instalado.
- **LibreOffice não instalado; Excel 16 instalado** → motivo da fase T0.
- Build + 55 pytest + 182 xUnit OK; add-in instalado via `build.ps1`.

## Registro de andamento
- 2026-11-26 — plano criado; aguardando arquivo 1 e respostas T1–T10.
- 2026-11-26 — planilha VP-T recebida; leitura inicial registrada acima; dúvidas T11–T17 acrescentadas.
  Roteiro detalhado das etapas T0–T7 no PROMPTS.md ("Fase 1b"). Próximo: etapa T0.
- 2026-11-26 — **T0 concluída**: `tests/recalcular.py` (Excel COM / LibreOffice). VP-L no Excel: motor × Excel
  3,8e-15; Excel × golden do LibreOffice 5,0e-15; 0 diferenças. Próximo: **T1** (mapeamento da planilha VP-T).
- 2026-11-26 — **T1 concluída**: `docs/02-planilha-VPT.md` (entradas, tabelas, cadeia de cálculo, 15 verificações,
  fórmulas mortas, diff com a VP-L, suspeitas). Ferramenta `tests/mapear_planilha.py` (grafo de dependências):
  2551 fórmulas, 2092 vivas, 459 mortas. T14 respondida (sem cargas pontuais); novas dúvidas T18–T21.
  Regra do usuário registrada: **VP-L intocável** (CLAUDE.md). Próximo: 🔶 revisão do docs/02-planilha-VPT.md, depois **T2**.
- 2026-11-27 — respostas T1–T21 registradas (tabela acima; regras em docs/03 §VP-T). Falta **T7b** (cabo superior)
  e rodar a T9 no Revit. Ponte MCP própria criada e instalada (`ferramentas/revit-mcp`); **Fluxor proibido**.
- 2026-11-27 — T7b respondida (2Ø9,5 com protensão). **T9 feita** pela ponte `cassol-revit` (1º uso real: ok) —
  família, tipos e parâmetros acima. Todas as dúvidas T1–T21 fechadas. Próximo: **T2**.
- 2026-11-27 — **T2 concluída**: `engine/vpt_engine.py` + `tests/validar_excel_vpt.py` + goldens `vpt_casos.json`/
  `vpt_motor_completo.json`; 40 casos no Excel 16 → 10 040 valores, 0 diferenças, erro máx. 7e-14 (detalhes em
  docs/02-planilha-VPT.md §Motor e validação). Trava `tests/test_vpl_intocavel.py` (hash de 15 arquivos da VP-L).
  154 pytest + 182 xUnit. Próximo: **T3** (pendências com exemplos numéricos) → T5 (otimizador; regras já respondidas).
- 2026-11-27 — **T3** registrada como feita (todas as dúvidas respondidas pelo usuário; regras RT1–RT10). **T4** fica para
  o PC da empresa (precisa de `calcvigas-main/`). **T5 concluída**: `engine/vpt_otimizador.py` (independente do da L)
  + `tests/gerar_golden_otimizador_vpt.py` → `tests/golden/otimizador_vpt_casos.json` (20 casos: 15 passam, 5 não —
  bw 25 leve pela faixa (T22), bw 25/50 pesados, capa inválida) + `tests/test_vpt_otimizador.py`. Modelo Revit V02
  (T45-40x25, vão 6,22): passa na própria seção, 6Ø12,7 + 2Ø16, MRU/Msd 1,11. 174 pytest + 182 xUnit.
  Próximo: 🔶 conferir 2–3 resultados contra planilha à mão (precisa das planilhas reais da obra) → **T6** (porte C#).
- 2026-11-27 — **T6 concluída**: `src/Cassol.Dimensionamento.Core/Vigas/VPT/` (TabelasVPT, EntradaVPT, ResultadoVPT,
  MotorVPT, OtimizadorVPT — arquivos novos; nenhum arquivo da L tocado; catálogo T lido do JSON bruto, sem mexer em
  CatalogoSecoes.cs). Paridade: motor **idêntico bit a bit ao Python** (40 casos, erro 0), × Excel 7e-14; otimizador
  20/20 com o golden. Tempo C#: vigas que passam 0,02–0,7 s; pior caso (bw 50, nada passa, 9 seções) 1,2–1,8 s
  (Python ~43 s). **292 xUnit** (182 L + 110 T) + 174 pytest. Próximo: **T7** (Revit) — começa por proposta de
  arquitetura em docs/06 para aprovação (generalização L+T sem mudar resultado da L).
- 2026-11-27 — **T7a e T7b concluídas** (docs/06 §Andamento da T7): leitura/entradas/pior caso/resumo/gravação da T no
  Core (8 testes) e no Revit (leitor, gravador, janelas com desenho da seção T, roteador do botão único). Só `App.cs` e o
  `.csproj` mudaram fora da pilha nova. Trava da L ampliada (41 arquivos). 200 pytest + 300 xUnit.
  Próximo: **T7c** 🔶 — instalar com o Revit fechado e testar no rvt-exemplo (V02 com LP26,5 | LP20).
- 2026-11-27 — Pedido do usuário: um botão dimensiona **todas** as vigas (L e T) numa tela com **abas L | T**; separação
  exigida é só dos motores. Implementado (docs/06 §Revisão): `DimensionarTodasCmd`, `UI/Unificada/*`, leitura do modelo
  inteiro sem seleção, Aplicar único. 200 pytest + 300 xUnit. Próximo: 🔶 instalar (Revit fechado) e testar.
- 2026-11-27 (fim da sessão no PC de casa) — **Próximos passos:** 🔶 T7c (testar no Revit o botão único com abas L | T:
  resultados da L iguais aos de antes, V02 na aba T, Aplicar + Ctrl+Z numa cópia); conferência à mão com planilhas reais de
  viga T (`planilha_mao/`); T4 (comparar com calcvigas-main) no PC da empresa; no PC da empresa rodar
  `.venv\Scripts\python -m pip install -r requirements.txt` e `ferramentas\revit-mcp\instalar.ps1` (Revit fechado). Depois: fase I.
- 2026-12-03 — **T7c ✅** testada no Revit pelo usuário. Fase I iniciada (docs/09-plano-VPI.md).
- 2026-12-03 — **T4 ✅** comparação com o app antigo feita pelo usuário (informado no chat, sem divergências relatadas).
