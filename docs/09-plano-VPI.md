# 09 — Plano de ataque: viga protendida I (VP-I)

Criado em 2026-12-03 (PC de casa), logo após o usuário confirmar a **T7c ✅** (botão único com abas L | T testado no
Revit). Ordem das tipologias (decisão 2026-11-26): T → **I** → R → lajes. Processo = o mesmo da VP-T (docs/08):
mapear a planilha → motor Python célula a célula validado no Excel → golden → otimizador → porte C# → Revit.

**Regras herdadas:** a VP-L (e agora também a VP-T) **não podem mudar**. A VP-I usa arquivos próprios
(`engine/vpi_engine.py`, `engine/vpi_otimizador.py`, `Core/Vigas/VPI/*`, `config/*_vpi.json`, catálogo I em arquivo
próprio). O `engine/catalogo_secoes.json` é travado (`tests/test_vpl_intocavel.py`) e **não** será editado.

## Arquivos
| # | Arquivo | Onde | Status |
|---|---|---|---|
| 1 | Planilha VP-I | `referencias/VIGA 01 - VPI 50X90.xlsx` | ✅ recebida 2026-12-03 |
| 2 | Planilha VP-I preenchida à mão (obra real) | `planilha_mao/VIGA 01 - VPI 50X90.xlsx` | ✅ **é o mesmo arquivo** (hash idêntico) — a planilha recebida já é um caso real (VIGA 01, I3-90x50). Mais 1–2 casos reais ajudariam |
| 3 | `calcvigas-main/` (app antigo) | raiz, só PC da empresa | para a fase I4 (opcional) |
| 4 | Modelo Revit com vigas I | `rvt-exemplo/` (PC da empresa): 3 peças `I70-40x70cm` | para a I7 |
| 5 | Catálogo das formas I | `referencias/render/05…11_*.png` + PDF/DWG | ✅ (geometria extraída abaixo) |

## Leitura inicial da planilha (2026-12-03)
- **Uma aba**, "Viga Protendida I": 345 linhas × 129 colunas, **2541 fórmulas** (1873 vivas, 668 mortas),
  **122 nomes definidos** (7 com `#REF!`: `b.l`, `b.s`, `b.s1`, `bw.eq`, `fat.f`, `x.v1`, `x.v2` — só `x.v1/x.v2` são
  usados, pelo bloco de cargas pontuais AP83:BB85, que **não chega a nenhuma saída**, como na T); 3 gráficos; 5 listas
  de validação (CAA, LP de cada lado, Ø cordoalha M147:M149, Ø barra O242:O248 até 32, uso/ψ).
  Análise de dependências: `python tests/mapear_planilha.py "referencias/VIGA 01 - VPI 50X90.xlsx" saida.json`.
- **Geometria do pré-moldado — 5 trechos de baixo para cima** (C41:C48): mesa inferior `bw × h.1`, mísula `h.2`
  (bw → ba), alma `ba × h.3`, mísula `h.4` (ba → bs), mesa superior `bs × h.5`; `h.p = Σh` (C49).
  Áreas a.1…a.5 (C83:C87), CG e Ix por trecho; `ac` C88.
  Caso do arquivo: bs 50, bw 50, ba 20, h 10/8/54/8/10 = **I3-90x50** (ac 2640 cm² = 0,264 m² ✓ catálogo).
- **Lajes dos dois lados apoiadas na mesa superior** (como na T): LP.esq/LP.dir (linhas 63–64) com modelo, PP, capa
  (`E = (capa+1)·25`), REV, ACD e vão próprio; apoio `be`/`bd` da tabela N62:Q68 (LP15 8 … LP50 25);
  `bf = bs − be − bd` (C37) = moldado no local entre as pontas das lajes; `hs` = maior laje (C79);
  `h = h.p + hs + capa` (C50: 90 + 20 + 10 = 120). Tabela de lajes igual à da T (**LP26,5 PP 370**).
- **Capa colaborante** `b.capa` C52 = **entrada** (170 no caso real); H52 = máximo calculado pelo diagrama (221).
  Na T fixamos 40 (RT/T11) — na I o valor do caso real é outro → pergunta I9.
