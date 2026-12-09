# Mapa do P-Calc 1.4 (fase PI1)

Fonte: descompilação local do `referencias/PCalc-1.4.exe` (CFR 0.152; 52 classes, ~16 mil linhas) em
`ferramentas/pcalc-local/fonte/` — **só local, nunca no git** (como regenerar: `ferramentas/pcalc/README.md`).
Autor do programa: Sander David Cardoso ("versão educacional, livre para compartilhar"). Bibliotecas: JFreeChart
(gráficos) e iText (memória PDF).

Objetivo deste mapa: permitir a réplica bit a bit em Python (`engine/pcalc_engine.py`, PI2b) e a janela "idêntica"
no Revit (RP10, PI6b). **Nada aqui é "corrigido"**: o que parece erro do P-Calc está listado em §11 e fica como está.

---

## 1. Unidades internas

| Grandeza | Unidade | Exemplo (`P1`) |
|---|---|---|
| fck, fyk, Es, tensões | **tf/cm²** | fck 0,5 (= 50 MPa); fyk 5; Es 2100 |
| N | tf (compressão **negativa**) | −155,08 |
| Momentos (entrada/saída) | tf·m | 37,47 |
| Dimensões da seção, cobrimento, Ø | cm | 60×60; cob 2,5; Ø 2,5 |
| Comprimento do pilar `l` | cm na entrada (`DadosSecao.l`); **m** dentro de `CalculaEsforcos` | 1518 |
| Deformações | ‰ | εc2 = 2, εcu = 3,5 |
| Áreas | cm² | Ac 3600; As 78,54 |

Os somatórios de momento interno são feitos em tf·cm e divididos por 100.

## 2. Entradas (classe `Dados`, serializada em Java = arquivo de projeto, ex. `referencias/P1`)

`Dados` = `config` (DadosConfig) + `secao` (DadosSecao) + `armacao` (DadosArmacao) + `esforcos` (DadosEsforcos) +
`resultados` (DadosResultados) + `erros` (DadosErros) + `unidades` + `versaoFull`.

### 2.1 Configuração (`DadosConfig`, padrões de `configDefault/ConfigIniciais`)

| Campo | Padrão | `P1` | Significado (tela) |
|---|---|---|---|
| tipoCurvaC | 0 | 0 | diagrama tensão-deformação do concreto (parábola-retângulo NBR 6118) |
| fck | 0,2 | **0,5** | tf/cm² (Materiais) |
| fyk / Es | 5 / 2100 | idem | CA-50 |
| γf / γf3 / γc / γs | 1,4 / 1,1 / 1,4 / 1,15 | idem | Materiais / Critérios |
| coefF | 1 | 1 | coeficiente de fluência φ (εc2 e εcu × (1+φ)) |
| considerarFluencia | 2 | 2 | **1** sempre · **2** só se λmáx > 90 · **3** nunca (0 = código morto, §11) |
| taxaAs | {0,004; 0,04} | idem | ρmín / ρmáx (fração de Ac) |
| tolIt / tolSomaN / tolVarLn | 1000 / 0,001 / 0,001 | idem | iterações; tolerância ΣN (tf); tolerância de x (relativa) |
| nSecao | 400 | 400 | nº de elementos da discretização (≤ 4000) |
| nGraficoMr / nGraficoMomCurv | 100 / 30 | idem | pontos das curvas (≤ 400 / ≤ 100) |
| limMb | true | true | limita M_B ≥ −0,5·M_A no Método Geral (§5.4) |
| limMomentoMin | true | true | verifica M1d,mín = Nsd(0,015+0,03h) |
| calcular2ord | 1 | 1 | **1** sempre · **2** só se λ ≥ λ1 · **3** não calcular |
| metodoSegOrd | 1 | 1 | ver §5 |
| cAA / cobrimento / controleCob | 1 / 2,5 / false | idem | classe de agressividade; cobrimento (cm) |
| fiDim | {T,T,T,T,T,F,F} | idem | Ø permitidos no dimensionamento automático: 10 / 12,5 / 16 / 20 / 25 / 32 / 40 mm |
| espMin | 3 | 3 | espaçamento mínimo livre (cm) — também ≥ 2 cm e ≥ Ø |
| fiEst / limFiEst | 0,5 / true | idem | Ø do estribo; se true, Ø25 → estribo 6,3; Ø32 → 8; Ø40 → 10 |
| custoAs / custoArm | 4 / 1 | idem | R$/kg de aço; R$/m de barra (§8) |

