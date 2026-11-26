# 07 — App existente (CassolPreCalc)

Análise de `CassolPreCalc/`, a versão anterior da ideia: um app em que se faz upload de tabelas
exportadas do Revit e ele dimensiona as peças. **Nada dentro de `CassolPreCalc/` foi alterado.**
Data: 2026-11-26.

> Como foi lido: a pasta só tem o **executável** (PyInstaller). O código do motor (`engine/*`,
> `ui/*`, `data/*`) não está como `.py`; está compilado (bytecode Python 3.14) dentro do
> `CassolPreCalc.exe`. Ele foi extraído **em memória/pasta temporária** e lido por desmontagem
> (`dis`) e execução direta. Só `app.py` e `pages/*.py` existem como fonte.
> Script reprodutível: `tests/comparar_app_existente.py` (ver §4).

---

## 1. Visão geral

| Item | Valor |
|---|---|
| Tipo | App desktop: **Streamlit 1.57** servido localmente e exibido numa janela **pywebview 6.2** (launcher PyInstaller) |
| Linguagem | Python **3.14**, pandas 3.0, numpy 2.4, openpyxl, tqdm |
| Como roda | duplo clique em `CassolPreCalc/CassolPreCalc.exe` (não precisa de Python instalado). Do código-fonte, segundo a própria página: `pip install -r requirements.txt` → `streamlit run app.py` |
| Fonte | **não está na pasta** — só `app.py`, `pages/*.py`, `.streamlit/config.toml`, logo e `data/laje_alv_base.xlsx` |

Estrutura (fonte + módulos extraídos do exe):
```
CassolPreCalc/
  CassolPreCalc.exe          launcher (Streamlit + pywebview), PYZ com engine/ ui/ data/
  _internal/
    app.py                   página inicial: "quadro estrutural importado" (upload vigas + pisos)
    pages/vpl.py             estudo paramétrico VP-L (produto cartesiano de parâmetros)
    pages/vpt.py             estudo paramétrico VP-T
    pages/vpt-modulacao.py   modulação VP-T (cache sqlite, multiprocesso)
    pages/lajes-alv.py       lajes alveolares
    data/laje_alv_base.xlsx  base da planilha de lajes (Plan1..3)
    [no exe] engine/  materials, section, loads, prestress, els, elu, runner (VP-L),
                      structural_frame (importação Revit + otimizadores), vpt, vpt_model,
                      vpt_modulation, vr (viga retangular), lajes_alv, lajes_alv_model
    [no exe] ui/      export (XLSX), memorial_pdf (PDF próprio, com gráficos), results_table,
                      sidebar, theme
    [no exe] data/    lp_table (LP15..LP50: pp e espessura)
```

O que já funciona:
- **Importação de duas tabelas do Revit** (vigas + pisos) em `.xlsx/.xls/.xlsm/.csv/.txt`
  (txt/csv com `;`, detecta UTF‑16/UTF‑8, acha a linha de cabeçalho abaixo do título da tabela do
  Revit, normaliza acentos/maiúsculas e aceita vários apelidos de coluna).
- **Validação** da tabela de pisos (colunas obrigatórias, vazios, marca duplicada, modelo de laje
  inválido, `LAJE_Psi` ∈ {0,1,2}, sobrecarga ≥ 200) e mensagens de erro por linha.
- **Dimensionamento automático por elemento**: VP-L, VP-T, VR e lajes alveolares, com
  sugestão de seção ("aumentar/reduzir seção para L75/50x40").
- Tela de resultados: contadores PASSA / NÃO PASSA / ERRO, filtros (status, tipo, laje),
  tabela com colunas ordenadas, **exportação XLSX** (abas Resumo/Parâmetros/Resultados) e
  **memorial PDF** (uma página por elemento: geometria/cargas, verificações, armaduras, gráficos de
  momento, cortante e tensões).
- Estudos paramétricos (VP-L, VP-T, lajes) com contagem de combinações e barra de progresso.

O que não faz: não grava nada de volta no Revit (sem reimportação de `TAXA-CA/TAXA-CP`), não agrupa
por Marca de Tipo (calcula cada linha), não considera cargas pontuais nem parede na VP-L.

---

## 2. Formato da tabela exportada do Revit

São **duas tabelas**. Exemplos embutidos no app (`sample_beam_table`, `sample_floor_table`):

**Vigas** (VPL, VPT e VR juntas, sem linhas de laje):

| ID_ELEMENTO | NOME_TIPO | PECA-Altura Pre | PECA-Largura Pre | VAO_VIGA_CM | TAXA-CA | TAXA-CP | LAJE_Marca_E | LAJE_Marca_D |
|---|---|---|---|---|---|---|---|---|
| V01 | L | 65 | 40 | 652.46 | 0 kg/m3 | 0 kg/m3 | LA01 | |
| V03 | T | 50 | 25 | 792.46 | 0 kg/m3 | 0 kg/m3 | LA01 | LA02 |

**Pisos estruturais** (lajes alveolares):

| Marca de tipo | Modelo | LAJE-Sobrecarga | LAJE-Vão | LAJE_Psi |
|---|---|---|---|---|
| LA01 | LP20 | 800 | 600 | 0 |
| LA02 | LP20 | 500 | 900 | 0 |

Unidades e tratamento:

| Coluna | Unidade | Tratamento no app |
|---|---|---|
| `PECA-Altura Pre`, `PECA-Largura Pre` | cm | h e bw da peça; `hsup = esp. laje + capa`, `hinf = h − hsup`, `bf = 20` |
| `VAO_VIGA_CM` | cm | → m (heurística: valor > 100 é dividido por 100) |
| `NOME_TIPO` | texto | tipologia: `L`/`VPL` → VP-L, `T`/`VPT`, `R`/`VR`, `LP…` → laje |
| `LAJE_Marca_E/_D` | texto | marca da laje apoiada → busca na tabela de pisos |
| `TAXA-CA`, `TAXA-CP` | texto "N kg/m3" | **saídas** (na VP-T são lidas como taxa-alvo) |
| `Modelo` | LP15…LP50 | tipo de laje (normaliza `LP26.5` → `LP26,5`) |
| `LAJE-Vão` | cm | → m |
| `LAJE-Sobrecarga` | kgf/m² | **total**: `rev = 200`, `acd = valor − 200` (exige ≥ 200) |
| `LAJE_Psi` | 0/1/2 | 0 residencial (ψ 0,5/0,4/0,3), 1 comercial (0,7/0,6/0,4), 2 garagem (0,8/0,7/0,6); com 2 lajes usa o maior ψ2 |

Colunas opcionais aceitas (apelidos): `capa`, `fck`, `fckj`, `fck_capa`, `rev`, `hinf_viga`,
`acd_esq/dir`, `rev_esq/dir`, `carga_fechamento/permanente/variavel_kgf_m`, `h_parede`… (as três
últimas e parede só são usadas na VR).

### Cobertura das entradas do motor (`EntradaVPL`, docs/02)

| Célula | Campo | Coberto pela tabela? |
|---|---|---|
| C3 | vao | ✅ `VAO_VIGA_CM` (cm → m) — **confirmar se é vão de cálculo ou comprimento** |
| C29 | bw | ✅ `PECA-Largura Pre` |
| C32 | h | ✅ `PECA-Altura Pre` |
| C30 | bf | ➖ fixo 20 (= catálogo, P9) |
| C39 | laje | ✅ `Modelo` da laje referenciada por `LAJE_Marca_E/D` |
| H39 | vao_laje | ✅ `LAJE-Vão` (cm → m) |
| G39 | acd | ✅ derivado: `LAJE-Sobrecarga − 200` |
| F39 | rev | ⚠️ fixo 200 (embutido na sobrecarga total) |
| B81 | uso | ✅ `LAJE_Psi` da laje |
| C2 | caa | ❌ padrão II |
| C4/C5/C6 | fck/fckj/fck_cp | ⚠️ colunas opcionais; padrão 50/35/40 |
| C7 | cob | ❌ padrão 2,5 |
| C33 | capa | ⚠️ coluna opcional; padrão 5 (o app só aceita 5, 7 ou 10) |
| C31, C34 | b_capa, hs | ❌ 0 |
| C44:F45 | cargas pontuais | ❌ **não suportado** |
| C47 | h_par (parede) | ❌ não suportado na VP-L |
| C103, C109, C112, H128, C243 | fat_pi, dpi, dps, fck_mt, frete | ❌ padrões |
| D96:E101, C148:E153 | cordoalhas e barras | otimizador |

Resumo: a tabela resolve **vão, seção, laje apoiada, vão da laje, sobrecarga e uso** — exatamente
o que P10 perguntava. Faltam CAA, revestimento real, cargas pontuais/parede, e a chave de
agrupamento (Marca de Tipo) não aparece na tabela de vigas.

---

## 3. Parâmetros da família no Revit

| Uso | Parâmetro | Onde |
|---|---|---|
| entrada | `ID_ELEMENTO` | viga (valores "V01"… — instância ou tipo?) |
| entrada | `NOME_TIPO` | viga (tipologia) |
| entrada | `PECA-Altura Pre`, `PECA-Largura Pre` | viga (grafia real provavelmente com acento: `PEÇA-Altura Pré`) |
| entrada | `VAO_VIGA_CM` | viga |
| entrada | `LAJE_Marca_E`, `LAJE_Marca_D` | viga |
| entrada | `Marca de tipo`, `Modelo` | laje (parâmetros nativos do tipo) |
| entrada | `LAJE-Sobrecarga`, `LAJE-Vão`, `LAJE_Psi` | laje |
| **saída** | `TAXA-CA` (taxa passiva, C233) | viga |
| **saída** | `TAXA-CP` (taxa protendida, C235) | viga |

Rascunho gerado: **`config/mapeamento_parametros.json`** (status "RASCUNHO"; instância×tipo,
storage type e grafia exata ficam para a etapa 4).

---

## 4. Lógica de cálculo × `engine/vpl_engine.py`

O app tem **motor próprio** (VP-L em `engine/section, loads, prestress, els, elu, runner`), escrito
"pela NBR" e inspirado na planilha, mas **não é uma réplica célula a célula**.

### Diferenças de fórmula encontradas

