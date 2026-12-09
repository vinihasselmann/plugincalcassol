# 02 — Planilha VP-I (aba `Viga Protendida I`) — mapeamento

Fonte: `referencias/VIGA 01 - VPI 50X90.xlsx` (caso real **VIGA 01**, seção I3-90x50; cópia idêntica em `planilha_mao/`).
Motor (etapa I2): `engine/vpi_engine.py` — arquivo novo; **nada** é importado do vpl_engine/vpt_engine (VP-L e VP-T
intocáveis). Mapeamento feito na etapa I1 (2026-12-03) com `tests/mapear_planilha.py`.
Regras do otimizador: docs/03 §VP-I (RI1–RI10). Plano: docs/09.

## Números da aba
- 345 linhas × 129 colunas; **2541 fórmulas**, 820 constantes; 122 nomes definidos (7 `#REF!`); 3 gráficos; 5 validações.
- Saídas consideradas: verificações J163, J164, E200, E201, E218:E221, J218:J221, B295, B304, B315 + C339, C341, C188,
  C155, C302, C334.
- **1873 fórmulas vivas** · **668 mortas** (desenho da seção S60:Z74, gráficos, H51/H52, cargas pontuais, C18, C30, C31…).
- Reproduzir: `python tests/mapear_planilha.py "referencias/VIGA 01 - VPI 50X90.xlsx" saida.json --saidas C339,C341,C188,C155,C302,E200,E201,E218,E219,E220,E221,J218,J219,J220,J221,J163,J164,B295,B304,B315,C334`.

## A peça
Pré-moldado I em 5 trechos; lajes LP **dos dois lados apoiadas em cima da mesa superior**; moldado no local entre as
pontas das lajes (largura `bf`) com a altura da **maior** laje; capa por cima → seção composta.

| Trecho | Largura | Altura | Área | cg (E) | I próprio (G) |
|---|---|---|---|---|---|
| mesa inferior `a.1` | bw (C42) | h.1 (C44) | C83 = bw·h.1 | E83 = h.1/2 | G83 = bw·h.1³/12 + a.1·(cg−E83)² |
| mísula inf. `a.2` | bw → ba | h.2 (C45) | C84 = (ba+bw)·h.2/2 | E84 = h.1 + h.2·(2ba+bw)/(3(ba+bw)) | G84 trapézio |
| alma `a.3` | ba (C43) | h.3 (C46) | C85 = ba·h.3 | E85 = h.1+h.2+h.3/2 | G85 |
| mísula sup. `a.4` | ba → bs | h.4 (C47) | C86 = (bs+ba)·h.4/2 | E86 = h.v − h.5 − h.4·(2ba+bs)/(3(ba+bs)) | G86 |
| mesa superior `a.5` | bs (C41) | h.5 (C48) | C87 = bs·h.5 | E87 = h.v − h.5/2 | G87 |
| **pré-moldado** | | **h.v** = Σh (C49) | ac C88 | cg C90 (com aço homogeneizado `fat.i−1`) | ix C91 = SUM(G83:H88) (G88 = aço) |
| moldado `a.sup` | bf = bs − be − bd (C37) → bf.eq = bf·fat.cp (C97) | hs = **maior** laje (C79) | C100 | E100 = h − capa − hs/2 | G100 |
| capa `a.capa` | b.capa (C52) → b.capa.eq = b.capa·fat.cp (C96) | capa (C51) | C99 | E99 = h − capa/2 | G99 |
| **composta** | | **h** = h.v + hs + capa (C50) | ac.f C101 = ac + a.capa + a.sup | cg.f C103 | ix.f C104 = ix + ac(cg.f−cg)² + G99 + G100 |

- Módulos: ws C93 = ix/(h.v−cg), wi C94 = ix/cg; ws.f C106 = ix.f/(h−cg.f), ws.f1 C107 = ix.f/(h.v−cg.f), wi.f C108 = ix.f/cg.f.
- `be`/`bd` C38/C39 = apoio da laje (coluna Q da tabela). **Não há degrau** (a T tinha h.4 = |lp.1−lp.2|): com lajes
  diferentes, o moldado tem a altura da maior.
- H51/H52 (largura colaborante máxima, `ROUNDDOWN(DT109,0)`) são **mortas** (informativas). `b.capa` = 40 fixo (RI9).

