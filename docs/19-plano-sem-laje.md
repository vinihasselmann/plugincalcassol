# Viga sem laje (laje "0") — plano de ataque (2026-12-08)

Pedido do usuário (2026-12-08): uma viga trocada de J para **I** dá ERRO porque a janela obriga a escolher a laje; nesse caso não
há laje e as cargas entram à mão nas cargas distribuídas. Permitir **"0"** em Modelo, vão da laje, revestimento e acidental em
todas as vigas, calculando mesmo sem cargas de laje.

## Levantamento
- As **planilhas já têm a linha "0"** (PP 0, H 0, apoio 0) no menu do Modelo: VP-T `N66:Q66`, VP-I `N62:Q62`, VP-L `O37:Q37`.
  O PROCV é aproximado, então o número 0 cai nessa linha. Ou seja, não é preciso "corrigir" fórmula nenhuma, só deixar
  nossos motores aceitarem a linha que a planilha já tem.
- **R**: já aceita (`engine/vpr_engine.py` tem `"0"` e a R vem sem laje por padrão).
- **J**: não tem laje (a carga é a cobertura), então não se aplica.
- **T e I**: `LAJES_T`/`LAJES_I` não têm a linha "0". Teste rápido acrescentando `"0": (0, 0, 0)`, um lado e dois lados sem laje
  com vão/rev./acidental 0: o cálculo roda sem NaN (T: Msd 87,6 / 10,9; I: Msd 112,7 / 11,7 tf·m).
- **L**: o motor é intocável (regra inviolável). O motor da R é a cópia validada da L **com** a linha "0".
- Janela: `EditorEntradasT/I.Validar` exige "escolha a laje do lado …" quando o lado é manual (peça de borda).
- Cargas distribuídas digitadas: só a I tem (M2). A T não tem.

## Fases
| Fase | O quê | Arquivos |
|---|---|---|
| SL0 | Plano + decisões (este doc) | docs/19 |
| SL1 | Motores Python T e I: acrescentar `"0": (0, 0, 0)` nas tabelas de laje. Os goldens atuais não mudam (laje "0" nunca aparece neles). | `engine/vpt_engine.py`, `engine/vpi_engine.py` — ✅ 2026-12-08: linha "0" primeiro (ordem da planilha); validadores sorteiam só entre as LP (40/40 casos antigos idênticos); `tests/test_sem_laje.py` (5); pendência SL-d (T, hc > 0 com um lado sem laje) em docs/05 |
| SL2 | Validação no Excel: 20 casos T + 20 casos I com laje "0" (um lado / dois lados, vão/rev./acd 0, capa 0 e > 0) → 0 diferenças; goldens novos `vpt_sem_laje_casos.json` / `vpi_sem_laje_casos.json` | `tests/validar_excel_vpt.py`/`vpi.py` (modo novo), `tests/test_vpt*.py`/`test_vpi*.py` — ✅ 2026-12-08 (§SL2) |
| SL3 | Otimizadores T/I com laje "0": conferir candidatas, assento, capa e largura colaborante (be/bd = 0); golden do otimizador com 2–3 casos sem laje | `engine/vpt_otimizador.py`, `engine/vpi_otimizador.py` — ✅ 2026-12-09 (§SL3) |
| SL4 | Porte C#: tabelas `TabelasVPT/VPI` + testes contra os goldens novos (1e-9) | `Core/Vigas/VPT`, `Core/Vigas/VPI` — ✅ 2026-12-09 (§SL4) |
| SL5 | Janela T/I: "0 (sem laje)" no combo Modelo; vão/rev./acd aceitam 0; lado manual sem laje deixa de ser erro (vira "sem laje"); se os dois lados forem "0", aviso "sem laje — só peso próprio, parede e cargas digitadas"; botão "Sem laje" ao lado de "Usar a mesma laje do outro lado" | `EntradasMarcaT/I.cs`, `VmEntradasT/I.cs`, `PainelEntradasT/I.xaml` — código ✅ 2026-12-09 (§SL5) — ✅ testado no Revit 2026-12-09 (SL8) |
| SL6 | Integração: memorial escreve 0 numérico em C67/C68 (T) e C63/C64 (I), como a R (✅ 2026-12-09, §SL6 — partes 1 e 2); Compatibilizar assento e SOLIDARIZAÇÃO ignoram lado sem laje; gravação inalterada | `Memoriais.cs`, `Core/Compatibilizar` |
| SL7 | L sem laje (só se aprovado — ver dúvida SL-a) | — |
| SL8 | Testes completos + trava da L + build + teste do usuário no Revit | — |

