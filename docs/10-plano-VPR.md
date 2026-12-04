# Plano de ataque — viga R (VP-R), fase R

Iniciada 2026-12-03. Mesmo roteiro da T e da I, mas **sem motor novo**: a R é calculada pelo **motor da L** (decisão do
usuário), que fica intocado.

## Contexto (usuário, 2026-12-03)
- Na Cassol, as vigas R são **vigas de fechamento** em 99,99 % dos casos: **sem laje** apoiada, só parede.
  → caixas **Laje** e **Parede** **desligadas por padrão**; parede = altura digitada à mão (ex.: 2,60 m).
- Sem formas pré-definidas: seções de **5 em 5 cm** em largura e altura (20x50, 25x50, 30x50, 35x60…).
- Primeiro passa estruturalmente; depois, por estética, **altura = altura total da maior viga L do projeto**, mesmo
  superdimensionada (ex.: L 40x65 e 40x75; R passa com 20x55 → adotar 20x75).

## Planilha R de referência — NÃO usada (decisão 2026-12-03)
`referencias/VIGA XX - VAR 00X00.xls` (formato .xls; cópia .xlsx só no scratchpad) é uma planilha de **concreto armado**
NBR 6118 de ~45 linhas (aba VIGA): carga q = bw·h·2,5 + esp·alt·1,5 (alvenaria) + carga extra (tf/m), M = qL²/8, flexão
(retangular/T, armadura dupla), mínima, cisalhamento (modelos I/II), torção, pele (h > 60), flecha imediata/diferida
(L/300), K6 ≥ 30 ("econômico") e taxa média. Não tem protensão nem laje. A aba "Planilha1" é só o relatório de
compatibilidade do Excel. **Decisão do usuário: usar o motor da L como base** (permite protensão quando precisar e já está
validado contra o Excel) — a planilha VAR fica só como referência.

## Motor próprio da R = CÓPIA do motor da L (decisão do usuário 2026-12-03, R1)
"Planilha L não pode ser alterada de forma alguma … se precisar alterar algo duplique, não mexer em NADA que está funcional."
Na conferência com a V11 à mão, o motor da L deu tudo idêntico **menos a taxa CA/custo**: a planilha tem a linha **"0" (sem
laje)** em O37:Q43 (peso 0, altura 0 → hinf = h − capa, que entra no comprimento do estribo C225 e no bloco do ELU
G164/G165) e o motor da L não a tem. Em vez de mexer na L: **`engine/vpr_engine.py` = cópia independente de
`vpl_engine.py`** com a linha "0" e padrões da R (fórmulas idênticas — `test_copia_so_difere_da_l_em_dados`).
- **Capa da R = 0** (usuário: o 5 da V11 foi engano).
- **Sem protensão = 0,01 cordoalha na camada 2** (como a planilha à mão; todas as camadas zeradas quebram a planilha).
- Validação: `tests/validar_excel_vpr.py` escreve 40 casos R numa **cópia** da planilha da L (C39 = 0 para "sem laje"),
  recalcula no Excel 16 → **0 diferenças, 1,9e-15**; golden `tests/golden/vpr_casos.json` (entrada + Excel + todas as
  saídas do motor). V11 à mão (capa 5): idêntica (erro 0, TX CA 116,13). `tests/test_vpr.py`.

### Entradas da R (antes: "como a R entra no motor da L")
| R | Entrada `EntradaVPL` |
|---|---|
| seção bw × h (retângulo) | `bw = bf = bw`, `h = h` (com bf = bw a inércia por partes = retângulo exato) |
| Laje desligada (padrão) | laje `"0"`, `vao_laje = 0`, capa 0 |
| Laje ligada | laje detectada/digitada (modelo, vão, rev, acd), como na L |
| Parede desligada (padrão) | `h_par = 0` |
| Parede ligada + altura (m) | `h_par` (convenção da L: C48 = 1200·0,2·h_par/1000 tf/m — esp. 0,20 m, 1200 kgf/m³) |
| pontuais | as da L (opcional) |
Teste: R 20x70, vão 9,13 m, sem parede → Msd 4,74 tf·m (= 1,3·0,35·9,13²/8), sem erro; com parede 2,60 m → Msd 13,84 e
2Ø16 reprova a flexão, como esperado. `elsd_inf/elsf_inf` (E143/J143) não são exigidos pelo otimizador (como na L).

