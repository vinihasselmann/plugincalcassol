# 06 — Arquitetura do add-in Revit

## Solução (`src/`)
```
src/
  Cassol.Dimensionamento.sln
  Cassol.Dimensionamento.Core/        net8.0 — sem Revit
    Vigas/VPL/EntradaVPL.cs, MotorVPL.cs, ResultadoVPL.cs
    Vigas/VPL/OtimizadorVPL.cs, ConfigOtimizador.cs
    Catalogo/CatalogoSecoes.cs  (lê catalogo_secoes.json embutido)
  Cassol.Dimensionamento.Core.Tests/  xUnit — golden JSON de tests/golden/
  Cassol.Dimensionamento.Revit/       add-in Revit 2025 (net8.0-windows, WPF)
    App.cs (Ribbon "Cassol" > "Dimensionar vigas")
    Comandos/DimensionarVigasCmd.cs, ConferirParametrosCmd.cs
    Leitura/LeitorVigas.cs  (coleta, pisos apoiados, agrupamento por Marca de tipo, moda do vão)
    Leitura/MapeamentoParametros.cs  (config/mapeamento_parametros.json)
    Escrita/GravadorResultados.cs  (taxas, troca de tipo — em Transaction)
    UI/JanelaEntradas.xaml, UI/JanelaDimensionamento.xaml  (WPF)
    Relatorio/MemorialVPL.cs  (preenche o template .xlsx da planilha como memorial)
  Cassol.Dimensionamento.addin   (manifesto; DLLs em Addins\2025\Cassol.Dimensionamento\)
build.ps1                        (build + testes + instalação no Revit 2025)
config/
  mapeamento_parametros.json
  padroes_projeto.json   (fck, CAA, capa, cobrimento, uso, revestimento, acidental…)
```

## Fluxo do comando "Dimensionar vigas"
1. Coleta as vigas VP-L (`CASSOL-PREO-Viga-L`, Quadro estrutural) da seleção ou da vista/modelo.
2. Detecta, por geometria, os **Pisos** apoiados em cada lado da viga e lê do FloorType:
   Modelo (LPxx), Marca de tipo, LAJE-Vão, LAJE-Sobrecarga e a capa (camada de capeamento).
3. Agrupa por **Marca de tipo** (aviso se vazia ou "0"). O vão do grupo é a **moda de
   PEÇA-Comprimento** (empate → o maior). bf = SEÇÃO-Largura − ASSENTO-Largura.
4. **Janela de entradas** (com desenhos da seção e da viga): confirma e edita vão da laje,
   revestimento, acidental, uso, CAA, fck, cargas pontuais e parede. Valores do modelo vêm pré-preenchidos.
5. Otimiza cada marca (regras de docs/03, cálculo do MotorVPL) e mostra a **janela de
   dimensionamento**: seção (reduzir/aumentar/L estendida), armadura, taxas, C143 × H140, avisos e
   checkbox "aplicar".
6. "Aplicar": grava `TAXA-CA` e `TAXA-CP` no tipo; se houve troca de seção, troca o tipo (cria o
   tipo se não existir) — **somente após aprovação**.
7. Gera o memorial (template Excel preenchido) por marca + log CSV.

Estado (etapa 7): "Aplicar" grava as linhas marcadas numa TransactionGroup "Cassol - Dimensionamento
de vigas": taxas no tipo; troca de seção → tipo "L{h}-{bw}x{hinf}cm-{marca}" (reaproveitado ou duplicado
do atual, com SEÇÃO-/ASSENTO- ajustados e a mesma Marca de tipo), todas as peças da marca trocadas, tipo
antigo mantido; log CSV "<modelo> - Cassol dimensionamento.csv" ao lado do .rvt. Etapa 6: "Dimensionar vigas" lê o modelo, abre a janela de entradas (desenhos da seção L e
da elevação; padrões da obra + sobrescrita por marca; lajes, cargas pontuais e parede) e a janela de
dimensionamento (otimizador em background, contadores/filtros, configuração). Aplicar (etapa 7) e
memorial (etapa 8) ainda desabilitados. Histórico: etapa 4 em andamento (comando "Conferir parâmetros" pronto; aguardando CSV do modelo). Etapas 1–3 concluídas (MotorVPL e OtimizadorVPL portados e validados — paridade com os golden; aba "Cassol" com o botão "Dimensionar vigas" mostrando
"Olá", build.ps1 instalando em `%AppData%\Autodesk\Revit\Addins\2025`).

