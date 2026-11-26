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