## Entradas
| Célula | Nome | Rótulo | Unid. | Caso real | Campo `EntradaVPI` (proposto) |
|---|---|---|---|---|---|
| C5 | caa | CAA (lista I–IV) | — | II | `caa` |
| C6 | vao | Vão | m | 9,5 | `vao` |
| C7 / C8 / C9 | fck / fckj / fck.cp | concretos | MPa | 50 / 35 / 40 | `fck`, `fckj`, `fck_cp` |
| C10 | cob | cobrimento | cm | 2,5 | `cob` |
| C13 | es | Es | MPa | 210000 | `es` |
| C19 | — | α.sec (I26:I28: T 1,2 · I 1,3 · R 1,5) | — | 1,3 | `alfa_sec` |
| C41:C48 | bs, bw, ba, h.1…h.5 | geometria | cm | 50, 50, 20, 10/8/54/8/10 | `bs, bw, ba, h1…h5` (do `catalogo_vpi.json`) |
| C51 | capa | capa | cm | 10 | `capa` |
| C52 | b.capa | largura da capa | cm | 170 | `b_capa` (RI9: 40) |
| C56 / C57 / C58 | — | SC-G1 / SC-G2 / SC-Q (vazias = 0) | tf/m | — | `sc_g1`, `sc_g2`, `sc_q` |
| C63 / C64 | — | modelo LP esq./dir. (lista N62:N68) | — | LP20 / LP20 | `laje_e`, `laje_d` |
| F63 / F64 | — | REV esq./dir. | kgf/m² | 200 / 200 | `rev_e`, `rev_d` |
| G63 / G64 | — | ACD esq./dir. | kgf/m² | 800 / 800 | `acd_e`, `acd_d` |
| H63 / H64 | — | vão da laje esq./dir. | m | 7,8 / 7,8 | `vao_laje_e`, `vao_laje_d` |
| C67 / C68 | eng.e / eng.d | engaste | — | 0 / 0 | `eng_e`, `eng_d` |
| C76 | — | H.par (parede) | m | 0 | `h_par` |
| C115 | qm | acidental de montagem | tf/m | 0 | `qm` |
| B121 | — | uso (lista O92:O94 → ψ1 E122, ψ2 G122) | — | "há predominância…" (comercial) | `uso` |
| D147:E149 | — | cordoalhas inf. n / Ø por camada | — | 8 Ø12,7 / 3 Ø12,7 / 0 | `cord[3]` |
| D152 / E152 | — | cabo superior n / Ø | — | 2 / 9,5 | `cord_sup` |
| C154 | _fpi | Fat.Pi | — | 0,95 | `fat_pi` |
| O152 | _fps | fator do cabo superior | — | 0,55 | `fat_ps` |
| N156 / N157 | — | pista / acomodação | m / mm | 100 / 6 | `pista`, `acomodacao` |
| C173 | — | %pf perdas finais | — | 0,21 | `pf` |
| C181:E183 | ys, ys… | barras inf. ys / n / Ø | cm / — / mm | 4/8/15; 2Ø25 | `barras[3]` (RI6: ys 5/12/18) |
| D186 / E186 | — | barra superior n / Ø | — | 2 / 10 | `barra_sup` |
| H197 | — | fck.mt (montagem) | MPa | 35 | `fck_mt` |
| C198 | — | σinf lim. montagem | kgf/cm² | 0 | `sinf_lim_mt` |
| C216 | — | σinf lim. ELS-D | kgf/cm² | 0 | `sinf_lim_elsd` |
| C329 | — | n.ram (ramos do estribo) | — | 2 | `n_ram` |

### Tabelas internas (iguais às da VP-T)
- N62:Q68 lajes (PP kgf/m², espessura, apoio): LP15 250/15/8 · LP20 290/20/10 · **LP26,5 370/27/14** · LP32 420/32/16 ·
  LP40 490/40/20 · LP50 650/50/25. VLOOKUP aproximado sobre texto ordenado (equivale ao exato para as chaves da lista).
- M147:N149 cordoalhas: 9,5 → 0,555 · 12,7 → 0,99 · 15,2 → 1,4 cm². O242:P248 barras 0/10/12,5/16/20/25/32 (π·Ø²/4).
- ψ (E122/G122): não-predominância 0,4/0,3 · predominância 0,6/0,4 · bibliotecas/garagens 0,7/0,6; outro texto → "erro".
- **Sem tabela de custo** (a T tinha M347:O375).