| # | Tema | Planilha / nosso motor | App antigo |
|---|---|---|---|
| F1 | fctf (H140) | `1,5·0,7·fctm` (C13, C16) | `1,5·fctm / fck^0,1` → limite ~3% menos negativo |
| F2 | fptd / fpyd | `1900/1,15` e `1710/1,15` | `1900/1,15·0,9` e `·0,81` |
| F3 | ELU flexão | domínio por `C171 ≤ 10`; tensão do aço C179–C181 | MRU = **máx(dom. 3, dom. 2)**; dom. 3 com fptd; εpd fixo 5,2‰ |
| F4 | Carga da capa (g2) | `25·(capa+1) + rev` (E39) | `esp_laje + rev + 25·capa` — soma a **espessura da laje (cm) como kgf/m²** (parece erro) |
| F5 | Cargas pontuais e parede | C44:F47 entram no Msd/Vsd | ignoradas: `Msd = pL²/8`, `Vsd = pL/2` |
| F6 | Ix | C64 homogeneiza barras (αe − 1) | Ix bruto, sem aço |
| F7 | Ws da seção composta | `ix_f / (h − cg_f)` | `ix_f / (h + hs + capa − cg_f)` (capa no braço, fora da área) → σsup ~10% maior |
| F8 | Ato (H112/H113) | pendências H113 e C113 de docs/05 | usa as **duas** cordoalhas no σinf e braço geométrico correto da superior (ou seja, "corrige" as fórmulas suspeitas) |
| F9 | Limite de compressão no ato | `H110 = 7·fckj` (kgf/cm² com fckj em MPa → 0,7 fckj) | `70·fckj` → limite 10× maior, nunca governa (parece erro) |
| F10 | Montagem (C131/C132) | verificada | não existe |
| F11 | Sem protensão | calcula tudo com 0,0001 cordoalha | ELS inteiro dispensado (`ok = True`); só a regra da faixa σ |
| F12 | VRd2/Vc sem protensão | `yp` da cordoalha 0,0001 (C96) | `yp` = ys médio das barras → VRd2 até 17% diferente |
| F13 | Taxas (C155, C228) | — | mesmas fórmulas (0,785; 0,782; h/10) ✔ |

### Resultado numérico (40 casos de `tests/golden/vpl_casos.json`)

`py -3.14 tests/comparar_app_existente.py` — o motor antigo recebe a **mesma armadura e as mesmas
posições** da planilha (para isolar as fórmulas). 5 casos não rodam no app (h menor que
laje + capa → `hinf ≤ 0`). Dos 35, 23 têm cargas pontuais e/ou parede (F5); a última coluna usa
só os outros 12.

| Grandeza | Casos | Dif. rel. mediana | Dif. rel. máx. | Casos > 1% | Mediana sem cargas pontuais |
|---|---|---|---|---|---|
| Msd ELU (C159) | 35 | 10.6% | 35.6% | 28 | 0.9% |
| MRU (C201) | 35 | 1.0% | 1.9% | 17 | 0.3% |
| Vsd (C206) | 35 | 9.4% | 32.6% | 28 | 0.9% |
| VRd2 (C210) | 35 | 0.0% | 16.5% | 5 | 0.0% |
| σinf ELS-D (C143) | 35 | 13.2% | 90.8% | 33 | 4.8% |
| limite fissuração (H140) | 35 | 2.4% | 3.4% | 35 | 1.8% |
| σsup ELS-D (C142) | 35 | 14.1% | 720.3% | 35 | 18.9% |
| σsup ELS-F (H142) | 35 | 13.2% | 279.8% | 33 | 19.2% |
| σinf ELS-F (H143) | 35 | 12.2% | 357.1% | 33 | 5.1% |
| σsup ato (H112) | 35 | 53.5% | 2799.7% | 34 | 36.0% |
| σinf ato (H113) | 35 | 4.7% | 5916.2% | 32 | 5.4% |
| cg seção composta (C69) | 35 | 0.0% | 0.0% | 0 | 0.0% |
| taxa passiva (C233) | 35 | 0.5% | 27.6% | 17 | 0.4% |
| taxa protendida (C235) | 35 | 0.0% | 100.0%¹ | 3 | 0.0% |
| montagem C131/C132, Ix C64, custo C241 | — | sem equivalente no app | | | |

¹ os 3 casos de "100%" são artefato: taxa ≈ 0 com 0,0001 cordoalha (Excel) × 0 (app).
Os valores máximos grandes em σ são casos em que a tensão de referência é próxima de zero.

Caso 0 (o exemplo original da planilha):

| Grandeza | Excel | App antigo | Dif. |
|---|---|---|---|
| Msd | 63.874 | 63.571 | 0.5% |
| MRU | 63.982 | 63.985 | 0.0% |
| Vsd | 26.587 | 26.461 | 0.5% |
| σinf ELS-D (C143) | -58.198 | -58.576 | 0.6% |
| H140 | -42.752 | -41.301 | 3.4% |
| σsup ELS-D (C142) | 161.967 | 178.309 | 10.1% |
| σsup ato (H112) | -45.735 | -46.927 | 2.6% |
| taxa passiva / protendida | 114.219 / 21.357 | 114.221 / 21.357 | 0.0% |

**Conclusão:** o motor antigo não serve como oráculo. A grandeza que decide a protensão (C143 × H140)
diverge em média ~5% mesmo sem cargas pontuais, e o limite H140 diverge sempre (F1). O motor de
`engine/` (validado em 5e‑15 contra o Excel) continua sendo a referência.

---

## 5. Regras de detalhamento e troca de seção × docs/03

O otimizador antigo (`structural_frame._optimize_vpl_case`) também foi rodado nos 15 casos de
`tests/golden/otimizador_casos.json` (`--otimizador`), alimentado como se viesse da tabela do Revit:

| # | Vão | Laje | Vão laje | acd | Seção modelada | Nosso: seção / modo / armadura / Tx CA / Tx CP | App antigo: seção / armadura / Tx CA / Tx CP |
|---|---|---|---|---|---|---|---|
| 0 | 11.85 | LP32 | 7.3 | 500 | L97/60x40 | L97/60x40 / CP / cord 6+0+0 Ø15.2; barras 4+0 Ø16 / 106 / 24 | **L87/50x40** / cord 6+4+0 Ø12,7; barras 2+2+0 Ø20/25 / 136 / 31 |
| 1 | 9.91 | LP32 | 5.5 | 300 | L97/60x40 | L97/60x40 / CP / cord 2+0+0 Ø15.2; barras 6+0 Ø12.5 / 104 / 10 | **L77/40x40** / cord 2+3+0 Ø12,7; barras 6+0+0 Ø12.5 / 120 / 20 |
| 2 | 11.48 | LP15 | 8 | 300 | L80/60x40 | L80/60x40 / CP / cord 8+9+0 Ø9.5; barras 2+0 Ø12.5 / 94 / 29 | L80/60x40 / cord 6+4+0 Ø12,7; barras 2+0+0 Ø10 / 89 / 31 |
| 3 | 5.12 | LP20 | 5.3 | 300 | L85/60x40 | L85/60x40 / CA / barras 6+0 Ø10 / 98 / 0 | **L65/40x40** / barras 2+0+0 Ø20 / 119 / 0 |
| 4 | 7.61 | LP15 | 7.6 | 300 | L70/50x40 | L70/50x40 / CP / cord 6+0+0 Ø9.5; barras 4+0 Ø10 / 100 / 14 | **L60/40x40** / cord 2+3+0 Ø12,7; barras 6+0+0 Ø10 / 114 / 24 |
| 5 | 5.68 | LP15 | 7 | 500 | L80/60x40 | L80/60x40 / CA / barras 4+0 Ø16 / 108 / 0 | **L70/50x40** / barras 2+0+0 Ø25 / 122 / 0 |
| 6 | 9.1 | LP26,5 | 5.4 | 300 | L72/40x40 | L72/40x40 / CP / cord 6+0+0 Ø9.5; barras 4+0 Ø12.5 / 113 / 16 | L72/40x40 / cord 4+0+0 Ø12,7; barras 2+0+0 Ø20 / 117 / 18 |
| 7 | 8.09 | LP15 | 9.2 | 300 | L70/50x40 | L70/50x40 / CP / cord 8+0+0 Ø9.5; barras 6+0 Ø10 / 105 / 18 | **L60/40x40** / cord 6+0+0 Ø12,7; barras 2+0+0 Ø20 / 121 / 28 |
| 8 | 8.76 | LP20 | 7.1 | 500 | L65/40x40 | L65/40x40 / CP / cord 6+0+0 Ø12.7; barras 2+0 Ø20 / 119 / 26 | L65/40x40 / cord 6+0+0 Ø12,7; barras 2+0+0 Ø25 / 132 / 26 |
| 9 | 7.49 | LP26,5 | 9.8 | 300 | L72/40x40 | L72/40x40 / CP / cord 4+0+0 Ø12.7; barras 2+0 Ø20 / 117 / 18 | L72/40x40 / cord 4+0+0 Ø12,7; barras 2+0+0 Ø25 / 130 / 18 |
| 10 | 5.81 | LP20 | 7.3 | 300 | L85/60x40 | L85/60x40 / CA / barras 6+0 Ø12.5 / 105 / 0 | **L75/50x40** / barras 2+0+0 Ø25 / 120 / 0 |
| 11 | 9.07 | LP20 | 7.1 | 300 | L75/50x40 | L75/50x40 / CP / cord 8+0+0 Ø9.5; barras 2+0 Ø16 / 102 / 17 | **L65/40x40** / cord 6+0+0 Ø12,7; barras 2+0+0 Ø20 / 119 / 26 |
| 12 | 12.92 | LP32 | 6.3 | 300 | L87/50x40 | L87/50x40 / CP / cord 8+9+2 Ø9.5; barras 2+0 Ø12.5 / 97 / 33 | L87/50x40 / cord 6+4+0 Ø12,7; barras 2+0+0 Ø25 / 118 / 31 |
| 13 | 8.15 | LP20 | 5.2 | 300 | L65/40x40 | L65/40x40 / CP / cord 4+0+0 Ø9.5; barras 2+0 Ø20 / 119 / 12 | L65/40x40 / cord 2+0+0 Ø12,7; barras 2+0+0 Ø25 / 132 / 12 |
| 14 | 5.08 | LP32 | 9.2 | 500 | L87/50x40 | L87/50x40 / CA / barras 8+3 Ø10 / 114 / 0 | **L77/40x40** / barras 4+0+0 Ø20 / 137 / 0 |

Todos "PASSA" nos dois. O app antigo **reduziu a seção em 8 de 15 casos**. Parte da diferença de
taxas vem do motor (F1–F12), não só das regras.

### Divergências de regra (não decidi nenhuma — ver perguntas no fim)

