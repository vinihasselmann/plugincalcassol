# Plano — separar viga J × telha W, botão da telha W, entradas gravadas no projeto (2026-12-09)

Pedido do usuário (2026-12-09): (1) a J não deve ter as entradas da telha W — a J recebe lajes como a L/T, cargas distribuídas e
pontuais; (2) a telha W ganha botão, janela e memorial próprios ("o motor já está pronto, é só separar da J"); (3) as entradas
digitadas na janela se perdem ao fechar — gravar no projeto e, quando a W estiver pronta, preencher automaticamente as cargas das
vigas que recebem W (editável).

## Decisões / respostas registradas (2026-12-09)
- **CL6** (aba J no Revit): funciona. **JA5 / JK2** (alvéolos / continuidade das lajes): funcionaram.
- **QC12–QC15** (calha J): aceitas como propostas (bf.eq = bf; verificação hidráulica; geometria mínima parede 8 / maciço 25;
  ordem largura → altura).
- **SL-d**: elementos moldados in loco não entram no plugin (hc = 0 sempre) — pendência fechada.
- **ME5** (memoriais): ainda não testado.
- Faixa σinf da I (RI2): fica na janela de **resultados** ("Dimensionar vigas" → depois de Dimensionar), aba **I**, bloco
  "Configuração do otimizador": "Faixa σinf C221 (kgf/cm²): de [−10] a [10]" (`PainelDimensionamentoI.xaml`). Hoje vale só na
  sessão (não é salva) — entra na fase P (persistência).

## O que existe hoje da "telha W" (levantamento)
- `referencias/REAÇÃO - TERÇAS W.xlsx` **não dimensiona a W** (sem armadura/taxas): calcula a **reação por metro** que as terças W
  passam para a viga de apoio — peso W × 1,25/3 + telha metálica, sobrecargas permanentes (8 + 20 + 10 + 20 kgf/m²), acidental
  (25 kgf/m²), × vão da W / 2, para 1 ou 2 lados — e traz a tabela de **vão máximo** por tipo (W37 160 kgf/m² até 20 m;
  W53 195 até 21 m; W53E 210 até 25 m).
- Esse cálculo está **dentro** do motor/planilha da J (`engine/vpj_engine.py`, planilha VPJ K38:K48) + a detecção geométrica das
  W apoiadas (`Revit/VPJ/LeitorVigasJ.cs`).

## Fases
| Fase | Entrega |
|---|---|
| **W0** | Respostas das dúvidas abaixo (DW1–DW5) |
| **W1** | Motor da W próprio: `engine/telha_w.py` (réplica da planilha REAÇÃO, célula a célula) + checagem de vão máximo/sugestão de tipo; validação no Excel; golden; porte C# `Core/Telhas/MotorTelhaW.cs` — ✅ 2026-12-09: Excel 16 40 casos / 360 valores / 0 dif. (`tests/validar_excel_w.py`, golden `telha_w_casos.json`); `tests/test_telha_w.py` (45); `Core.Tests/TelhaWTests.cs` (42) |
| **W2** ✅ | Leitura da W no Revit: marcas `CASSOL-PREO-Viga-W` (tipo W37/W53/W53E, vão = moda de PEÇA-Comprimento, largura) + **apoios** de cada W (em que vigas ela apoia e de que lado — generalizar a detecção que hoje só olha as J, para L/T/I/R/J/U) |
| **W3** ✅ código, ✅ testado no Revit 2026-12-09 | Botão **"Dimensionar telhas W"** (painel Vigas): janela própria (entradas editáveis por marca: tipo, vão, peso, sobrecargas, acidental; resultado: reação 1/2 lados, vão ≤ máximo, sugestão de tipo); gravação no modelo conforme DW2 |
| **W4** ✅ código, ✅ testado no Revit 2026-12-09 | Memorial da W: planilha REAÇÃO preenchida por marca ("Exportar memorial" + "Gerar memoriais"), validação no Excel |
| **J1** | **Separar a J da W**: tirar da J o bloco da cobertura W (telha, lados, vão da terça, peso, largura/espaçamento, telha metálica, sobrecargas, acidental). A J passa a ter: canal + água no canal (RCL4, continua) + **lajes apoiadas** (2 lados, como a T: modelo LP ou 0, vão, revest., acidental, capa — DW3) + **cargas distribuídas SC-G1/SC-G2/SC-Q** (como a I) + pontuais (já tem). Planilha VPJ ajustada (é nossa) + motor + **revalidação no Excel (40 casos)** + goldens J regenerados; motor/planilha da L intocados — ✅ 2026-12-09 (detalhes abaixo) |
| **J2** ✅ código, ✅ testado no Revit 2026-12-09 | Janela/leitura/gravação/memorial da J com as entradas novas (lajes detectadas no modelo como na T) |
| **P1** ✅ código, ✅ testado no Revit 2026-12-09 | **Entradas gravadas no projeto** (DW4): tudo o que o usuário digita por marca (L/T/I/R/J/U/W e lajes LP) + configuração do otimizador (faixa da I, MRU/Msd, Ø) — gravado ao Dimensionar/Aplicar, recarregado ao abrir a janela (marca que sumiu do modelo é ignorada; campo vindo do salvo fica marcado, com "voltar ao valor do modelo") |
| **P2** ✅ código, ✅ testado no Revit 2026-12-09 | **Auto-preenchimento pela W**: vigas onde W apoia recebem SC-G1 = peso próprio W + telha, SC-G2 = sobrecarga permanente, SC-Q = acidental (× lados), com aviso "vindo das terças W …", editável (o valor digitado/salvo prevalece) |
| **U1** | Viga U (CL7): geometria do canal em degrau (DU1) → mesma rota da J (motor da J com canal da U) — código ✅ 2026-12-09 (§U1) |
| **SL8** | Teste da T sem laje no Revit (pendente) |

