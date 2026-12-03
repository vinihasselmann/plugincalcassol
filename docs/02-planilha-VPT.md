# 02 — Planilha VP-T (aba `Viga T Protendida`) — mapeamento

Fonte: `referencias/VIGA 00 - VPT 00X00.xlsx` (data do arquivo 29/04/2025). Motor (a fazer, etapa T2):
`engine/vpt_engine.py`. Mapeamento feito na etapa T1 (2026-11-26) com `tests/mapear_planilha.py`
(grafo de dependências de todas as fórmulas e nomes definidos).

Nomes dos campos `EntradaVPT` abaixo são **propostos** (definitivos na T2).

## Números da aba
- 375 linhas × 129 colunas; **2551 fórmulas**, 883 constantes; 110 nomes definidos; 4 gráficos; 5 validações.
- Saídas consideradas: as 15 verificações (J169, J170, E207, E208, E225:E228, J225:J228, B300, B310, B321)
  + C344, C346, C352, C307, C308, C248, C315, C319, C323, C332, C75:C77, G75:G76, H47.
- **2092 fórmulas vivas** (influenciam alguma saída) · **459 mortas** (não influenciam nada — ver §Fórmulas mortas).
- Reproduzir a análise: `python tests/mapear_planilha.py "referencias/VIGA 00 - VPT 00X00.xlsx" saida.json`.

## A peça
Pré-moldado T com **mesa em cima**; lajes LP **dos dois lados**, apoiadas em cima da mesa; concreto moldado
no local entre as pontas das lajes e capa por cima → seção composta. De baixo para cima:

| Trecho | Largura | Altura | Área (C) | cg (E) |
|---|---|---|---|---|
| alma `a.4` | bw | h.1 (C39) | C94 = bw·h.1 | E94 = h.1/2 |
| mísula `a.3` (trapézio) | bw → b.s | h.2 (C40) | C93 = (bw+b.s)·h.2/2 | E93 |
| mesa `a.2` | b.s = bw+40 (C88) | h.3 (C41) | C92 | E92 |
| degrau `a.1` | b.s1 = bw+20 (C87) | h.4 = \|lp.1 − lp.2\| (C43) | C91 | E91 |
| pescoço `a.0` | bw | hc (C42) | C90 | E90 |
| **pré-moldado** | | **h.v = h.p** = h.1+h.2+h.3+h.4+hc (C44) | ac = C95 | cg = C97 |
| moldado no local `a.sup` | bf = bw+40−be−bd (C34) → bf.eq = bf·fat.cp | hs = menor laje − hc (C84) | C107 | E107 |
| capa `a.capa` | b.capa (C47) → b.capa.eq = b.capa·fat.cp | capa (C46) | C106 | E106 |
| **seção composta** | | **h** = h.1+h.2+h.3+maior laje+capa (C45) | ac.f = C111 | cg.f = C112 |

- `be`/`bd` (C35/C36) = apoio da laje esquerda/direita (coluna Q da tabela de lajes).
- `h.p` corresponde ao `h` do nome do catálogo `T{h}/{hinf}x{bw}` quando h.4 = hc = 0 (h.1 = hinf, h.2 = 10).
- Ix do pré-moldado C98 = Σ G90:G95, incluindo a armadura passiva homogeneizada com `fat.i = Es/Eci` (G95).
  Ix composto C113. Módulos: ws C100, wi C101 (pré-moldado); ws.f C115 (topo da capa, h), ws.f1 C116
  (topo do pré-moldado, h.v), wi.f C117.
- **H47 (informativo, não entra no cálculo)** = largura colaborante máxima da capa = `bf + 20·a`, a = trecho
  do vão com momento positivo (DT118, em m) → é o `bf + 2·0,10·a` da NBR 6118. `b.capa` (C47) é entrada.