| # | Tema | Nosso (docs/03) | App antigo |
|---|---|---|---|
| D1 | **Troca de seção** (R7) | começa na seção modelada e **só sobe** | testa **todas** as L do catálogo com o mesmo hsup, da menor (`h·bw`) para a maior; a 1ª que passa vence → pode **reduzir** |
| D2 | Seção modelada fora do catálogo | vai para o catálogo (R7) | entra como candidata mesmo fora do catálogo |
| D3 | **Limite por camada** (P5) | cordoalhas e barras independentes (8/9/8 cada, bw 40) | **compartilhado**: cordoalhas + barras ≤ 8/9/8 na mesma camada |
| D4 | Preenchimento sequencial (R3) | por tabela | pela soma cordoalhas + barras da camada |
| D5 | Paridade cordoalhas (R3) | cam 1 e 3 par; cam 2 = 0 ou ímpar ≥ 3 | cam 1 par; cam 2 e 3 qualquer nº ≠ 1 (ex.: 6+4) |
| D6 | Paridade barras (R3) | cam 1 par; cam 2 = 0 ou ímpar ≥ 3 | **par em todas** as camadas (0, 2, 4…) |
| D7 | Faixa C143 × H140 (R1/R2) | ±5; sem protensão basta `C143 ≥ H140 − 5` | **±10 nos dois modos** (sem protensão também precisa ficar ≤ H140 + 10 — é isso que leva à redução de seção) |
| D8 | Teto taxa protendida (R8) | 60 kg/m³ | **40** kg/m³ |
| D9 | Teto taxa passiva (R8) | 200 | 200; **160 quando não há protensão** |
| D10 | Margem ELU | `MRU > Msd` | `MRU/Msd ≥ 1,10` |
| D11 | Ø cordoalha | 9,5 / 12,7 / 15,2 (mesmo Ø nas camadas) | **só 12,7** |
| D12 | Ø barras inferiores (P6) | mesmo Ø em todas as camadas | Ø independente por camada (10–25) |
| D13 | Posição das barras (R9) | ys 8 e 13; cam 3 não usada | ys **5 / 12 / 18**; cam 3 usada |
| D14 | Posição das cordoalhas (R9) | C96 = cob + 1 + Ø/20, +4, +8 | fixas 4,1 / 8,1 / 12,1 |
| D15 | Barra superior (R5) | 2 × Ø {10; 12,5; 16} | 2Ø10 fixo |
| D16 | Cordoalha superior (R6) | 2Ø9,5 com protensão | igual ✔ |
| D17 | Critério de escolha | menor custo (C241 interpolado) | ordem lexicográfica: estágio de camadas, nº de barras, distância à faixa, nº de cordoalhas, taxas, MRU/Msd − 1,1, Ø |
| D18 | Agrupamento | por Marca de Tipo, pior caso | cada linha calculada isolada |
| D19 | Capa | qualquer | só 5, 7 ou 10 cm |
| D20 | bw 25 | sem regra (seção ignorada) | 4/5/4 (usado na VP-T) |

---

## 6. O que reaproveitar e o que descartar

**Reaproveitar**
- **Formato da tabela e nomes de parâmetros** (§2–3) → base do `mapeamento_parametros.json`;
  em especial a ligação viga → laje por `LAJE_Marca_E/D` + `Marca de tipo` (muito mais simples e
  confiável que detectar laje por interseção geométrica).
- **Regras de leitura**: `LAJE-Sobrecarga` total → rev 200 + acd; `LAJE_Psi` 0/1/2 → uso, maior ψ2
  entre lajes; normalização de `LP26.5`; tolerância a acentos/maiúsculas nos nomes.
- **Validações** da entrada e mensagens por linha (colunas obrigatórias, vazios, marca de laje
  inexistente/duplicada, modelo inválido, ψ inválido, sobrecarga < 200) → aviso de leitura no
  `LeitorVigas` e na janela.
- **UI/relatório**: contadores PASSA/NÃO PASSA/ERRO, filtros por status/tipo/laje, mensagem
  "aumentar seção para …", exportação XLSX (Resumo/Parâmetros/Resultados), layout do memorial PDF
  (geometria/cargas, verificações, armaduras, gráficos de M, V e tensões) como referência visual.
- **Leitor da tabela exportada** como modo offline/teste: o mesmo `.txt` do Revit pode alimentar o
  Core em testes sem Revit (fixtures realistas).
- **Casos de teste**: exportações reais que você tenha usado no app viram fixtures para a etapa 5.
- **Catálogo**: o catálogo L do app (12 seções, `(h, hinf)`) bate com `engine/catalogo_secoes.json` ✔;
  o catálogo VP-T (`VPT_SECTION_CATALOG`, com h1/h2/h3/hp) pode adiantar a fase das vigas T,
  depois de conferido com o PDF.