### 2.2 Seção (`DadosSecao`)

- `tipoSecao`: "Retangular", "Retangular Vazada", "Circular", "Circular Vazada" (+ "I" na discretização).
- `tipoVinculacao`: **0** Única seção (sem 2ª ordem; só esforços de uma seção) · **1** Pilar biapoiado ·
  **2** Pilar em balanço. `P1` = 1 (biapoiado, l = 1518 cm).
- hx, hy (cm); para vazadas, espessuras; xm, ym (centro de gravidade); Ix, Iy (cm⁴); Ac; l; λx, λy, λmáx
  (`P1`: 60×60, xm = ym = 30, Ix = Iy = 1 080 000, Ac 3600, λ 88).
- λ = lFlamb·√(Ac/I) com lFlamb = l (biapoiado) ou 2l (balanço).

### 2.3 Armação (`DadosArmacao.listaAs`)

Lista de barras `[x, y, As, Ø]` em cm a partir do canto inferior esquerdo. Telas: **Armação 1** (arranjo por nº de
barras nos lados, cobrimento d′) e **Armação 2** ("Por coordenadas", tabela editável; Ctrl + botão).
`P1`: 16 Ø25 (5 por lado, contorno), As = 78,54 cm² (ρ = 2,18 %).

### 2.4 Esforços (`DadosEsforcos.listaEsforcos`)

Uma linha por combinação: **`[N, Mx_topo, My_topo, Mx_base, My_base]`** (tf, tf·m, valores **característicos** —
o programa multiplica por γf). `P1`: `[[-155,08; 0,01; 0; 37,47; 3,74], [-127,43; 0,01; 0; 37,47; 3,74]]`
(= Fz máx e Fz mín da planilha REV.09; My = 10 % Mx — RP3).

## 3. Fluxo de cálculo

`JFramePrincipal.verifica()` (botão "Calcular!"):

```
se há barras:  erros.iniciarErros → DiscretizaSecao → CurvaMr → CalculaMomCurv → CalculaEsforcos
               → CalculaFs → CalculaFsMomentoMin          (na verificação, sempre todas)
senão:         dimensiona()  — só se dados.versaoFull (o exe distribuído tem versaoFull = false:
               o usuário arma "na mão" e verifica). O plugin terá o automático (RP9).
```

`Dimensiona.calculaFs()` (usado em cada tentativa do automático) repete a cadeia: DiscretizaSecao →
`iniciarErros` → CurvaMr → CalculaMomCurv (se calcular2ord 1 ou 2) → CalculaEsforcos → CalculaFs →
CalculaFsMomentoMin (se limMomentoMin) → devolve `fsMin`.

**Aprovação:** FS mínimo (todas as combinações, todos os pontos ao longo do pilar e o momento mínimo) **≥ 1,0**.
O FS é truncado em 2 casas (`floor(fs·100)/100`). `P1`: FS por ponto [2,27; 1,29; 8694,11] e [2,19; 1,43; 8377,72];
FS mín = **1,29** (comb. 0, ponto central).

⚠️ **Ordem das chamadas importa (PI2b):** `CurvaMr.calculaMr` guarda o estado do solver (`xAnterior`, `limXMin`,
`limXMax`) entre chamadas (partida "quente"). A réplica em Python tem de fazer **as mesmas chamadas na mesma ordem**
para dar o mesmo número.

## 4. Seção resistente

### 4.1 `DiscretizaSecao`

- Retangular: nHx = max(10, (int)√(hx·nSecao/hy)); nHy = max(10, nSecao/nHx) (divisão inteira). Elemento =
  `[x, y, área, dx, dy]` com coordenadas **relativas ao CG** (x − xm, y − ym); mais os 4 vértices com área 0
  (para achar a fibra extrema). Vazadas, circulares e "I" têm discretização própria (mesmo formato).
