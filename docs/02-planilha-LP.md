# 02 — Planilha de laje LP (aba `Plan1`) — mapeamento

Fonte: `referencias/LAJE 01 - LP26,5 SC2000 LMÁX=07,80M.xlsx` (não versionada). Etapa **J1** (2026-12-04), feita com
`tests/mapear_planilha.py` (saídas J3:J8). Plano e decisões: `docs/12-plano-lajes.md`.
Motor (etapa J2, a fazer): `engine/lp_engine.py` — arquivo novo, nada importado das vigas.

## Números da aba
- `Plan1` A1:V56: **130 fórmulas**, 226 constantes, **sem nomes definidos**, sem `#REF!`.
- Saídas: **J3:J8** (configuração de cordoalhas escolhida por LP, ou "NÃO PASSA").
- **57 fórmulas vivas** · **73 mortas** (não chegam a J3:J8): continuidade N3:V8, frete O11:O16, vãos máximos O21:O26,
  concretagem de alvéolos C39:E42, verificações não usadas (I25, I27, I29, M17:M20).
- `Plan2` / `Plan3`: fora (decisão J1 — orçamento e lista "não fabrica").
- Reproduzir: `python tests/mapear_planilha.py "referencias/LAJE 01 - LP26,5 SC2000 LMÁX=07,80M.xlsx" saida.json --saidas J3,J4,J5,J6,J7,J8`.

## Entradas
| Célula | Nome | Rótulo | Unid. | Caso da planilha | Campo `EntradaLP` (proposto) | Origem no Revit (J7) |
|---|---|---|---|---|---|---|
| L3 | sc | SOBRECARGA | kgf/m² | 2000 | `sc` | `LAJE-Sobrecarga` do tipo do piso |
| L4 | vao | VÃO | m | 7,8 | `vao` | **vão geométrico** (docs/12 §Vão de cálculo); inicial `LAJE-Vão` (cm → m) |
| L5 | capa | CAPA | cm | 5 | `capa` | camada de capeamento do tipo (Substrate) |
| L6 | fck_capa | fck capa | MPa | 40 | — | **morta** para J3:J8 (só a continuidade, em standby) |
| P1 | m_cont | 1 CONTINUIDADE | kgf·m | 0 | — | **morta** (standby J14) |

LP (espessura do painel) **não é entrada**: a planilha calcula as 6 LP de uma vez; o plugin lê `Modelo` do tipo e usa a
linha correspondente (as outras servem para sugerir a troca — J15).

## Constantes da planilha (tabelas)
### Peso próprio e vão máximo por LP
| LP | Linha | PP C (kgf/m²) | Vão máx. (m) | Célula do vão máx. | Usada na escolha? |
|---|---|---|---|---|---|
| LP15 | 3 | 245 (C3) | 9,5 | C45 | **não** (J3 não confere — SJ2) |
| LP20 | 4 | 285 (C4) | 12 | C46 | sim |
| LP26,5 | 5 | 370 (C5) | 15 | C47 | sim |
| LP32 | 6 | 410 (C6) | 16 | C48 | sim |
| LP40 | 7 | 470 (C7) | 17 | C49 | sim |
| LP50 | 8 | 650 (C8) | 17 | C50 | sim |