- **Vão único** C6 (9,5 m); engaste `eng.e`/`eng.d` C67/C68; parede `H.par` C76; cargas distribuídas extras
  SC-G1/SC-G2/SC-Q (C56:C58, vazias no caso) — **novidade em relação à T**.
- **Materiais**: fck 50 (C7), fckj 35, fck.cp 40, cob 2,5; `α.sec` C19 = 1,3 (tabela I26:I28: T 1,2 · I 1,3 · R 1,5).
- **Protensão** (145–176): cordoalhas inferiores 3 camadas `C147 = cob+1+Ø/20`, +4, +8; cabo superior
  `C152 = −(cob+1+Ø/20)`; Fat.Pi 0,95; perdas imediatas (pista 100 m, acomodação 6 mm), perdas finais `%pf` 0,21.
  Caso real: 8 + 3 cordoalhas Ø12,7, cabo sup. 2Ø9,5.
- **Barras passivas** (179–186): **ys 4 / 8 / 15** no caso (L/T usam 5/12/18 — pergunta I7), Ø até 32; barra
  superior `C186 = −(cob+0,8+Ø/20)`, 2Ø10 no caso.
- **Verificações**: ato da protensão J163/J164; montagem E200/E201 (limite σinf `C198 = 0`, como na T);
  ELS-D E218:E221 e ELS-F J218:J221; ELU flexão domínios 2/3 (C302 = MRU/Msd, B304); cisalhamento (VRd2 B315,
  Vc0, Asw, estribo com as mesas `c.est.abas` C331).
- **Saídas**: TX.s C188, **taxa passiva C339 = TX.s + Tx.asw (estribo)**, taxa protendida C341 (= C155), área C343.
  Conferir na I1 se a "taxa passiva" da L/T também soma o estribo (para o teto de 200 kg/m³ valer igual).
- **Análogo da faixa R2**: σinf ELS-D `C221` × `H216 = −fctf·10`. **O caso real não fica na faixa**: C221 = −18,6
  ("Excede" em E221) e H216 = −37,1 → pergunta I5.
- Resultado do caso real: MRU/Msd 1,126 (domínio 2), TX.p 35,5, taxa passiva 141,6 kg/m³ — passa, exceto E221.

## Catálogo I — geometria extraída das formas (2026-12-03)
`b` do nome `I{forma}-{h}x{b}` = **largura da mesa inferior** (bw da planilha). Regra por forma (cm):

| Forma | h | b | h.1 | h.2 | h.3 | h.4 | h.5 | ba (alma) | bs (mesa sup.) |
|---|---|---|---|---|---|---|---|---|---|
| 1 | 65–80 | 40/50 | 8 | 7 | 34 | 7 | h − 56 | b − 30 | b |
| 2 | 90–110 | 40/50/60 | 10 | 10 | 53 | 7,5 | h − 80,5 | b − 25 | ba + 50 |
| 3 | 90–105 | 40/50 | 10 | 8 | 54 | 8 | h − 80 | b − 30 | b |
| 4 | 100–125 | 40/50 | 10 | 8 | 64 | 8 | h − 90 | b − 29 | b |
| 5 | 115–135 | 40/50 | 15 | 10 | 73 | 7,5 | h − 105,5 | b − 25 | ba + 50 |
| 6 | 120–140 | 50/55 | 10 | 10 | 75 | 10 | h − 105 | b − 39 | b |
| 7 | 80/105/120/140 | 40/55 | — | — | — | — | — | — | — (mesa superior com **rebaixo/cavidade**; não cabe nos 5 trechos da planilha) |

Conferência das áreas com o catálogo: **59 de 63 batem** (≤ 0,001 m²). Divergências:
- `I1-80x50`: regra 0,277 × catálogo 0,273.
- `I5-120x50`: regra 0,441 × catálogo 0,460.
- `I5-135x60`: o desenho mostra mesa inferior **40** (alma 15, mesa sup. 65) e área 0,419 = regra para **135x40** →
  nome errado na prancha (deveria ser I5-135x40?).