- Barras → `secaoS = [x − xm, y − ym, As]`.

### 4.2 Diagramas dos materiais (`CurvaMr`, `CurvaMrRotEixos`, `ELS`)

- fck ≤ 0,5 tf/cm² (≤ 50 MPa): n = 2; εc2 = 2 ‰; εcu = 3,5 ‰.
  Senão: n = 1,4 + 23,4(0,9 − fck)⁴; εc2 = min(2 + 0,085(100fck − 50)^0,53; 2,6); εcu = 2,6 + 35(0,9 − fck)⁴.
- fcd = fck/γc; fyd = fyk/γs.
- Concreto (ε em ‰, compressão negativa): −εc2 < ε < 0 → σ = −0,85·fcd·[1 − (1 + ε/εc2)ⁿ];
  −εcu·1,0001 ≤ ε ≤ −εc2 → σ = −0,85·fcd; tração = 0.
  Em `CurvaMrRotEixos`/`ELS` o 0,85 vira `betaC` (0,85 na curva de cálculo; **1,10** na curva com γf3 — "Curva com
  1.10fcd" no gráfico do EI sec).
- Aço: elastoplástico (Es·ε limitado a ±fyd), **descontando o concreto deslocado** (σs − σc(ε)).
- Fluência: se considerarFluencia = 1, ou = 2 e λmáx > 90 → εc2 e εcu × (1 + coefF).

### 4.3 `CurvaMr` — diagrama de interação Mx × My para cada Nd

- Nd = γf·N. Para cada ângulo θj = j·2π/(nGraficoMr − 1), `calculaMr` acha a profundidade da linha neutra por
  **regula falsi** sobre os domínios de deformação (pivôs εcu / 10 ‰ / εc2) com ΣN = Nd (tolerâncias §2.1) e
  integra Mrx, Mry.
- Também gera as curvas Nrd × Mrd (FCN) por `momExt(−εc2)` e `momExt(10)` — gráficos "Diagrama de Interação N, M".
- Se a seção não resiste ao Nd → erro "A seção não resiste ao esforço normal Nd" (`erros.listaErroNrd`), FS = 0.

### 4.4 `CalculaMomCurv` — momento × curvatura e EI secante

Para cada combinação, 8 curvas M × 1/r (`CurvaMrRotEixos`, bisseção): θ = 0, π (eixo x, ±) e π/2, 3π/2 (eixo y, ±),
cada uma **sem γf3** (βc 0,85) e **com γf3** (Nd/γf3, βc 1,10). EI sec (por sentido) = Mu/γf3 ÷ curvatura
interpolada na curva com γf3 (`CalculaEIAprox`); `getEIsec(comb, M, eixo)` devolve EI·1000 conforme o sinal de M.

### 4.5 `ELS` — rigidez secante na flexão oblíqua (método 5)

Dado (Nd, Mx, My): procura o ângulo da LN em que o momento interno tem a direção do externo (passo inicial 1°,
depois regula falsi; tolerância 100·tolVarLn·π/180) e o x da LN em que |M interno| = |M externo| (regula falsi);
`calculaMrd` usa bisseção em x. Devolve `[θLN, εcg, curvatura, MintX, MintY, curvX, curvY, EIx, EIy]`
(EI = M/curv·1000). Com βc = 1,1 e fluência quando aplicável.

## 5. Esforços solicitantes (`CalculaEsforcos`)

- l em **m**; lFlamb em **cm**: l (biapoiado) ou 2l (balanço). Eci = 5600·√(100·fck)/100 (tf/cm²).
- Nsd = γf·N. Mx: topo = γf·esf[1], base = γf·esf[3] (usa **hy** como h). My: topo = −γf·esf[2], base = −γf·esf[4]
  (usa **hx**). h nas fórmulas em **m**.
- n pontos ao longo do pilar: 3 (base, meio, topo) nos métodos 1–3; **11** nos métodos 4 e 5.
- **tipoVinculacao 0** (única seção): Msd = γf·esf[1], esf[2]; sem 2ª ordem.
- Combinação com erro de Nrd → esforços `null` (FS 0).

### 5.1 1ª ordem (`calculaMomento1Ord`) e αb (`calcula/AlphaB`)

- Métodos 1–3, **biapoiado**: Ma = max(|Mt|,|Mb|), Mb' = min(...), Ma negativo se Mt·(−Mb) < 0 (curvatura dupla);
  αb = min(1; max(0,6 + 0,4·Mb'/Ma; 0,4)); momento central = αb·(o maior, com sinal); vetor md = [−Mbase, Mi, Mtopo].
- **Balanço**: Ma = −Mbase, Mc = (Mtopo − Mbase)/2, αb = min(1; max(0,8 + 0,2·Mc/Ma; 0,85)).
- Métodos 4–5: diagrama linear em 11 pontos (biapoiado: −Mbase + (Mbase+Mtopo)/l·z; balanço: idem pela ponta);
  com limMb, se curvatura dupla, o menor extremo é limitado a 0,5 × o maior.

### 5.2 Quando calcular a 2ª ordem

- calcular2ord = 1 e Nsd < 0 → sempre.
- calcular2ord = 2 e Nsd < 0 → só se λ ≥ λ1, λ1 = **round**(min(90; max(35; (25 + 12,5·e1/h)/αb))),
  e1 = max(|Mt|,|Mb|)/|Nsd|.
- calcular2ord = 3 ou Nsd ≥ 0 (tração) → M2 = M1.

### 5.3 Métodos (tela "2ª Ordem local")

| nº | Nome na tela | Fórmula (código) |
|---|---|---|
| 1 | Pilar-Padrão com curvatura aproximada | ν = \|Nsd/(Ac·fcd)\|; 1/r = min(0,005/(h(ν+0,5)); 0,005/h); M2,meio = M1,meio − Nsd·(le/100)²/10·1/r·sinal(M1,meio) |
| 2 | Pilar-Padrão com rigidez κ aproximada | a = 5h; b = −h²Nsd + Nsd·(le/100)²/320 − 5h·\|M1\|; c = Nsd·h²·\|M1\|; M = (−b + √(b² − 4ac))/(2a)·sinal |
| 3 | Pilar-Padrão acoplado com diagrama N, M, 1/r | κ = EIsec(comb, M1)/(Ac·h²·fcd); M = M1/(1 − λ²/(120κ)·ν) |
| 4 | Método Geral acoplado com diagrama N, M, 1/r | iteração da elástica em 11 pontos: Nsd, M ÷ γf3; M(z) = M1(z) − Nsd·δ(z); 1/r = −M/EIsec(sinal de M); integra 2× (trapézio) e corrige pelas condições de apoio; converge quando \|máx δ novo − máx δ ant.\|/máx δ < 1e-4; máx. 100 iterações ou δ > l → aviso "não convergiu"; resultado × γf3 |
| 5 | Método Geral acoplado com diagrama N, Mx, My, 1/r (direções acopladas) | como o 4, nas duas direções ao mesmo tempo, com EIx/EIy do `ELS` (βc 1,1) em cada ponto |

### 5.4 Momento mínimo

M1d,mín,x = |Nsd·(0,015 + 0,03·hy)|; M1d,mín,y = |Nsd·(0,015 + 0,03·hx)| (h em m). Se calcular2ord ≠ 3 e Nsd < 0,
aplica a 2ª ordem do método escolhido com M1 = M1d,mín constante (λ1 com αb = 1, **sem** round; métodos 4/5 com
topo = +Mmín e base = −Mmín, pega o máximo em módulo). Resultado `momentoMin[comb] = [Mx,mín, My,mín, Mx2,mín,
My2,mín, FS]`. `P1`: [7,1647; 7,1647; 48,856; 48,856; 2,25] e [5,887; 5,887; 40,145; 40,145; 2,65].

## 6. Fator de segurança

### 6.1 `CalculaFs` (esforços do pilar)

Para cada combinação e cada ponto j: reta pela origem com inclinação m = Msxd/Msyd (zeros → 1e-9); intersecta os
segmentos da curva Mr (`curvasMr[comb]`, colunas θ, Mrx, Mry); escolhe a interseção **no mesmo quadrante** mais
próxima da origem; FS = |Mr| / |Msd|. Casos especiais: se a curva não envolve a origem (xMáx·xMín > 0) → FS = 1e10
se o ponto está dentro da caixa da curva, senão 0; Msd = 0 → 1e10; curva nula → 0. FS truncado em 2 casas. Guarda
FS e o θ de cada ponto; `fsMin` e `combFsMin`.

### 6.2 `CalculaFsMomentoMin`

Elipse dos momentos mínimos (Mx2,mín, My2,mín) com 50 + 48 pontos; FS da elipse = menor FS dos pontos (mesmo
cálculo de interseção, sem o caso da caixa); atualiza `fsMin` se for menor. Se My2,mín = 0 e limMomentoMin → FS 0.

## 7. Saídas (`DadosResultados`)

`esforcos = [nsd, msxd, msyd, msxd2, msyd2, fs, θ]` (listas por combinação; msxd2/msyd2 com 3 ou 11 pontos);
`momentoMin`; `curvasMr`; `momCurv` (8 curvas); `eiSecX1/X2/Y1/Y2`; `fsMin`, `combFsMin`; `secaoC`, `secaoS`;
`resultadoAs` e `custoMin` (dimensionamento automático). Erros: `listaErroNrd`, `listaErro2Ord`,
`listaErro2OrdMmin` (aparecem na tela "Avisos").

## 8. Dimensionamento automático (`Dimensiona`) — base da RP9

Para cada Ø marcado em fiDim (10; 12,5; 16; 20; 25; 32; 40 mm):

1. Estribo: fiEst (ou 6,3/8/10 para Ø25/32/40 com limFiEst). dl = **Ø + cob + Øest** (distância da face ao eixo das
   barras de canto usada pelo programa — §11).
2. Polígono das barras: retângulo afastado dl das faces (circular: perímetro π·(D − 2dl)).
3. Limites por lado (barras **intermediárias**, além das 4 de canto): mín = (int)(L/espMáx), espMáx = min(2·hmín; 40);
   máx = (int)((L − espMín − Ø)/(espMín + Ø)), espMín = max(espMin; 2; Ø). Circular: mín 6 barras.
4. `montaAs`: 4 cantos + nX intermediárias nos lados horizontais e nY nos verticais, igualmente espaçadas
   (total = 4 + 2nX + 2nY).
5. Mínimo de barras passa (FS ≥ 1 e sem erros) → "nº mín de barras". Senão testa o máximo: não passa → "Não passa".
   Passa → busca gulosa: a cada passo soma 1 barra no lado (x ou y) que dá **maior FS**, até FS ≥ 1.
6. Retangular: tenta equilibrar espaçamentos (passa barra de um lado para o outro enquanto o menor espaçamento
   aumenta e FS ≥ 1).
7. As > As,máx (ρmáx·Ac) → "As > As,max" (rejeitado). As < As,mín → acrescenta barras até As > As,mín com FS ≥ 1
   ("As = As,min").
8. Escolha final entre os Ø: **menor custo** = As/10⁴ · 7850 · custoAs + nº de barras · custoArm
   (atenção: o "nº de barras" entra sem comprimento — §11). Tela "Dimensionamento" (`JFrameSelecAs`) lista as
   opções (Ø, nº de barras, As, obs) e o usuário escolhe uma.

Resultado por Ø: `[listaAs, Ø, nBarras lado x (= nX+2), nBarras lado y (= nY+2), dl, observação]`.

## 9. Telas (para a janela "idêntica" — RP10)

Janela principal **"PCalc 1.4"** (`JFramePrincipal`):
- Menus: **Arquivo** (Novo, Abrir, Salvar, Salvar Como, Memória (PDF), Sair) · **Dados** (Geometria, Materiais,
  Esforços, Armação [+ "Por coordenadas"], Apagar armaduras, Edição rápida) · **Critérios** (Critérios,
  2ª Ordem local, Unidades, Salvar config. iniciais, Restaurar configurações) · **Resultados** (Avisos, Diagrama
  N, M, 1/r [+ txt], Rigidez secante (EIsec), Discretização da seção) · **Sobre**.
- Barra de ferramentas: Geometria, Materiais, Esforços, Armação (Ctrl = por coordenadas), **Calcular!**, e os
  botões dos gráficos: Diagrama de interação N, Mx (FCN) · N, My (FCN) · N, Mx, My (FCO) · Deformação · Tensão.
- Painéis: **Seção Transversal** (desenho da seção com barras, eixos Mx/My), **Esforços** (diagramas Nsd, Msd,x,
  Msd,y ao longo do pilar, Topo/Base, com seletor "Combinação:"), **Resultados** (curva Mr com os pontos Msd e o
  FS; deformação/tensão na seção).

| Classe | Título / conteúdo |
|---|---|
| JFrameSecao (+ JFrameGeometria) | "Entrada de dados: Geometria" — tipo de seção, hx, hy, vínculo, l; propriedades (Ac, I, λ) |
| JFrameMateriais | "Entrada de dados: Materiais" — fck, fyk, Es, γc, γs, γf, curva do concreto |
| JFrameEsforcos | "Entrada de dados: Esforços" — tabela N, Mx topo, My topo, Mx base, My base por combinação (cola do Excel — `ExcelAdapter`) |
| JFrameArmacao1 / 2 | "Entrada de dados: Armação" — por nº de barras/lado e d′ · por coordenadas |
| JFrame2Ord | "2ª Ordem local" — quando calcular (sempre / λ > λ1 / não) e método 1–5 |
| JFrameConfig | "Critérios" — LN (tolerâncias, iterações), discretização, pontos dos gráficos, fluência (figuras da NBR), momento mínimo (figura), γf3, taxas mín./máx., CAA e cobrimento, Ø permitidos, Ø estribo, espaçamento mínimo (agregado), custos aço/armação |
| JFrameUnidades | "Unidades" — kN/tf, m/cm (só exibição; cálculo em tf, cm) |
| JFrameSelecAs | "Dimensionamento" — "Escolha um opção de armação" (tabela Ø, nº barras, As, Obs) |
| JFrameEIsec / EIsec3 | "Diagrama N, M, 1/r" — Momento × Curvatura (LN // eixo ±X/±Y), curvas 0,85fcd e 1,10fcd, Mrd, Mrd/γf3, EIsec |
| JFrameEIsec2 | "Rigidez Secante" |
| JFrameAvisos | "Avisos" — erros de Nrd e de convergência da 2ª ordem |
| JFrameMemoriaPDF + ResumoPDF (3085 linhas) | "Gerar memória de cálculo em formato PDF" (iText) — inclui dispensa da 2ª ordem (`resumoPDF/Dispensa2Ord`) |

Gráficos (JFreeChart): `GraficoMr` (Mrx × Mry no Nd, com Msd), `GraficoNrMr` ("Diagrama de Interação N, M" FCN),
`GraficoEIsec` (momento × curvatura), `GraficoResultadosSec` (deformação e tensão na seção: εc, εs, fcd, fsd, xLN,
θLN), `GraficoGeometria` (discretização). Desenhos próprios (`JPanel`): `DesenhaSecao`, `DesenhaEsforcos`.

## 10. Leitura de projetos e oráculo (PI2a)

- `ferramentas/pcalc/ler_pcl.js` e `ler_esf.js` (jjs do JRE 8, com o jar do P-Calc no classpath) desserializam um
  projeto e imprimem entradas e resultados.
- `ferramentas/pcalc/oraculo.js` monta o `Dados` (seção retangular como a tela "Geometria" — λ = round(lfl/i);
  armação como a tela "Armação" — nx barras nas faces horizontais, ny nas verticais, d′ do eixo à face; ou barras
  por coordenadas; ou lê um projeto salvo), roda a cadeia do §3 (`verificar`) ou `new Dimensiona` (`dimensionar`)
  sem abrir janela e grava JSON. `tests/gerar_golden_pcalc.py` → `tests/golden/pcalc_casos.json` (56 casos;
  determinístico; `tests/test_pcalc_golden.py` confere o `P1`).
- `P1` recalculado = valores salvos no arquivo (FS 1,29; momentos mínimos e de 2ª ordem idênticos), lido do arquivo
  ou montado do zero (`armacao` nx = ny = 5, d′ = 5, Ø25). Dimensionamento automático do `P1`: **14 Ø20** (menor
  custo; Ø10 "Não passa", Ø12,5 36 barras, Ø16 22, Ø25 10).

## 10b. Réplica Python (PI2b)

`engine/pcalc_engine.py` — mesmas classes e ordem de operações; funções auxiliares `jdiv`/`jsqrt`/`jround`/`jmax`
reproduzem a aritmética do Java (divisão por zero → ±Infinity/NaN, `Math.round`, `Math.max` com NaN) e `formatar`
reproduz o `String.format` HALF_UP do texto de erro. Entrada: `dados_de_entradas(entradas_do_golden)` ou
`Dados(Config(...), secao_retangular(hx, hy, vínculo, l), armacao_tela(...)/barras, esforços)`; saídas em
`d.resultados` (mesmos nomes do P-Calc). Inclui as curvas Nrd × Mrd (FCN) para os gráficos (ainda fora do golden).

## 11. Observações (ficam como no P-Calc — não corrigir)

- **PC1** `considerarFluencia = 0` chama `calculaMomentoF` (fluência aproximada da NBR) com ψN, ψM e coefF **nunca
  atribuídos** (= 0) → divisão por zero. Inacessível pela tela (só 1/2/3). Não replicar além do necessário.
- **PC2** `Dimensiona`: dl = Ø + cob + Øest (o eixo da barra fica Ø/2 mais para dentro que o usual). Conferir na
  PI2a se as barras do `P1` seguem isso (o `P1` foi armado à mão).
- **PC3** `Dimensiona`: custo da armação = nº de barras × custoArm (sem comprimento).
- **PC4** `Dimensiona`: nos laços de As,mín, quando os dois lados já estão no máximo o código faz `stop2 = false`
  (laço sem saída se As,mín não for atingível). O plugin precisa de uma guarda (não muda resultado nos casos que
  terminam).
- **PC5** Métodos 4/5: o teste de convergência percorre índices 0–10 fixos (n = 11, ok).
- **PC6** `CurvaMr`: estado do solver entre chamadas (partida quente) — ordem das chamadas faz parte do resultado.
- **PC8** `DadosErros.iniciarErros` **insere** nulos no início das listas (não limpa): erros de rodadas anteriores
  ficam depois do índice nComb e não são lidos. Sem efeito no resultado.
- **PC7** O `P1` usa vínculo **biapoiado** com l = 1518 cm (altura do tramo), não balanço. **Decisão do usuário
  (2026-12-09): o plugin manda igual ao fluxo manual — biapoiado, l = altura do tramo.**
- **PC9** (2026-12-09, achado na PI5) `Dimensiona`, troca de barras entre os lados (x2 = x ∓ 1): o nº de barras
  intermediárias de um lado pode chegar a −1 → espaçamento = (…)/0 = ±Infinity no Java (divisão em double). O motor
  Python dividia em inteiro e quebrava (ZeroDivisionError) — corrigido com `jdiv` (agora igual ao Java e ao C#). O
  caminho não estava no golden do P-Calc; apareceu no golden do otimizador (seção 30x30 com momento alto).

## 12. Porte C# (PI5)

`src/Cassol.Dimensionamento.Core/Pilares/PCalc/` — `DadosPCalc.cs` (ConfigPCalc, SecaoPCalc + ArmacaoTela, ErrosPCalc,
ResultadosPCalc, OpcaoArmacao, FormatoPCalc), `SecaoPCalcCalculo.cs` (DiscretizaSecao, CurvaMr, SecaoRot,
CurvaMrRotEixos, ELS), `MotorPCalc.cs` (MomCurv, CalculaEsforcos, CalculaFs, `MotorPCalc.Verificar/Dimensionar`).
Mesma ordem de operações do Python; a aritmética do .NET já é a do Java (divisão por zero → ±Infinity/NaN,
`Math.Max/Min` propagam NaN). `PCalcTests.cs`: **49/49 verificações e 7/7 dimensionamentos** iguais ao golden do
próprio P-Calc (tolerância 1e-9), ~18 s para todos (o Python leva vários minutos).
