# Changelog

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
