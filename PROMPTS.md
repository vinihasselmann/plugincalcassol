# Roteiro de implementação — prompts para o Claude Code (VS Code)

Como usar:
- Abra a pasta `plugin-dimensionamento-cassol` no VS Code e inicie o Claude Code nela.
- Rode **um prompt por vez**, na ordem. Só avance quando o critério de aceite for atendido.
- Cada prompt assume que o Claude leu o `CLAUDE.md` (ele lê automaticamente ao abrir a pasta).
- Faça um commit git ao fim de cada etapa (`git init` no prompt 0).
- 🔶 = etapa que precisa de algo seu (arquivo, resposta ou teste no Revit).
- Trabalho em **dois computadores** (empresa e casa) via git: ao fim de cada etapa, registrar o que foi
  feito/decidido no CHANGELOG.md e no doc da fase (ex.: docs/08 "Registro de andamento"), commit e push.
  Nada pode ficar só na conversa.

## Onde estamos (atualizar a cada etapa)
| Fase | Etapas | Status |
|---|---|---|
| 1a VP-L | 0–7 | ✅ feitas (7: falta só o 🔶 teste em cópia do modelo + Ctrl+Z) |
| 1b VP-T | T0–T7 | ✅ T0–T7 (T7c testada no Revit 2026-12-03; T4 feita pelo usuário 2026-12-03); pendente: conferência à mão com planilhas reais de T |
| Ferramenta | ponte MCP Revit | ✅ `ferramentas/revit-mcp` (própria; Fluxor proibido) — instalar em cada PC |
| 1c VP-I | I0–I7 | ✅ I0–I7 (abas L/T/I, testada no Revit); melhorias M1–M3 ✅; "Testar viga sem protensão" (L/T) ✅; "Peças no modelo" ✅ |
| 1d VP-R | R0–R4c | ✅ R0–R4c (2026-12-03), motor = cópia do motor da L (docs/10) |
| Renumerar | N0–N4 | ✅ (2026-12-03, docs/11; D6 confirmado) |
| 1d U | — | futuro (R/U adequáveis no catálogo com `usar: false`; U8 60/65/70 × 40) |
| 2 Lajes | J0–J7 | ▶ J0 ✅ (docs/12-plano-lajes.md), J1 ✅ (docs/02-planilha-LP.md), J2 ✅ (engine/lp_engine.py, 40 casos Excel = 0 dif.), J3 ✅ (RJ1–RJ7), J5 ✅ (lp_otimizador.py, golden 20), J6 ✅ (Core/LajeAlveolar, bit a bit), J7a ✅ (diagnóstico do vão, testado no Revit), J7b ✅ (testada); próxima feature: Compatibilizar assento (docs/12 §Onde paramos); J4 no PC da empresa |
| 2b Lajes: alvéolos e continuidade | JA0–JA5, JK1–JK2, JC0–JC5 | ▶ JA0/JC0 ✅, JA1 ✅, **JA2 ✅** 2026-12-07 (docs/17-plano-lajes-alveolos-continuidade.md, docs/02-planilha-LP-cortante.md; `engine/lp_cortante_engine.py`, 40 casos × 6 abas no Excel = 0 dif.); **JT ✅** (JQ10: tabela de esforços na capa real), **JA3 ✅** (`engine/lp_alveolos.py`), **JA4 ✅** (porte C# `MotorCortanteLP.cs`); **JA5 código ✅** 2026-12-08 (janela + gravação `ALVEOLO-*`) → 🔶 teste no Revit |
| Memoriais | 8 | ▶ ME0–ME4 código ✅ (docs/15-memoriais.md; validação no Excel 200/200); 🔶 ME5 teste do usuário |
| Validação / distribuição | 9–10 | depois dos memoriais |
| 3 Pilares | — | futuro |

---

## Etapa 0 — Preparar o ambiente

```
Leia CLAUDE.md e todos os arquivos em docs/. Depois:
1. Inicialize um repositório git com um .gitignore para Python e .NET (bin/, obj/, .vs/, __pycache__/, *.user).
2. Crie requirements.txt (openpyxl, pytest) e um venv em .venv; instale e rode `python -m pytest tests -q`.
   (O Python 3.12 padrão desta máquina não tem pytest; o 3.14 tem. tests/comparar_app_existente.py
   é opcional e só roda com `py -3.14` — não faz parte da suíte. Não versionar CassolPreCalc/ nem
   calcvigas-main/: são referência somente leitura.)
3. Verifique se o .NET SDK está instalado (`dotnet --list-sdks`) e me diga o que falta.
4. Me faça um resumo de 10 linhas do projeto e liste as pendências de docs/05-pendencias.md que
   bloqueiam as próximas etapas.
Não escreva código de produção ainda. Faça o commit inicial.
```
✅ Aceite: 55 testes passando, commit inicial feito.

---

## Etapa 1 — Esqueleto da solução C#

```
Crie a solução C# descrita em docs/06-arquitetura-revit.md, em src/:
- Cassol.Dimensionamento.Core (net8.0, sem referência ao Revit)
- Cassol.Dimensionamento.Core.Tests (xUnit, net8.0)
- Cassol.Dimensionamento.Revit (add-in para **Revit 2025**: net8.0-windows, UseWPF; pacotes NuGet
  Nice3point.Revit.Api.RevitAPI e RevitAPIUI 2025.*, com PrivateAssets=all / ExcludeAssets=runtime)
- Cassol.Dimensionamento.addin (manifesto) e um script build.ps1 que compila e copia o add-in para
  %AppData%\Autodesk\Revit\Addins\2025.
Por enquanto o add-in só cria a aba "Cassol" com um botão "Dimensionar vigas" que mostra um TaskDialog
"Olá". Garanta que `dotnet build` e `dotnet test` rodam limpos. Commit.
```
✅ Aceite: build limpo; 🔶 você abre o Revit e vê o botão.

---

## Etapa 2 — Portar o motor VP-L para C#

```
Porte engine/vpl_engine.py para Cassol.Dimensionamento.Core/Vigas/VPL/ (EntradaVPL, MotorVPL.Calcular,
ResultadoVPL com as mesmas chaves e o dicionário de checks).
Regras:
- Tradução fiel, mesma ordem de cálculo, mantendo o comentário com a célula de origem em cada variável.
- Não corrija nenhuma fórmula (ver docs/05-pendencias.md).
- Use double; Math.Pow para potências fracionárias.
Crie testes xUnit que leem tests/golden/vpl_casos.json (copie como arquivo de conteúdo do projeto de
teste) e comparam cada grandeza com tolerância relativa 1e-9. Todos os 40 casos devem passar. Commit.
```
✅ Aceite: 40/40 casos golden passando em C#.

---

## Etapa 3 — Catálogo + otimizador em C#

```
Porte engine/vpl_otimizador.py e engine/catalogo_secoes.json (recurso embutido) para o Core:
CatalogoSecoes, ConfigOtimizador (mesmos valores padrão), OtimizadorVPL.Dimensionar.
As regras são as do app existente (docs/03); a ordem de geração dos layouts e a pontuação
lexicográfica decidem empates — porte as duas exatamente.
Testes xUnit:
1. Regras de camadas (limite compartilhado, paridade, preenchimento sequencial, 18 750 layouts
   para bw 40, sem repetição) — espelhe tests/test_vpl.py.
2. Paridade com tests/golden/otimizador_casos.json (19 casos): mesmo `passou`, `modo`, seção,
   `secoes_testadas`, `mensagem`, layout (cordoalhas/barras/Ø por camada) e C143 (rel. 1e-9).
3. Meça o tempo: o pior caso golden deve rodar em < 1 s. Se precisar, paralelize por seção ou
   pode-se podar a busca, desde que os testes de paridade continuem passando.
Commit.
```
✅ Aceite: testes de paridade passando; tempo < 1 s por viga.

---

## Etapa 4 — 🔶 Conferir o mapeamento de parâmetros no Revit

```
Crie o comando "Conferir parâmetros" no add-in: para as vigas selecionadas (Quadro estrutural,
famílias CASSOL-PREO-Viga-*) e os pisos (categoria Pisos) que apoiam nelas, verifica cada
parâmetro de config/mapeamento_parametros.json: existe? instância ou tipo? storage type? unidade?
valor lido e convertido. Inclui a detecção geométrica piso → viga (lado esquerdo/direito, como em
calcvigas-main/revit_laje_viga_dynamo, mas sobre Pisos), a espessura da capa lida das camadas do
FloorType e o comprimento da peça usado como vão. Gera um CSV em %TEMP% com esses campos e abre no fim.
```
🔶 Você roda em rvt-exemplo/ e num modelo real com algumas VP-L e lajes, e me devolve o CSV.

```
Com base no CSV <cole/anexe o arquivo>, finalize config/mapeamento_parametros.json (tirar o
status RASCUNHO, corrigir o que divergir) e crie config/padroes_projeto.json com os campos de
"sem_origem_no_modelo". Atualize docs/02 (coluna "Origem no Revit") e liste o que ainda não foi
possível mapear.
```
✅ Aceite: mapeamento revisado por você; pendência P10 fechada em docs/05.

---

## Etapa 5 — Leitura do modelo

```
Implemente Leitura/LeitorVigas.cs usando config/mapeamento_parametros.json e padroes_projeto.json:
- coleta vigas VP-L (seleção atual ou, se vazia, toda a vista ativa);
- monta EntradaVPL por instância (convertendo unidades Revit → cm/m);
- detecta os pisos (categoria Pisos) apoiados em cada lado da viga; do FloorType lê Modelo (LPxx),
  Marca de tipo, LAJE-Vão, LAJE-Sobrecarga e a capa (camada de capeamento) como valores iniciais —
  vão da laje, revestimento (200), acidental (LAJE-Sobrecarga − 200) e uso são confirmados/editados
  na janela de entradas (etapa 6);
- a capa usada no cálculo e na altura das seções do catálogo é a do piso apoiado
  (h = hinf + laje + capa — docs/03 R1);
- bf = SEÇÃO-Largura − ASSENTO-Largura;
- agrupa por Marca de Tipo; o vão de cálculo do grupo é o comprimento que mais se repete entre as
  instâncias (moda de PEÇA-Comprimento; empate → o maior), ex.: 5×5 m, 10×6,5 m, 5×4 m → 6,5 m;
- devolve lista de GrupoViga {marca, instâncias, histograma de comprimentos, entrada do grupo,
  avisos de leitura}; avisos como no CassolPreCalc (sem laje, laje ambígua, modelo LP inválido,
  Marca de tipo vazia ou "0").
Crie também um comando de diagnóstico que mostra num TaskDialog o resumo da leitura.
Escreva testes do agrupamento/moda no Core com dados falsos (sem Revit).
```
🔶 Você testa em um modelo real e confere 3 marcas contra a planilha preenchida à mão.

---

## Etapa 6 — Janela de dimensionamento (WPF)

```
Crie UI/JanelaEntradas.xaml (MVVM simples, sem framework externo) — janela de entradas com
desenhos dos elementos, aberta antes do dimensionamento:
- desenho da seção L cotado (bw, bf, h, hsup/hinf, capa) e da viga em elevação com o vão, as lajes
  apoiadas em cada lado, cargas pontuais (posição x, G1/G2/Q) e parede;
- campos dos dados que o modelo não tem ou que variam por obra: CAA, fck/fckj/fck capa, laje de cada
  lado (vão, revestimento, acidental, uso → ψ), cargas pontuais, altura de parede; padrão da obra
  (config/padroes_projeto.json) + sobrescrita por Marca de Tipo; valores lidos do modelo pré-preenchidos.
Crie UI/JanelaDimensionamento.xaml (MVVM simples, sem framework externo):
- tabela com uma linha por Marca de Tipo: marca, nº de peças, seção atual, vão, laje, cargas
  (editáveis), resultado (seção final, SEM/COM protensão, cordoalhas por camada, barras, C143 x H140,
  taxas, custo, avisos em destaque), checkbox "aplicar";
- botões: Dimensionar (roda o otimizador em background com barra de progresso), Aplicar, Exportar memorial;
- linha em vermelho quando não passou; em laranja quando houve troca de seção ou aviso;
- painel de configuração (ConfigOtimizador) para tolerância, teto de taxa passiva, Ø permitidos;
- cabeçalho com contadores PASSA / NÃO PASSA / ERRO e filtros por status/laje (como no CassolPreCalc);
  mensagem "aumentar seção para …" na linha.
O comando "Dimensionar vigas" abre a janela de entradas e depois esta, com os grupos do LeitorVigas.
```

---

## Etapa 7 — Gravação no modelo

```
Implemente Escrita/GravadorResultados.cs:
- numa TransactionGroup "Cassol - Dimensionamento de vigas", para as linhas marcadas:
  grava TAXA-CA e TAXA-CP no tipo da marca (parâmetros de tipo, Densidade de massa, kg/m³ →
  unidade interna); arredondamento do CassolPreCalc: CA ao múltiplo de 5, CP ao inteiro (meio para cima);
- se houve troca de seção: encontra o FamilySymbol correspondente ao nome do catálogo; se não
  existir, duplica o tipo atual e ajusta SEÇÃO-Altura/SEÇÃO-Largura/ASSENTO-Altura/ASSENTO-Largura
  conforme o mapeamento; troca o tipo das instâncias
  e atualiza a Marca de Tipo seguindo o padrão "<prefixo>-L <bw>x<h>" (confirme comigo o padrão);
- grava um log CSV (antes/depois) ao lado do .rvt.
Nunca troque seção sem o checkbox "aplicar" marcado.
```
🔶 Teste em cópia do modelo; confira Ctrl+Z desfazendo tudo.

---

# MUDANÇA DE ROTA (2026-11-26)
Decisão do usuário: **antes do memorial (etapa 8)**, desenvolver os motores das outras tipologias na
ordem **T → I → R → lajes**; os memoriais vêm depois, para todas de uma vez. Cada tipologia segue o
mesmo processo da VP-L: mapear a planilha → réplica Python célula a célula → validar contra o Excel →
golden → regras → otimizador → porte C# → Revit.

---

# Fase 1b — Viga T protendida (VP-T)

Plano, dúvidas (T1–T17) e leitura inicial da planilha: **docs/08-plano-VPT.md**.
Planilha: `referencias/VIGA 00 - VPT 00X00.xlsx` (aba "Viga T Protendida", 2551 fórmulas, 110 nomes).

## Etapa T0 — Validação pelo Excel

```
Leia CLAUDE.md e docs/08-plano-VPT.md.
O PC de casa tem Excel 16 e não tem LibreOffice; o PC da empresa tem LibreOffice.
Refatore tests/validar_excel.py para ter um "recalculador" plugável:
- LibreOffice (soffice --headless --convert-to xlsx, como hoje) e
- Excel via COM (pywin32: abrir, Application.CalculateFull, salvar cópia, fechar; Excel invisível,
  DisplayAlerts = False, sempre Quit no finally);
- escolha automática (o que estiver disponível) ou forçada por --recalculador excel|libreoffice.
Acrescente pywin32 ao requirements.txt (só Windows). Rode a validação VP-L com o Excel e confirme que
os 40 casos batem com o golden atual (erro máx. na faixa de 1e-12; registre o valor obtido).
Não mude o golden. Registre no CHANGELOG e em docs/08.
```
✅ Aceite: validação VP-L pelo Excel com erro máx. ≲ 1e-12; pytest e xUnit continuam verdes.
**Feito 2026-11-26:** motor × Excel 3,8e-15; Excel × golden 5,0e-15. Comando:
`.venv\Scripts\python tests\validar_excel.py "referencias/VIGA_00 - VPL_00X00.xlsx" %TEMP%\val 40 --recalculador excel`
(acrescente `--gravar-golden` só quando o motor/gerador mudar de propósito).

## Etapa T1 — Mapeamento da planilha VP-T

```
Mapeie referencias/VIGA 00 - VPT 00X00.xlsx em docs/02-planilha-VPT.md, no mesmo formato de
docs/02-planilha-VPL.md:
1. Entradas (células sem fórmula usadas por fórmulas): célula, nome definido, rótulo, unidade,
   valor do modelo, lista de validação. Inclua lajes LP.e/LP.d (C67:H68), b.capa, hc, eng.e/eng.d,
   parede, uso/ψ (B128), cordoalhas (C153:E158), barras (C188:E193), Fat.Pi, %pf, perdas (M162:M163).
2. Tabelas internas (N66:Q72 lajes, M153:N155 cordoalhas, O249:P255 barras, M347:O375 custo).
3. Cadeia de cálculo por bloco (materiais, geometria pré-moldada, seção composta, cargas, diagramas
   em 100 pontos V…DR, protensão/perdas, ELS, ELU flexão, cisalhamento, taxas) com as fórmulas.
4. Verificações (todas as células "Tensão ok"/"Excede"/"Redimensionar"/textos) → nome do check.
5. Nomes definidos: os 110, marcando os #REF! (b.l, bw.eq, fat.f, x.v2) e se algum é usado.
6. Descubra se o bloco CARGAS PONTUAIS (AK85:BB93) influencia alguma saída (rastreie dependências
   de C344, C346, C307, C308 e de todas as verificações). Idem para os gráficos.
7. Diff com a VP-L: tabela "bloco VP-T × bloco VP-L — igual / igual com outras células / diferente",
   para sabermos o que pode reaproveitar do vpl_engine.py.
8. Identifique o análogo da faixa R2 (VP-L: C143 × H140) — hipótese C228 × H223.
Não escreva código do motor ainda. Atualize docs/08 (registro) e o CHANGELOG.
```
✅ Aceite: 🔶 você revisa o docs/02-planilha-VPT.md; dúvidas novas vão para docs/08 e docs/05.
**Feito 2026-11-26:** docs/02-planilha-VPT.md + `tests/mapear_planilha.py`; dúvidas T18–T21. Lembrete para a T2:
**VP-L intocável** — vpt_engine.py é arquivo novo; tabelas/funções iguais são copiadas, não importadas do vpl_engine.

## Etapa T2 — Motor Python VP-T + golden

```
Crie engine/vpt_engine.py replicando a planilha VP-T célula a célula (padrão de vpl_engine.py):
EntradaVPT (dataclass com os valores do modelo da planilha como padrão), calcular() → ResultadoVPT
com as mesmas saídas e dicionário de checks; comentário com a célula de origem em cada variável;
os diagramas de 100 pontos (V…DR) replicados como laços, mantendo a mesma discretização (vao/100).
Não corrija fórmulas — suspeitas vão para docs/05 (seção VP-T).
Reaproveite funções de vpl_engine.py só onde o diff da T1 disse "igual"; senão duplique.
Crie tests/validar_excel_vpt.py (ou parametrize o validar_excel.py) que gera 40 casos aleatórios
cobrindo: bw 25/30/40/50, h.1, h.3 10/15/20, LP.e ≠ LP.d (inclusive h.4 > 0), vãos diferentes por
lado, capa 5/7/10, CAA I–IV, uso/ψ, engaste 0/1 em cada ponta, parede, cordoalhas 0–3 camadas,
barras e Ø variados — recalcula no Excel (T0) e grava tests/golden/vpt_casos.json.
Adicione tests/test_vpt.py (golden, tolerância rel. 1e-9) e um caso fixo = o modelo da planilha.
Gere também tests/golden/vpt_motor_completo.json (todas as saídas) para o porte C#.
```
✅ Aceite: 40/40 casos, erro máx. ~1e-12; pytest verde.
**Feito 2026-11-27:** 10 040 valores, 0 diferenças, erro máx. 7e-14 (Excel 16). Comando:
`.venv\Scripts\python tests\validar_excel_vpt.py "referencias/VIGA 00 - VPT 00X00.xlsx" %TEMP%\val_vpt 40 --recalculador excel`
(`--gravar-golden` só quando o motor mudar de propósito). Trava da VP-L: `tests/test_vpl_intocavel.py`.

## Etapa T3 — Pendências e perguntas de detalhamento

```
Com o motor pronto, atualize docs/05 (seção VP-T): fórmulas suspeitas (célula + observação) e
as perguntas de regra T4–T17 de docs/08 reformuladas com exemplos numéricos do motor (ex.: efeito
de b.capa 40 × máximo H47 numa viga típica). Proponha um valor provisório para cada uma.
```
🔶 Você leva as perguntas à engenharia e me responde. **T5 depende das respostas T4–T8, T11, T13, T15, T16.**

## Etapa T4 — (opcional) Comparação com o app antigo

```
Se calcvigas-main/ estiver na pasta (PC da empresa): compare o motor VP-T do app e o
VPT_SECTION_CATALOG com tests/golden/vpt_casos.json e com engine/catalogo_secoes.json["T"],
adaptando tests/comparar_app_existente.py. Registre as diferenças em docs/07 (nova seção VP-T).
```

## Etapa T5 — Otimizador Python VP-T

```
Com as respostas da T3, escreva as regras da VP-T em docs/03 (seção VP-T, numeração RT1…) e crie
engine/vpt_otimizador.py no padrão de vpl_otimizador.py: candidatas do catálogo T (regra de troca
respondida em T4), layouts de cordoalhas/barras com limite por camada por bw, faixa R2 da T,
tetos de taxa da tipologia T (padroes_projeto.json limites_taxas.T), ordem lexicográfica de escolha.
Crie tests/gerar_golden_otimizador_vpt.py → tests/golden/otimizador_vpt_casos.json (~20 casos,
pelo menos 1 que não passa) e testes pytest das regras de camada e da paridade.
```
✅ Aceite: pytest verde; 🔶 você confere 2–3 resultados contra a planilha à mão (planilha_mao/).
**Feito 2026-11-27:** `engine/vpt_otimizador.py`, golden 20 casos (`python tests/gerar_golden_otimizador_vpt.py`, ~4 min),
`tests/test_vpt_otimizador.py`. Falta a 🔶 conferência à mão (planilhas reais de viga T em `planilha_mao/`).

## Etapa T6 — Porte C# (motor + otimizador VP-T)

```
Porte vpt_engine.py e vpt_otimizador.py para Cassol.Dimensionamento.Core/Vigas/VPT/
(EntradaVPT, MotorVPT, ResultadoVPT, OtimizadorVPT), mesmas regras da etapa 2/3:
tradução fiel, comentário da célula, double, sem corrigir fórmulas. Catálogo T já está no
CatalogoSecoes embutido — exponha as seções T. Testes xUnit: vpt_casos.json e
vpt_motor_completo.json (rel. 1e-9) e paridade com otimizador_vpt_casos.json; pior caso < 1 s.
```
✅ Aceite: paridade total; `dotnet test` e pytest verdes.
**Feito 2026-11-27:** motor C# = Python bit a bit (40 casos), × Excel 7e-14; otimizador 20/20; 292 xUnit. Pior caso
1,2–1,8 s (bw 50, nenhuma das 9 seções passa); vigas que passam ≤ 0,7 s.

## Etapa T7 — Integração Revit (generalização por tipologia)

```
Antes de codar, proponha em docs/06 o desenho genérico por tipologia (com L e T reais):
interface comum (ex.: IDimensionadorTipologia: ler grupo → entradas → otimizar → resumo → plano de
gravação), o que é específico (geometria, lajes de 1 ou 2 lados, desenho da seção, nomes de tipo)
e o que é comum (agrupamento por marca, moda do vão, pior caso por laje, tetos de taxa, log CSV).
Depois de eu aprovar:
1. Mapeie a família T no config/mapeamento_parametros.json (🔶 com o modelo aberto, conferir pelo
   Fluxor MCP ou pelo comando "Conferir parâmetros"): nome da família, SEÇÃO-*, mesa, assentos.
2. Leitura: lajes dos dois lados (LP.e/LP.d com vão e cargas próprios), detecção geométrica dos
   pisos dos dois lados, capa, cenários de pior caso (combinações de lajes por lado).
3. Janela de entradas: desenho da seção T cotada (alma, mísula, mesa, lajes dos dois lados, capa) e
   elevação; campos novos (b.capa, engaste, hc) conforme as respostas da T3.
4. Janela de dimensionamento: mesma tabela, com a tipologia na linha; tetos da linha T.
5. Gravação: tipo novo no padrão respondido em T10, TAXA-CA/CP, log CSV — mesma transação da L.
Refatore a VP-L para a interface comum sem mudar resultado (testes da L continuam iguais).
```
✅ Aceite: 🔶 você roda num modelo com vigas L e T juntas, confere 2 marcas T contra planilha à mão e
testa o Aplicar + Ctrl+Z numa cópia do modelo.
**Feito 2026-11-27 (T7a/T7b):** opção C aprovada; botão único via roteador; detalhes em docs/06 §T7.
**T7c — roteiro de teste 🔶:** (1) feche o Revit e rode `.\build.ps1`; (2) abra o rvt-exemplo (cópia!), sem seleção,
numa vista 3D com L e T → "Dimensionar vigas" deve perguntar L ou T; (3) escolha L → janelas e resultados da L iguais a
antes; (4) escolha T → V02 com par LA00|LA01 (LP20|LP26,5), desenho da seção T, dimensiona; (5) Aplicar numa cópia,
conferir TAXA-CA/CP e o tipo novo (se trocou), log "… VPT.csv", Ctrl+Z desfaz tudo; (6) selecionar só uma T de borda
(se houver) → pede a laje do outro lado.
**T7c ✅ 2026-12-03:** testada no Revit pelo usuário ("deu certo para as T").

---

# Fase 1c — Vigas I (VP-I) · Fase 1d — Vigas R (VR) e U · Fase 2 — Lajes

Para cada uma, ao receber a planilha em `referencias/`, crie `docs/0x-plano-<X>.md` (como o docs/08) e
siga **as mesmas 8 etapas** da VP-T, com o prefixo da fase (I0–I7, R0–R7, J0–J7 para lajes):
X0 recalculador (já pronto após a T0) · X1 mapeamento `docs/02-planilha-<X>.md` + diff com as
anteriores · X2 motor Python + golden 40 casos · X3 pendências/perguntas · X4 comparação com o app
(calcvigas-main tem VR e lajes alveolares) · X5 otimizador · X6 porte C# · X7 Revit (encaixando na
interface comum criada na T7).
Particularidades já conhecidas:
- **I**: plano em **docs/09-plano-VPI.md** (planilha `referencias/VIGA 01 - VPI 50X90.xlsx`, caso real I3-90x50).
  Geometria das formas 1–6 transcrita em docs/09 (59/63 áreas conferidas); forma 7 não cabe nos 5 trechos da planilha;
  pendência P12 (I5-135x60, base 40).
