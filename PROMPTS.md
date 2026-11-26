# Roteiro de implementação — prompts para o Claude Code (VS Code)

Como usar:
- Abra a pasta `plugin-dimensionamento-cassol` no VS Code e inicie o Claude Code nela.
- Rode **um prompt por vez**, na ordem. Só avance quando o critério de aceite for atendido.
- Cada prompt assume que o Claude leu o `CLAUDE.md` (ele lê automaticamente ao abrir a pasta).
- Faça um commit git ao fim de cada etapa (`git init` no prompt 0).
- 🔶 = etapa que precisa de algo seu (arquivo, resposta ou teste no Revit).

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

## Etapa 8 — Memorial de cálculo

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
3. Adapte tests/validar_excel.py para gerar 40 casos, recalcular no LibreOffice e gerar
   tests/golden/<x>_casos.json; erro máximo deve ser ~1e-12.
4. Liste em docs/05 as fórmulas suspeitas e as regras de detalhamento que preciso definir.
5. Se calcvigas-main tiver motor dessa tipologia (VP-T, VR, lajes alveolares), compare-o com o
   golden adaptando tests/comparar_app_existente.py e registre as diferenças em docs/07.
Só depois de eu responder as regras: otimizador Python → porte C# → integração Revit.
```
Ordem sugerida: vigas T → I → U/R → **lajes** → **pilares**.