## Entradas (células cinza "PREENCHER", salvo indicação)
| Célula | Nome | Campo `EntradaVPT` | Descrição | Unid. | Modelo |
|---|---|---|---|---|---|
| C5 | caa | caa | Classe de agressividade (lista I–IV) | — | II |
| C6 | vao | vao | Vão da viga | m | 9,1 |
| C7 | fck | fck | fck da viga | MPa | 50 |
| C8 | fckj | fckj | fck na protensão | MPa | 35 |
| C9 | fck.cp | fck_cp | fck da capa / moldado no local | MPa | 40 |
| C10 | cob | cob | Cobrimento | cm | 3 |
| C13 | es | es | Es (fixo, fundo laranja) | MPa | 210000 |
| C18 | — | alfa_t | α (fctf = α·fcti) (fixo) | — | 1,5 |
| C38 | bw | bw | Largura da alma | cm | 40 |
| C39 | h.1 | h1 | Altura da alma (= hinf do catálogo) | cm | 25 |
| C40 | h.2 | h2 | Altura da mísula | cm | 10 |
| C41 | h.3 | h3 | Altura da mesa | cm | 15 |
| C42 | hc | hc | Pescoço acima da mesa (largura bw) | cm | 0 |
| C46 | capa | capa | Espessura da capa | cm | 5 |
| C47 | b.capa | b_capa | Largura colaborante da capa | cm | 40 |
| C67 / C68 | lp.e / lp.d (LP) | laje_e / laje_d | Laje esquerda / direita (lista N67:N72) | — | LP26,5 / LP26,5 |
| F67 / F68 | — | rev_e / rev_d | Revestimento de cada laje | kgf/m² | 200 / 200 |
| G67 / G68 | — | acd_e / acd_d | Acidental de cada laje | kgf/m² | 300 / 300 |
| H67 / H68 | — | vao_laje_e / vao_laje_d | Vão de cada laje | m | 9,6 / 6,6 |
| C71 / C72 | eng.e / eng.d | eng_e / eng_d | Engastamento na extremidade esq./dir. (fator; 0 = apoiado) | — | 0 / 0 |
| C81 | — | h_par | Altura de parede sobre a viga (C82 = 1200·0,2·H/1000 tf/m) | m | 0 |
| C124 | qm | qm | Acidental de montagem (fixo, laranja) | tf/m | 0 |
| B128 | — | uso | Tipo de uso → ψ1 (E129), ψ2 (G129) (lista O99:O101) | — | garagem |
| D153:E155 | — | cord | Cordoalhas inferiores: nº e Ø por camada (lista M153:M155) | — | 6Ø12,7 / 3Ø12,7 / 0 (Ø15,2) |
| D158:E158 | — | cord_sup | Cordoalha superior (CABO EQ.) | — | 0 × Ø9,5 |
| N158 | fat.ps | fat_ps | Fator de protensão do cabo superior | — | 0,3 |
| C160 | fat.pi | fat_pi | Fator de protensão inicial | — | 0,95 |
| M162 | — | pista | Comprimento da pista (não-cinza) | m | 100 |
| M163 | — | acomodacao | Acomodação da ancoragem (não-cinza) | mm | 6 |
| C180 | — | pf | Perdas finais estimadas | — | 0,21 |
| C188:E190 | — | barras | Barras inferiores: ys, nº, Ø (lista O249:O255) | cm, —, mm | 5/2/25 · 12/2/20 · 18/0/32 |
| D193:E193 | — | barra_sup | Barra superior (ys = C193 fórmula) | —, mm | 2 × 12,5 |
| H204 | — | fck_mt | fck adotado para montagem | MPa | 35 |
| C205 | — | sinf_lim_mt | Limite σinf na montagem (não-cinza) | kgf/cm² | 0 |
| C223 | — | sinf_lim_elsd | Limite σinf ELS-D (não-cinza) | kgf/cm² | 0 |
| C334 | — | n_ram | Ramos de estribo (fixo, laranja) | — | 2 |
| C354 | — | frete | Frete (custo) | — | 0 |
| V120, V131, V137, V143 | — | — | Posição inicial dos diagramas = 0 (fixo) | m | 0 |

### Tabelas internas
- **Lajes N66:Q72** (VLOOKUP **aproximado**, lista ordenada; N66 = 0): modelo → PP (kgf/m²), espessura (cm), apoio (cm)

  | LP | PP | esp. | apoio |
  |---|---|---|---|
  | LP15 | 250 | 15 | 8 |
  | LP20 | 290 | 20 | 10 |
  | LP26,5 | **370** | 27 | 14 |
  | LP32 | 420 | 32 | 16 |
  | LP40 | 490 | 40 | 20 |
  | LP50 | 650 | 50 | 25 |

  ⚠ **VP-L usa PP 340 para LP26,5; a VP-T usa 370.** Cada motor reproduz a sua planilha (pendência).