## Princípios
- Núcleo 100% testável sem Revit; porte C# validado contra `tests/golden/*.json` (rel. 1e-9).
- Toda escrita no modelo em uma única `TransactionGroup` com nome claro (Ctrl+Z desfaz tudo).
- Unidades: Revit API trabalha em pés → converter na borda (`UnitUtils`).
- Nada de nomes de parâmetro hardcoded: tudo em `mapeamento_parametros.json`.

---

# T7 — integração da VP-T no Revit (proposta 2026-11-27, **APROVADA** com ajustes — ver §Decisões do usuário)

## Restrição que manda no desenho
Regra inviolável: **nada que mude o resultado da VP-L**. Hoje toda a cadeia Revit/UI é tipada para a L
(`GrupoViga`/`CenarioLaje` carregam `EntradaVPL`; `EntradasMarca`, `ResumoResultado`, `PlanoGravacao`, `VmEntradas`,
`VmDimensionamento`, `GravadorResultados` dependem dela). E **leitura Revit, janelas e gravação não têm testes
automáticos** — uma refatoração para "genérico" não teria como ser provada idêntica só por pytest/xUnit.

## Opções consideradas
| | A — pilha T paralela | B — refatorar tudo para genérico | **C — híbrida (recomendada)** |
|---|---|---|---|
| Arquivos da L alterados | nenhum | muitos (leitura, UI, gravação) | **nenhum** (só `App.cs` ganha 1 botão) |
| Risco para a L | zero | alto (Revit/UI sem teste) | **zero** |
| Duplicação | alta, e repetida em I/R | nenhuma | média: só na T; I/R reaproveitam a pilha nova |
| Quando a L entra no genérico | nunca | já | só se você pedir, com validação no Revit |

**C — híbrida:** a L fica **congelada** na pilha atual. A T nasce numa pilha **nova e já genérica por tipologia**
(pensada para T agora e I/R depois). Helpers comuns e estáveis são **chamados sem alteração** (somente leitura):
`AgrupadorVigas.Moda/MarcaVazia`, `LeitorPisos`, `DetectorPisos`, `RevitParametros`, `Votacao`, `LimitesTaxas`,
`PadroesProjeto`, `Observavel` (MVVM). Se a T precisar de comportamento diferente em algum deles → **cópia** na
pilha nova, nunca alteração do original.

## Pilha nova (opção C)
```
Core (sem Revit)
  Vigas/Tipologias/                         ← genérico, usado por T agora e I/R depois
    ITipologia.cs           contrato: ler grupo → entradas → otimizar → resumo → plano de gravação
    GrupoTipologia.cs       marca, instâncias, histograma/moda do vão, cenários, avisos
    DimensionadorGrupoTip.cs  pior caso entre cenários (mesma regra P18 da L)
    ResumoTipologia.cs      linha da tabela (status, seção, armadura, faixa, taxas, avisos)
    PlanoGravacaoTip.cs     taxas arredondadas (CA múltiplo de 5, CP inteiro), nome do tipo, log
  Vigas/VPT/Leitura/
    VigaLidaT.cs, AgrupadorVigasT.cs        cenário = PAR de lajes (esq., dir.) por instância
    EntradasMarcaT.cs                        duas lajes editáveis, engaste esq./dir., parede, uso…
    TipologiaVPT.cs                          implementa ITipologia com MotorVPT/OtimizadorVPT
config/mapeamento_parametros_vpt.json        (arquivo NOVO; o da L é travado)
Revit
  Comandos/DimensionarVigasTCmd.cs           botão NOVO "Dimensionar vigas T" (o da L fica igual)
  Leitura/LeitorVigasT.cs                    família CASSOL-PREO-Viga-T, Modelo "T"
  Escrita/GravadorTipologia.cs               TransactionGroup própria, tipo novo, taxas, log
  UI/T/JanelaEntradasT.xaml, JanelaDimensionamentoT.xaml (+ VMs)   desenho da seção T com 2 lajes
```