- Desenhos com cotas atípicas que **não** mudam a área pela regra: I2-100x40 (mesa sup. "25 15 30"), I2-105x60
  ("30 30 25"), I5-125x40 (alma "20" em cima e "15" em baixo), I5-130x50 ("25 25 30").
- Nas imagens de render há linhas diagonais cruzando a Forma 2 (X) e outras — provavelmente o X da prancha inteira;
  confirmar que a Forma 2 continua válida (pergunta I2).

O catálogo da I entrará num arquivo **novo** (`engine/catalogo_vpi.json`) com bw/ba/bs/h.1…h.5 por seção.

## Respostas do usuário (2026-12-03)
| # | Resposta |
|---|---|
| I1 | (implícito) como a planilha: lajes LP dos dois lados apoiadas na mesa superior, `bf = bs − be − bd` |
| I2 | **Formas 2 e 5 fora** (mesa superior mais larga que a base — "não considerar"). **Forma 7 fora do automático** (cavidade na mesa; se a modelada for forma 7, avisa e não dimensiona). **I1-80x50 = geometria do desenho (0,277 m²)** — o 0,273 da prancha é erro de texto. Com as formas 2 e 5 fora, as divergências I5-120x50 e I5-135x60 deixam de importar. **Candidatas: formas 1, 3, 4 e 6** (todas com topo = base). |
| I3 / I13 | ✅ família lida 2026-12-03 (§Família I no Revit); `b` do nome = mesa inferior ✓. Nome do tipo novo: ver I15 |
| I4 | **pode trocar de forma e pode reduzir** (candidatas de mesmo b, qualquer forma válida) |
| I5 | **faixa da tensão inferior perto de zero: `−5 ≤ C221 ≤ +5` kgf/cm²** (σinf ELS-D) — diferente da L/T (que usam −fctf·10 ± 10). Assumido "com e sem protensão", como na L/T |
| I6 | mesmo limite das anteriores: 40 → 8/9/8; 50 → 10/11/10; **55 → 10/11/10** (igual a 50, conservador) |
| I7 | como na L/T: barras em ys **5 / 12 / 18**, Ø 10/12,5/16/20/25 (sem 32); cordoalha só Ø12,7; cabo superior 2Ø9,5 obrigatório com protensão; barra superior 2Ø10 (planilha I) |
| I8 / I14 | tetos 200 / 160 sem protensão / **50** kg/m³ na taxa protendida (I14, 2026-12-03 — subiu de 40; L/T seguem 40) |
| I9 | `b.capa` = **40 fixo**, como na T |
| I10 | materiais padrão do caso real: fck 50 / fckj 35 / fck.cp 40 / cob 2,5 (editáveis) |
| I11 | cargas extras SC-G1/SC-G2/SC-Q e parede = 0 por padrão, editáveis na janela de entradas |
| I12 | engaste padrão 0 (apoiado), editável |