- Cordoalhas M153:N155: Ø9,5 → 0,555; Ø12,7 → 0,99; Ø15,2 → 1,4 cm² (igual à VP-L).
- Barras O249:P255: Ø 0/10/12,5/16/20/25/32, área = π(Ø/10)²/4 (igual à VP-L).
- ψ por uso (E129 ψ1 / G129 ψ2; C129 ψ0 não é usado): residencial 0,4/0,3; comercial 0,6/0,4; garagem 0,7/0,6
  (iguais à VP-L). Textos exatos da lista em O99:O101 (iguais aos da VP-L).
- Custo M347:O375: taxa passiva arredondada (M344:Q344, limiar 0,4 na casa da dezena) → R$/m³ (igual à VP-L).

## Cadeia de cálculo
1. **Materiais** C11–C32: Eci (C11), Ecs (C12), fat.i = Es/Eci (C14), fctm (C15), fcti = 0,7fctm (C16),
   fctf = α·fcti (C19), Eci.cp/Ecs.cp/fat.cp = Ecs.cp/Ecs (C21–C23), Eci.j (C26), fctm.j/fcti.j (C27/C28),
   αj = Es/Eci.j (C30), fptd = 1900/1,15 (C31), fpyd = 1710/1,15 (C32).
2. **Geometria** C34–C47, C84–C117 (tabela acima). O cg e o Ix do pré-moldado dependem das barras (homogeneização).
3. **Cargas** (tf/m): PP viga C119 = 2,5·ac/10⁴; M_pp C120 (isostático, kgf·cm);
   g1 C121 = PP das lajes·vão/2 dos dois lados + PP viga; g2 C122 = capa das lajes ((capa+1)·25 kgf/m², E67/E68)
   + moldado no local `(bf·(capa+hs) − a.0)·2,5/10⁴`; g3 C123 = revestimento das lajes (vão/2 + bf/2) + parede;
   qm C124; q C125 = acidental das lajes (vão/2) + acidental sobre bf.
4. **Esforços ELU** (linhas 118–125, colunas V…DR = **101 pontos**, x de 0 a vão com passo vão/100):
   - m.e/m.d (N121/N122): engaste `eng·1,4·(g3+q)·L²/8` (só um lado) ou `/12` (os dois).
   - m1 (linha 121) = isostático de montagem `R·x − (1,3g1+1,4g2)x²/2`; m2 (122) = hiperestático de
     `1,4(g3+q)` com os engastes; M− (123) = m2 se < 0; M+ (124) = m1 se m2 < 0, senão m1+m2.
   - **Msd = N123 = máx(M+)**; reações Q121:Q124; **Vsd = Q125 = máx(R.E2, R.D2) + R.E1**.
   - C75/C76 = −m.e/−m.d; G75/G76 = Vsd esq./dir. (só exibição).
5. **Esforços ELS** — mesmo esquema, sem majoração: CQP (131–135, g3 + ψ2·q), CF (137–141, g3 + ψ1·q),
   CR (143–147, g3 + q); máximos N134, N140, N146.
6. **Protensão** (151–183): yp das camadas `cob+1+Ø/20`, +4, +8 (C153:C155); yp eq. C156; cabo superior C158;
   Fpi C164 = (1 − Δpi)·Σ Fpi; **perdas imediatas calculadas** (M162:M168: acomodação 6 mm/100 m + encurtamento
   elástico com αj) → Δpi C169; tensões no ato H169/H170; perdas finais %pf C180 (0,21); Mp final C179; σ finais C182/C183.
   Taxa protendida **C161** = (asp + Asp,sup)·0,782·10⁴/ac.
7. **Barras** (186–195): As por camada, ys eq. C191; taxa longitudinal C195 = (ΣAs + As,sup + h/10)·0,785·10⁴/ac.
8. **Montagem (ELS-F)** (198–208): M = (g1+g2+qm)L²/8 (N118/N119, isostático) sobre a seção pré-moldada;
   σsup C207 ≤ 7·fck.mt (C204); σinf C208 ≥ C205 (0).
