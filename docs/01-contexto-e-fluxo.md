# 01 — Contexto e fluxo

## Empresa e problema
Cassol Pré-Fabricados. O dimensionamento de cada peça (por Marca de Tipo) é feito em planilhas
Excel, por tentativa e erro de cordoalhas de protensão e barras passivas. Os dados de entrada
(seção, vão, laje apoiada, cargas) já existem no modelo Revit, mas são redigitados na planilha.

## Exemplos de Marca de Tipo
`V01-L 40x65`, `V02-T 40x45`, `V05-R 30x60` → prefixo da viga, tipologia (L, T, R, I, U), bw x h.

## Saídas gravadas no modelo
- Taxa de armadura protendida (kg/m³) — planilha `C235`
- Taxa de armadura passiva (kg/m³) — planilha `C233` (longitudinal + estribos, sem dente Gerber)

## Roadmap
| Fase | Elemento | Planilha | Status |
|---|---|---|---|
| 1a | Viga L protendida (VP-L) | `VIGA_00 - VPL_00X00.xlsx` | motor validado + otimizador |
| 1b | Viga T (VP-T) | a receber (`referencias/`) | plano em docs/08 |
| 1c | Vigas I, U, R | a receber | — |
| 2 | Lajes | a receber | — |
| 3 | Pilares | a receber | — |