## Regras da R (respostas do usuário 2026-12-03)
| # | Regra |
|---|---|
| RR1 | Seções bw ≥ **20** (mudado de 15 pelo usuário em 2026-12-03; configurável na janela, 20–50), h ≥ **30**, de 5 em 5 cm, por área crescente; a 1ª que passa define bw (e h estrutural). |
| RR2 | Em cada seção: primeiro **só barras** (regras do "Testar sem protensão": sem `montagem_inf` e sem faixa C143); só se nenhuma passar, **com protensão** (regras normais da L). |
| RR3 | **Protensão só com bw ≥ 25**; bw 15/20 → só barras. |
| RR4 | Aprovação: verificações da L (Config.checks), MRU/Msd ≥ 1,10; taxa CA ≤ **160** só barras; com protensão, tetos da L (200/40). Teto "R" em `limites_taxas` (linha já reservada). |
| RR5 | Altura final = **altura total da maior viga L do projeto** (PEÇA inteira, h pré-moldado), **depois de dimensionada** na mesma rodada (só vigas L; T e I não contam). Se a R precisar de mais, fica a dela (aviso). Sem L no projeto → não alinha. Armaduras recalculadas na seção final (é ela que é gravada). **Na altura da maior L a largura é refeita do bw mínimo** (20, 25, … — a 1ª que passa), não fica presa à largura estrutural (usuário, 2026-12-03). |
| RR6 | "Dimensionar tudo": a R roda **depois** da L. |
| RR7 | Sem protensão: 0,01 cordoalha na camada 2 (nunca tudo zero). Barras como na L: ys 5/12/18, Ø 10–25, pares, cam 1 ≥ 2, superior 2Ø10; cordoalha Ø12,7 + 2Ø9,5 sup. com protensão. |
| RR8 | **Limite por camada (✅ confirmado pelo usuário 2026-12-03):** bw 25 → 4/5/4, 30 → 6/7/6, 40 → 8/9/8, 50 → 10/11/10 (os da L); bw 15 e 20 → 2/2/2; 35 → 6/7/6; 45 → 8/9/8 (o da largura conhecida logo abaixo). |

## Família R no Revit (lida 2026-12-03 com a ponte `cassol-revit`, modelo 30.352-01, PC de casa)
- Família **`CASSOL-PREO-Viga-R`**; 5 tipos: `R90-30x90cm-V10` (52 peças), `R50-20x50cm-V11` (31), `R60-25x60cm`,
  `R60-30x60cm`, `R60-20x60cm` (0). Nome = **`R{h}-{bw}x{h}cm`** + `-{marca}` (como L/T/I). A V10 já usa h 90 = maior L
  do modelo (L90-40x65 / L90-40x58.5) — confirma a RR5.
- **Seção paramétrica no TIPO:** `SEÇÃO-Largura` e `SEÇÃO-Altura` (editáveis) → tipo novo = duplicar + gravar os dois.
- Leitura: `PEÇA-Largura Preo/Total`, `PEÇA-Altura Preo/Total` (instância, só leitura), `PEÇA-Comprimento` (vão, moda como
  na L), `Marca de tipo` (tipo), `TAXA-CA`/`TAXA-CP` (tipo, kg/m³ — mesmos nomes da L).
- Outros: `SOLIDARIZAÇÃO-Altura/Largura/Visibilidade` (tipo; V10 com visibilidade Não), consolos/Gerber/furos/neoprene
  (instância — não entram no cálculo), `CONSOLO-Taxa CA` (tipo, 200 — não mexer).

