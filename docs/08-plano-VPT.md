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

## Dúvidas (respostas da engenharia vão para docs/05 e docs/03)
Sobre a peça (T1–T3 respondidas pela planilha — só confirmar)
- **T1** ~~Uso da T~~ → planilha: lajes LP dos dois lados apoiadas em cima da mesa. Confirmar.
- **T2** ~~h_mesa~~ → `h.3` é a mesa do pré-moldado (10/15/20 do catálogo); laje + capa ficam por cima.
  Confirmar que o `h` do nome `T{h}/{hinf}x{bw}` é a altura pré-moldada (h.1 + 10 + h.3).
- **T3** ~~Cargas~~ → duas lajes independentes (modelo, vão, REV, ACD). Confirmar.
- **T11** `b.capa` (C47, largura colaborante da capa): qual valor usar? (modelo tem 40; H47 calcula o máximo)
- **T12** `hc` (C42): o que é e quando ≠ 0?
- **T13** Engastamento `eng.e`/`eng.d`: usado na prática? De onde vem (padrão 0)?
- **T14** Cargas pontuais (AK85): ainda são usadas? A planilha parece não ligá-las ao cálculo.
- **T15** Faixa da regra R2 na T = `C228` × `H223 ± 10`?
- **T16** Ø permitidos: barra até 32? cam 3 de cordoalha Ø15,2 (o modelo traz)? barra superior 2Ø12,5 ou 2Ø10?
- **T17** Custo (C352, tabela CA, frete C354): ignorar na escolha, como na L?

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
| T0 Preparação | `tests/validar_excel.py` aceita **Excel (COM)** além do LibreOffice | — |
| T1 Mapeamento | `docs/02-planilha-VPT.md` (entradas, fórmulas, verificações, nomes definidos) + **diff com a VP-L** | arquivo 1 |
| T2 Motor Python | `engine/vpt_engine.py` célula a célula; 40 casos recalculados → `tests/golden/vpt_casos.json` (erro ~1e-12) | T1 |
| T3 Pendências | fórmulas suspeitas + perguntas de detalhamento em docs/05 | T2 |
| T4 Comparação app | motor VP-T do app × golden → docs/07 | arquivo 3 |
| T5 Otimizador Python | `engine/vpt_otimizador.py` + golden | respostas T4–T8 |
| T6 Porte C# | `MotorVPT.cs` + `OtimizadorVPT.cs`, paridade 1e-9 | T5 |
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