- **R**: ver a seção "Fase 1d — Viga R" abaixo (feita com o motor da L duplicado). **U**: U8 (forma 8) 60/65/70 × 40 — futuro.
- **Lajes**: no Revit são **Piso** (não Quadro estrutural); vão e sobrecargas vêm da janela (docs/07 §8).
  Não confundir **LP** (laje protendida) com **L** (viga).

---

# Fase 1d — Viga R (VP-R)  — plano: docs/10-plano-VPR.md

Contexto (usuário, 2026-12-03): na Cassol a R é **viga de fechamento** (99,99 %): sem laje, só parede → caixas **Laje** e
**Parede** DESLIGADAS por padrão (parede digitada, ex.: 2,60 m). Sem formas pré-definidas: seções de **5 em 5 cm**. Passa
estruturalmente e depois, por estética, **altura = maior viga L do projeto** (ex.: L 40x65 e 40x75; R passa 20x55 → 20x75).
Planilha `referencias/VIGA XX - VAR 00X00.xls` = concreto armado NBR 6118, **não usada**: a R é calculada na **planilha da L**
(bf = bw, laje "0", capa 0, 0,01 cordoalha na camada 2 quando sem protensão — tudo zero quebra a planilha).
**A L não pode mudar de forma alguma** → tudo da R é **cópia** (motor, porte C#), com testes que garantem fórmulas idênticas.

Regras RR1–RR8 (docs/10): bw ≥ 20 (era 15 até 2026-12-03), h ≥ 30, passo 5, por área; em cada seção 1º só barras (sem montagem_inf e sem faixa C143),
senão com protensão (só bw ≥ 25, regras normais da L); MRU/Msd ≥ 1,10; CA ≤ 160 só barras (tetos "R"); altura final = maior L
DEPOIS de dimensionada (só vigas L; se a R precisar de mais, fica a dela); camadas 15/20 → 2/2/2, 25 → 4/5/4, 30/35 → 6/7/6,
40/45 → 8/9/8, 50 → 10/11/10.

| Etapa | Entrega | Status |
|---|---|---|
| R0 | plano docs/10 + família `CASSOL-PREO-Viga-R` lida no Revit (SEÇÃO-Largura/Altura no tipo, TAXA-CA/CP, `R{h}-{bw}x{h}cm`) | ✅ |
| R1 | `engine/vpr_engine.py` = cópia do motor da L + linha "0" das lajes; `tests/validar_excel_vpr.py` (40 casos na planilha da L, Excel: 0 diferenças); V11 à mão idêntica | ✅ |
| R2 | `engine/vpr_otimizador.py` (RR1–RR8) + golden 12 casos | ✅ |
| R3 | porte C# `Core/Vigas/VPR/` (cópias da L + OtimizadorVPR) — 40/40 Excel, 12/12 golden | ✅ |
| R4a | Core `Vigas/VPR/Leitura|Escrita` (agrupamento, entradas com caixas, AlturaMaiorL, linha, plano de gravação) | ✅ |
| R4b | Revit `VPR/` + aba **R** nas janelas unificadas (R dimensionada depois da L; Aplicar L+T+I+R) | ✅ |
| R4c | teste do usuário no Revit (V10/V11 do 30.352-01) | ✅ 2026-12-03 |

| R5 | desenhos da seção/elevação na aba R (`VPR/UI/DesenhosR.cs`) | ✅ (testada no Revit 2026-12-03) |

---

## Etapa 8 — Memorial de cálculo  (ADIADA — depois das lajes; vale para todas as tipologias)

```
Implemente Relatorio/MemorialVPL.cs: para cada marca, copia o template
referencias/VIGA_00 - VPL_00X00.xlsx, preenche as células de entrada (mapa em docs/02) com a
solução final (incluindo cordoalhas, barras, ys) e salva como "<Marca>.xlsx" numa pasta escolhida.
Use ClosedXML (não exige Excel instalado). Ao abrir no Excel as fórmulas recalculam — o memorial é a
própria planilha que a engenharia já conhece. Gere também um resumo geral (uma linha por marca).
```
✅ Aceite: 🔶 você abre 2 memoriais no Excel e confere que todas as verificações dão "Tensão ok"
(exceto E143/J143, substituídas pela regra da faixa).

---

## Etapa 9 — Validação em obra real

```
Prepare um checklist e um comando "Comparar com dimensionamento manual": lê dos parâmetros atuais
do modelo as taxas que o projetista já gravou à mão e compara com o resultado do plugin, gerando
uma tabela (marca, taxa manual x plugin, seção manual x plugin, diferença %).
```
🔶 Rode em 1–2 obras já dimensionadas manualmente; me traga as divergências para calibrar
(teto de taxa passiva, ordem de troca de seção etc. — pendências P1–P8).

---

## Etapa 10 — Distribuição

```
Crie o empacotamento: pasta de deploy com o .addin e as DLLs por versão do Revit, script de
instalação (copia para %AppData%\Autodesk\Revit\Addins\<ano>) e um README de instalação para a
equipe. Adicione versão do assembly e a versão do add-in visível no botão (tooltip).
```

---

## Próximas tipologias e fases (repita este bloco)

```
Recebi a planilha <NOME>.xlsx (em referencias/). Siga o mesmo processo da VP-L:
1. Mapeie todas as células (entradas, fórmulas, verificações, nomes definidos) em docs/02-planilha-<X>.md.
2. Replique em engine/<x>_engine.py célula a célula, com comentário da célula de origem.
3. Adapte tests/validar_excel.py para gerar 40 casos, recalcular no Excel ou LibreOffice (etapa T0) e gerar
   tests/golden/<x>_casos.json; erro máximo deve ser ~1e-12.
4. Liste em docs/05 as fórmulas suspeitas e as regras de detalhamento que preciso definir.
5. Se calcvigas-main tiver motor dessa tipologia (VP-T, VR, lajes alveolares), compare-o com o
   golden adaptando tests/comparar_app_existente.py e registre as diferenças em docs/07.
Só depois de eu responder as regras: otimizador Python → porte C# → integração Revit.
```
Ordem sugerida: vigas T → I → U/R → **lajes** → **pilares**.
