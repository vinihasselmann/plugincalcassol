# Plano de ataque — vigas calha J e U (VP-J / VP-U)

Iniciado 2026-12-08. Pedido do usuário: "incluir o motor para cálculo das vigas J/U (calha); não temos planilha — use a
planilha da viga L, como foi feito para a viga R, para criar uma nova planilha de viga J". Mesmo roteiro da R
(docs/10-plano-VPR.md): **a L não muda** — tudo em arquivos próprios (cópias), validado contra uma planilha Excel.

Prefixos desta fase: fases **CL0–CL6**, dúvidas **QC1…**, regras **RCL1…** (J/JA/JC/JK já são das lajes).

## 1. O que existe no Revit (lido 2026-12-08 pela ponte `cassol-revit`, modelo 30.362 Paletrans)
**Viga J** — família `CASSOL-PREO-Viga-J` (Modelo "J"; `CASSOL-Linha de Produção` = VIGAS PROTENDIDAS; TECNOLOGIA-Aço = ARMADO E
PROTENDIDO; TAXA-CA 150–170 e TAXA-CP 50–65 kg/m³ no modelo). Parâmetros do **tipo** (cm):
| Parâmetro | J60-40x60cm | Significado (seção cotada pelo usuário) |
|---|---|---|
| `SEÇÃO-Largura` | 40 | largura total |
| `SEÇÃO-Altura` (só leitura) | 60 | = maior dos dois lados |
| `SEÇÃO-Altura do Lado Maior` / `do Lado Menor` | 60 / 60 | J = um lado mais alto (U assimétrica); aqui iguais |
| `CALHA-Largura do Topo` | 24 | largura interna da calha no topo |
| `CALHA-Largura do Fundo` | 22 | largura interna no fundo |
| `CALHA-Altura do Fundo` | 42 | altura maciça abaixo da calha (60 − 18) |
| `CALHA-Espessura da Lateral do Fundo` (só leitura) | 9 | parede no fundo da calha ((40 − 22)/2) |
| `CALHA-Altura do Fechamento` / `Espessura do Fechamento` | 18 / 5 | tampa/fechamento da calha (visível só na ponta 1) |
| `CONDUTOR PLUVIAL-Diâmetro` | 19 | furo do condutor (instância: deslocamentos) |
Instância: `PEÇA-Comprimento` (vão), consolos, neoprene, `FECHAMENTO DA CALHA 1/2-Visibilidade`.
Seção do J60-40x60 (imagem do usuário): retângulo 40 × 60 com o canal trapezoidal no topo — 24 em cima, 22 embaixo, 18 de
profundidade; paredes de 8 cm no topo e 9 cm no fundo do canal; maciço de 42 cm embaixo.

**Viga U** — família `CASSOL-PREO-Viga-U` (Modelo "U"; sem peças neste modelo; tipos U60/U65/U70-40xHcm). Parâmetros diferentes:
`CALHA-Largura do Topo` 24, `do Meio` 20, `do Fundo` 10, `CALHA-Profundidade` 18, `Profundidade da Borda` 15, `Espessura da
Borda` 8 → **canal em degrau** (geometria a confirmar — QC2).

**Telha W** (`CASSOL-PREO-Viga-W`, 142 peças, W37-125x37) apoia nas calhas — é a carga principal (QC4).

## 2. Ideia: a calha cabe no modelo de duas faixas da L
O motor da L trata a seção como **dois retângulos empilhados**: embaixo `bw × hinf`, em cima `bf × hsup`
(`hinf = h − capa − lp`, `hsup = lp + capa`; área, CG, Ix, ELU com a mesa comprimida em cima — docs/02-planilha-VPL.md §Geometria).
A calha é exatamente isso **de cabeça para baixo do ponto de vista da laje**: maciço embaixo + duas paredes em cima.
| Calha | Entrada do motor da L |
|---|---|
| largura total 40 | `bw = 40` |
| paredes (2 × 8…9) | `bf = bw − (Ltopo + Lfundo)/2 = 40 − 23 = 17` (área das paredes **exata**; as duas paredes viram um retângulo de mesma largura total — mesma resultante de compressão no ELU) |
| profundidade do canal 18 | `hsup = 18` → linha nova "CALHA" na tabela de lajes com **altura = profundidade e peso 0** (o mesmo truque da linha "0" da R) e `capa = 0` |
| altura 60 | `h = 60` → `hinf = 42` = `CALHA-Altura do Fundo` ✔ |
Erro da aproximação (J60-40x60, conferido 2026-12-08): área exata (1 986 cm²); CG 25,62 × 25,60 cm; **Ix +0,56 %** (488 189 × 485 447 cm⁴) — as paredes em trapézio (9 → 8 cm) viram um retângulo de 8,5 cm.
**Protensão, barras, perdas, ELS, ELU, cisalhamento, taxas: tudo igual ao da L** (já validado no Excel).

