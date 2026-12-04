# Memoriais de cálculo (etapa 8, prefixo ME)

Iniciado 2026-12-04 (PC de casa). Etapa adiada desde 2026-11-26 para depois das lajes; vale para todas as tipologias.

## Decisões do usuário (2026-12-04)
| # | Decisão |
|---|---|
| ME1 | **Formato:** a **própria planilha Cassol preenchida** (plano original da etapa 8): para cada marca, cópia da planilha da tipologia com as entradas da solução final; ao abrir no Excel as fórmulas recalculam. |
| ME2 | **Botões nos dois lugares:** (a) botão "Memorial" nas janelas do "Dimensionar vigas" (abas L/T/I/R) e do "Dimensionar lajes" — usa a solução que está na tela, com as entradas editadas; (b) botão próprio "Gerar memoriais" na aba Cassol — lê o modelo e redimensiona com as entradas padrão. |
| ME3 | **Escopo:** todas as tipologias implementadas — L, T, I, R (planilha da L) e lajes LP. |
| ME4 | **Resumo geral:** uma planilha com uma linha por marca (tipologia, seção, vão, laje, armaduras, taxas, PASSA/NÃO PASSA). |
| ME6 | **Nome dos arquivos (usuário, 2026-12-04):** viga `VIGA XX - VPX YYXZZ.xlsx` (XX = número da marca, V05 → 05; VPX = VPL/VPT/VPI/VPR; YY = largura da base — bw, na I a mesa inferior —; ZZ = altura total pré-moldada; convenção da planilha recebida `VIGA 01 - VPI 50X90` = I3-90x50). Laje `LAJE XX - LPXX SCXXXX LMÁX=XX,XXM.xlsx` (LMÁX = vão de cálculo, maior vão da marca; ex. `LAJE 01 - LP26,5 SC2000 LMÁX=07,80M.xlsx`) — já aplicado ao motor atual e mantido quando entrar o motor com continuidade/alvéolos (J13/J14). Nome repetido → " (2)". |

## Como funciona (desenho)
- **Planilhas-modelo** (as mesmas de `referencias/`, embutidas no add-in): VP-L `VIGA_00 - VPL_00X00.xlsx` (aba VP-L; também a R),
  VP-T `VIGA 00 - VPT 00X00.xlsx`, VP-I `VIGA 01 - VPI 50X90.xlsx`, LP `LAJE 01 - LP26,5 SC2000 LMÁX=07,80M.xlsx` (Plan1).
- **Células de entrada** = exatamente as que os validadores escrevem (`tests/validar_excel*.py`, conferidas em 40 casos no
  Excel cada): L/R C2–C7, C10, C15, C29–C34, C39/F39/G39/H39, C44:F45 (pontuais), C47, B81 (uso), D96:E98 + D101:E101
  (cordoalhas), C103, C109, C112, H128, C148:E150 + D153:E153 (barras), C243; T e I conforme `validar_excel_vpt/vpi.py`;
  LP L3 (SC), L4 (vão), L5 (capa).
- **Escrita sem biblioteca externa** (`Core/Memorial/PlanilhaXlsx.cs`: ZIP + XML): troca só o valor das células de entrada,
  preserva formatação, fórmulas, gráficos e validações; marca `fullCalcOnLoad` para o Excel recalcular ao abrir (os valores
  em cache da cópia ficam velhos até abrir no Excel). Evita conflito de DLL com o Revit.
- **Aba extra "Plugin"** em cada memorial: obra, marca, peças, data, versão, seção/armadura escolhidas, avisos e o que a
  planilha **não** representa (ex.: cargas pontuais da T/I são extensão do plugin — docs/02-planilha-VPT/VPI §Extensão).
- **Resumo** `Resumo memoriais.xlsx` (gerado do zero, mesma técnica).
- Saída: pasta escolhida pelo usuário (padrão: `Memoriais <data>` ao lado do .rvt); nomes conforme ME6.

## Detalhes de implementação
- Marcas **NÃO PASSA** também geram memorial (melhor tentativa), com observação na aba Plugin; pendentes/erro ficam fora (listadas).
- T/I com **cargas pontuais** (extensão do plugin): a planilha não tem onde pô-las → observação "NÃO representadas" na aba Plugin.
- Lajes: observação de continuidade/alvéolos (J13/J14 standby). R: planilha da L com a linha de laje "0".
- Os testes pesados de memorial rodam na coleção sem paralelismo (`ColecaoPesadosR`) para não derrubar o teste de tempo da L.
- **A planilha LP (`referencias/LAJE 01 - LP26,5 …xlsx`) passou a ser necessária para compilar** (recurso embutido) — tem que estar no git.

## Aceite
Memoriais gerados pelo C# para os casos dos goldens, recalculados no Excel (`tests/recalcular.py`), batem com os goldens
(mesmas células comparadas pelos validadores). 🔶 Usuário abre 2 memoriais de cada tipologia no Excel e confere.

## Fases
| Etapa | Entrega | Estado |
|---|---|---|
| ME0 | este plano | ✅ 2026-12-04 |
| ME1 | Core `Memorial/PlanilhaXlsx.cs` (escrita de células + aba nova + xlsx do zero; caminho rápido em texto: a planilha T/I tem 18 MB de XML → ~0,45 s por memorial T/I) | ✅ 2026-12-04 |
| ME2 | Core `Memorial/Memoriais.cs` (células por tipologia L/R/T/I/LP + aba Plugin + resumo) + `MemoriaisTests` (7) + **validação no Excel 16** (`tests/validar_memorial.py`): **200 memoriais (40 por tipologia), 23.520 células, 0 diferenças, erro máx. 5e-15** | ✅ 2026-12-04 |
| ME3 | Revit `Memorial/MontadorMemoriais.cs` + `ExportadorMemoriais.cs`: botão **"Exportar memorial"** habilitado na janela do Dimensionar vigas (abas L/T/I/R) e novo na do Dimensionar lajes; pasta escolhida → "Memoriais AAAA-MM-DD HHMM" | ✅ código 2026-12-04 |
| ME4 | `Comandos/GerarMemoriaisCmd` — botão **"Gerar memoriais"** (painel novo "Memoriais"): lê vigas + lajes, dimensiona com as entradas padrão numa janela de progresso, grava (não altera o modelo) | ✅ código 2026-12-04 |
| ME5 | teste do usuário no Revit/Excel (abrir 2 memoriais de cada tipologia; conferir a aba "Plugin" e o resumo) | 🔶 próxima |