## Fases
| Fase | Entrega | Estado |
|---|---|---|
| R0 | este plano + leitura da família R | ✅ 2026-12-03 |
| R1 | `engine/vpr_engine.py` (cópia do motor da L + linha "0") + Excel 40 casos + V11 | ✅ 2026-12-03 |
| R2 | `engine/vpr_otimizador.py` (RR1–RR8) + golden `tests/golden/otimizador_vpr_casos.json` (12 casos) | ✅ 2026-12-03 |
| R3 | porte C# `Core/Vigas/VPR/`: `TabelasVPR/EntradaVPR/ResultadoVPR/MotorVPR` = cópias da L (+ linha "0", padrões R, tipos `CamadaCordR`…) + `OtimizadorVPR` (porte de vpr_otimizador.py) — 40/40 Excel, 12/12 golden; teste de integridade da cópia (`test_copia_csharp_so_difere_da_l_em_nomes_e_dados`) | ✅ 2026-12-03 |
| R4a | Core: `Core/Vigas/VPR/Leitura` (LeituraR: VigaLidaR/GrupoVigaR/AgrupadorVigasR/PadroesVPR; EntradasMarcaR/EditorEntradasR com caixas Laje/Parede; ResultadoGrupoR: DimensionadorGrupoR + AlturaMaiorL + ResumoResultadoR) e `Escrita/PlanoGravacaoR` (tipo `R{h}-{bw}x{h}cm-{marca}`, TAXA-CP 0 só barras); `LeituraVPRTests` | ✅ 2026-12-03 |
| R4b | Revit: `config/mapeamento_parametros_vpr.json`, `Revit/VPR/` (LeitorVigasR + `AlturasLDoModelo` — altura modelada de TODAS as L do modelo, independe da seleção; GravadorResultadosR: duplica o tipo e grava SEÇÃO-Largura/Altura + taxas; log "… VPR.csv"; UI VmEntradasR/VmDimensionamentoR), painéis `PainelEntradasR`/`PainelDimensionamentoR` (sem desenhos), aba **R** nas duas janelas, R dimensionada por último (altura da maior L: dimensionada se passou, senão a modelada), Aplicar grava L+T+I+R juntas, "Peças no modelo" na aba R | ✅ 2026-12-03 |
| R4c | teste do usuário no Revit (V10/V11 do 30.352-01 aplicadas em R84) | ✅ 2026-12-03 |
| R5 | desenhos na aba R (`Revit/VPR/UI/DesenhosR.cs`: seção retangular bw × h do modelo com laje/capa e parede quando ligadas; elevação com vão, apoios, parede, laje e pontuais) | ✅ código 2026-12-03 — falta teste no Revit |

## Arquivos
Novos e próprios (nada da L muda): `engine/vpr_engine.py`, `engine/vpr_otimizador.py`, `tests/test_vpr*.py`,
`tests/golden/*vpr*`, `Core/Vigas/VPR/`, `Revit/VPR/`, `config/*_vpr.json`, painéis R da janela unificada.

## Otimizador (R2, 2026-12-03)
`engine/vpr_otimizador.py` — arquivo próprio (não importa nada do otimizador da L; layouts/pontuação copiados).
- Seções 20–50 × 30–120 (bw mín. 20 desde 2026-12-03; antes 15) (passo 5) por área crescente (empate: menor bw); em cada uma `testar_secao`: só barras com
  `config_so_barras` (sem montagem_inf e sem faixa) → senão com protensão (bw ≥ 25, regras normais).
- RR5: `h_alvo` (maior L) > h estrutural → refaz em h_alvo **a partir do bw mínimo** (desde 2026-12-03; antes partia do bw estrutural), bw de 5 em 5; se nada passar, mantém a
  estrutural com aviso). h_alvo < h estrutural → mantém a da R (aviso). Mensagem "altura igualada à maior L (estrutural R..)"
  + "reduzir/aumentar seção para R.." em relação à modelada. Nome no Revit: `R{h}-{bw}x{h}cm` + `-{marca}`.
- Layouts: bw 15/20 → 155 (só barras); 25 → 725; 30 → 5015; 40 → 18750; 50 → 50780.
- Testes `tests/test_vpr_otimizador.py`; golden `tests/golden/otimizador_vpr_casos.json` (`gerar_golden_otimizador_vpr.py`).
