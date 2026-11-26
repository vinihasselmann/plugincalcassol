# 02 — Planilha VP-L (aba `VP-L`) — mapeamento

Fonte: `referencias/VIGA_00 - VPL_00X00.xlsx`. Motor: `engine/vpl_engine.py` (`EntradaVPL`, `calcular`).

## Entradas (células amarelas "PREENCHER")
| Célula | Campo `EntradaVPL` | Descrição | Unid. | Origem no Revit (conferida no rvt-exemplo, 2026-11-26) |
|---|---|---|---|---|
| C2 | caa | Classe de agressividade (I–IV) | — | janela de entradas (padrão II, `config/padroes_projeto.json`) |
| C3 | vao | Vão | m | **`PEÇA-Comprimento`** (instância, cm, somente leitura): moda das peças da Marca de tipo, empate → o maior |
| C4 | fck | fck da viga | MPa | janela (padrão 50); `Material estrutural` do tipo só informativo |
| C5 | fckj | fck na protensão | MPa | padrão 35 |
| C6 | fck_cp | fck da capa | MPa | padrão 40 |
| C7 | cob | Cobrimento | cm | padrão 2,5 |
| C29 | bw | Largura inferior | cm | **`SEÇÃO-Largura`** (tipo, comprimento) |
| C30 | bf | Largura da alma superior | cm | **`SEÇÃO-Largura` − `ASSENTO-Largura`** (tipo) |
| C31 | b_capa | Largura de capa colaborante | cm | padrão 0 |
| C32 | h | Altura total | cm | **`SEÇÃO-Altura`** (tipo); `ASSENTO-Altura` (tipo) = hsup, só conferência |
| C33 | capa | Espessura da capa | cm | **camada de capeamento do tipo de Piso apoiado** (material "Concreto, Capeamento*") |
| C34 | hs | — (altura adicional sobre a seção) | cm | padrão 0 |
| C39 | laje | Tipo de laje apoiada (LP15…LP50) | — | **`Modelo`** do tipo de Piso apoiado (detecção geométrica) |
| F39 | rev | Revestimento | kgf/m² | janela (inicial 200) |
| G39 | acd | Sobrecarga acidental | kgf/m² | janela (inicial `LAJE-Sobrecarga` − 200); `LAJE-Sobrecarga` = rev + acd, tipo do Piso, força/área |
| H39 | vao_laje | Vão da laje apoiada | m | **`LAJE-Vão`** do tipo de Piso (cm), editável na janela |
| C44:F45 | pontuais | 2 cargas pontuais (x, G1, G2, Q) | m, tf | janela de entradas |
| C47 | h_par | Altura de parede sobre a viga | m | janela de entradas |
| B81 | uso | Tipo de uso (ψ0, ψ1, ψ2) | — | janela (padrão comercial) |
| D96:E98 | cord | Cordoalhas inferiores: nº e Ø por camada | — | **otimizador** (só Ø12,7) |
| D101:E101 | cord_sup | Cordoalhas superiores (`CABO EQ.`) | — | **otimizador** (2 Ø9,5 com protensão) |
| C103 | fat_pi | Fator de protensão inicial | — | padrão 0,95 |
| C109/C112 | dpi/dps | Perdas estimadas inf./sup. | — | padrão 0,20/0,10 |
| H128 | fck_mt | fck para montagem | MPa | padrão 35 |
| C148:E150 | barras | Barras passivas: ys, nº, Ø por camada | cm | **otimizador**; ys = 5 / 12 / 18 (regras do app, docs/03 R8) |
| D153:E153 | barra_sup | Barras superiores (`BARRA SUP.`) | — | **otimizador** (2 Ø10) |
| C243 | frete | Frete | — | padrão 0 |

Saídas gravadas no modelo: C233 → **`TAXA-CA`**, C235 → **`TAXA-CP`** (tipo, compartilhados, Densidade de
massa, kg/m³). Agrupamento: **`Marca de tipo`** (tipo). Detalhes em `config/mapeamento_parametros.json`.

Tabelas internas: lajes O37:Q43, cordoalhas M96:N98, barras O148:P154, custo R$/m³ × taxa Q234:R261,
ψ por uso O65:O67.

## Geometria
`hinf = h − capa − lp` (C51), `hsup = h − hinf − hs` (C50) → com hs = 0, **hsup = lp + capa**.
Área `ac = bw·hinf + bf·hsup`. Ix homogeneiza a armadura passiva com `Es/Eci` (C64).

## Verificações (flags "Tensão ok/Excede" e textos)
| Chave | Célula | Condição |
|---|---|---|
| ato_sup | J112 | H112 ≥ H109 (−12·fctmj) |
| ato_inf | J113 | H113 ≤ H110 (7·fckj) |
| montagem_sup | E131 | C131 ≤ C128 |
| montagem_inf | E132 | C132 ≥ C129 |
| elsd_sup | E142 | C142 ≤ 5·fck |
| elsd_inf | E143 | C143 ≥ 0 — **substituída pela regra R1/R2** |
| elsf_sup | J142 | H142 ≤ 5·fck |
| elsf_inf | J143 | H143 ≥ H140 — **substituída pela regra R1/R2** |
| elu_flexao | B203 | MRU (C201) > Msd (C159) |
| elu_biela | B212 | VRd2 (C210) > Vsd (C206) |
| dominio | B195 | domínio 2 ou 3 (não "ERRO de domínio") |

`C143` = σinf ELS-D (CQP p/ CAA I–II, frequente p/ III–IV). `H140 = −fctf·10` (limite de formação de fissura).

## Resultados
- `C233` Taxa passiva = C155 (longitudinal) + C228 (estribos) — kg/m³
- `C235` Taxa protendida = C104 — kg/m³
- `C241` Custo aproximado por metro

## Validação
`tests/validar_excel.py` gera N casos aleatórios, grava cópias da planilha, recalcula no LibreOffice
e compara 18 grandezas com o motor. Resultado em 2026-11-19: 40 casos, 0 diferenças, erro máx. 5e-15.