## Cadeia de cálculo
**Materiais (C11–C35)** — Eci C11 (5600√fck até 50; 21500·(fck/10+1,25)^⅓ até 90); Ecs C12; fat.i C14 = es/eci;
fcd C15 = fck/1,4; **fctm C16 com o ramo > 50 MPa** (`2,12·ln(1+0,11fck)` — a T só tinha 0,3fck^⅔); fcti C17 = 0,7fctm;
fctf C20 = fcti·α (C19); fcd.cp C22; Eci.cp C23 (**testa fck.cp** no 2º ramo — a T testava fck); Ecs.cp C24;
fat.cp C25 = ecs.cp/ecs; Eci.j C28; fctm.j C29 = 0,3·fckj^⅔ (sem ramo > 50); acs.j C32 = es/C28;
fptd C33 = 1900/1,15; fpyd C34 = 1710/1,15; **fyd C35 = 500/1,15**.

**Lajes (D63:L64, C37:C39, C79)** — PP D63/D64, capa da laje `E63 = E64 = (capa+1)·25`, espessura L63/L64 (lp.1, lp.2),
apoio be/bd; bf C37 = bs − be − bd; **hs C79 = LARGE(L63:L64,1)** (maior laje).

**Cargas (tf/m, C110:C116, C77)**
- pp viga C110 = 2,5·ac/100²; Mpp C111 = (C110·vão²/8)·10⁵ kgf·cm; E111 = (C110·vão²/8)·100 tf·cm.
- g.1 C112 = (D63·H63 + D64·H64)/2000 + C110 + **SC-G1 (C56)**.
- g.2 C113 = (E63·H63 + E64·H64)/2000 + (hs+capa)·bf·2,5/10000.
- g.3 C114 = (F63·(H63+bf/100) + F64·(H64+bf/100))/2000 + C77 + **SC-G2 (C57)**; parede C77 = 1200·0,2·H.par/1000.
- q C116 = (G63·(H63+bf/100) + G64·(H64+bf/100))/2000 + **SC-Q (C58)**; qm C115 (entrada).
- ⚠ g.3 e q têm a **mesma álgebra** da T, mas outra ordem de operações → replicar a forma da I (paridade bit a bit).

**ELU — momentos e cortante (linhas 109–116, diagrama V111:DR115)** — igual à T: Ms.mt N109 = (g.1+g.2+qm)·vão²/8
(N110 em kgf·cm); engastes N112/N113 (1,4·(g.3+q), /8 ou /12); R.E2/R.D2 Q112/Q113; R.E1/R.D1 Q114/Q115 =
vão·(1,3g.1+1,4g.2)/2; diagrama de 101 pontos (x = 0…vão, passo vão/100 acumulado): m1 = Q114·x − (1,3g.1+1,4g.2)·x²/2,
m2 = −m.e + Q112·x − 0,7(g.3+q)·x², M+ = m1 (se m2 < 0) senão m1+m2; **Msd = N114 = máx M+**; **Vsd Q116 = máx(Q112,Q113) + Q114**.

**ELS (linhas 124–140, diagramas V124:DR140)** — igual à T: CQP D126 = g.3 + q·ψ2; CF D132 = g.3 + q·ψ1; CR D138 = g.3+q;
g.1+g.2 em D125/D131/D137; engastes N125/N126… (sem 1,4); momentos máximos N127, N133, N139 (D128, D134, D140 em kgf·cm).

**Protensão (C147:C176, N158:N162)**
- Cordoalhas: C147 = cob+1+Ø/20, C148 = +4, C149 = +8; F = área·n; G = F·15,2·Fat.Pi; asp F150; yp C150; cabo sup.
  C152 = −(cob+1+Ø/20), F152, G152 = F152·15,2·_fps. **TX.p C155 = (asp+F152)·0,782·10⁴/ac** (= C341).
- Perdas imediatas: N158 = acomodação/1000/pista; N159 = −15,2·Fat.Pi·N158;
  **N160 = −acs.j·((G150+G152)/ac + G150·(cg−yp)²/ix − E111·(cg−yp)/ix)** — ⚠ **sem** o termo do cabo superior
  (a T tem `(E120 + G158·C167)`); N161 = N159+N160; **%pi C163 = N162 = N161/−(15,2·Fat.Pi)**.