Ordem proposta: **W0 → W1 → J1 → W2/W3 → J2 → P1 → P2 → W4 → U1** (J1 antes da janela da W porque é ela que tira o bloco W da J;
a persistência antes do auto-preenchimento porque o valor salvo tem que prevalecer sobre o automático).

## J1 — feito (2026-12-09)
- **Planilha** `referencias/VIGA 00 - VPJ 00X00.xlsx` regenerada por `tests/gerar_planilha_vpj.py`: linha 39 = laje esquerda (a da L;
  E39 = (K43 + 1)·25), linha 41 = laje direita (nova), tabela de lajes O37:Q43 da L de volta (com a linha 0); bloco "CALHA E CARGAS"
  K38:K46 (canal, lado maior, água, **capa das lajes K43**, **SC-G1/SC-G2/SC-Q K44:K46**). C77/C78/E78/C79 = soma dos dois lados
  + SC (SC-G2 fora de E78, como na I) + água. Mapa completo em docs/02-planilha-VPJ.md.
- **Lajes só como carga, fórmulas da L** (vão/2 de cada lado); as parcelas da T sobre a largura do topo da viga (rev./acd × bf) não
  se aplicam — o topo da J é o canal.
- **Motor** `engine/vpj_engine.py` (EntradaVPJ: `laje_e/rev_e/acd_e/vao_laje_e`, idem `_d`, `capa_laje`, `sc_g1/sc_g2/sc_q`; saem
  `lados`, `telha`, `peso_w`, `larg_w`, `esp_w`, `telha_met`, `perm`, `cap`, `acd`, `vao_terca`). **Excel 16: 40 casos × 29 grandezas,
  0 diferenças (7,7e-15)**; golden `vpj_casos.json`. Otimizador: aviso de torção (RCL9) quando há **laje de um lado só**; golden
  `otimizador_vpj_casos.json` com 14 casos (reação da W37 20 m pelas SC, U com lajes dos dois lados, "0" com vão…).
- **C#** `Core/Vigas/VPJ` (MotorVPJ 40/40, OtimizadorVPJ = golden), leitura: a W detectada vira **SC-G1/SC-G2/SC-Q pela planilha
  REAÇÃO** (`MotorTelhaW`, cargas padrão; 2 lados = C23:C25) com aviso, editável — antecipa parte do P2 para a J não perder a carga
  da cobertura; lajes da J ainda **não lidas do modelo** (J2) → "0" + aviso. Janela: bloco "Lajes apoiadas" (esq./dir., modelo
  LP/0, vão, rev., acd, capa) + "Cargas distribuídas" (SC-G1/G2/Q); grade de resultados: coluna "Lajes / cargas", filtro por laje.
  Memorial J: células novas (laje "0" = número 0); `FormulaSobrescrevivel` vazio.
  Aceite dos memoriais no Excel 16 (todas as tipologias, `tests/validar_memorial.py`): **320 memoriais, 45 800 células, 0 diferenças**.