9. **ELS em serviço** (214–228): ΔM = M_ELS − M_montagem sobre a seção composta. CAA I–II: ELS-D = CQP,
   ELS-F = CF; CAA III–IV: ELS-D = CF, ELS-F = CR (C216/H216).
   Três tensões de topo: MIL2 = topo da capa (ws.f), MIL1 = topo do pré-moldado (ws.f1), PRÉ = topo do
   pré-moldado com protensão + montagem; e σinf. Limites: topo ≤ 5·fck (C222/H222); σinf ELS-D ≥ C223 (0);
   σinf ELS-F ≥ H223 = −fctf·10.
10. **ELU flexão** (247–310): domínio 3 (C268–C279) e domínio 2 com pré-alongamento (C284–C298); bloco de
    compressão pela seção composta zona a zona (capa → moldado → degrau → mesa → mísula [raiz da
    quadrática, J270 = (b.s−bw)/h.2] → alma) em C273/C292; momentos por zona H279:H283 (mr.1…mr.5);
    MRU C307 (dom. 3 se ε ≤ 10‰, senão dom. 2 se εc ≤ 3,5‰, senão dom. 3); **MRU/Msd C308**; x/d H291.
11. **Cisalhamento** (313–339): VRd2 C319 (pré-moldado bw·(h.v−yp) + moldado bf.eq·hs); Vc0 C323;
    Asw calc. C328, mínimo C330, adotado C332; peso de estribos C337 = (Asw/n.ram·c.est + 3,35·c.est.aba)·0,782
    com c.est.aba = (2·b.s + h.e + h.d)/100 (estribo da mesa); taxa C339.
12. **Resumo**: **taxa passiva C344 = C195 + C339**; **taxa protendida C346 = C161**; área C348; custo C352.

## Verificações
| Chave proposta | Célula | Condição | Equivalente VP-L |
|---|---|---|---|
| ato_sup | J169 | H169 ≥ H166 (−12·fctmj) | J112 |
| ato_inf | J170 | H170 ≤ H167 (7·fckj) | J113 |
| montagem_sup | E207 | C207 ≤ C204 (7·fck.mt) | E131 |
| montagem_inf | E208 | C208 ≥ C205 (= 0, entrada) | E132 (VP-L: ≥ −fctf·10·fck.mt/fck) |
| elsd_sup_capa | E225 | C225 ≤ 5·fck | — (novo) |
| elsd_sup_pre | E226 | C226 ≤ 5·fck | — (novo) |
| elsd_sup_pre_total | E227 | C227 ≤ 5·fck | E142 |
| elsd_inf | E228 | C228 ≥ C223 (= 0) | E143 → **substituída pela faixa R2 na VP-L** |
| elsf_sup_capa / _pre / _pre_total | J225 / J226 / J227 | ≤ 5·fck | J142 |
| elsf_inf | J228 | H228 ≥ H223 (−fctf·10) | J143 → **substituída pela faixa R2 na VP-L** |
| dominio | B300 | x/d ≤ 0,45 e domínio 2 ou 3 | B195 (VP-L não testa x/d) |
| elu_flexao | B310 | MRU C307 > Msd C248 | B203 |
| elu_biela | B321 | VRd2 C319 > Vsd | B212 |

**Análogo da faixa R2 (VP-L: H140 − 10 ≤ C143 ≤ H140 + 10):** na VP-T seria **H223 − 10 ≤ C228 ≤ H223 + 10**
(C228 = σinf ELS-D, H223 = −fctf·10 — mesmas grandezas da VP-L). A confirmar (dúvida T15).

## Saídas
- **C344** taxa passiva (kg/m³) → `TAXA-CA` · **C346** taxa protendida → `TAXA-CP` · C352 custo.
- Para o golden: Msd C248, MRU C307, MRU/Msd C308, Vsd C315, VRd2 C319, Vc0 C323, Asw C332, σ das
  verificações (H169, H170, C207, C208, C225:C228, H225:H228), C344, C346, C352, ix C98, cg.f C112, Ix.f C113,
  Δpi C169, H47.