- Ato: Fpi C158 = (1−%pi)·G150; ep.inf C159 = cg − yp; Fps C160 = (1−%pi)·G152; ep.sup C161 = h.v − cg + C152;
  Mp.ato C164 = (C158·C159 − C160·C161)/100 (C166 em kgf·cm); limites H160 = −12·fctm.j, H161 = 7·fckj;
  σsup H163 = (C158+C160)·1000/ac − mpi/ws + C111/ws; σinf H164 = … + mpi/wi − C111/wi.
- Montagem (sem peso próprio): C167/C168 = (C158+C160)·1000/ac ∓ mpi/ws|wi.
- Final: **perdas diferidas C169 = %pf − %pi**; **C170 = C158·(1−C169)·1000**, C171 = C160·(1−C169)·1000 — ⚠ a T usa
  `G·(1−%pf)` a partir da força inicial; mpf C172 = C170·C159 − C171·C161; σ finais C175/C176.

**Barras (C181:F186)** — F181:F183 = área·n; as.i F184; ys C184 (média ponderada; 0 se as.i = 0); barra sup.
C186 = −(cob+0,8+Ø/20), F186. **TX.s C188 = (as.i + as.s + h.v/10)·0,785·10⁴/ac** — ⚠ a T usa `h/10` (altura total).

**Montagem ELS (C192:E201)** — Ms.mt C193 = N110; C194 = C193/ws; C195 = −C193/wi; σsup C200 = C167+C194 ≤ C197 = 7·fck.mt;
σinf C201 = C168+C195 ≥ C198 (0).

**ELS em serviço (C207:J221)** — Ms-D C209 / Ms-F H209 pela CAA (I/II: CQP e CF; III/IV: CF e CR; outra → "Erro CAA");
Δms C210/H210 = M − C193; σ da composta: sup capa C211 = Δ/ws.f; sup pré C212 = Δ/ws.f1; inf C213 = −Δ/wi.f (idem H).
Limites: C215 = H215 = 5·fck; **C216 = 0 (entrada)**; H216 = −fctf·10.
σ totais: C218 = C211; C219 = C212; C220 = C175 + C194 + C212; **C221 = C176 + C195 + C213** (σinf ELS-D, faixa RI2);
H218…H221 análogos com H.

**ELU flexão (C241:C302, G259:H276)** — ⚠ formulação **diferente** da T (que homogeneizava larguras e usava 8,5·fck/1,4 e /1,3):
- resultantes do concreto por trecho (kgf): rcc.cp H260 = capa·b.capa·fcd.cp·8,5 (com **b.capa real**); rcc.sup H262 =
  bf·hs·fcd.cp·8,5; rcc.5 H264 = a.5·fcd·8,5; rcc.4 H266 = a.4·fcd·8,5; inclinação da mísula H270 = (bs−ba)/h.4.
- **Domínio 3:** Rt.Ap3 C261 = asp·fpyd·10; Rt.As C262 = as.i·**fyd·10**; Rt.3 C263; ys.eq C264; y3 C267 por trechos
  (capa → moldado → mesa sup. → mísula (raiz) → alma); x3 C268 = y3/0,8; Def. Ap3 C270 = 3,5·(h − x3 − ys.eq)/x3;
  MR1…MR4 H273:H276 = rcc·(cg_trecho − ys.3); MRU3 C272 (C273 em tf·m).
- **Domínio 2:** Ɛpdi C278 = 0,9·G150·(1 − **%pf C173**)/(asp·2) — ⚠ a T usa as perdas imediatas; spd2 C280 = fpyd +
  (fptd−fpyd)·C278/25; Rt.Ap2 C281; Rt.As C282 = as.i·**4347** (domínio 3 usa fyd·10 = 4347,83); y2 C287; x2 C288;
  Def. C290 = 10·x2/(h − ys.eq − x2); MRU2 C292 (mr.* calculados com ys.3, como na T).
- x/d H286 = H284/H285 (x do domínio vigente / (h − ys.3)); limite 0,45 (H287, só texto).
- MRU C301 = MRU3 se C270 ≤ 10, senão MRU2 se C290 ≤ 3,5, senão MRU3; **MRU/Msd C302**; B295 texto do domínio; B304.

