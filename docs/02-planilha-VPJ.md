# Planilha da viga calha J — `referencias/VIGA 00 - VPJ 00X00.xlsx` (etapa CL1, 2026-12-08)

Gerada por `tests/gerar_planilha_vpj.py` (Excel via COM) a partir de uma **cópia** da planilha da L
`referencias/VIGA_00 - VPL_00X00.xlsx` (que não é alterada). Mesmo padrão da L: mesma aba (renomeada **VP-J**), mesmas células,
nomes definidos, formatação (entradas/resultados com os estilos de C29/C35), validações, logo; protegida como a L (aba +
estrutura) mas **sem senha** (a da L é desconhecida — a cópia é feita sem a proteção e protegida de novo).
Plano e decisões: docs/18-plano-VPJ.md. Tudo o que não está na tabela abaixo é **idêntico à L** (protensão, perdas, ELS, ELU,
cisalhamento, armaduras, taxas).

**J1 (2026-12-09, docs/20):** a cobertura W **saiu** da J (a W tem motor/botão próprios — `engine/telha_w.py`). A J recebe
**lajes dos dois lados** (só como carga — o topo da J é o canal, sem seção composta), **capa das lajes** e **cargas distribuídas
SC-G1/SC-G2/SC-Q** (convenção da I; a reação das terças W entra por elas). Planilha regenerada pelo mesmo script; **revalidada no
Excel 16: 40 casos × 29 grandezas, 0 diferenças (7,7e-15)**; goldens `vpj_casos.json` e `otimizador_vpj_casos.json` regenerados.

## Ideia
Seção da calha = as duas faixas da L: maciço `bw × hinf` + paredes como **um retângulo equivalente** `bf × hsup`, com
`bf = bw − largura média do canal` (área das paredes exata) e `hsup = profundidade do canal` (no lugar de laje + capa).
J60-40x60 (Paletrans): bf = 40 − (24 + 22)/2 = 17; hsup = 18; hinf = 42 → área 1 986 cm² (exata), CG 25,62 cm (exato 25,60),
Ix +0,56 % (paredes em trapézio 9 → 8 cm viram retângulo de 8,5).

## Diferenças em relação à planilha da L
| Célula | L | J |
|---|---|---|
| aba | VP-L | **VP-J** |
| desenho D2:H31 | seção da L (EMF) | seção cotada da calha J60-40x60 (`referencias/vpj_secao_J60-40x60.png`, imagem do usuário) |
| C3 vão | 9,61 | 10,99 (V01 do Paletrans, PEÇA-Comprimento 1 098,61 cm) |
| C29 bw / C32 h | 40 / 70 | 40 / 60 — **h = lado MENOR** da J (QC1) |
| C30 bf | 15 (digitado) | `=bw-(K38+K39)/2` |
| C31 b.capa / C33 capa | 0 / 5 | 0 / 0 |
| C37 | LAJE APOIADA AO LONGO DA VIGA | LAJES APOIADAS AO LONGO DA CALHA |
| B39 / B41 | — | rótulos ESQ. / DIR. |
| C39:H39 | laje (lista O37:O43), PP, CAP, REV, ACD, VÃO | **lado esquerdo**, igual à L exceto E39 |
| E39 CAP | `=(capa+1)*25` | `=(K43+1)*25` — capa **das lajes** (K43); a capa C33 da seção continua 0 |
| C41:H41 (novo) | — | **lado direito**, mesmo formato: C41 laje (lista O37:O43, padrão 0), D41 `=VLOOKUP(C41,O37:Q43,2)`, E41 `=(K43+1)*25`, F41 rev, G41 acd, H41 vão |
| C40 lp | `=VLOOKUP(C39,O37:Q43,3)` | `=K40` (profundidade do canal → hsup) — as lajes **não** entram na geometria |
| C54 bf.eq | `=(bf+2)*C20` | `=bf` — sem a junta +2 e sem o fator da capa da L: as paredes são do concreto da viga (**QC12**, confirmar) |
| C75 PP.Viga | `=2.5*ac/100^2` | `=2.5*(ac+(K41-h)*(bw-K38)/2)/100^2` — + a parede mais alta do lado maior (só peso, QC1) |
| C77 g1 | `=D39*H39/2000+C75` | `=(D39*H39+D41*H41)/2000+C75+K44` (+ SC-G1) |
| C78 g2 | `=(E39+F39)*H39/2000+C48+2.5*a.sup/100^2` | `=((E39+F39)*H39+(E41+F41)*H41)/2000+C48+2.5*a.sup/100^2+K45` (+ SC-G2) |
| E78 | `=E39*H39/2000+2.5*a.sup/100^2` | `=(E39*H39+E41*H41)/2000+2.5*a.sup/100^2` (SC-G2 fora, como na I: carga pós-solidarização) |
| C79 q | `=G39*H39/2000` | `=(G39*H39+G41*H41)/2000+K42/100^2+K46` — + **água no canal cheio** (acidental, 1 tf/m³ — QC5) + SC-Q |
| J37:L46 (novo) | — | bloco "CALHA E CARGAS": K38 larg. topo, K39 larg. fundo, K40 profundidade, K41 h lado maior, K42 = A.canal, K43 capa das lajes (5), K44 SC-G1, K45 SC-G2, K46 SC-Q (tf/m, 0) |
| O37:Q43 | tabela de lajes (0, LP15…LP50) | **igual à L** (desde o J1; antes era a tabela de telhas W) |

Conferência à mão (padrão da planilha desde o J1: J60-40x60, vão 10,99, LP20 vão 7,5 só à esquerda, rev 200, acd 300, capa das
lajes 5): PP 0,4965 tf/m; g1 = 290·7,5/2000 + 0,4965 = 1,584; g2 = (150 + 200)·7,5/2000 = 1,3125; q = 300·7,5/2000 + 414/10⁴ =
1,1664 tf/m — **= Excel**. (Com 6 Ø12,7 não passa na flexão — é só o modelo; o otimizador leva a J70-40x70.)
Antes do J1 (cobertura W37, vão da W 20 m): g1 1,1633 / g2 0,58 / q 0,2914 — hoje = SC-G1/SC-G2/SC-Q 0,6668 / 0,58 / 0,25 + água.

## Suspeitas (não corrigidas — docs/05)
- **SCL1** `REAÇÃO - TERÇAS W` C7: telha metálica **0,015 kg/m²** (praticamente zero; F3 diz "terça metálica aprox. 7 kg/m²") —
  copiado como está (K47), editável.
- **SCL2** `REAÇÃO - TERÇAS W` C5: peso da terça W digitado **192 kg/m²**, mas a tabela da própria planilha dá W37 160 / W53 195 /
  W53E 210 — a J usa a tabela pelo tipo de telha (K43), editável.
- **SCL3** `VIGA 00 - DIMENSIONAMENTO DE CALHAS` (verificação hidráulica, Manning): C15 largura = 0,128/C14 → área molhada
  fixa em 0,128 m²; C7 "diâmetro do condutor" = √(área de contribuição). Não entra no motor estrutural (QC13).