- Testes: 1 297 pytest + 1 521 xUnit, todos passando (trava da L intocada).

## W2/W3 — feito (2026-12-09; usuário aceitou as observações do J1)
- **Modelo real** (30.352-01, via ponte MCP): família `CASSOL-PREO-Viga-W` com 3 tipos — `W37-125x37cm_TELHA 01` (marca W01),
  `W53-125x53cm_TELHA 03`, `W53E-125x53cm_TERÇA 02` (marca W02, 142 peças, vão 2 434 cm). O parâmetro "Modelo" do W53E diz "W53" —
  o tipo vem do **prefixo do nome** (como na J). Os tipos têm geometria própria (abas, fundo, altura 37/53) → não dá para só renomear.
- **RW3 (aceita pelo usuário 2026-12-09):** quando o vão pede outro tipo, as peças da marca passam para um **tipo W já existente** no projeto cujo nome
  começa pelo tipo novo (vários → o mais usado; nenhum → não troca, aviso "carregue/crie o tipo"). A Marca de tipo passa a ser a do
  tipo de destino. Nada é gravado na W além do tipo (DW2).
- **Core** `Core/Telhas/LeituraW.cs`: `ApoiosTelhaW.Detectar` (a regra geométrica da J — ponta da W sobre o eixo, ≤ bw/2 + 30 cm,
  dentro do comprimento ± 30, fundo da W na cota do topo ± 30 — generalizada para **qualquer viga Cassol**; cada ponta apoia na viga
  mais próxima do eixo), `AgrupadorTelhasW` (marca; vão = moda de PEÇA-Comprimento por faixas de 10 cm; tipo mais frequente; avisos
  sem marca / sem apoio / apoio numa ponta só), `EditorEntradasW` (vão, tipo, peso vazio = tabela, cargas da REAÇÃO), `PlanoGravacaoW`
  (RW3). Testes `LeituraWTests` (7).
- **Revit** `Revit/Telhas/` (LeitorTelhasW: W da seleção ou do modelo inteiro + todas as vigas `CASSOL-PREO-Viga-*` do modelo como
  apoio, largura por SEÇÃO-Largura / ALMA-Largura / MESA INFERIOR-Largura; JanelaTelhasW + VmTelhasW: grade por marca com entradas
  editáveis, status PASSA / TROCA / NÃO PASSA, vão máximo, reação 1 e 2 lados G1/G2/Q em tf/m, novo tipo, "Apoia em", mensagens;
  GravadorTelhasW: `ChangeTypeId` numa TransactionGroup "Cassol - Telhas W", log `… - Cassol telhas W.csv`). Botão
  **"Dimensionar telhas W"** no painel Vigas (`DimensionarTelhasWCmd`; ícone = letra "W" até existir `dimensionar-telhas-w` na pasta
  de ícones). A detecção das W na **J** continua a do `LeitorVigasJ` (mesma regra); o P2 passa a usar `ApoiosTelhaW` para todas as vigas.
- 1 528 xUnit (o teste de tempo da L `Pior_caso_do_golden_roda_em_menos_de_1_s` oscilou uma vez sob carga e passou ao rodar de novo —
  nenhum arquivo da L mudou). → 🔶 teste no Revit (W3).
- W3 testada no Revit pelo usuário (2026-12-09: "deu certo").

## W nas vigas I — feito (2026-12-09; antecipa parte do P2, pedido do usuário)
- O usuário notou que as **vigas I** do modelo também recebem as terças W. Pedido: preencher SC-G1/SC-G2/SC-Q **automaticamente só
  nas I** (as demais tipologias ficam para o P2).
- **Core** `Core/Telhas/CargasW.cs`: `Reacao` (MotorTelhaW, cargas padrão da REAÇÃO, por W), `PorViga` (para cada viga de apoio: em
  cada lado, a **maior** reação das W que apoiam ali; soma dos lados → G1/G2/Q em tf/m, nº de W, lados, tipos), `PorMarca` (maior
  componente a componente entre as peças da marca; texto "cobertura: …"). `AgrupadorVigasI.Agrupar(..., cargasW)` aplica nas
  entradas-base da marca (logo também nos cenários de laje) e põe o aviso informativo "cobertura: …" (valor editável na janela).