## Mapeamento Revit da T (de docs/08 §Família T)
| Campo | Parâmetro | Nível |
|---|---|---|
| h.p (altura pré-moldada) | `SEÇÃO-Altura` | tipo |
| bw | `ALMA-Largura` | tipo |
| h.3 (mesa) | `MESA SUPERIOR-Altura` | tipo |
| h.2 (mísula) | `ABA SUPERIOR-Altura` (só leitura; conferir = 10) | tipo |
| hc | `EXTENSÃO DA ALMA-Altura` (conferir = 0) | tipo |
| hinf (h.1) | **= SEÇÃO-Altura − ABA SUPERIOR-Altura − MESA SUPERIOR-Altura** | calculado |
| Marca / tipologia | `Marca de tipo` / `Modelo` = "T" | tipo |
| vão | `PEÇA-Comprimento` (moda por faixas de 10 cm, como a L) | instância |
| saídas | `TAXA-CA`, `TAXA-CP` | tipo |
| conferência | `SOLIDARIZAÇÃO-Altura` ≈ laje + capa → aviso se diferente (análogo P19) | tipo |

## Regras de leitura específicas da T
- **Pisos dos dois lados:** `DetectorPisos` sem alteração, chamado com meia largura = **(bw + 40)/2** (borda da
  mesa) em vez de bw/2 — na T a laje apoia sobre a mesa e o vão entre as pontas é concreto moldado no local.
  Conferir no `rvt-exemplo` pela ponte MCP antes de fechar.
- **Cenário = par (laje esq., laje dir.)** de cada peça; pares diferentes na mesma marca → pior caso (P18).
- Capa = a do piso apoiado (como a L); engaste = 0 por padrão, editável (RT9).

## Gravação da T
- TransactionGroup "Cassol - Dimensionamento de vigas T"; tipo novo `T{h}-{bw}x{hinf}cm-{marca}` (reaproveita se
  existir, senão duplica o atual) com `SEÇÃO-Altura`, `ALMA-Largura`, `MESA SUPERIOR-Altura`; mesma Marca de tipo;
  todas as peças da marca trocadas; tipo antigo mantido; `TAXA-CA`/`TAXA-CP` arredondadas como na L.
- Log CSV próprio: "<modelo> - Cassol dimensionamento VPT.csv" (o da L não muda de formato).

## Decisões pedidas ao usuário
1. Aprovar a opção **C** (L congelada; pilha nova genérica; L só migra se você pedir).
2. Botão **separado** "Dimensionar vigas T" agora (unificar num botão só depois, quando a L migrar).
3. **T com laje de um lado só** (peça de borda): (a) não dimensiona e avisa; (b) o projetista escolhe a laje do
   outro lado na janela de entradas; (c) outra regra.
4. Log CSV **separado** para a T.

## Garantias da L durante a T7
- Nenhum arquivo da L editado (conferível por `git diff`); `tests/test_vpl_intocavel.py` ampliado para travar também
  os arquivos Revit/UI/Escrita/Leitura da L e `App.cs` só com a linha do botão novo.
- 🔶 Teste no Revit: rodar "Dimensionar vigas" (L) antes/depois da T7 no mesmo modelo → mesmo resultado.

## Decisões do usuário (2026-11-27)
1. **Opção C aprovada** (L congelada; pilha nova para a T; L só migra se o usuário pedir).
2. **Um botão só** "Dimensionar vigas". Implementação sem tocar na L: o botão passa a chamar um **comando roteador
   novo** (`DimensionarVigasRoteadorCmd`). Só L na seleção/vista → executa o `DimensionarVigasCmd` da L **sem
   nenhuma alteração**; só T → fluxo da T; L e T juntas → pergunta qual tipologia dimensionar. Única linha alterada
   fora da pilha nova: o destino do botão em `App.cs`.
3. **T com laje de um lado só:** a marca aparece com aviso e o **projetista informa a laje do lado vazio** na janela
   de entradas (ou escolhe a mesma do outro lado); até lá a marca fica "não pronta".
4. **Log CSV separado:** "<modelo> - Cassol dimensionamento VPT.csv".