**Descartar**
- **Motor de cálculo VP-L** (F1–F12) — o oráculo é `engine/vpl_engine.py`.
- **Otimizador** como está (regras divergentes D1–D20; regras valem as de docs/03 até você decidir).
- Heurística de unidade "> 100 ⇒ cm" — no plugin a unidade vem do Revit (`UnitUtils`).
- Estudos paramétricos e modulação (ferramentas de pesquisa, fora do fluxo do plugin).
- Stack Streamlit/pywebview (o plugin é C#/WPF).
- Motores VP-T, VR e lajes: **não** usar como oráculo das próximas fases sem antes validar contra
  as planilhas (mesmo processo da VP-L); servem como referência secundária.

---

## 7. Ajustes propostos no PROMPTS.md

**Aprovados e aplicados em 2026-11-26**, adaptados às respostas do §8. As lajes passaram a ser
Pisos com detecção geométrica, foi criada a janela de entradas, o vão segue a moda do comprimento
e as taxas são parâmetro de tipo. As etapas 2 e 3 não mudaram (ver §8.3). Diff original:

**Etapa 0** — item 2: deixar explícito o interpretador e a comparação opcional.
```diff
-2. Crie requirements.txt (openpyxl, pytest) e um venv em .venv; instale e rode `python -m pytest tests -q`.
+2. Crie requirements.txt (openpyxl, pytest) e um venv em .venv; instale e rode `python -m pytest tests -q`.
+   (O Python 3.12 padrão desta máquina não tem pytest; o 3.14 tem. tests/comparar_app_existente.py
+   é opcional e só roda com `py -3.14` — não faz parte da suíte.)
```

**Etapa 4** — encurtar: a tabela do CassolPreCalc já dá os nomes; o comando vira uma
**verificação** do rascunho em vez de um dump completo.
```diff
-## Etapa 4 — 🔶 Descobrir os parâmetros da família no Revit
+## Etapa 4 — 🔶 Conferir o mapeamento de parâmetros no Revit
 ```
-Crie o comando "Exportar parâmetros" no add-in: para as vigas selecionadas, exporta um CSV em
-%TEMP% com: Id, família, tipo, Marca de Tipo, e TODOS os parâmetros de instância e de tipo
-(nome, grupo, storage type, valor como string, valor interno, se é shared/builtin), além de:
-comprimento da curva de localização, comprimento de corte, elementos de apoio (pilares/consolos
-conectados) e lajes que tocam a viga (BoundingBox/intersecção). Abra o CSV no fim.
+Crie o comando "Conferir parâmetros" no add-in: para as vigas selecionadas (e as lajes que elas
+referenciam por LAJE_Marca_E/LAJE_Marca_D → Marca de tipo), verifica cada parâmetro de
+config/mapeamento_parametros.json: existe? instância ou tipo? storage type? unidade? valor lido
+e convertido. Inclui também comprimento da curva de localização e comprimento de corte (para
+comparar com VAO_VIGA_CM). Gera um CSV em %TEMP% só com esses campos + os parâmetros cujo nome
+contenha LAJE, PECA/PEÇA, VAO/VÃO, TAXA (para achar grafias diferentes) e abre no fim.
 ```
-🔶 Você roda em um modelo real com algumas VP-L e lajes alveolares, e me devolve o CSV.
+🔶 Você roda em um modelo real com algumas VP-L e lajes alveolares, e me devolve o CSV.
 ```
-Com base no CSV <cole/anexe o arquivo>, proponha config/mapeamento_parametros.json ligando cada
-campo de EntradaVPL (docs/02-planilha-VPL.md, coluna "Origem no Revit") ao parâmetro do modelo,
-e os parâmetros de saída (taxa protendida, taxa passiva). Campos sem origem no modelo vão para
-config/padroes_projeto.json com valores padrão. Liste para mim o que não foi possível mapear.
+Com base no CSV <cole/anexe o arquivo>, finalize config/mapeamento_parametros.json (tirar o
+status RASCUNHO, corrigir grafias, nível e storage type) e crie config/padroes_projeto.json com
+os campos de "sem_origem_no_modelo". Atualize docs/02 (coluna "Origem no Revit") e liste o que
+ainda não foi possível mapear.
 ```
```

**Etapa 5** — laje por referência, não por geometria; e leitor da tabela para testes.
```diff
-- detecta laje apoiada e vão da laje conforme o mapeamento;
+- obtém laje apoiada, vão da laje, sobrecarga e uso pela laje referenciada em LAJE_Marca_E/D
+  (Marca de tipo da laje), com as regras de docs/07 §2 (sobrecarga total − rev, ψ por LAJE_Psi);
+  avisos de leitura iguais às validações do CassolPreCalc (marca inexistente, modelo inválido...);
 ...
-Escreva testes do agrupamento/pior caso no Core com dados falsos (sem Revit).
+Escreva testes do agrupamento/pior caso no Core com dados falsos (sem Revit). Crie também no Core
+um leitor da tabela exportada do Revit (mesmo formato do CassolPreCalc: .txt ';' / .csv / .xlsx)
+para usar exportações reais como fixtures de teste.
```

**Etapa 6** — reaproveitar padrões de tela.
```diff
 - painel de configuração (ConfigOtimizador) para tolerância, teto de taxa passiva, Ø permitidos.
+- cabeçalho com contadores PASSA / NÃO PASSA / ERRO e filtros por status/laje (como no CassolPreCalc);
+  mensagem "aumentar seção para …" na linha.
```

**Etapa 7** — formato de gravação das taxas.
```diff
-  grava taxa protendida e taxa passiva em todas as instâncias da marca;
+  grava TAXA-CP e TAXA-CA (nomes do mapeamento) em todas as instâncias da marca, respeitando o
+  storage type (número, ou texto "N kg/m3" como no modelo atual);
```

**Próximas tipologias** — usar o app antigo só como referência secundária.
```diff
 4. Liste em docs/05 as fórmulas suspeitas e as regras de detalhamento que preciso definir.
+5. Se o CassolPreCalc tiver motor dessa tipologia (VP-T, VR, lajes alveolares), compare-o com o
+   golden adaptando tests/comparar_app_existente.py e registre as diferenças em docs/07.
```

As regras do otimizador (D1–D20) **não** entram no PROMPTS até você decidir; se alguma mudar, a
alteração vai para docs/03, `engine/vpl_otimizador.py` e o golden do otimizador antes da etapa 3.

---

## 8. Respostas do usuário e conferências (2026-11-26)

### 8.1 Respostas

| # | Pergunta | Resposta |
|---|---|---|
| 1 | Código-fonte do app | Está em `calcvigas-main/` (somente leitura, como o `CassolPreCalc/`). |
| 2 | Chave de agrupamento | **Marca de tipo**. |
| 3 | Vão da marca | O comprimento que **mais se repete** entre as peças da marca (30 V01: 5×5 m, 10×6,5 m, 5×4 m → 6,5 m). Em caso de empate, adotei o maior (a confirmar). |
| 4 | Sobrecarga / revestimento | Vão, revestimento e acidental entram numa **janela de entradas com desenhos dos elementos**. |
| 5 | Grafia dos parâmetros | Conferida no `rvt-exemplo/` (§8.2). |
| 6 | Cargas pontuais, parede, CAA | Entram na janela de entradas. |
| 7 | Divergências D1–D20 | "Podemos usar o motor do app existente, pois ele já está confirmado e foi feito com as tabelas Excel como base." Ver §8.3. |
| 8 | Ajustes no PROMPTS.md | Aprovados e aplicados (§7). |
| 9 | Obras reais dimensionadas à mão | Ainda não existem; o usuário cria quando forem pedidas. |
| ps | Lajes | Usar **Piso** do Revit (não Quadro estrutural); vão e sobrecargas vêm da janela. |

### 8.2 O que o modelo `rvt-exemplo/XX.XXX-XX - MODELO - ORC.rvt` tem (só leitura)

- **Vigas.** 18 peças de Quadro estrutural: 6 `CASSOL-PREO-Viga-L : L60-40x40cm`, 3 T45, 3 I70 e 6 R50.
  - A família L tem 7 tipos: L60-40x40, L65-40x40, L70-40x43, L70-40x50, L75-40x50, L80-40x60 e L85-40x60.
    `L70-40x43` não existe no catálogo.
  - Parâmetros de tipo: `SEÇÃO-Altura` (h), `SEÇÃO-Largura` (bw), `ASSENTO-Altura` (= hsup),
    `ASSENTO-Largura` (20), `Modelo` = "L", `Marca de tipo` (vazia em todos os tipos),
    e `TAXA-CA` / `TAXA-CP` (Densidade de massa, "0 kg/m³").
  - Parâmetros de instância: `PEÇA-Altura Preo`, `PEÇA-Largura Preo`, `PEÇA-Altura Total`,
    `PEÇA-Largura Total` e `PEÇA-Comprimento` (452,46 / 622,46).
    Também há `Comprimento` (eixo: 500 / 670) e `Comprimento do corte` (454,46).
  - Não existem `ID_ELEMENTO`, `VAO_VIGA_CM` nem `LAJE_Marca_E/D`. Eram criados por parâmetro de
    projeto e Dynamo (`calcvigas-main/revit_laje_viga_dynamo`). O plugin não precisa deles.
- **Pisos.** Dois tipos da família de sistema `Piso`:
  - `*Laje 01-LP26,5`: Marca LA01, `Modelo` LP26,5, `LAJE-Vão` 720, `LAJE-Sobrecarga` 800,
    camadas 26,5 + capa 7 cm.
  - `*Laje 00-LP20 2`: Marca LA00, `Modelo` LP20, `LAJE-Vão` 750, `LAJE-Sobrecarga` 400,
    camadas 20 + capa 5 cm.
  - Não existe `LAJE_Psi`. Vão, sobrecarga e capa servem como **valores iniciais** da janela.
- **Taxas** (de `calcvigas-main/revit_taxas_dynamo`): são gravadas **por tipo**. CA é arredondada
  ao múltiplo de 5 e CP ao inteiro, ambas com meio para cima. Só são gravadas linhas `PASSA`.
- Tudo isso foi registrado em `config/mapeamento_parametros.json` (rev. 2).

### 8.3 Item 7: "usar o motor do app existente"

**O fonte é o mesmo motor que comparei.** Compilei `calcvigas-main/` com Python 3.14 e comparei
com o bytecode do `.exe`, função por função:
- Iguais: `runner`, `elu`, `els`, `prestress`, `loads`, `section`, `materials`, `lp_table` e `ui/*` (exceto `sidebar`).
- Diferentes: apenas `structural_frame.read_frame_table`, duas funções da VP-T e `ui/sidebar`.

Portanto o §4 vale para o fonte.

**Contra o que o app foi validado.** `calcvigas-main/tests/test_engine.py` confere dois casos da
planilha, com tolerância de 1–2%:

| Caso (valores da planilha) | Grandeza | Planilha | Nosso motor | App |
|---|---|---:|---:|---:|
| REF 40x70, vão 9,61, LP20 | Msd | 63,87 | 63,874 (+0,01%) | 63,571 (−0,47%) |
| | MRU | 52,43 | 52,319 (−0,21%) | 52,319 (−0,21%) |
| | Vsd | 26,59 | 26,587 (−0,01%) | 26,461 (−0,49%) |
| | VRd2 | 166,95 | 166,951 | 166,951 |
| V04 40x85, vão 9,52, LP26,5 | MRU | 164,74 | 163,91 (−0,5%) | 162,80 (−1,2%) |
| | TX passiva | 160 | 159,70 | 159,77 |
| | TX protendida | 31 | 31,195 | 31,195 |
| | C143 / H140 | — | −29,0 / −42,75 | −32,1 / −41,30 |

- Nesses dois casos o app fica perto da planilha, e o nosso motor fica ainda mais perto.
- As diferenças do §4 aparecem onde esses testes não chegam:
  - cargas pontuais e parede (o app não tem);
  - tensões ELS e ato (C143, H140, H112/H113), que **decidem com ou sem protensão (R1/R2)**;
  - 5 dos 40 casos golden, que o app não consegue calcular.
- O nosso motor foi validado em 40 casos recalculados no próprio Excel (erro máximo 5e-15).

**Proposta (aguarda decisão do usuário):** separar o "motor" em duas partes.
1. **Cálculo da seção** (esforços, tensões, ELU, taxas): manter `engine/vpl_engine.py`.
   Ele reproduz a planilha e passa nos casos de referência do próprio app.
2. **Regras de detalhamento e troca de seção** (D1–D20): adotar as do app, se for isso que o usuário
   quis dizer com "motor confirmado". Nesse caso, docs/03, `engine/vpl_otimizador.py` e o golden do
   otimizador são atualizados antes da etapa 3, e o CLAUDE.md (R1–R9) é revisado.

Se a decisão for usar o cálculo do app (opção A), os 40 casos golden deixam de ser a verdade da
etapa 2. Seria preciso gerar um golden novo a partir de `calcvigas-main` e registrar em docs/05 que
o plugin não reproduz a planilha nos pontos F1–F13.

### 8.4 Perguntas que ainda restam

1. Item 7. Escolher uma opção:
   - (A) usar o motor do app inteiro (cálculo + regras);
   - (B) manter o nosso cálculo e adotar as regras do app;
   - (C) manter o nosso cálculo e as regras de docs/03.
2. Vão. Usar a moda de `PEÇA-Comprimento` (peça, 622,46) ou de `Comprimento` (eixo, 670)?
   E no empate, ficar com o maior?
3. `ASSENTO-Largura` (20) é o bf da planilha ou o dente (bw − bf)? Na L 40 os dois valem 20.
4. `Marca de tipo` está vazia no exemplo. Enquanto não for preenchida, agrupar pelo nome do tipo?
5. `LAJE-Sobrecarga` dos pisos (800 / 400) é revestimento + acidental?
   O pré-preenchimento usaria rev 200 e acd = total − 200.

### 8.5 Decisões (2026-11-26, 2ª rodada)

| # | Decisão |
|---|---|
| 1 | **Opção B**: o cálculo fica no `engine/vpl_engine.py`; as regras de detalhamento e de troca de seção vêm do app. |
| 2 | Vão = moda de **`PEÇA-Comprimento`**. |
| 3 | `ASSENTO-Largura` = dente (bw − bf), logo **bf = SEÇÃO-Largura − ASSENTO-Largura**. |
| 4 | As Marcas de tipo foram preenchidas no modelo (V01 no tipo L60-40x40cm). Quando faltar, o plugin mostra um aviso na janela. |
| 5 | `LAJE-Sobrecarga` = revestimento + acidental. |

**O que foi feito com a opção B:**
- `engine/vpl_otimizador.py` foi reescrito com as regras do app, usando o nosso motor (docs/03 R1–R11).
- `tests/comparar_otimizador_app.py` roda o `_optimize_vpl_case` do próprio app, trocando apenas o
  cálculo pelo nosso motor, e compara a escolha.
  - Resultado: **18/18 casos com a mesma seção e a mesma armadura**.
  - Os 18 casos incluem um que não passa, um com capa 7 e um com seção modelada fora do catálogo.
- O golden do otimizador foi regenerado com 18 casos. O anterior está guardado só no scratchpad desta sessão.
- 52 testes passando.
- docs/03, docs/05, CLAUDE.md, PROMPTS (etapa 3) e CHANGELOG foram atualizados.

**Diferenças entre o app e a opção B** (são diferenças de cálculo, não de regra):
- Os checks de montagem e de domínio da planilha continuam exigidos.
- As cordoalhas ficam na posição da fórmula C96 (4,135 cm), e não em 4,1 cm.

**Novas pendências** (docs/05):
- **P14**: com capa 7 ou 10 nenhuma L do catálogo combina, porque o catálogo usa sempre laje + 5.
  O rvt-exemplo tem LP26,5 com capa 7.
- **P15**: empate na moda dos comprimentos.

### 8.6 Decisões (2026-11-26, 3ª rodada)
- **P14 (capa):** usar a capa do modelo. As formas do catálogo definem bw, bf e hinf, e a altura é
  h = hinf + laje + capa.
  - Exemplo: LP26,5 (espessura 27 na planilha) com capa 7 → L74/40x40, L84/50x40 e L94/60x40.
  - Isso **difere do app**, que com capa ≠ 5 só testava a seção modelada.
  - O caso 18 do golden mostra a diferença: o app não acha solução e o plugin troca para L84/50x40.
  - Nos outros 18 casos a escolha continua igual à do app.
- **P15:** em caso de empate na moda dos comprimentos, usar o maior.
- 54 testes passando.

### 8.7 Decisão P13 (2026-11-26)
- **Só para a viga L:** além do catálogo, a seção pode crescer em altura de 5 em 5 cm.
- No otimizador, depois da maior L do catálogo para a laje vêm L estendidas com hinf 65, 70 e assim
  por diante, até `l_h_max` (120 cm, provisório, P16).
- Se a escolha cair numa L estendida, o plugin mostra o aviso "conferir a forma".
- O caso 15 do golden (vão 14 m, LP26,5, laje de 10 m, acidental de 500) não passava em nenhuma
  seção. Agora passa em L107/75x40, que também é uma divergência esperada em relação ao app.
- **P16/P17 (2026-11-26):** o limite de 120 cm está confirmado. O catálogo da **viga L** só vai até
  **L85**; L87, L92 e L97 do DWG passam a ser L estendidas.
  - Exemplo com LP32: L77 (catálogo) → L82/45 → L87/50 → …
  - Paridade com o app: 15 casos iguais e 4 divergências esperadas (0, 12, 15 e 18).