## 3. "Planilha da viga J" (pedido do usuário)
`referencias/VIGA 00 - VPJ 00X00.xlsx` = **cópia** da planilha da L (`VIGA_00 - VPL_00X00.xlsx`, que não é tocada) com:
1. linha **"CALHA"** na tabela de lajes (O37:Q43 — peso 0, altura = profundidade do canal digitada);
2. bloco de entrada da calha: Ltopo, Lfundo, profundidade → `bf` calculado (C30 = fórmula);
3. cargas da calha (QC4–QC6): telha W apoiada (peso + sobrecarga de cobertura × vão da telha / 2, de um ou dos dois lados) e
   água no canal (área do canal × 1 tf/m³) — entrando nas mesmas parcelas g2/q da planilha (C78…), com rótulos próprios;
4. cabeçalho/títulos "VIGA CALHA J" e desenho da seção (se der; senão nota).
Toda mudança de fórmula fica listada em `docs/02-planilha-VPJ.md` (célula → antes → depois). O motor `engine/vpj_engine.py` =
**cópia** de `vpl_engine.py` (como a `vpr_engine.py`) + essas diferenças, validado **contra a planilha nova no Excel 16**
(40 casos, 0 diferenças) — e a planilha nova também é o **memorial** da J.

## 4. Fases
| Fase | Entrega | Estado |
|---|---|---|
| CL0 | este plano + leitura das famílias J/U + respostas QC | ✅ 2026-12-08 |
| CL1 | planilha nova `VIGA 00 - VPJ 00X00.xlsx` (cópia da L + linha CALHA + cargas da calha) + `docs/02-planilha-VPJ.md`; conferência à mão de um caso real (J60-40x60 do Paletrans: área, Ix, cargas) | ✅ 2026-12-08 → revisão do usuário |
| CL2 | `engine/vpj_engine.py` (cópia da L + diferenças) + `tests/validar_excel_vpj.py` (40 casos no Excel 16 → 0 dif.) + golden `vpj_casos.json` + `test_vpj.py` (inclui "cópia só difere da L nos pontos listados") | ✅ 2026-12-08 — 40 casos no Excel 16: 0 diferenças, 7e-14 (29 grandezas/caso); J60-40x60 = planilha |
| CL3 | `engine/vpj_otimizador.py` (regras RCL — QC7–QC10: seções candidatas, protensão, camadas) + golden | ✅ 2026-12-08 — golden `otimizador_vpj_casos.json` (13 casos), `test_vpj_otimizador.py`; QC14/QC15 propostas |
| CL4 | porte C# `Core/Vigas/VPJ/` (cópias da L, bit a bit com os goldens) | ✅ 2026-12-08 — `MotorVPJ` 40/40 Excel + Python (1e-9), `OtimizadorVPJ` 13/13 com o golden (~5 s os 13); `MotorVPJTests`, `OtimizadorVPJTests` |
| CL5 | Revit: leitura da família J (e U), aba **J** nas janelas do "Dimensionar vigas" (como a R), gravação (TAXA-CA/CP; tipo novo `J{h}-{b}x{lado menor}cm-{marca}` se a seção mudar — D9 do Renumerar), memorial = planilha nova | código ✅ 2026-12-08 (§7) + memorial J ✅ (planilha VPJ, 40 casos no Excel: 0 dif. — docs/15 §Calha J); ✅ testado no Revit (CL6) |
| CL6 | teste do usuário no Revit (Paletrans: V01/V02 J60-40x60) | |
| CL7 | viga **U** (depois da J): mesma pilha se a geometria couber nas duas faixas (QC2) | código ✅ 2026-12-09 — canal em degrau editável, trapézio equivalente (docs/20 §U1); ✅ testado no Revit 2026-12-09 |

