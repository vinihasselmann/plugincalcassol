# 05 — Pendências e observações

Atualize este arquivo quando a engenharia responder. Marque com ✅ e a data.

## Decididas
| # | Pergunta | Decisão |
|---|---|---|
| P1 | Tetos de taxa | ✅ 2026-11-26 (rev.) — regras do app: passiva ≤ 200 (≤ 160 sem protensão), protendida ≤ **40** kg/m³ |
| P2 | Altura das seções | ✅ 2026-11-26 — formas do catálogo; adequáveis não são usadas; seção modelada fora do catálogo também é testada (regra do app) |
| P3 | Ordem da troca de seção | ✅ 2026-11-26 (rev.) — regra do app: da menor para a maior, pode **reduzir** |
| P4 | Posição das camadas | ✅ 2026-11-26 (rev.) — barras ys 5/12/18 (cam 3 usada); cordoalhas pela fórmula da planilha |
| P5 | Máximo por camada | ✅ 2026-11-26 — **compartilhado** (cordoalhas + barras na mesma camada), regra do app |
| P6 | Ø diferentes entre camadas | ✅ 2026-11-26 — barras: Ø por camada; cordoalha só Ø12,7 |
| P7 | Protensão mínima já acima da faixa | ✅ 2026-11-26 — não aceita (faixa ±10 obrigatória); relata NÃO PASSA com a melhor solução estrutural |
| P8 | Cordoalhas superiores | ✅ 2026-11-26 — sempre 2 Ø9,5 com protensão; barra sup. 2 Ø10 |
| P9 | bf da planilha (15) × catálogo (20) | ✅ 2026-11-26 — catálogo; no Revit bf = SEÇÃO-Largura − ASSENTO-Largura |
| P10 | Origem dos dados no Revit | ✅ 2026-11-26 (parcial) — config/mapeamento_parametros.json rev. 3; falta conferir em obra real (etapa 4) |
| P11 | Versão do Revit | ✅ 2026-11-26 — **Revit 2025** (.NET 8) |
| — | Faixa C143 × H140, E143/J143 | ✅ 2026-11-26 (rev.) — H140 ± 10 com e sem protensão; E143/J143 fora |
| — | Camada superior | ✅ 2026-11-19 — `BARRA SUP.` e `CABO EQ.` |
| — | Motor × regras | ✅ 2026-11-26 — opção B: cálculo = engine/vpl_engine.py; regras = app existente (docs/03, docs/07 §8) |
| — | Vão da marca | ✅ 2026-11-26 — moda de PEÇA-Comprimento das instâncias |
| — | Sobrecarga do piso | ✅ 2026-11-26 — LAJE-Sobrecarga = revestimento + acidental (janela abre com rev 200, acd = total − 200) |
| — | Marca de tipo vazia | ✅ 2026-11-26 — aviso na janela do plugin |
| P14 | Capa ≠ 5 cm | ✅ 2026-11-26 — usar a capa do modelo: formas do catálogo (bw, bf, hinf) + h = hinf + laje + capa (LP26,5 capa 7 → L74/L84/L94) |
| P15 | Empate na moda dos comprimentos | ✅ 2026-11-26 — usar o maior |
| P13 | Viga que não passa em nenhuma L do catálogo | ✅ 2026-11-26 — **só VP-L**: acima da maior L do catálogo, aumentar a altura de 5 em 5 cm (hinf +5…), com aviso "L estendida — conferir a forma"; não passa até `l_h_max` → avisa |

## Em aberto
| # | Pergunta | Valor provisório no código |
|---|---|---|
| P12 | PDF/DWG: "I5-135x60" tem base cotada 40 — rótulo correto? | mantido como no desenho |
| P16 | Altura máxima da L estendida (P13)? | `l_h_max = 120` cm (provisório) |
| P17 | "Só vai até L85": o limite do catálogo é por laje (LP15 → L80, LP20 → L85, LP26,5 → L92, LP32 → L97) ou L85 para todas? | por laje (estende acima da maior L da laje) |

## Fórmulas da planilha que parecem inconsistentes (o motor reproduz como está)
| Célula | Observação |
|---|---|
| H113 | σinf no ato soma só `G99` (cordoalhas inferiores); H112 soma inferiores + superiores (`C107+C110`). |
| C113, C119 | braço da cordoalha superior usa `hinf − cg + C111`; o Ix (C64) usa `h − cg + C153` para a barra superior. Se a cordoalha superior fica no topo da peça, a excentricidade está ~hsup menor. |
| C171 | `C171 ≤ 10` aceita domínio 4 (não verifica escoamento do aço, εyd ≈ 2,07‰). |
| C18 | 2º ramo do IF testa `fck` em vez de `fck.cp` (sem efeito para fck.cp ≤ 50). |
| C22 | `Eci.j = 5600·fckj` sem raiz (não é usada em nenhuma outra célula). |
| bw.eq, fat.f | nomes definidos com `#REF!` (não usados). |
| C206 | Vsd = maior reação; não considera dente Gerber (texto do C233 avisa). |
