# Planilha "PILARES - LEVANTAMENTO DE ESFORÇOS REV.09" (fase PI3)

Arquivo: `referencias/PILARES - LEVANTAMENTO DE ESFORÇOS REV.09.xlsx`. Réplica: `engine/pilar_levantamento.py`
(catálogo da aba BASES em `engine/pilar_bases.json`, extraído por `tests/gerar_pilar_bases.py`). Validação:
`tests/validar_excel_pilares.py` — **40 casos no Excel 16, 2 152 valores, 0 diferenças (erro 0)**; golden
`tests/golden/pilar_levantamento_casos.json`; testes `tests/test_pilar_levantamento.py`.

Unidades: tf, m, m²; pesos de catálogo em kgf/m² (÷ 1000); concreto 2,5 tf/m³.

## Abas
| Aba | Papel |
|---|---|
| BASES (oculta) | tabelas DADOS_LAJE (LP: peso, seção, alvéolo, capa), SEÇÃO_PILAR (30x30 … 80X80, H 50X100 … — volume = A×B, m²), FECHAMENTO_LATERAL, TIPO_COB, TIPO_TELHAS |
| DADOS DA OBRA | tabelas LAJES (nº, LP, CP, sobrecarga → TOTAL), VIGAS (nº, seção m²), ARRIMO (nº, LP, seção PM → TOTAL); cobertura: P2 utilidades (80), P8 acidental (25), P11 vão entre terças, P12 tipo de telha |
| P1 … P25 | uma aba por pilar, **fórmulas idênticas** (conferido) |
| RESUMO | uma linha por pilar: seção, altura, **TAXA**, Fz mín, Fz máx, Mk topo, Mk base, altura tramo, **PCALC** (ρ digitado) + resumo dos itens adicionais |
| FUNDAÇÃO | fora desta fase (PQ9) |

## Aba do pilar — entradas
C1 nº · B2 seção · D2 altura (m) · B4 tipo de cobertura · D4 área (m²) · K3/K4/K5 quantidade de condutor Ø150/200/250 ·
B8/C8 alpendre metálico (área, utilidades) · B11:C16 lajes por pavimento (nº da laje da obra, área) · A19:D28 vigas
(nº, comprimento, repetição, reação) · B31:C35 arrimos (nº, comprimento) · A38:D38 escada (espessura, área) e alvenaria
(altura, comprimento) · A41:D41 fechamento lateral (2 tipos × área) · H11 altura do tramo · H12/H13 momentos topo/base
(do pórtico) · RESUMO!J PCALC (ρ).

## Fórmulas
| Célula | Fórmula | Significado |
|---|---|---|
| E2 | IFERROR(((VLOOKUP(B2;SEÇÃO_PILAR;4;0)·D2) − furo·(D2 − 0,7))·2,5; ) | peso próprio; furo = π·Ø²/4 do maior condutor presente (Ø250 → Ø200 → Ø150) |
| E4 | IFERROR((VLOOKUP(B4;TIPO_COB;2;0)/1000·D4) + (B5/1000·D4); ) | cobertura + utilidades (B5 = obra P2) |
| E5 | (D5/1000)·D4 | acidental da cobertura (D5 = obra P8) |
| D8 / E8 | B8·0,06 + B8·C8/1000 / B8·P8/1000 | alpendre metálico (permanente / acidental) |
| D11:D16 | SUMIFS(LAJES.TOTAL; LAJES.nº; B)·C | lajes (permanente) |
| E11:E16 | SUMIFS(LAJES.SOBRECARGA; LAJES.nº; B)/1000·C | lajes (acidental) |
| E19:E28 | SUMIFS(VIGAS.SEÇÃO; VIGAS.nº; A)·B·2,5·C + D | vigas (peso × repetição + reação) |
| E31:E35 | SUMIFS(ARRIMO.TOTAL; ARRIMO.nº; B)·C | arrimos |
| E37 / E38 | A38·B38·2,5 + C38·D38·0,2·1,5 / B38·0,3 | escada + alvenaria / acidental da escada |
| E41 | SUMIFS(FECH.PESO; TIPO; A41)·B41 + SUMIFS(…; C41)·D41 | fechamento lateral |
| H2 | SUM(E2; E4; D11:D16; E19:E28; E31:E35; E37; E41; D8) | **permanente** |
| H3 | SUM(E5; E8; E11:E16; E38) | acidental |
| H4 | SUM(E2; E4:E5; D11:D16; E11:E16; E19:E28; E31:E35; E37; E41; D8; E8) | total |
| H5 | −(D4 + B8)·0,08 | sucção do vento na cobertura |
| **H7** | H4·1,1 | **Fz máx** |
| **H8** | H2 + H5 | **Fz mín** |
| OBRA E | (SUMIFS(DADOS_LAJE.PESO; LAJES; LP) + SUMIFS(DADOS_LAJE.PESO CAP; ESPESSURA CAP; CP))/1000 | TOTAL da laje (tf/m²) |
| OBRA M | IF(LP = 0; SEÇÃO PM·2,5; SUMIFS(DADOS_LAJE.SEÇÃO; LAJES; LP)·2,5) | TOTAL do arrimo (tf/m) |
| BASES B19/B20 | peso da W (155/176)·1,25/P11 + SUMIFS(TIPO_TELHAS.PESO; tipo; P12) | terça W 37/53 (kgf/m²); P11 = 0 → #DIV/0! (E4 vira 0 se a cobertura for essa terça) |
| **RESUMO D** | MROUND(J·100·80 + 20; 10) | **TAXA** (kg/m³) → parâmetro `TAXA-CA` (RP7) |

## Semântica do Excel (conferida no Excel, 2026-12-09)
- SUMIFS: texto sem diferenciar maiúsculas, mas **o espaço final conta** (o catálogo tem "LP 20 " com espaço — "LP 20"
  não acha nada); número 1 = texto "1"; critério vazio não soma nada; linhas repetidas somam.
- VLOOKUP exato: sem diferenciar maiúsculas ("80x80" acha "80X80"); devolve a 1ª linha (SEÇÃO_PILAR tem "H 60X130" duas vezes).
- MROUND: meio para longe do zero (ρ = 0,000625 → 25 → 30).

## Observações (ficam como na planilha — não corrigir)
- **SP1** H4 (total → Fz máx) **não inclui E38** (acidental da escada), que está em H3.
- **SP2** Utilidades da cobertura (E4) entram no **permanente** (H2 → Fz mín).
- **SP3** Fz mín = permanente + sucção **sem** coeficiente; Fz máx = total × 1,1.
- **SP4** "LP 20 " com espaço final no catálogo DADOS_LAJE.
- **SP5** P1!H18 = 10,57 é constante solta (não usada por nenhuma fórmula).
- **SP6** O `P1` do P-Calc usou N = 155,08 / 127,43, e a aba P1 da planilha hoje dá 157,16 / 129,33 (planilha editada depois).

## Uso no plugin
Fz máx (H7) e Fz mín (H8) viram o N das 2 combinações do P-Calc; H12/H13 (do pórtico, PI4a) os momentos Mx topo/base;
My = 10 % de Mx (RP2); vínculo **biapoiado** com l = altura do tramo (H11) — decisão do usuário 2026-12-09 (PC7).
O ρ do P-Calc (As/Ac do arranjo aprovado) → TAXA (RESUMO D) → `TAXA-CA`.
