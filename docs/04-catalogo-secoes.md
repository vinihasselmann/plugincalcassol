# 04 — Catálogo de seções Cassol

Fontes: `referencias/SECOES_VIGAS.dwg` e `referencias/SECOES_VIGAS-Model.pdf` (prancha S01-B
"Seção das vigas"). Renders em `referencias/render/`. Dados em `engine/catalogo_secoes.json`.

> **Regra (engenharia, 2026-11-26): usar somente as medidas das formas do catálogo, nunca outra
> medida.** As seções "adequáveis" (LH2/H1xbw, RH1xb) que aparecem fora da prancha no DWG estão no
> JSON com `"usar": false` e não entram no dimensionamento.

Conferências feitas:
- **L (12)**: área pela fórmula da planilha (`bw·hinf + bf·hsup`) = área anotada, todas.
- **T (39)**: área por `bw·hinf + b_mesa·h_mesa + mísula (bw+b_mesa)/2·10`, com
  `b_mesa = bw + 2·20` e `h_mesa = h − hinf − 10` = área anotada, todas.
- **I, U**: nome, h, b e área transcritos; geometria detalhada fica para a fase dessas tipologias.

## Vigas L (nome `L{h}/{hinf}x{bw}`), bw = 40, bf = 20
| hinf \ hsup | 20 (LP15) | 25 (LP20) | 32 (LP26,5) | 37 (LP32) |
|---|---|---|---|---|
| 40 | L60/40x40 · 0,200 | L65/40x40 · 0,210 | L72/40x40 · 0,224 | L77/40x40 · 0,234 |
| 50 | L70/50x40 · 0,240 | L75/50x40 · 0,250 | L82/50x40 · 0,264 | L87/50x40 · 0,274 |
| 60 | L80/60x40 · 0,280 | L85/60x40 · 0,290 | L92/60x40 · 0,304 | L97/60x40 · 0,314 |

hsup = espessura da laje + capa 5 cm (com outra capa no modelo, h = hinf + laje + capa do modelo — decisão 2026-11-26, docs/03 R1) → a laje apoiada define a coluna; a troca de seção sobe
hinf (40 → 50 → 60) mantendo a coluna. **Lajes LP40 e LP50 não têm seção L** (aviso). **O catálogo L vale só até L85** (P17): L87/50, L92/60 e L97/60 do DWG
não são usados como catálogo. Acima da maior L ≤ 85 de cada laje o plugin usa L "estendidas" de 5 em 5 cm
até 120 cm (P13, docs/03 R12).

## Vigas T (nome `T{h}/{hinf}x{bw}`) — 39 seções
bw 25/30/40/50; hinf 25/35/45/55/65; mesa = bw + 2×20; mísula 10 cm.

## Vigas I
Forma 1 (I1, h 65–80, b 40/50) · Forma 2 (I2, h 90–110, b 40/50/60) · Forma 3 (I3, h 90–105) ·
Forma 4 (I4, h 100–125) · Forma 5 (I5, h 115–135) · Forma 6 (I6, h 120–140, b 50/55) ·
Forma 7 (I17-80x40, I37-105x40, I47-120x40, I67-140x55).

## Vigas U — Forma 8
U8-60x40, U8-65x40, U8-70x40.

## Lógica de troca de seção (VP-L) — `sequencia_secoes()`
1. Seção do catálogo igual à modelada (bw, bf, h).
2. Se a modelada não existe no catálogo → aviso e começa pela menor seção do catálogo com área ≥
   à modelada.
3. Demais L compatíveis com a laje, por área crescente.