## Família I no Revit (I3/I13, lida 2026-12-03 com a ponte `cassol-revit`, PC de casa)
Modelo real `30.352-01 - MODELO - ORC.rvt` (`Downloads\projetobase\projetobase\projetoreal\`): 246 vigas, das quais
**104 I** — `I90-50x90cm-V01` ×46, `I90-40x90cm-V03` ×37, `I90-50x90cm-V02` ×14, `I95-40x95cm-V02` ×7 (+ L, T, R).
- Família **`CASSOL-PREO-Viga-I`**, 69 tipos. Nome = **`I{h}-{b}x{h}cm[_sufixo][-marca]`** (h = SEÇÃO-Altura, b = mesa
  inferior). Sufixos: `_BA65/75/85cm` = mesa superior alargada (formas 2/5 — fora, RI1); `_MS20/25/30/35cm` = altura da
  mesa superior, usado para distinguir formas de mesmo h e b (ex.: `I105-40x105cm_MS25cm` = forma 3; `I120-50x120cm_MS30cm`
  = forma 4). Nenhum tipo representa a forma 7 (cavidade).
- Parâmetros de **tipo** (cm) → planilha VP-I:

  | Parâmetro | I90-50x90cm-V01 | Planilha | Obs. |
  |---|---|---|---|
  | `SEÇÃO-Altura` | 90 | h.p (C49) | editável |
  | `MESA INFERIOR-Altura` | 10 | h.1 (C44) | editável |
  | `MESA INFERIOR-Largura` | 50 | bw (C42) | **somente leitura** = ALMA + 2·ABA INFERIOR-Lagura |
  | `ABA INFERIOR-Altura` | 8 | h.2 (C45) | editável |
  | `ABA INFERIOR-Lagura` (sic) | 15 | (bw − ba)/2 | editável |
  | `ALMA-Largura` | 20 | ba (C43) | editável |
  | `ABA SUPERIOR-Altura` | 8 | h.4 (C47) | editável |
  | `ABA SUPERIOR-Lagura` (sic) | 15 | (bs − ba)/2 | editável |
  | `MESA SUPERIOR-Altura` | 10 | h.5 (C48) | editável |
  | `MESA SUPERIOR-Largura` | 50 | bs (C41) | **somente leitura** |
  | `EXTENSÃO DA ALMA-Altura` | 0 | — | ≠ 0 fora dos 5 trechos da planilha |
  | `SEÇÃO SUPERIOR-Altura/-Largura/-Deslocamento/-Visibilidade` | 0 / 20 / 0 / Não | — | bloco extra, oculto em todos os tipos |
  | `SOLIDARIZAÇÃO-Altura` / `-Largura` | 25 / 20 | maior laje + capa / — | V02 (LP26,5 + 7) = 33,5 |
  | `TAXA-CA`, `TAXA-CP` | 145 / 36 kg/m³ | C339, C341 | graváveis (já preenchidas à mão na obra) |
  | `Marca de tipo` | V01 | agrupamento | |
- **h.3 = SEÇÃO-Altura − h.1 − h.2 − h.4 − h.5** (90 − 10 − 8 − 8 − 10 = 54 ✓ I3-90x50).
- Conferência com o catálogo I: V01/V02 (I90-50) = **I3-90x50**; V02 (I95-40) = **I3-95x40**; V03 = **I3-90x40**;
  `I65-40x65cm` = I1-65x40; `I120-55x120cm` = I6-120x55; `_BA65cm` = I2 (forma 2, fora).
- Instância: `PEÇA-Comprimento` (947,46 na V01 — vão, como L/T), `PEÇA-Altura Total` 115 (= 90 + 25), `PEÇA-Largura Preo` 50.
- Lajes do modelo: `LA02-LP20 SC=1000` (capa **5**, vão 780 — a mesma laje da VIGA 01, mas a planilha à mão usou capa
  **10**), `LA01-LP26.5 SC=2000` (capa 7), `LA03-LP20 SC=500` (capa 5). O plugin usa a capa do modelo.
- **Varredura dos 69 tipos (I15):** todos os não-`_BA` batem com uma seção do catálogo; os 38 do catálogo existem na
  família. Regra de nome: `I{h}-{b}x{h}cm`; com 2 formas no mesmo h e b, a de mesa superior mais grossa leva `_MS{h.5}cm`
  (I3-100x40/50 `_MS20`, I3-105x40/50 `_MS25`, I4-120x40/50 `_MS30`, I4-125x40/50 `_MS35`). Tipo novo = esse nome +
  `-{marca}` (como L/T) — campo `tipo_revit` do `catalogo_vpi.json`. Nenhum tipo usa EXTENSÃO DA ALMA ou SEÇÃO SUPERIOR.
- Taxas já gravadas à mão: V01 145 / 36 (planilha VIGA 01: 141,6 → 145 e 35,5 → 36 — mesmo arredondamento do plugin).

## Dúvidas (perguntas originais — respostas acima)
Sobre a peça
- **I1** A I trabalha como a T: lajes LP dos dois lados **apoiadas em cima da mesa superior**, `bf = bs − be − bd`,
  `h = h.p + maior laje + capa`? (é o que a planilha faz).
- **I2** Geometria do catálogo pela tabela acima? Corrigir as 3 divergências (I1-80x50, I5-120x50, I5-135x60 → 135x40?).
  A Forma 2 está cancelada (X no desenho)? A Forma 7 (mesa com cavidade) fica **fora** do dimensionamento automático?
- **I3** O `b` do nome é a mesa inferior (`bw` da planilha) — confirmar. No Revit há `I70-40x70cm` no rvt-exemplo: qual
  é o padrão de nome do tipo (h-bw x ?)?

Regras (vale igual à L/T?)
- **I4** Troca de seção: candidatas = seção modelada + I do catálogo de **mesmo b**? Pode mudar de forma (1→3→4…)? Ordem
  da menor para a maior (por h, depois área)? Pode reduzir? Sem "I estendida"?
- **I5** Faixa R2 `H216 − 10 ≤ C221 ≤ H216 + 10`, com e sem protensão? **O caso real VIGA 01 tem C221 = −18,6 e
  H216 = −37,1 (fora da faixa, "Excede")** — a I segue outro critério (ex.: só C221 ≥ H216, ELS-F)?
- **I6** Limite de cordoalhas/barras por camada, compartilhado, pela largura da **mesa inferior**: 40 → 8/9/8;
  50 → 10/11/10; e para **55 e 60**?
- **I7** Barras: ys **4/8/15** (planilha I) ou 5/12/18 (L/T)? Ø 10/12,5/16/20/25 (sem 32)? Barra superior 2Ø10?
  Cabo superior obrigatório 2Ø9,5 com protensão? Cordoalha só Ø12,7?
- **I8** Tetos 200 / 160 sem protensão / 40 kg/m³? (A taxa passiva da planilha I **inclui o estribo** — C339.)
- **I9** `b.capa`: o caso real usa 170 (máx. calculado 221). Fixar um valor, usar o máximo da norma (H52) ou outra regra?
- **I10** Materiais padrão da I: fck 50 / fckj 35 / fck.cp 40 / cob 2,5 (o caso real) — ou o padrão da L/T?
- **I11** Cargas extras SC-G1/SC-G2/SC-Q (C56:C58) e parede `H.par`: padrão 0, editáveis na janela de entradas?
- **I12** Engaste padrão 0, editável (como na T)?
- **I13** Tipo novo no Revit: `I{h}-{b}x…cm-{marca}` (definir após ler a família no PC da empresa).

## Fases
| Fase | Entrega | Depende de |
|---|---|---|
| I0 Catálogo ✅ | `engine/catalogo_vpi.json` (38 seções, formas 1/3/4/6) gerado por `tests/gerar_catalogo_vpi.py`; `tests/test_vpi_catalogo.py` | I2 ✅ |
| I1 Mapeamento ✅ | `docs/02-planilha-VPI.md` (entradas, cadeia de cálculo, verificações, nomes) + **diff com a VP-T** | arquivo 1 |
| I2 Motor Python ✅ | `engine/vpi_engine.py` célula a célula; 40 casos no Excel → `tests/golden/vpi_*.json`; caso VIGA 01 idêntico | I1 |
| I3 Pendências ✅ (SI1–SI8 mantidas; SI9 J221 não exigida) | fórmulas suspeitas em docs/05 §VP-I | I2 |
| I4 Comparação app | (opcional, PC da empresa) | arquivo 3 |
| I5 Otimizador Python ✅ | `engine/vpi_otimizador.py` + golden | I4–I8 respondidas |
| I6 Porte C# ✅ | `Core/Vigas/VPI/*` (MotorVPI, OtimizadorVPI), paridade 1e-9 | I5 |
| I7 Revit (I7a ✅ Core; I7b ✅ Revit; I7c 🔶 teste no modelo) | leitura/gravação da I + **aba I** na janela unificada | arquivo 4, I3, I13 |

## Registro de andamento
- 2026-12-03 — T7c ✅ confirmada pelo usuário. Planilha VP-I recebida (caso real VIGA 01 I3-90x50, mesma em
  `referencias/` e `planilha_mao/`). Leitura inicial, geometria do catálogo I (59/63 áreas conferidas), dúvidas I1–I13.
  Próximo: respostas I1–I13 → **I1** (mapeamento completo) e I0 (catálogo).
- 2026-12-03 — Respostas I1–I12 recebidas (tabela acima; regras RI1–RI10 em docs/03 §VP-I). Só I3/I13 (nome do tipo
  no Revit) ficam para o PC da empresa. Próximo: **I1** (mapeamento) + **I0** (catálogo).
- 2026-12-03 — **I0 ✅** `engine/catalogo_vpi.json` (38 seções; gerador + 41 testes; 241 pytest). **I1 ✅**
  `docs/02-planilha-VPI.md`: entradas, cadeia de cálculo, verificações, diff com a VP-T (diagramas/tabelas iguais;
  geometria, perdas, ELU flexão, cisalhamento e TX.s diferentes → motor próprio), suspeitas SI1–SI9 em docs/05.
  Próximo: revisão do usuário → **I2** (motor Python + 40 casos no Excel + caso VIGA 01).
- 2026-12-03 — SI9 aceita (J221 não exigida), SI1–SI8 mantidas → **I3 ✅**. **I2 ✅** `engine/vpi_engine.py`: VIGA 01
  idêntica aos valores do Excel (242 células, 4e-16); 40 casos no Excel 16 → 0 diferenças (6,4e-16); goldens
  `tests/golden/vpi_*.json`; `tests/test_vpi.py`. **326 pytest.** Próximo: **I5** (otimizador Python VP-I, regras RI1–RI10).
- 2026-12-03 — **I5 ✅** `engine/vpi_otimizador.py` (RI1–RI9; detalhes em docs/03 §VP-I como aplica); golden
  `tests/golden/otimizador_vpi_casos.json` (23 casos: 8 passam, 13 não, 2 entradas inválidas… ver docs/03);
  `tests/test_vpi_otimizador.py`. **339 pytest.** VIGA 01 → aumenta para I3-95x50. Dúvida nova **I14** (teto CP 40 na I).
  Próximo: **I6** (porte C#: MotorVPI + OtimizadorVPI) — I14 não bloqueia (o teto é configuração).
- 2026-12-03 — **I14 ✅** teto CP da I = 50 (golden regenerado: 12 de 21 passam; VIGA 01 → reduz para I1-80x50).
  **I6 ✅** `src/Cassol.Dimensionamento.Core/Vigas/VPI/` (TabelasVPI, EntradaVPI, ResultadoVPI, MotorVPI, OtimizadorVPI;
  catálogo `engine/catalogo_vpi.json` embutido no Core). Motor C# = Python **bit a bit** (erro 0), × Excel ~6e-16;
  otimizador 23/23 com o golden; 0,6–2,8 s por viga (Python 18–78 s). Testes `MotorVPITests` + `OtimizadorVPITests`
  (112). **339 pytest + 412 xUnit.** Nenhum arquivo da L/T alterado (só o `.csproj` do Core ganhou o recurso).
  Próximo: **I7** (Revit — leitura da família I no PC da empresa, I3/I13; aba I na janela unificada).
- 2026-12-03 — **I7a ✅** pilha Core da I (`Core/Vigas/VPI/Leitura|Escrita`, `config/padroes_vpi.json` com teto CP 50) —
  detalhes em docs/06 §VP-I no Revit. VIGA 01 pelo fluxo da janela (padrões da obra) → I1-80x50, igual ao golden.
  **339 pytest + 422 xUnit.** Próximo: **I7b** — precisa ler a família I num modelo (PC da empresa, ou modelo com vigas I
  aberto aqui + ponte `cassol-revit`): parâmetros, nome do tipo (I13), como reconhecer a forma 7.
- 2026-12-03 — Família I lida no modelo real (§Família I no Revit); **I15 ✅** (nome = tipo da família + marca);
  **I16 ✅** (usuário: EXTENSÃO DA ALMA ≠ 0 / SEÇÃO SUPERIOR ligada → avisa e não dimensiona). **I7b ✅** leitor,
  gravador, janelas e **aba I** no botão único (docs/06 §VP-I no Revit). 340 pytest + 430 xUnit. Próximo: **I7c** 🔶 —
  fechar o Revit, `.uild.ps1`, abrir o 30.352-01 (cópia!) e testar: V01/V02/V03 na aba I, desenho, dimensionar,
  Aplicar + Ctrl+Z; L e T iguais a antes.

## Dúvida nova (2026-12-03, etapa I5)
- **I14** Teto da taxa protendida da I = 40 kg/m³ (como L/T)? Com a faixa −5…+5, vários casos moderados só reprovam pela
  taxa CP (43–49 kg/m³); com teto 50 passariam. Manter 40, subir para a I, ou outra regra? (dados em docs/03 §VP-I)

## Melhorias pedidas após o teste no Revit (2026-12-03) — plano aprovado pelo usuário
Conferência da V01 (planilha à mão `VIGA 01 - VPI 50X75`) × plugin: o plugin reproduz a planilha exatamente; as
diferenças vinham de capa 10 (mão) × 5 (piso LA02 do modelo), b.capa 170 × 40 (RI9) e barras ys 4/8/15 × 5/12/18 (RI6).
Decisões (respostas 1–5):
- **M1 `b.capa` digitável por marca nas três vigas** (L, T e I). Padrões: **L 0** (padroes_projeto), **T 40**, **I 40**;
  ao lado, o máximo da norma da planilha como referência (T: H47; I: H52). L: autorizado mexer nos arquivos travados da
  interface (`Core/Vigas/Leitura/EntradasMarca.cs`, `Revit/UI/VmEntradas.cs`) — motor da L intocado, padrão 0 →
  resultado idêntico; trava atualizada com o motivo.
- **M2 cargas pontuais na T e na I** (até 2, x + G1/G2/Q, como na L) = **extensão nossa** (as planilhas T/I têm o bloco
  quebrado com #REF! e ele não chega ao Msd/Vsd). Convenção da L: ELU 1,3·G1 + 1,4·(G2 + Q); ELS G1 + G2 + ψ·Q; entram
  nos diagramas de 101 pontos (Msd e momentos de serviço) e nas reações (Vsd); não entram na montagem. **Com engaste > 0
  as pontuais são tratadas como viga biapoiada, com aviso.** Sem pontuais → resultado bit a bit igual (goldens T/I
  inalterados).
- **M3 cargas distribuídas da I (SC-G1/SC-G2/SC-Q, C56:C58 — ex.: estrutura do telhado)**: já existiam (I7a/I7b);
  ficam **digitadas na janela** (sem parâmetro do Revit); só a I. Melhorar rótulos/tooltips e mostrar na tabela.
- Ordem: M3 → M1 → M2; build + teste no Revit + commit a cada fase.
- **M3 ✅** rótulos/tooltips "Cargas distribuídas sobre a viga (ex.: estrutura do telhado) — SC-G1/SC-G2/SC-Q" na aba I e
  coluna "Cargas dist. G1/G2/Q" na tabela de dimensionamento da I.
- **M1 ✅** `b.capa` por marca: L (padrão da obra 0 — `EntradasMarca`/`VmMarca`, hashes da trava atualizados com o motivo),
  T (padrão 40) e I (padrão 40; o otimizador da I deixou de forçar 40 — usa o da marca; goldens do otimizador com
  `b_capa: 40` explícito, resultados idênticos). Referência "máx. da norma" ao lado do campo: T = H47, I = H52 (DT109
  implementado no motor I — informativo, validado no Excel com tolerância de 1 ponto do diagrama, como DT118/H47 da T).
  Testes `BCapaEditavelTests` (3). 340 pytest + 433 xUnit. Próxima: **M2** (pontuais na T e I).
- **M2 ✅** cargas pontuais na T e na I (extensão — docs/02-planilha-VPT/VPI §Extensão): motores Python e C# (sem pontuais =
  bit a bit igual; goldens antigos intactos), golden `tests/golden/pontuais_ti.json` (24 casos do motor + 4 do otimizador,
  paridade C# 1e-9), entradas (validação de x, avisos "extensão" e "biapoiada com engaste"), tabela de pontuais nas abas T
  e I, setas no desenho. 348 pytest + 462 xUnit. Próximo: build + teste no Revit (M1/M2/M3).