## Conferido no modelo (ponte MCP, 2026-11-27)
- Viga T `T45-40x25cm` eixo x = 900 cm, mesa 860–940; laje esq. (LP26,5, capa 7) termina em x = 880, laje dir.
  (LP20, capa 5) começa em x = 920 → apoiam 20 cm sobre a mesa. Sonda do `DetectorPisos` na borda da mesa + 5 cm
  (meia largura (bw + 40)/2) cai dentro das duas lajes e é robusta também quando a laje termina mais longe da alma.
- O modelo tem lajes diferentes nos dois lados (h.4 = 27 − 20 = 7) — caso de teste real do degrau.

## Fases da T7
- **T7a** Core (sem Revit, com xUnit): `Core/Vigas/VPT/Leitura/` — VigaLidaT, CenarioT (par de lajes), GrupoVigaT,
  AgrupadorVigasT, EntradasMarcaT/EditorEntradasT, DimensionadorGrupoT, ResumoResultadoT, PlanoGravacaoT; padrões da T
  em `config/padroes_vpt.json` (arquivo novo; `padroes_projeto.json` é travado — dele só se LÊ obra, uso, rev e tetos "T").
- **T7b** Revit: `config/mapeamento_parametros_vpt.json`, LeitorVigasT, GravadorResultadosT, roteador, janelas T.
- **T7c** 🔶 instalação (Revit fechado) e teste no modelo; L antes/depois igual.

## Andamento da T7 (2026-11-27)
- **T7a ✅** `Core/Vigas/VPT/Leitura/` (LeituraT: VigaLidaT, CenarioT, GrupoVigaT, PadroesVPT, AgrupadorVigasT;
  EntradasMarcaT + EditorEntradasT com "usar a mesma laje do outro lado"; ResultadoGrupoT: DimensionadorGrupoT +
  ResumoResultadoT) e `Core/Vigas/VPT/Escrita/PlanoGravacaoT.cs`; `config/padroes_vpt.json`. Testes `LeituraVPTTests` (8).
- **T7b ✅** `config/mapeamento_parametros_vpt.json`; `Revit/VPT/` (LeitorVigasT, GravadorResultadosT, DimensionarVigasTCmd,
  UI: VmEntradasT, VmDimensionamentoT, DesenhosT — seção T com as duas lajes —, JanelaEntradasT, JanelaDimensionamentoT);
  `Revit/Comandos/DimensionarVigasRoteadorCmd.cs`. Arquivos existentes alterados: **só** `App.cs` (destino/tooltip do
  botão) e o `.csproj` (copia os 2 JSON da T). Nenhum arquivo da L alterado — trava ampliada para 41 arquivos.
- **T7c ✅** 2026-12-03: instalada e testada no Revit pelo usuário (botão único, abas L | T).

## Revisão 2026-11-27 — um botão dimensiona TUDO (abas L | T)
Esclarecimento do usuário: a separação exigida é a dos **motores de cálculo**; a interface pode ser única.
- **"Dimensionar vigas"** → `Comandos/DimensionarTodasCmd`: lê **todas** as vigas L e T da **seleção** ou, sem seleção,
  do **modelo inteiro** (antes: vista ativa). `LeitorVigas.Ler`/`LeitorVigasT.Ler` ganharam `modeloInteiro` (padrão =
  comportamento original — o "Diagnóstico leitura" continua lendo a vista ativa).
- **Janela de entradas unificada** (`UI/Unificada/JanelaEntradasTodas`): padrões da obra comuns + abas "Vigas L" e
  "Vigas T" (painéis `PainelEntradasL/T`, gerados como cópia das janelas existentes — que não foram alteradas).
- **Janela de dimensionamento unificada** (`JanelaDimensionamentoTodas`): contadores gerais, abas com a tabela de cada
  tipologia (L: C143×H140; T: C228×H223), "Dimensionar tudo" calcula L e depois T, **Aplicar** grava as duas numa
  TransactionGroup "Cassol - Dimensionamento de vigas (L e T)" (os gravadores de cada tipologia rodam dentro dela) →
  um Ctrl+Z desfaz tudo; logs CSV continuam separados (L e VPT). Tetos de taxa: a aba T usa as mesmas linhas da aba L.