- **Revit** `LeitorVigasI.Ler`: lê todas as W do modelo (`LeitorTelhasW.LerModelo`) e detecta os apoios com `ApoiosTelhaW` (mesma
  regra da J/W). Falha na leitura das W → aviso "informe SC-G1/G2/Q à mão", sem travar o dimensionamento.
- Até o P1 não há valor salvo: o automático vale a cada abertura da janela; o digitado vale só naquela sessão.
- Teste `LeituraVPITests.Telhas_W_apoiadas_preenchem_SC_da_marca_e_os_cenarios`.

## J2 — feito (2026-12-09)
- **Leitura** (`Revit/VPJ/LeitorVigasJ.cs`): os pisos do modelo inteiro com o **mesmo** `LeitorPisos`/`DetectorPisos` da L/T (sem
  alteração; mapa de pisos = o da L, `ConfigJ.MapaPisos`); sonda a bw/2 + 5 cm do eixo, de cada lado (a laje encosta na face da calha).
- **Core** (`AgrupadorVigasJ.Lajes` / `ComLajes`): por peça, o par (esquerda, direita) de lajes LP (piso não LP → lado "0" com aviso;
  laje ambígua → aviso). Pares diferentes na marca → **pior caso = peça de maior carga das lajes** (PP + capa + sobrecarga, × vão/2,
  somando os lados) — a J não tem cenários como a T: a carga das lajes só soma. Entradas como na T: sobrecarga do piso = revestimento
  da obra + resto acidental; vão = LAJE-Vão (ou padrão da obra, com aviso); **capa das lajes = a maior** das duas (aviso se diferem);
  estrutural ≠ modelo → aviso. Sem laje detectada → "0" + aviso informativo. Tudo editável na janela (os campos já existiam desde a J1).
- Peças com laje de um lado só → o otimizador já avisa a torção (RCL9). Gravação/memorial sem mudança (já usam as entradas da J1).
- Testes `LeituraVPJTests.J2_*` (2). 1 532 xUnit.

## P1 — feito (2026-12-09)
- **Onde**: Extensible Storage dentro do .rvt (DW4) — um `DataStorage` com o schema `CassolEntradasDimensionamento`
  (GUID 6F3C2A1E-8B4D-4E7A-9C51-2D7E0B9A4C13, vendor CASSOL), um campo texto com o JSON (`Revit/Persistencia/ArmazenamentoEntradas.cs`).
  Gravação numa transação própria "Cassol - entradas do dimensionamento" (só se o JSON mudou; modelo somente leitura / sem
  permissão → aviso, as entradas valem só na sessão).
- **O que**: só o que o usuário **mudou em relação ao valor lido do modelo** (`Core/Persistencia/EntradasSalvas.cs`: `DiffJson`).
  Ao reabrir, o resto segue o modelo (vão, lajes, seção, cargas automáticas…) e o campo salvo prevalece. Listas (cenários de
  laje, pares da T/I) item a item, com a identidade (`Rotulo`) do item: se o item mudou no modelo (outra laje, outro número de
  cenários), o salvo daquele item é ignorado com aviso. Marca que sumiu do modelo fica guardada sem efeito; marca vazia não é salva.
- **Quais janelas**: "Dimensionar vigas" (marcas L/T/I/R/J = registro `EntradasMarca*` inteiro; padrões da obra CAA/fck/fckj/fck
  capa; configuração do otimizador de cada aba — faixa σinf da I, tolerâncias, MRU/Msd, h máx. da L, Ø marcados, "testar sem
  protensão"); "Dimensionar telhas W" (vão, tipo, peso, cargas); "Dimensionar lajes" (vão, SC, capa, γM,A/γM,B, P1, g3, fck capa —
  γM e P1 só quando digitados, não quando automáticos). **Não** entram: tetos de taxa (continuam no arquivo do usuário
  `%AppData%\Cassol\Dimensionamento\limites_taxas.json`), caixas de decisão da sessão (Aplicar/Incluir/Aceitar troca).
- **Quando grava**: vigas — ao clicar "Dimensionar tudo" e de novo ao fechar a janela de resultados (pega a configuração mexida
  lá); W e lajes — ao fechar a janela. Cancelar a janela de entradas das vigas não grava.