## Fórmulas mortas (não influenciam nenhuma saída — o motor não precisa replicar)
- **Bloco "CARGAS PONTUAIS" AK85:BB93** — desligado e quebrado (usa `x.v2` = #REF! e `#REF!` direto em
  AS93, AX93, BA93, BB93). **Responde T14: a VP-T não tem cargas pontuais.**
- Coordenadas do desenho da seção S64:Z78; dados dos gráficos R249:T259 (os 4 gráficos são só ilustração).
- C17 fcts, C28/C29 fcti.j/fcts.j, C99/C114 (Ix em m⁴), C129 ψ0, C176, C181, C199, C214/H214 (textos),
  C215/H215, C272, C285, **C291 (ACC − As,eq: rótulo sugere descontar a barra; não é usado — acc.2 = C290)**,
  C302:C304 (deformações, exibição), M278/M279 (MRU alternativo antigo), E332, C350, D156, H46, M67/M68,
  reações Q133/Q135/Q139/Q141/Q145/Q147.
- Nomes definidos com #REF!: `b.l`, `bw.eq`, `fat.f` (não usados), `x.v2` (só no bloco morto).
  Nomes não usados: `b.l`, `bw.eq`, `fat.f`, `fcts`, `hinf` (aponta para C85, que é h.e).

## Diff com a VP-L (o que dá para reaproveitar do vpl_engine.py — sem alterá-lo)
| Bloco | VP-T × VP-L |
|---|---|
| Materiais | **igual** (mesmas fórmulas; mesma suspeita do 2º ramo de Eci.cp testando fck — C21 aqui, C18 na L) |
| Tabelas cordoalhas, barras, ψ, custo | **iguais** |
| Tabela de lajes | **diferente**: LP26,5 PP 370 (L: 340); coluna de **apoio** nova |
| Geometria | **diferente** (T com mísula, mesa, degrau, pescoço; seção composta com moldado no local) |
| Lajes | **diferente**: duas lajes independentes (L: uma) |
| Cargas pontuais | **não existem** na T (L: 2 cargas) |
| Esforços | **diferente**: diagramas em 101 pontos com engaste opcional nas pontas; Vsd = máx(R2) + R1 (L: isostático, Vsd = maior reação) |
| Posição das cordoalhas | **igual** (`cob+1+Ø/20`, +4, +8) |
| Perdas de protensão | **diferente**: imediatas calculadas (acomodação + encurtamento elástico) e finais 21 % (L: estimadas 20 %/10 %) |
| Taxas (0,782 / 0,785, h/10) | **iguais** na forma; estribos com parcela da mesa (3,35 cm²/m × c.est.aba) |
| Montagem | **diferente**: limite σinf = entrada C205 (0) (L: −fctf·10·fck.mt/fck) |
| ELS em serviço | **parecido**: mesmas combinações por CAA; três tensões de topo (capa, pré, pré total) |
| ELU flexão | **mesmo método** (domínios 2/3, pré-alongamento), bloco de compressão por zonas diferente; x/d ≤ 0,45 novo |
| Cisalhamento | **diferente** (VRd2/Vc0 somam a parcela do moldado no local) |

Conclusão: o motor VP-T será um arquivo novo (`engine/vpt_engine.py`). Só tabelas e funções de material
idênticas podem ser **copiadas** (não importadas de vpl_engine, para a VP-L ficar intocável — CLAUDE.md).

## Fórmulas que parecem inconsistentes (o motor vai reproduzir como está — ver docs/05)
| Célula | Observação |
|---|---|
| C21 | 2º ramo do IF testa `fck` em vez de `fck.cp` (mesma da VP-L C18; sem efeito com fck.cp ≤ 50). |
| N66:Q72 | LP26,5 com PP 370 (VP-L: 340). Qual está certo? |
| C35/C36/D67/L67 | VLOOKUP aproximado: LP fora da lista daria a linha anterior em vez de erro (o motor aceitará só a lista). |
| C122 | moldado no local soma `bf·(capa+hs)`; a capa sobre bf também está na capa das lajes? (capa conta só sobre o vão/2 das lajes — conferir sobreposição). |
| C123 | revestimento usa `0,5·(vão_laje + bf/100)` — metade de bf para cada laje (ok?). |
| N121/N122 | momento de engaste só com `(g3+q)` majorado por 1,4 (g1, g2 são de montagem, isostáticos — coerente com pré-moldado, conferir). |
| C205 | limite σinf de montagem = 0 (VP-L usa −fctf·10·fck.mt/fck). |
| C271 × C290 | ACC dom. 3 com γc 1,4; dom. 2 com γc 1,3. |
| C291 | "ACC − As,eq" calculado mas não usado (acc.2 = C290, sem descontar). |
| C323 | Vc0 usa a **área** `ac − bw·yp` (não bw·d) para o pré-moldado. |
| C337 | estribo da mesa com área fixa 3,35 cm²/m. |

