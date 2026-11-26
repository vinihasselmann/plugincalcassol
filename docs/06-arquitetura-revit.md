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
    Comandos/DimensionarVigasCmd.cs, ExportarParametrosCmd.cs
    Leitura/LeitorVigas.cs  (coleta, agrupamento por Marca de Tipo, pior caso)
    Leitura/MapeamentoParametros.cs  (config/mapeamento_parametros.json)
    Escrita/GravadorResultados.cs  (taxas, troca de tipo — em Transaction)
    UI/JanelaDimensionamento.xaml  (WPF)
    Relatorio/MemorialVPL.cs  (preenche o template .xlsx da planilha como memorial)
  Cassol.Dimensionamento.addin
config/
  mapeamento_parametros.json
  padroes_projeto.json   (fck, CAA, capa, cobrimento, uso, revestimento, acidental…)
```

## Fluxo do comando "Dimensionar vigas"
1. Coleta `FamilyInstance` de vigas estruturais das famílias VP-L (seleção ou vista/modelo inteiro).
2. Agrupa por **Marca de Tipo**. Para cada grupo, extrai dados de cada instância e escolhe o
   **pior caso** (maior Msd de cálculo — rodar o motor em todas e pegar o maior Msd).
3. Mostra janela: uma linha por marca com entradas lidas (editáveis: cargas, laje, CAA, uso),
   resultado (seção, armadura, taxas, C143 vs H140, avisos) e checkbox "aplicar".
4. "Aplicar": grava taxas nos parâmetros; se houve troca de seção, troca o tipo (cria o tipo no
   catálogo se não existir) — **somente após aprovação**.
5. Gera memorial (template Excel preenchido) por marca + log CSV.

## Princípios
- Núcleo 100% testável sem Revit; porte C# validado contra `tests/golden/*.json` (rel. 1e-9).
- Toda escrita no modelo em uma única `TransactionGroup` com nome claro (Ctrl+Z desfaz tudo).
- Unidades: Revit API trabalha em pés → converter na borda (`UnitUtils`).
- Nada de nomes de parâmetro hardcoded: tudo em `mapeamento_parametros.json`.