## SL2 — validação no Excel (✅ 2026-12-08)
- Modo `--sem-laje` em `tests/validar_excel_vpt.py` / `validar_excel_vpi.py` (sementes 211 / 213; casos 1…40 do sorteio normal +
  variante `i % 4`: 0 = os dois lados "0" e capa zero, 1 = direita "0", 2 = esquerda "0", 3 = os dois lados "0" com capa;
  lado sem laje com vão/rev./acd 0; I com cargas distribuídas digitadas em metade dos casos sem laje). Laje "0" vai para a
  planilha como **número 0** (é o que o menu da planilha tem).
- Excel 16: **T 40 casos, 10 040 valores, 0 diferenças (2e-15); I 40 casos, 9 680 valores, 0 diferenças (9e-15).**
  Goldens `tests/golden/vpt_sem_laje_casos.json`, `vpt_sem_laje_motor_completo.json`, `vpi_sem_laje_*` + testes em
  `tests/test_sem_laje.py`.
- **Ajuste no motor (T e I):** `C217 = C216 − C200` (T) e `C210 = C209 − C193` (I) passaram a usar `_sub_excel` (a regra do
  Excel para subtração de números quase iguais, já usada no motor). Sem laje o momento de serviço ≈ o da fase pré-moldada e o
  Excel devolve 0 exato; o motor dava ±1e-15 (64 + 48 células). Os 40 + 40 casos antigos continuam **bit a bit iguais**
  (`vpt/vpi_motor_completo.json`). **A SL4 (C#) precisa replicar isso.**
- **SL-e — T sem laje dos dois lados com capa 0:** a própria planilha quebra (a.cap = C109 = 0 → E109, C112, C113 e as
  tensões de serviço C218:J228 em #DIV/0!; a I não tem esse problema). Proposta = "capa zero" como o CORD_ZERO: capa
  **0,001 cm** (`CAPA_ZERO_T`) — com ela a planilha calcula (10 dos 40 casos validados usam esse valor) e as cargas não mudam
  na prática. Afeta a decisão SL-b na T: com os dois lados "0", a capa automática da T seria 0,001 (mostrada como 0).
  **Aprovada pelo usuário em 2026-12-09.**

## SL3 — otimizadores (✅ 2026-12-09)
- **Nada nas regras depende da laje** (candidatas por bw/b, camadas, faixa RT2/RI2, tetos): a laje "0" só entra no motor. A T
  força hc = 0 (RT9), então a SL-d não aparece no otimizador.
- **SL-e no otimizador da T:** com os dois lados "0" e capa 0, `dimensionar_t` calcula com `CAPA_ZERO_T` = 0,001 cm (constante
  em `engine/vpt_engine.py`, como o `CORD_ZERO_T`) e põe o aviso `AVISO_CAPA_ZERO_T`. `res.entrada.capa` sai 0,001 (o memorial
  escreve esse valor — a planilha precisa dele). Um lado só sem laje, ou capa > 0: capa intocada. A I não precisa (capa 0 calcula).
- **SL-c no motor Python da T (adiantada):** `EntradaVPT.sc_g1/sc_g2/sc_q` (tf/m, extensão nossa — a planilha T não tem as
  células), mesma convenção da I: g1 → C121, g2 → C123, q → C125. Padrão 0 = cálculo de antes bit a bit (goldens T intactos).
  O memorial da T não tem onde escrever essas cargas (como as pontuais) — tratar na SL6 (aviso).
- **Golden novo** (arquivos próprios; os goldens antigos não mudam): `tests/gerar_golden_otimizador_sem_laje.py` →
  `tests/golden/otimizador_vpt_sem_laje.json` (3 casos: dois lados "0" capa 0 + cargas → T45/25x40 com capa 0,001; dois lados
  "0" capa 5; um lado "0" bw 30) e `otimizador_vpi_sem_laje.json` (3 casos: o caso do usuário — I sem laje, capa 0, cargas
  digitadas → I1-70x40; capa 10; um lado "0" → I4-100x40). Todos passam. Testes em `tests/test_sem_laje.py` (paridade,
  capa simbólica, SL-c).
- **A SL4 (C#) precisa portar:** linha "0" das tabelas, `_sub_excel` em C217/H217 e C210/H210, `CAPA_ZERO_T` + aviso no
  OtimizadorVPT, `sc_g1/sc_g2/sc_q` na EntradaVPT C#; testes contra `vpt/vpi_sem_laje_*` e `otimizador_vpt/vpi_sem_laje.json`.

## SL4 — porte C# (✅ 2026-12-09)
- `TabelasVPT/VPI.Lajes` com a linha `"0"` (primeira, como a planilha); `TabelasVPT.CapaZero = 0,001`.
- `MotorVPT`: `ScG1/ScG2/ScQ` (EntradaVPT) em C121/C123/C125; `SubExcel` em C217/H217. `MotorVPI`: `SubExcel` em C210/H210.
- `OtimizadorVPT.Dimensionar`: dois lados "0" e capa 0 → capa `CapaZero` + `AvisoCapaZero` (texto igual ao Python).
- `EditorEntradasT/I.ModelosLaje` **ainda sem o "0"** (o combo ganha "0 (sem laje)" na SL5, junto com a validação).
- `Core.Tests/SemLajeTests.cs` (169): T 40 casos Excel + 40 motor Python, I 40 + 40, otimizadores 3 + 3 (igual ao golden, inclusive
  avisos e capa usada), linha "0", capa simbólica, SL-c. Golden I do otimizador sem laje passou a gravar `b_capa` 40 na entrada.
- Suítes: **1 252 pytest + 1 472 xUnit** (1 falha só de tempo — `OtimizadorVPLTests.Pior_caso…< 1 s` com a máquina carregada;
  sozinho passa). Goldens antigos e trava da L intactos.

## SL5 — janela T/I (código ✅ 2026-12-09)
- **Combo Modelo** (T e I): `"0"` primeiro (= sem laje; coluna "Modelo (0 = sem)"). Continua editável só no lado informado à
  mão (peça de borda / viga sem laje no modelo) — lado detectado no modelo não muda.
- **Escolher "0"** zera vão, revestimento e acidental do lado (editáveis depois); **os dois lados "0" → capa 0** (SL-b, editável;
  na T o cálculo usa 0,001, SL-e). Situação do lado = "sem laje".
- **Botão "Sem laje"** (ao lado de "Usar a mesma laje do outro lado"): todos os lados informados à mão viram "0".
  Núcleo testável: `EditorEntradasT/I.SemLajeNosLadosManuais`.
- **Validação:** vão/revestimento/acidental aceitam 0 (só negativos são erro); lado vazio pede "LPxx, ou 0 = sem laje".
- **Avisos do cenário:** "sem laje nos dois lados — só peso próprio, capa, parede e cargas digitadas"; "lado X sem laje";
  "laje LPxx com vão 0 — não carrega a viga". O aviso "informada à mão" não aparece para o lado "0".
- **T — cargas distribuídas SC-G1/SC-G2/SC-Q** (SL-c) na janela, abaixo do b.capa (como na I) + aviso "extensão do plugin".
- Desenhos T/I: lado "0" desenhado como sem laje (`EspessuraNominal("0")` não é chamado).
- **SL-d** não aparece no plugin: o otimizador da T usa hc = 0 sempre (RT9).
- Testes: `Core.Tests/JanelaSemLajeTests.cs` (5: T sem laje nenhuma + botão + cargas → capa simbólica no cálculo; T de borda com
  um lado "0" mantém a capa; zeros aceitos/negativos não; I = caso do usuário passa com capa 0). **1 477 xUnit**, todos passando.

## SL6 — memorial (parte 1 ✅ 2026-12-09)
- **Teste do usuário (2026-12-09)**, `referencias/teste/VIGA 01 - VPI 40X100.xlsx` (memorial) e `... -mao.xlsx` (à mão), V01 da obra
  30.362-01, I3-100x40 sem laje, 7 peças:
  - **Memorial com #N/D:** a laje "0" ia como TEXTO em C63/C64 → PROCV sem resultado. Corrigido: `Memoriais.Laje()` grava o
    **número 0** na T (C67/C68) e na I (C63/C64), como a R. O memorial do usuário com 0 numérico, recalculado no Excel 16, dá
    exatamente o plugin (C221 −0,64; taxa CA 102,36; taxa CP 47,47).
  - **Planilha à mão ≠ plugin:** o motor com as entradas da planilha à mão reproduz o Excel à mão exatamente (C221 −33,72;
    CA 106,39; CP 46,13) — a diferença é só de entradas: SC-G2/SC-Q 0,685/0,611 à mão × 0,342/0,306 digitados no plugin
    (Msd 136 → 166 tf·m, MRU/Msd 1,19 → 0,98 — sozinho explica quase tudo); ba 11 à mão × 10 do catálogo I3-100x40;
    b.capa 170 (padrão da planilha) × 40 (RI9); capa 0,001 × 0; ys 4/8/15 × 5/12/18; vão 16,17 × 16,175 (efeito mínimo).
- Testes do memorial com os goldens sem laje (`vpt/vpi_sem_laje_casos.json`); export para o Excel com numeração contínua por
  tipologia. **Excel 16: 80 memoriais sem laje, 21 120 células, 0 diferenças.**

## SL6 — parte 2 (✅ 2026-12-09)
- **Memorial da T com SC-G1/G2/Q** (a planilha T não tem as células): observação na aba Plugin "Cargas distribuídas consideradas
  pelo plugin e NÃO representadas nesta planilha…" (`Memoriais.CargasDistribuidasT`) — mesmo padrão das cargas pontuais T/I
  (nenhuma fórmula da planilha é alterada). Sem laje nos dois lados com capa 0,001: observação da capa simbólica
  (`Memoriais.CapaSimbolicaT`).
- **Compatibilizar assento:** já tratava peça sem laje LP ("nenhuma laje LP detectada — altura não muda"; peças sem laje não
  pesam no valor) — nada a mudar. **SOLIDARIZAÇÃO-Largura** = bw (T) / ba (I) independe da laje (CA7) — continua igual.
- **Gravação** ("Aplicar" do Dimensionar vigas): `Escrita` T/I não usa a laje — nada a mudar.
- Teste `MemoriaisTests.T_sem_laje_grava_zero_numerico_e_observa_cargas_SC_e_capa_simbolica`.
- Próxima: **SL8** — teste do usuário no Revit (T sem laje com SC-G1/G2/Q; I já testada).

- **SL-a:** a viga **L exige laje** (L sem laje = modelar como R). SL7 cancelada.
- **SL-b:** sim. Com os dois lados "0", a capa vira 0 automaticamente (editável).
- **SL-c:** sim. A T ganha cargas distribuídas digitadas (g1/g2/q, extensão do plugin como as pontuais), entrando na SL5/SL4.

## Dúvidas (respondidas acima)
- **SL-a — viga L sem laje.** O motor da L não pode mudar. Opções: (1) L com laje "0" calcula pelo motor da R, que é a cópia da
  L com a linha "0" e dá os mesmos números da L para as outras lajes; a seção fica a modelada, porque o catálogo da L depende
  da laje (R1); (2) L sempre exige laje (uma L sem laje deveria ser modelada como R). Recomendação: (2), mais simples e coerente.
- **SL-b — capa sem laje.** A capa sobre a viga continua entrando (C46 / (hs + capa)·bf). Quando os dois lados forem "0",
  propor capa = 0 automaticamente (editável)?
- **SL-c — T sem cargas distribuídas.** A I tem cargas distribuídas digitadas e a T não. Acrescentar g1/g2/q distribuídos na T
  (extensão do plugin, como as pontuais)? Sem isso, uma T sem laje só leva peso próprio, parede e pontuais.