- **Na janela**: barra amarela "Entradas salvas no projeto aplicadas: L V01 (VaoCm, …); config:I (FaixaMin)…" + botões
  **"Marca da aba / Selecionada: voltar ao modelo"** e **"Tudo: voltar ao modelo"**. Simplificação em relação ao plano: os campos
  vindos do salvo são **listados** na barra (por nome do campo), não coloridos um a um nas caixas.
- L: nenhum arquivo travado mudou — a persistência usa só `VmMarca.Entradas()/Carregar()` e as propriedades públicas da `VmConfig`
  de fora (`DimensionarTodasCmd`, `VmTodas`).
- Testes `EntradasSalvasTests` (4: diferença/reaplicação sobre modelo novo, item de lista trocado, ida e volta JSON das 5
  tipologias, documento vazio/inválido/versão futura). 1 536 xUnit.

## P2 — feito (2026-12-09)
- **Regra comum** (`Core/Telhas/CargasW.cs`, já usada na I): detecção dos apoios das W em qualquer viga Cassol (`ApoiosTelhaW`);
  por viga, em cada lado a **maior** reação das W apoiadas (planilha REAÇÃO, cargas padrão), somando os lados; por marca, a pior peça.
  Helper Revit único `LeitorTelhasW.CargasPorMarca/CargasPorViga` (falha na leitura → aviso, sem travar).
- **I** (feito antes) e **T** (novo): SC-G1/SC-G2/SC-Q da marca preenchidos automaticamente (entrada-base → todos os cenários),
  aviso informativo "cobertura: …", editáveis. Na T as SC são a extensão SL-c (convenção da I: C121/C123/C125) — a linha fica
  laranja com o aviso "extensão do plugin — conferir", como já era ao digitar SC na T.
- **J**: continua pela rota da J1 (`LeitorVigasJ` + `PadroesVPJ.ScDaCobertura`, mesma planilha REAÇÃO) — já testada no Revit (CL6/J1).
- **L e R: a carga NÃO entra.** A planilha da L não tem carga distribuída extra e o motor da L não pode mudar (regra inviolável);
  a R é cópia do motor da L. Em vez disso, a janela de entradas mostra uma **barra vermelha** "ATENÇÃO — terças W apoiadas em
  vigas L/R… NÃO entra no cálculo" com a reação G1/G2/Q de cada marca L/R afetada. Se a engenharia quiser a carga na L/R, é
  decisão nova (ex.: SC na R, que tem arquivos próprios, com validação; ou converter em parede/pontuais) — registrado em docs/05.
- **O salvo prevalece** (P1): o valor automático faz parte do "valor do modelo"; só o que o projetista digitou diferente é salvo
  e reaplicado — se a W mudar no modelo, o campo não digitado acompanha a W. Teste `EntradasSalvasTests.P2_*`.
- Testes: `LeituraVPTTests.P2_telhas_W_apoiadas_preenchem_SC_da_marca_e_os_cenarios`, `EntradasSalvasTests.P2_*`. 1 538 xUnit.

## P24 respondida (2026-12-09)
- Usuário: **a W não apoia em L nem em R** → fica só a barra vermelha de aviso (caso de modelagem errada). docs/05 §P24 fechada.

## W4 — feito (2026-12-09)
- **Planilha** `referencias/REAÇÃO - TERÇAS W.xlsx` embutida (`modelo_w.xlsx`, aba "Planilha1"). Células de entrada = as do
  `tests/validar_excel_w.py`: C3 vão (m), C5 peso da W (kgf/m²; tabela do tipo quando vazio), C7 telha metálica, C8 iluminação,
  C9 dutos, C10 sprinkler, C11 forro, C13 acidental. O tipo não é célula (G23:M25 é só consulta) → aba "Plugin" (tipo W, apoios,
  vão, reação 1 e 2 lados, resultado, vão máximo do tipo, troca de tipo).