### Configurações de cordoalhas (Mmáx kgf·m/m / Vmáx kgf/m) — por metro de largura (J11 ✅)
Cabeçalhos da planilha: "CAPA 5cm / fck=30MPa" (LP32: "CAPA 7cm / fck=30MPa"). **Em negrito as 3 testadas** (regra J2).
| LP | Configurações (célula: Mmáx / Vmáx) |
|---|---|
| LP15 | **9 x 9,5mm (B13: 6490 / 6000)**; **7 x 9,5mm (B14: 5180 / 5254)**; 5 x 9,5mm (B15: 3760 / 4509) |
| LP20 | **7 x 12,7mm (B21: 11900 / 6087)**; **5 x 12,7mm (B22: 8850 / 5023)**; **7 x 9,5mm (B23: 6930 / 4425)**; 5 x 9,5mm (B24: 4960 / 3837) |
| LP26,5 | **10 x 12,7mm (F13: 21850 / 7879)**; **8 x 12,7mm (F14: 17950 / 6900)**; **6 x 12,7mm (F15: 13700 / 5921)**; 4 x 12,7mm (F16: 9040 / 4941); 6 x 9,5mm (F17: 7470 / 4608); 4 x 9,5mm (F18: 5040 / 4066) |
| LP32 | **11 x 12,7mm (F24: 29890 / 10192)**; 10 x 12,7mm (F25: 27450 / 9604); **9 x 12,7mm (F26: 25020 / 9017)**; 8 x 12,7mm (F27: 22410 / 8430); **7 x 12,7mm (F28: 19680 / 7842)**; 5 x 12,7mm (F29: 14330 / 6668) |
| LP40 | **14 x 12,7mm (J13: 44230 / 12514)**; **13 x 12,7mm (J14: 41340 / 11915)**; **11 x 12,7mm (J15: 35400 / 10717)**; 10 / 9 / 8 / 7 / 5 x 12,7mm (J16:J20) |
| LP50 | **14 x 12,7mm (J25: 55820 / 14697)**; **13 x 12,7mm (J26: 52430 / 14078)**; **11 x 12,7mm (J27: 44840 / 12838)**; 10 / 9 / 8 / 7 / 5 x 12,7mm (J28:J32) |

## Cálculo (linhas 3–8, uma por LP) — fórmulas vivas
| Célula | Variável | Fórmula | Unid. |
|---|---|---|---|
| D | sc | `=$L$3` | kgf/m² |
| E | g_capa | `=(($L$5+1)/100)*2500` — capa **+ 1 cm** × 2500 kgf/m³ | kgf/m² |
| F | q | `=C+D+E` (PP + SC + capa) | kgf/m² |
| G | vao | `=L$4` | m |
| H | msd | `=(F·G²)/8` | kgf·m/m |
| I | vsd | `=(F·G)/2` | kgf/m |

Sem coeficientes de majoração: M e V de serviço comparados com Mmáx/Vmáx da tabela.

## Escolha (J3:J8) — reproduzir exatamente
Verificação de uma configuração k da LP: `ok(k) = AND(Mmáx_k ≥ H, Vmáx_k ≥ I, vão_máx_LP ≥ G)` (células E20:E22,
I13:I15, I24/I26/I28, M13:M15, M25:M27). A escolha testa da **menor** para a **maior** das 3 e devolve o texto da 1ª que
passa; nenhuma → `"NÃO PASSA"`.
| Saída | Fórmula | Ordem testada (menor → maior) |
|---|---|---|
| J4 (LP20) | `IF(E22,B23,IF(E21,B22,IF(E20,B21,"NÃO PASSA")))` | 7×9,5 → 5×12,7 → 7×12,7 |
| J5 (LP26,5) | `IF(I15,F15,IF(I14,F14,IF(I13,F13,"NÃO PASSA")))` | 6×12,7 → 8×12,7 → 10×12,7 |
| J6 (LP32) | `IF(I28,F28,IF(I26,F26,IF(I24,F24,"NÃO PASSA")))` | 7×12,7 → 9×12,7 → 11×12,7 |
| J7 (LP40) | `IF(M15,J15,IF(M14,J14,IF(M13,J13,"NÃO PASSA")))` | 11×12,7 → 13×12,7 → 14×12,7 |
| J8 (LP50) | `IF(M27,J27,IF(M26,J26,IF(M25,J25,"NÃO PASSA")))` | 11×12,7 → 13×12,7 → 14×12,7 |
| **J3 (LP15)** | `IF(H3<C14, IF(I3<D14, B14, B13), IF(H3>C13, "NÃO PASSA", B13))` | lógica própria — ver abaixo |

**J3 (LP15), copiado como está (J3 ✅):** comparações **estritas** (`<`) com a 7×9,5 e `>` com a 9×9,5:
- M < 5180 e V < 5254 → **7 x 9,5mm**;
- M < 5180 e V ≥ 5254 → **9 x 9,5mm** (sem conferir V ≤ 6000);
- 5180 ≤ M ≤ 6490 → **9 x 9,5mm** (sem conferir V nem o vão máximo 9,5);
- M > 6490 → **NÃO PASSA**.