- O roteador (pergunta L/T) foi removido. `DimensionarVigasCmd` (só L) e `DimensionarVigasTCmd` (só T) continuam no
  código, fora do botão.

## VP-I no Revit (etapa I7) — mesma opção C da T
- **I7a ✅ (2026-12-03, Core, sem Revit):** `Core/Vigas/VPI/Leitura/` — `LeituraI.cs` (VigaLidaI com a geometria da
  planilha bs/bw/ba/h.1…h.5 + `MotivoBloqueio` p/ forma 7; CenarioI = par de lajes; GrupoVigaI com `Bloqueio`; PadroesVPI;
  AgrupadorVigasI: moda do vão, tipo mais frequente, pares de lajes → pior caso, I de borda → lado manual; avisos de
  geometria fora do catálogo e de mesa superior mais larga que a inferior), `EntradasMarcaI.cs` (EditorEntradasI — além
  da T: cargas extras SC-G1/SC-G2/SC-Q, engaste, parede), `ResultadoGrupoI.cs` (DimensionadorGrupoI + ResumoResultadoI com
  C221 e forma) e `Escrita/PlanoGravacaoI.cs` (log CSV próprio). Config nova `config/padroes_vpi.json` (fixos da planilha I
  + **tetos da I: CP 50** — vencem o "I" de `padroes_projeto.json`, que é travado; se o projetista salvar um teto "I" no
  arquivo do usuário, vale o dele: `PadroesVPI.LimitesEfetivos`). Testes `LeituraVPITests` (10).
- **Nome do tipo novo — PROVISÓRIO:** `{seção do catálogo}-{marca}` (ex.: `I1-80x50-V01`) até ler a família I (I13); o
  rvt-exemplo tem `I70-40x70cm`.
- **I7b ✅ (2026-12-03):** `config/mapeamento_parametros_vpi.json` (família `CASSOL-PREO-Viga-I`, Modelo "I"; h.3 =
  SEÇÃO-Altura − h.1 − h.2 − h.4 − h.5; larguras das mesas lidas, com fallback alma + 2·aba); `Revit/VPI/LeitorVigasI.cs`
  (sonda das lajes na borda da mesa superior bs/2 + 5; **I16: EXTENSÃO DA ALMA ≠ 0 ou SEÇÃO SUPERIOR ligada → avisa e não
  dimensiona**); `Revit/VPI/GravadorResultadosI.cs` (TransactionGroup própria; tipo novo = `tipo_revit` + `-{marca}`;
  grava ALMA-Largura, ABA INFERIOR/SUPERIOR-Lagura = (mesa − alma)/2, as alturas e SEÇÃO-Altura — as larguras das mesas
  são fórmula; log "… - Cassol dimensionamento VPI.csv"); `Revit/VPI/UI/` (VmEntradasI com cargas extras SC-G1/G2/Q,
  VmConfigI — faixa −5…+5 editável, linha "I" da tabela de tetos com o teto efetivo da I —, VmDimensionamentoI, DesenhosI
  — seção I cotada com as duas lajes e elevação); `UI/Unificada/PainelEntradasI` e `PainelDimensionamentoI` (coluna C221);
  **aba I** em VmTodas/JanelaEntradasTodas/JanelaDimensionamentoTodas; `DimensionarTodasCmd` lê L + T + I do modelo inteiro
  (ou seleção) e o Aplicar grava as três numa TransactionGroup só; `.csproj` copia os 2 JSON da I. Nenhum arquivo travado
  da L alterado (só DimensionarTodasCmd, VmTodas e as janelas unificadas, que não são da L).
- **I7c:** instalar com o Revit fechado e testar no modelo (como a T7c).

## Peças no modelo (2026-12-03)
Na janela unificada de dimensionamento, a barra acima do detalhe da marca lista "todas da marca ×N" e, se a marca tem
tipos diferentes, um link por tipo. Clique = `PecasNoModelo.Mostrar` (definida no `DimensionarTodasCmd`): `Selection.SetElementIds`
+ `ShowElements` com a janela escondida e um TaskDialog "Esc (ou Fechar) para voltar" (opção B do usuário). A janela é modal: girar/zoom
com o mouse só depois de fechá-la (janela não-modal exigiria gravar via ExternalEvent — não feito).