## Motor e validação (etapa T2, 2026-11-27)
- Motor: `engine/vpt_engine.py` — `EntradaVPT` (padrões = o exemplo da planilha), `calcular()` → dicionário
  `{célula: valor}` com ~260 células, `checks` e apelidos (`Msd`, `MRU`, `MRU_Msd`, `Vsd`, `VRd2`, `TX_passiva`,
  `TX_prot`, `custo`, `sigma_inf_elsd` = C228, `lim_faixa` = H223). Não importa nada de `vpl_engine.py`.
- Exemplo da planilha: **253/253 células** iguais aos valores salvos no arquivo (erro máx. 4e-16, textos idênticos).
- `tests/validar_excel_vpt.py`: 40 casos aleatórios (semente 11; bw 25–50, h.1 25–65, h.3 10/15/20, lajes iguais e
  diferentes (h.4 > 0), capa 5/7/10, b.capa 40–100, CAA I–IV, uso, engaste 0/0,5/1 em cada ponta, parede, 0–3
  camadas de cordoalha incl. Ø9,5/15,2, barras até Ø32) recalculados no **Excel 16** → **10 040 valores, 0
  diferenças, erro máx. 7e-14**. Goldens: `tests/golden/vpt_casos.json` (Excel) e `vpt_motor_completo.json` (motor,
  base do porte C#).
- **Aritmética do Excel reproduzida (não é fórmula):** o Excel devolve 0 exato em `a − b` quando a e b distam
  **até 7 ULPs** (medido no Excel 16 em 1459 pares, 0 exceções). O motor aplica isso no teste de sinal do diagrama
  (m2 no apoio), que decide DT118/H47. Em 1 dos 40 casos o próprio Excel calcula x² com 1 ULP de diferença e
  conta um ponto a mais; por isso **DT118/H47 (informativos, não usados por nenhuma saída) são comparados com
  tolerância de 1 ponto do diagrama**. Todas as demais células: tolerância relativa 1e-9.
- `#NUM!` (raiz negativa na mísula, C273/C292) vira `ValueError` no motor (no Python daria número complexo).
- Testes: `tests/test_vpt.py` (golden Excel, regressão do motor, exemplo da planilha, regra de subtração,
  independência da VP-L, LP26,5 = 370).

## Extensão do plugin: cargas pontuais (M2, 2026-12-03 — NÃO está na planilha)
A planilha tem o bloco "CARGAS PONTUAIS" quebrado (#REF!) e ele não chega ao Msd/Vsd. Por decisão do usuário o motor
calcula até 2 cargas pontuais (x em m; G1, G2, Q em tf) com a convenção da VP-L: ELU **1,3·G1 + 1,4·(G2 + Q)**; serviço
**G1 + G2 + ψ·Q** (CQP ψ2, CF ψ1, CR 1); momento de **viga biapoiada** P·(L−a)·x/L | P·a·(L−x)/L somado ao M+ de cada um dos
101 pontos dos diagramas (Msd e momentos de serviço); reações P·(L−a)/L e P·a/L somadas a R.E2/R.D2 no Vsd; **não entram
na montagem**. Com engaste > 0 o efeito das pontuais continua biapoiado (aviso na janela). Sem pontuais o código não é
executado (goldens idênticos). Conferência: `tests/test_pontuais_ti.py` (carga central ΔM = P·L/4, ΔV = P/2) e golden
`tests/golden/pontuais_ti.json` (paridade C#).