## 5. Dúvidas para o usuário (QC)
| # | Pergunta | Proposta do Claude |
|---|---|---|
| QC1 | **J assimétrica** (lado maior ≠ menor): como calcular? | seção resistente com h = **lado menor** (a sobra do lado maior entra só como peso próprio) — a favor da segurança e cabe nas duas faixas |
| QC2 | **Viga U**: mandar a seção cotada (canal em degrau: topo 24, meio 20, fundo 10, profundidades 15/18?). Fazer J primeiro e U depois? | J primeiro; U na CL7 |
| QC3 | Seção resistente: aceita as duas paredes como **um retângulo equivalente** (bf = b − largura média do canal), com a compressão do ELU nas paredes? E o **fechamento** (tampa de 5 cm na ponta) fica fora do cálculo? | sim / sim (só na ponta) |
| QC4 | **Telha W**: a calha recebe a reação da telha de **um lado (J, calha de beirada)** ou **dos dois (U, calha central)**? Carga: peso da telha W por m² (ou por peça) + sobrecarga de cobertura — quais valores Cassol (ex.: peso W37-125 ≈ ? kgf/m², sobrecarga 25 kgf/m² NBR 6120)? Vão da telha = comprimento da peça W no modelo? | ler o vão das W apoiadas no Revit (como o vão da laje); valores-padrão editáveis na janela |
| QC5 | **Água no canal**: considerar canal cheio (área × 1 000 kgf/m³) como **acidental**? | sim, acidental |
| QC6 | Outras cargas: manutenção / pessoa na calha, platibanda/parede sobre o lado maior (usar o campo parede da L)? | parede da L opcional (desligada); sem manutenção |
| QC7 | **Seções candidatas** quando não passa: há catálogo de calhas Cassol (os tipos J130-70x130, J150-60x110, J80-50x50… da família)? Ou de 5 em 5 cm como a R? A **calha (canal) fica fixa** ao trocar a seção? | catálogo dos tipos da família + canal fixo; confirmar |
| QC8 | Protensão na J: mesmas regras da L (Ø12,7, camadas por largura 40 → 8/9/8, 2Ø9,5 sup., faixa σinf)? Limite por camada para larguras 60/70? | regras da L; 60 → 12/13/12, 70 → 14/15/14 (= proporção da L) — confirmar |
| QC9 | Tetos de taxa da J (L: CA 200 / CP 40)? O modelo tem TAXA-CP 50–65 — o teto CP da J é maior? | linha "J" em `limites_taxas`, padrão = L; usuário ajusta |
| QC10 | Classe de agressividade / cobrimento da calha (contato com água): CAA II/2,5 cm como a L, ou III/3,5? | **CAA III, cobrimento 3,5 cm** (proposta — calha molhada) |
| QC11 | Torção (telha de um lado só na J) — a planilha da L não verifica torção. Ignorar (como hoje é feito à mão)? | ignorar, com aviso no memorial |