- **Tipo do memorial** = o tipo final (RW2: o modelado se atende; senão o mais leve que atende). NÃO PASSA também gera (observação).
- **Nome**: `TERÇA W XX - W53E VÃO=24,34M.xlsx` (XX = número da marca). Resumo: tipologia "W"; colunas de armadura = reação 1/2 lados.
- **Revit**: botão **"Exportar memorial"** na janela "Dimensionar telhas W"; **"Gerar memoriais"** passa a incluir as W (seleção
  ou modelo inteiro). Desde o W4 o "Gerar memoriais" **reaplica as entradas salvas no projeto** (P1) em vigas, lajes e W antes de
  dimensionar — antes usava só as padrão. Sessões das janelas centralizadas em `Revit/Persistencia/SessoesJanelas.cs`.
- **Aceite no Excel 16 ✅ (2026-12-09)**: memoriais de todos os goldens (L/T/I/R/J/LP + 40 casos da W) recalculados no Excel —
  360 memoriais, 46 160 células comparadas, **0 diferenças** (pior erro relativo 5e-15; `tests/validar_memorial.py --recalculador excel`).
- Testes: `MemoriaisTests.Telha_W_preenche_a_planilha_REACAO_e_a_aba_Plugin` + W nos casos dos goldens.

## Correção — W inclinada (2026-12-09)
- A I não recebia as cargas das W no 30.362: W inclinada, apoio da ponta alta descartado (fundo avaliado só na cota mais baixa).
  Corrigido: fundo por ponta = fundo mais baixo (bbox) + desnível do eixo naquela ponta (`ApoiosTelhaW.Detectar` e `LeitorVigasJ`).
  Vale para a janela das W (apoios), T/I (SC automáticas) e J.

## U1 — feito (2026-12-09) — ✅ testado no Revit 2026-12-09 (com o canal editável)
- **Rota**: a U entra na **mesma pilha da J** (aba J do "Dimensionar vigas" — título "Vigas calha J / U" quando há U —, motor,
  otimizador, limites "J" e planilha VPJ). Nada da L/J mudou de resultado (goldens J intocados).
- **Canal em degrau → trapézio equivalente** (planilha VP-J só tem topo/fundo/profundidade): mesmo topo, mesma profundidade e
  mesma área. Área = (topo+meio)/2·prof.borda + (meio+fundo)/2·(prof − prof.borda); fundo equivalente = 2·área/prof − topo.
  Família padrão 24/20/10, prof. 18, borda 15 → área 375 cm² (= hipótese DU1), fundo equivalente 17,667 cm.
  `PadroesVPJ.CanalEquivalenteU`; aviso "viga U: canal em degrau …" na marca.
- **Leitura**: família `CASSOL-PREO-Viga-U` (Modelo "U"), `config/mapeamento_parametros_vpu.json` (conferido pela ponte MCP:
  SEÇÃO-Largura, SEÇÃO-Altura, CALHA-Largura do Topo/Meio/Fundo, CALHA-Profundidade, CALHA-Profundidade da Borda; Espessura da
  Borda é fórmula). Altura única = lados menor e maior; altura do fundo = h − profundidade. Terças W e lajes como na J.
- **Canal da U editável** (usuário 2026-12-09: "a J e a U são a mesma viga e podem ter diversos tipos de canal" — confirma DU1):
  a janela mostra o degrau real (largura do topo, do meio, do fundo, profundidade, profundidade da borda) + o trapézio equivalente
  calculado ao vivo; validação: meio/borda > 0, borda < profundidade, fundo equivalente > 0. `EntradasMarcaJ.CanalMeio/CanalProfBorda`,
  `GrupoVigaJ.CanalU/DegrauU`. (Na 1ª versão do U1 o canal era fixo — revertido.)
- **Gravação**: TAXA-CA/TAXA-CP no tipo; seção ou degrau trocados → tipo novo `U{h}-{bw}x{h}cm-{marca}` (duplicado do tipo da
  peça) com SEÇÃO-Largura, SEÇÃO-Altura, CALHA-Largura do Topo/Meio/Fundo, CALHA-Profundidade, CALHA-Profundidade da Borda e Marca
  de tipo. Log CSV = o da J.
- **Memorial**: planilha VPJ (aba VP-J) com o fundo equivalente em K39; aba Plugin "Viga U (canal em degrau, planilha VP-J)" +
  observação com o canal real; arquivo `VIGA XX - VPU {bw}X{h}.xlsx`. Renumerar já tratava a U (D10/D11).
