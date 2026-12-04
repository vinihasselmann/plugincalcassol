# Ícones dos botões — prompt para o Claude Design (2026-12-04)

**Implementado 2026-12-04:** ícones entregues em `referencias/cassol-dimensionamento-icones-v2/` (6 botões; 16/32/@2x/64
+ SVG + folha de prévia). A pasta **não vai para o GitHub** (`.gitignore`, pedido do usuário). O `.csproj` do Revit embute
`*_16.png` e `*_32.png` dessa pasta como recurso `Cassol.Icones.{nome}_{tamanho}.png` **só se ela existir**;
`Icones.Para(nome, tamanho, letras)` carrega o PNG (normaliza para 96 dpi) e, sem ele, desenha o ícone de letras antigo.
→ No outro PC, copiar a pasta para `referencias/` à mão para ter os ícones (sem ela o build funciona com as letras).

## Prompt (colar no Claude Design)

```
Crie um conjunto de 6 ícones para os botões de um add-in do Autodesk Revit 2025 chamado "Cassol Dimensionamento",
usado pela Cassol Pré-Fabricados (estruturas de concreto pré-moldado: vigas protendidas e lajes alveolares).
Identidade visual: use a [LOGO DA EMPRESA] como referência de cores e estilo (paleta, cantos, peso do traço). NÃO coloque
a logo inteira dentro dos ícones (fica ilegível em 16 px) — no máximo um pequeno detalhe/acento de cor da marca, igual
em todos os ícones, para que se reconheçam como uma família.

Onde aparecem: na faixa de opções (Ribbon) do Revit, aba "Cassol", em 3 painéis. O Revit 2025 tem tema claro (fundo
~#F0F0F0) e tema escuro (fundo ~#3B4453): os ícones precisam ser legíveis nos dois.

Os 6 botões (nome no botão — o que faz — sugestão de desenho):
Painel "Vigas"
1. "Dimensionar vigas" (principal, o mais usado) — calcula a armadura das vigas pré-moldadas protendidas —
   seção transversal de uma viga pré-moldada em L ou I, vista de frente, com 3–4 pontos na parte de baixo (cabos
   de protensão).
2. "Conferir parâmetros" — confere se os parâmetros do modelo estão preenchidos — a mesma viga pequena + um
   visto (✓) ou uma lista de verificação.
3. "Diagnóstico leitura" — mostra o que o plugin leu das vigas do modelo, sem alterar nada — viga + lupa.
Painel "Modelo"
4. "Renumerar elementos" — renomeia os tipos e preenche as marcas (V01, V02, LA01…) — etiqueta/tag com "01" ou
   o símbolo #, sugerindo sequência numérica.
Painel "Lajes"
5. "Dimensionar lajes" (principal da laje, NOVO) — escolhe os cabos das lajes alveolares protendidas — seção
   transversal de laje alveolar (placa retangular com 4–5 furos ovais/circulares em linha) com pontos de cabos
   embaixo; opcional: seta de vão (↔) acima.
6. "Diagnóstico lajes" — mede o vão das lajes entre as vigas, sem alterar nada — a mesma laje alveolar +
   lupa ou régua/cota.

Requisitos técnicos:
- Tamanhos: 32×32 px (botão grande) e 16×16 px (botão pequeno); também 64×64 e 32×32 "@2x" para telas de alta
  resolução. Desenhe a versão de 16 px separadamente (simplificada), não só reduzida.
- Formato: PNG com fundo transparente + o SVG fonte de cada ícone.
- Alinhar ao grid de pixels; traço de 1 px nos de 16 px e ~2 px nos de 32 px; sem texto, exceto "01"/"#" no ícone 4.
- Paleta limitada (2–3 cores + o acento da marca); "Dimensionar" (1 e 5) um pouco mais destacados que os
  diagnósticos (3 e 6), que podem ser mais neutros.
- Mesmo estilo nos 6 (família): mesmo peso de traço, mesma perspectiva (seções vistas de frente, sem 3D).
- Nomes dos arquivos: dimensionar-vigas, conferir-parametros, diagnostico-leitura, renumerar-elementos,
  dimensionar-lajes, diagnostico-lajes — com o sufixo do tamanho: _16.png, _32.png, _16@2x.png, _32@2x.png, e .svg.
- Entregue também uma folha de prévia com os 6 ícones em 32 e 16 px lado a lado sobre fundo claro (#F0F0F0) e
  escuro (#3B4453).
```