## 5b. Respostas do usuário (2026-12-08) e regras
Planilhas recebidas: `referencias/REAÇÃO - TERÇAS W.xlsx` (reação das terças W na viga: peso W × 1,25/3, telha metálica,
permanentes 8+20+10+20, acidental 25 kgf/m², × vão da W / 2, um ou dois lados; tabela W37/W53/W53E) e
`referencias/VIGA 00 - DIMENSIONAMENTO DE CALHAS.xlsx` (verificação hidráulica — vazão de projeto × capacidade de Manning).
| # | Resposta | Regra |
|---|---|---|
| QC1 | ok | **RCL1** J assimétrica: seção resistente com h = lado menor; a parede a mais do lado maior só como peso (C75) |
| QC2 | "seção cotada em anexo" — **a imagem recebida é a mesma da J60-40x60**; a seção da U (canal em degrau) ainda falta | U fica para a CL7 |
| QC3 | sim | **RCL2** paredes = um retângulo equivalente (bf = bw − largura média do canal); fechamento fora |
| QC4 | sim — peso e sobrecarga das planilhas acima; vão da W lido no modelo | **RCL3** carga da cobertura pela planilha "REAÇÃO - TERÇAS W", J = 1 lado, U = 2 lados, vão da terça W do modelo. **Revisada no J1 (2026-12-09, docs/20):** a W saiu da planilha/motor da J; a reação (motor `telha_w`) entra nas **SC-G1/SC-G2/SC-Q** da J (K44:K46), e a J recebe **lajes dos dois lados** (só carga) como a L/T |
| QC5 | sim | **RCL4** água no canal cheio = acidental (C79) |
| QC6 | sim | parede da L opcional (desligada); sem manutenção |
| QC7 | **de 5 em 5 cm como a R; o canal nem sempre tem essas cotas → editável** | **RCL5** seções de 5 em 5 (bw, h); canal (larg. topo/fundo, profundidade) editável por marca na janela (lido da família) |
| QC8 | sim | **RCL6** protensão/camadas da L; 60 → 12/13/12, 70 → 14/15/14 |
| QC9 | sim | **RCL7** linha "J" em `limites_taxas`, padrão = L |
| QC10 | **manter os cobrimentos padrões das planilhas** | **RCL8** cobrimento/CAA = os da planilha da L (C2 II, C7 2,5) |
| QC11 | sim | **RCL9** torção não verificada (aviso no memorial) — desde o J1 o aviso sai quando há **laje de um lado só** |
| — | "manter o mesmo padrão na nova planilha" | planilha J = cópia da L pelo Excel (docs/02-planilha-VPJ.md) |
Abertas: **QC12** bf.eq da J = bf (sem a junta +2 e sem o fator da capa da L) — proposto e já na planilha; **QC13** incluir a
verificação hidráulica (planilha de calhas) no plugin? (suspeita SCL3 nas fórmulas); seção cotada da **U**.

**Propostas da CL3 (2026-12-08, a confirmar):**
| # | Pergunta | Proposta (já no otimizador, configurável em `ConfigJ`) |
|---|---|---|
| QC14 | Geometria mínima ao trocar a seção com o canal fixo | parede no topo do canal (bw − larg. topo)/2 ≥ **8 cm** (= J60-40x60) e maciço abaixo do canal ≥ **25 cm** (barras até ys 18 + cobrimento); bw 30–70, h (lado menor) 40–150 |
| QC15 | Ordem das seções | pela **largura** e depois pela **altura** (menor largura que cabe o canal, subindo a altura; só alarga quando nem h 150 passa). A ordem por área da R testava larguras demais (até 220 mil arranjos por seção com bw 70) e a largura da calha costuma ser fixada pela cobertura |
| — | Lado maior ao trocar a seção | a diferença lado maior − lado menor fica fixa (J55-40x45 vem de J90-40x80) |
Exemplos (golden): J60-40x60 do Paletrans (vão 10,99, W37, 1 lado) → **J50-40x50** (6 Ø12,7 + 4 Ø20; CP 39,6, CA 168);
U 2 lados W53E/25 m → J75-40x75; vão 15 → J70-40x70.

**CL1 ✅ 2026-12-08** — `referencias/VIGA 00 - VPJ 00X00.xlsx` gerada por `tests/gerar_planilha_vpj.py`; diferenças, conferência à
mão (= Excel) e suspeitas SCL1–SCL3 em `docs/02-planilha-VPJ.md`. → revisão do usuário (abrir a planilha) → CL2.

## 6. Modelo (pergunta do usuário)
O trabalho é o mesmo da R (cópia validada do motor da L + dados novos), com uma planilha a montar e a conferir no Excel.
**Não precisa de um modelo mais potente** — o Opus atual dá conta; o ponto crítico são as decisões de engenharia (QC1–QC11),
não a capacidade do modelo.