Atenção às fronteiras: nas demais LP a igualdade passa (`≥`); na LP15, M = 5180 já vai para a 9×9,5 e M = 6490 passa.

## Saída para o Revit (J10 ✅)
Texto `"{n} x {Ø}mm"` → `LAJE-Número de Cabos` = n (inteiro) e `LAJE-Diâmetro dos Cabos` = Ø (mm; 9,5 ou 12,7).
`"NÃO PASSA"` → não grava cabos; aviso + sugestão de LP (J15).

## Blocos mortos (não reproduzidos no motor da J2)
| Bloco | Células | Por quê |
|---|---|---|
| Continuidade | N3:V8 (usa P1, L6) | não entra em J3:J8; **standby** (J14 — planilha própria da Cassol) |
| Concretagem de alvéolos | C38:E42 | manual (C38, C40 digitados; C39 = H24 fixo); **standby** (J13) |
| Vãos máximos | O19:O26 | informativo (SC O19 = 150, capa O20 = 5) |
| Frete | O10:O16 | informativo |
| Verificações sem uso | I25, I27, I29, M17:M20 | linhas da tabela não testadas (SJ1 = regra J2) |

## Suspeitas (SJ) — decisões
| # | Observação | Decisão |
|---|---|---|
| SJ1 | Só 3 configurações testadas por LP (LP32 pula 10/8/5; LP26,5 pula 4×12,7, 6×9,5, 4×9,5…) | ✅ regra (J2): só as 3 |
| SJ2 | LP15 (J3): não confere V da 9×9,5 nem o vão máximo; fronteiras estritas | ✅ copiar como está (J3) |
| SJ3 | Continuidade calculada (N/P) mas a escolha usa M/V biapoiados | standby (J14) |
| SJ4 | Alvéolos: "Vmáx tabela" fixo em H24 (LP32 11×12,7) | standby (J13) |
| SJ5 | Tabelas de capacidade fixas para "capa 5 cm / fck 30" (LP32: capa 7); a capa da entrada só muda a **carga**; `fck capa` (L6) não entra | réplica: como está. **Plugin (JQ10, 2026-12-07): tabela de esforços da Cassol na capa real** (docs/17 §JT) |
| SJ6 | Peso da capa com **capa + 1 cm** | reproduzir como está |

## Motor e validação (J2 ✅ 2026-12-04)
- `engine/lp_engine.py`: `TABELAS` (PP, vão máximo, configurações com a célula, índices testados na ordem da fórmula),
  `calcular(EntradaLP)` → J3..J8 + F/H/I por linha + detalhes por LP (`checks`, `escolha`, `n_cabos`, `diametro`);
  `verificar(modelo, entrada)` → a LP modelada + sugestão da próxima LP mais espessa que passa (J15); `cabos()`;
  `normalizar_lp()` (`LP26.5` → `LP26,5`).
- `tests/validar_excel_lp.py`: 22 casos fixos (3 pisos do modelo, caso da planilha, igualdades M = Mmáx e V = Vmáx,
  fronteiras da LP15, vão máximo exato/excedido, capa 0/7/10, SC 0) + 18 aleatórios (semente 23) → Excel 16:
  **0 diferenças, erro relativo 0** (24 células por caso). Golden `tests/golden/lp_casos.json`.
- `tests/test_lp.py` (53 testes): golden bit a bit, pisos do modelo (LA03 → 5×12,7; LA02 → 7×12,7; LA01 NÃO PASSA →
  sugere LP32 11×12,7), só 3 configurações, LP15, vão máximo, capa + 1 cm, motor sem import das vigas.

### Plano original da J2
- `engine/lp_engine.py`: `EntradaLP(sc, vao, capa)` → para cada LP: `pp, g_capa, q, msd, vsd, checks por configuração,
  escolha` (texto igual ao da planilha) + `n_cabos`, `diametro`. Cada variável com a célula de origem.
- Validação: 40 casos no Excel 16 via `tests/recalcular.py` (L3/L4/L5 variando; inclui as fronteiras da LP15, vão acima do
  máximo de cada LP, igualdades M = Mmáx e V = Vmáx) → `tests/golden/lp_casos.json`; casos do modelo (LA01/LA02/LA03).