**Cisalhamento (C309:C334)** — ⚠ diferente da T (que usava bw, fck/1,3 e bf.eq):
Vsd C309 = Q116; αv2 C311 = 1 − fck/250; **VRd2 C313 = 0,27·αv2·((10·fcd)·ba·(h.v−yp) + (10·fcd.cp)·ba·(hs+capa))/1000**;
**Vc0 C317 = 0,6·((fcti·10/1,3)·ba·(h.v−yp) + (fcti·10/1,4)·(hs+capa)·ba)/1000**; Vsw C320; Asw.calc C322 =
Vsw·100/(0,9·(h−yp)·5/1,15) se Vsw > 0; ρsw C323 = 0,2·fctm/500; Asw.min C324 = ρsw·**ba**·100; Asw C327 = máx;
c.est C330 = 2(h+ba)/100; **c.est.abas C331 = 2,3·(bw+bs+h.1+h.5)/100**; peso C332 = ((Asw/n.ram)·c.est + 3,35·c.est.abas)·0,782;
Tx.asw C334 = peso/(ac/100²).

## Verificações
| Célula | Condição | Nome no motor | Otimizador |
|---|---|---|---|
| J163 | σsup ato H163 ≥ H160 | `ato_sup` | exigida |
| J164 | σinf ato H164 ≤ H161 | `ato_inf` | exigida |
| E200 | σsup montagem C200 ≤ C197 | `montagem_sup` | exigida |
| E201 | σinf montagem C201 ≥ C198 (0) | `montagem_inf` | exigida |
| E218 / E219 / E220 | σsup ELS-D (capa, pré, pré total) ≤ 5fck | `elsd_sup_*` | exigidas |
| **E221** | σinf ELS-D C221 ≥ C216 (0) | `elsd_inf` | **substituída pela faixa RI2** (−10 ≤ C221 ≤ +10; era ±5 até 2026-12-09) |
| J218 / J219 / J220 | idem ELS-F ≤ 5fck | `elsf_sup_*` | exigidas |
| **J221** | σinf ELS-F H221 ≥ H216 (−fctf·10) | `elsf_inf` | **não exigida** (como E228/J228 da T — usuário 2026-12-03) |
| B295 | texto começa com "Para a armadura imposta a seção" (domínio II/III) | `dominio` | exigida |
| B304 | MRU > Msd | `elu_flexao` | exigida (+ MRU/Msd ≥ 1,10) |
| B315 | VRd2 > Vsd | `elu_biela` | exigida |

## Saídas
- **Taxa passiva C339 = TX.s C188 + Tx.asw C334** (inclui estribo — igual à T: C344 = C195 + C339).
- **Taxa protendida C341 = C155.** Área AC C343 = ac/100² (m²). Vão C345. Sem custo.