## 7. CL5 — integração Revit (código ✅ 2026-12-08)
Arquivos: Core `Vigas/VPJ/Leitura/` (`LeituraJ.cs`, `EntradasMarcaJ.cs`, `ResultadoGrupoJ.cs`), `Vigas/VPJ/Escrita/PlanoGravacaoJ.cs`;
Revit `VPJ/LeitorVigasJ.cs`, `VPJ/GravadorResultadosJ.cs`, `VPJ/UI/VmEntradasJ.cs`, `VPJ/UI/VmDimensionamentoJ.cs`,
`UI/Unificada/PainelEntradasJ.xaml`, `PainelDimensionamentoJ.xaml`; config `config/mapeamento_parametros_vpj.json` (seção `tercas`).
Testes `LeituraVPJTests` (7).

- **Leitura da J**: família `CASSOL-PREO-Viga-J`; bw = SEÇÃO-Largura; h = SEÇÃO-Altura do Lado Menor (RCL1); lado maior =
  SEÇÃO-Altura do Lado Maior; canal = CALHA-Largura do Topo / do Fundo; **profundidade = lado menor − CALHA-Altura do Fundo**;
  vão = moda de PEÇA-Comprimento (faixas de 10 cm, como a L). Marca com tipos diferentes → o mais frequente + aviso.
- **Terças W apoiadas** (família `CASSOL-PREO-Viga-W`, todo o modelo, mesmo com seleção): uma W conta como apoiada numa J se uma
  ponta está a ≤ bw/2 + 30 cm do eixo da J, dentro do comprimento (± 30 cm) e a base da W está a ≤ 30 cm do topo da J. Lado = lado
  da outra ponta em relação ao eixo. Por marca: lados = maior nº de lados distintos numa peça; vão da terça = maior PEÇA-Comprimento
  das W (aviso se variam > 10 cm); telha = prefixo `W37`/`W53`/`W53E` do nome do tipo da W (a mais comum; aviso se há outras);
  largura = SEÇÃO-Largura da W; espaçamento = menor, entre peças/lados, da mediana das distâncias entre W consecutivas.
  Sem W detectada → aviso e a marca fica pendente até o vão da terça ser digitado.
  **J1 (2026-12-09):** a W detectada vira **SC-G1/SC-G2/SC-Q** pela planilha REAÇÃO (`MotorTelhaW`, cargas padrão; 2 lados = C23:C25),
  com aviso "cobertura: SC-G1/SC-G2/SC-Q = … vindas das terças W"; sem W a marca fica pronta (só canal/água + o que for digitado).
  Lajes apoiadas na J ainda **não são lidas** do modelo (fase J2) — padrão "0" nos dois lados, com aviso.
- **Janela (aba J)**: canal, **lajes esquerda/direita** (modelo LP ou 0, vão, revestimento, acidental), capa das lajes, **SC-G1/SC-G2/SC-Q**,
  parede (desligada), pontuais — tudo editável por marca (J1; antes: telha, lados, vão da terça, peso/largura/espaçamento da W,
  telha metálica, sobrecargas, acidental). Config: tetos da linha
  "Viga calha J (VP-J)" (padrão 200/160/40 — RCL7; `LimitesTaxas` da L não foi mexido, a linha é acrescentada na tabela comum),
  MRU/Msd, Ø das barras, parede mín. 8 / maciço mín. 25 (QC14).
- **Gravação** (junto com L/T/I/R na mesma TransactionGroup; log `… - Cassol dimensionamento VPJ.csv`): TAXA-CA/TAXA-CP em todas
  as peças; **se a seção ou o canal mudam**, tipo novo `J{max(h, lado maior)}-{bw}x{h}cm-{marca}` com SEÇÃO-Largura, os dois lados,
  CALHA-Largura do Topo/Fundo e **CALHA-Altura do Fundo = h − profundidade** (mantém o canal); tipo antigo mantido.
- Memorial: "Exportar memorial" e "Gerar memoriais" incluem as J (planilha VPJ preenchida; docs/15 §Calha J).
- Fora da CL5: viga U (CL7).