- Testes: `LeituraVPJTests.U1_*` (3, com edição do degrau) + `MemoriaisTests.Viga_U_usa_a_planilha_VPJ_com_observacao_do_canal_equivalente`.
- **Teste no Revit (U2)**: modelo com U (o 30.352-01 só tem os tipos U60/65/70-40, sem peças) — colocar uma U, rodar "Dimensionar
  vigas", conferir o aviso do canal, Aplicar (tipo novo U…-marca) e o memorial VPU.

## Respostas W0 (usuário 2026-12-09) → regras RW
- **DW1:** só reação + escolha do tipo pelo vão máximo; cargas (telha metálica, iluminação, dutos, sprinkler, forro, acidental)
  editáveis. **RW1** motor = planilha REAÇÃO célula a célula (C6 = C5·1,25/3 fixo, como na planilha).
- **DW2:** só troca o tipo pelo vão máximo; a W não tem parâmetros de resultado. **RW2** tipo modelado que atende (vão ≤ máximo)
  fica; senão o mais leve que atende (W37 → W53 → W53E); nenhum → NÃO PASSA. Peso da W = tabela do tipo (editável).
- **DW3:** "funcionar como nas demais" → lajes na J com as mesmas entradas da T (modelo LP/0, vão, revestimento, acidental, capa,
  dois lados) entrando como **carga** (fórmulas da T); sem seção composta (o topo da J é o canal).
- **DW4:** ok, desde que não precise carregar arquivo à mão → **Extensible Storage dentro do .rvt** (automático).
- **DU1:** as seções J/U são flexíveis (o catálogo só tem 3 U) → U paramétrica como a J (5 em 5 cm, canal lido da família e
  editável); forma do canal da U = hipótese abaixo até um corte cotado dizer o contrário.

## Dúvidas (W0)
- **DW1 — "dimensionar a W"** = só reação + vão máximo (escolher o tipo W mais leve cujo vão máximo ≥ vão da peça)? Ou a W tem
  armadura/taxas a calcular (TAXA-CA/TAXA-CP na família)? No segundo caso falta a planilha de dimensionamento da W.
- **DW2 — o que gravar na W**: trocar o tipo quando o vão excede (W37 → W53 → W53E)? Gravar a reação em algum parâmetro? Nada?
- **DW3 — lajes na J**: entram **só como carga** (PP + capa + revestimento + acidental × vão/2, de cada lado, como na T), sem seção
  composta (a parte de cima da J é o canal)? Recomendado: sim.
- **DW4 — onde gravar as entradas**: (a) **dentro do .rvt** (Extensible Storage — vai junto com o modelo, funciona nos dois PCs e
  no modelo central) — recomendado; (b) arquivo `.json` ao lado do .rvt (como o log CSV).
- **DU1 — seção da U** (catálogo só tem U8-60/65/70x40 com área; família: Largura do Topo 24, do Meio 20, do Fundo 10, Profundidade
  18, Profundidade da Borda 15, Espessura da Borda 8). Hipótese que fecha as áreas do catálogo (0,202 / 0,222 / 0,242 m², erro
  < 0,3 %): bloco bw 40 × h; canal = trapézio 24 → 20 nos primeiros 15 cm (borda de 8 = (40 − 24)/2) + trapézio 20 → 10 nos 3 cm
  de baixo (profundidade total 18). Área do canal 375 cm² → U8-60x40 = 2 400 − 375 = 2 025 cm². Confirmar com um corte cotado.

## Próximos passos (2026-12-09, depois dos testes do usuário)
Plano J × W × persistência **concluído** (W0–W4, J1, J2, P1, P2, U1; SL8 e ME5 testados). O que resta no projeto:
1. **Instalador (etapa 10, docs/16)** — gerar a versão nova (`ferramentas\instalador\gerar-instalador.ps1`) e instalar num PC
   **sem o projeto** (único item 🔶 do docs/16).
2. **PC da empresa** — `git pull` + `.\build.ps1` (Revit fechado) para ficar igual ao de casa.
3. **Conferência à mão da T** com planilhas reais de obra (pendente de vigas; L, I, R e J já conferidas).
4. ~~P12~~ ✅ fica conforme o desenho. ~~Fórmulas suspeitas~~ ✅ todas ficam conforme a planilha (usuário 2026-12-09).
5. **Fase 3 — pilares**: iniciada 2026-12-09 → docs/21-plano-pilares.md.