## Fórmulas mortas
Desenho da seção (S60:Z74), gráficos, H51/H52 (b.capa máximo), cargas pontuais AP83:BB85 (usam `x.v1`/`x.v2` = #REF!),
C18 fcts, C30/C31, C80/C81 (h.e/h.d), C122 (y0), C265/C285 (ACC), H277 (mr.5). Nomes não usados: ac.4, ac.5, ac.cp,
ac.sup, acc.2, acc.3, b.l, b.s, b.s1, bw.eq, fat.f, fcts, hinf, hsup, mr.5.

## Diff com a VP-T (o que muda no motor)
| Bloco | VP-I × VP-T |
|---|---|
| Tabelas (lajes, cordoalhas, barras, ψ) | **iguais** (copiar — não importar) |
| Materiais | **diferente**: fctm com ramo > 50; Eci.cp testa fck.cp; fcd/fyd nomeados |
| Geometria | **diferente**: 5 trechos (bw/ba/bs, h.1…h.5); sem degrau h.4/hc; hs = maior laje; bf = bs − be − bd |
| Seção composta | igual à T com hc = 0 (sem subtração de a0) |
| Cargas | g.1/g.2 iguais (+SC-G1); g.3/q mesma álgebra, **outra ordem de operações** (+SC-G2/SC-Q) |
| Diagramas ELU/ELS, Msd, Vsd | **iguais** (mesmas fórmulas e discretização; regra de subtração do Excel no m2) |
| Perdas imediatas | **diferente**: encurtamento elástico sem o termo do cabo superior |
| Perdas finais | **diferente**: (1−%pi)·(1−(%pf−%pi)) × (1−%pf) |
| Montagem / ELS | iguais em estrutura (células diferentes) |
| TX.s | **diferente**: h.v/10 (a T usa h/10) |
| ELU flexão | **diferente**: resultantes com fcd/fcd.cp e larguras reais; domínio 2 com %pf; fyd·10 × 4347 |
| Cisalhamento | **diferente**: largura ba, fcd = fck/1,4, estribo das mesas |
| Custo | não existe na I |

## Fórmulas que parecem inconsistentes (o motor vai reproduzir como está — docs/05 §VP-I)
- **SI1** N160 (encurtamento elástico) ignora o momento do cabo superior (a T inclui `G158·C167`).
- **SI2** Perdas finais C170/C171: (1−%pi)·(1−(%pf−%pi)) em vez de (1−%pf).
- **SI3** Ɛpdi C278 usa %pf (a T usa %pi).
- **SI4** TX.s C188 usa h.v/10 (armadura de pele pela altura do pré-moldado; a T usa h).
- **SI5** Rt.As: C262 = as.i·fyd·10 (4347,83) × C282 = as.i·4347.
- **SI6** Densidade do aço: 0,782 em C155/C332 × 0,785 em C188 (igual à T).
- **SI7** VRd2/Vc0 usam a largura da alma `ba` também no trecho moldado no local (conservador).
- **SI8** Lajes com espessuras diferentes: moldado com a altura da **maior** laje em toda a largura bf (sem degrau).

## Motor e validação (etapa I2, 2026-12-03)
- `engine/vpi_engine.py` (`EntradaVPI` com os valores da VIGA 01 como padrão; `calcular()` → {célula: valor} + `checks`
  + apelidos `Msd`, `MRU`, `MRU_Msd`, `Vsd`, `VRd2`, `TX_passiva`, `TX_prot`, `sigma_inf_elsd`). Independente da L e da T
  (tabelas, `_diagrama` com cache e a regra de subtração do Excel `_sub_excel` copiados da VP-T).
- **VIGA 01 (caso real) × valores gravados pelo Excel:** 242 células, 0 diferenças, erro máx. 4e-16.
- **40 casos aleatórios recalculados no Excel 16** (`tests/validar_excel_vpi.py`, semente 13; formas 1/3/4/6 + 15 % fora
  do catálogo, fck até 60, CAA I–IV, lajes diferentes, engastes, SC-G1/G2/Q, parede, qm): **9680 valores, 0 diferenças,
  erro máx. 6,4e-16**. Cobertura: y3/y2 em todos os trechos (capa, moldado, mesa, mísula, alma), domínios II/III e
  ruptura frágil. Não exercitados: Vsw ≤ 0 e Asw = Asw.min (comparações simples).
- Goldens: `tests/golden/vpi_casos.json` (Excel) e `tests/golden/vpi_motor_completo.json` (motor — base do porte C#).
  Testes: `tests/test_vpi.py` (85). Regerar: `python tests/validar_excel_vpi.py "referencias/VIGA 01 - VPI 50X90.xlsx"
  %TEMP%pi 40 --recalculador excel --gravar-golden`.

## Extensão do plugin: cargas pontuais (M2, 2026-12-03 — NÃO está na planilha)
A planilha tem o bloco "CARGAS PONTUAIS" quebrado (#REF!) e ele não chega ao Msd/Vsd. Por decisão do usuário o motor
calcula até 2 cargas pontuais (x em m; G1, G2, Q em tf) com a convenção da VP-L: ELU **1,3·G1 + 1,4·(G2 + Q)**; serviço
**G1 + G2 + ψ·Q** (CQP ψ2, CF ψ1, CR 1); momento de **viga biapoiada** P·(L−a)·x/L | P·a·(L−x)/L somado ao M+ de cada um dos
101 pontos dos diagramas (Msd e momentos de serviço); reações P·(L−a)/L e P·a/L somadas a R.E2/R.D2 no Vsd; **não entram
na montagem**. Com engaste > 0 o efeito das pontuais continua biapoiado (aviso na janela). Sem pontuais o código não é
executado (goldens idênticos). Conferência: `tests/test_pontuais_ti.py` (carga central ΔM = P·L/4, ΔV = P/2) e golden
`tests/golden/pontuais_ti.json` (paridade C#).
