# Renumerar elementos — botão novo (substitui a rotina Dynamo `referencias/RenomearElementos.dyn`)

Pedido do usuário (2026-12-03): um botão "Renumerar elementos" que faça **exatamente** o que a rotina Dynamo faz, mas com
uma janela: lista "Elemento (vigas/pisos/pilares) | Modelo (L/R/T/I/LP) | Marca de tipo" com a marca editável, botão
"Renumerar" e botão para preencher a marca de tipo automaticamente.

## O que a rotina faz (transcrito do nó Python do .dyn — referência para os testes)
- Renomeia **TIPOS** (FamilySymbol / FloorType), não instâncias; só tipos com **pelo menos uma instância** no projeto.
- O nome é **sempre recalculado** (independe do nome atual). Marca de tipo = parâmetro nativo `ALL_MODEL_TYPE_MARK` (trim).
- Números: `fmt(v)` = `round(v, 2)`; inteiro → sem casas; senão até 2 casas sem zeros à direita (58.5, 22.25).
  Comprimento em cm; outras unidades na unidade de exibição do parâmetro (sobrecarga em kgf/m²).

| Elemento | Família / filtro | Nome |
|---|---|---|
| Viga L | `CASSOL-PREO-Viga-L` | `L{SEÇÃO-Altura}-{SEÇÃO-Largura}x{SEÇÃO-Altura − ASSENTO-Altura}cm[-{marca}]` |
| Viga T | `CASSOL-PREO-Viga-T` | `T{SEÇÃO-Altura}-{ALMA-Largura}x{SEÇÃO-Altura − MESA SUPERIOR-Altura − ABA SUPERIOR-Altura}cm[-{marca}]` |
| Viga R | `CASSOL-PREO-Viga-R` | `R{SEÇÃO-Altura}-{SEÇÃO-Largura}x{SEÇÃO-Altura}cm[-{marca}]` |
| Viga I | `CASSOL-PREO-Viga-I` | `I{SEÇÃO-Altura}-{MESA INFERIOR-Largura}x{SEÇÃO-Altura}cm[-{marca}]` (+ sufixo `_MS`, ver D1) |
| Pilar | `CASSOL-PREO-Pilar-R` | `R-{SEÇÃO-Largura}x{SEÇÃO-Altura}cm[-{marca}]` |
| Laje | FloorType com `LAJE-Sobrecarga` **e** `LAJE-Vão` (os outros pisos são ignorados) | `{marca}-LP{Espessura-padrão − 5} SC={LAJE-Sobrecarga}` — **marca obrigatória** |
Erros da rotina (o tipo fica como está): parâmetro de seção/apoio ausente; laje sem marca; Revit recusou o nome.

## Decisões (usuário, 2026-12-03)
| # | Decisão |
|---|---|
| D1 | **Viga I mantém o sufixo `_MS{h5}cm`** (diferente da rotina, que o apagava; vale a regra I15 do plugin). Também o `_BA{bs}cm`, se existir. O sufixo é recalculado com MESA SUPERIOR-Altura / -Largura. |
| D2 | Pilares: exatamente como a rotina (só `CASSOL-PREO-Pilar-R`). |
| D3 | Marca automática: prefixos **V** (todas as vigas L/T/I/R numa numeração só, como no modelo: V01 I, V05 L, V08 T, V10 R), **P** (pilares), **LA** (lajes); 2 dígitos (V01…V99, depois V100). |
| D4 | ✅ **confirmado pelo usuário 2026-12-04.** Marca automática preenche **só as vazias** por padrão (próximo número livre); opção "renumerar tudo" (do 01, em ordem modelo L→T→I→R, depois h, bw). Só preenche a coluna; grava apenas no "Renumerar". |
| D5 | Antes de gravar, a janela marca **nomes repetidos** (dois tipos dariam o mesmo nome → o Revit recusa) e lajes sem marca. |

## Achados da N2 (modelo 30.352-01)
- Parâmetro existente **sem valor** → a rotina lê 0 (`AsDouble()`); o leitor do plugin faz o mesmo. Por isso os pisos
  "CASSOL-IN LOCO-Laje-20cm" e "Terra+Areia" (têm LAJE-Sobrecarga/LAJE-Vão vazios, parâmetros de projeto ligados a todos os
  pisos) **entram** na rotina e só param por falta de marca; com marca virariam "X-LP15 SC=0". → dúvida **D6**.
- Marca V02 em dois tipos I (I95-40x95 e I90-50x90): nomes diferentes, sem conflito — a janela só avisa.
- Tipo sem peças `R-50x40cm-P02` existe: se outro pilar 50x40 receber P02, o nome colide → a janela marca (D5).

| D6 | ✅ **confirmado pelo usuário 2026-12-03.** Pisos com LAJE-Sobrecarga **vazia** (in loco, terreno) ficam **escondidos** por padrão; a caixa "Mostrar pisos com LAJE-Sobrecarga vazia (como a rotina)" os traz de volta. |
| D7 | ✅ **usuário, 2026-12-04** — laje: **LP = Espessura-padrão − capa REAL** (camada de capeamento do tipo; capa 5 ou 7…). A rotina subtraía 5 fixo: LA01 (26,5 + capa 7 = 33,5) virava "LP28.5"; agora "LP26.5". Sem camada de capa lida → 5 (como a rotina; os 108 casos do golden seguem iguais). `Renumerador.CapaLaje` + `LeitorRenumerar` (camadas via `LeitorLajes.Camadas`). |
| D8 | ✅ **usuário, 2026-12-08** (JA5) — laje com alvéolos preenchidos (`ALVEOLO-Quantidade Preenchida` inteiro ≥ 1 e `ALVEOLO-Comprimento Preenchido` > 0, em cm) = tipo próprio **`{marca}-LP{lp}+{n}AP{comp}cm`** (ex.: `LA01-LP26.5+2AP69cm`, sem SC). Golden da rotina inalterado. `Renumerador.NomeLajeAlveolos`. |
| D9 | ✅ **usuário, 2026-12-08** (modelo 30.362 Paletrans) — **viga J (calha)** `CASSOL-PREO-Viga-J`: `J{SEÇÃO-Altura}-{SEÇÃO-Largura}x{SEÇÃO-Altura do Lado Menor}cm[-{marca}]` (como os tipos do catálogo da família: J150-60x110cm). *Extensão do plugin (não existe na rotina).* |
| D10 | ✅ **usuário, 2026-12-08** — **viga U (calha)** `CASSOL-PREO-Viga-U`: `U{SEÇÃO-Altura}-{SEÇÃO-Largura}x{SEÇÃO-Altura}cm[-{marca}]` (como a R; tipos U70-40x70cm). J e U entram na numeração única **V** (ordem L→T→I→R→J→U). |
| D11 | ✅ **usuário, 2026-12-08** — **pilar com tubo de drenagem** `CASSOL-PREO-Pilar-R+PL` (Modelo "R+PL"): `R-{SEÇÃO-Largura}x{SEÇÃO-Altura}cm Ø{CONDUTOR PLUVIAL-Diâmetro em mm}mm[-{marca}]` (modelo do nome na família: "R-00x00cm Ø000mm"); ex.: R-50x50cm Ø150mm-P02. Marca automática **P** com os outros pilares. **Telha W (`CASSOL-PREO-Viga-W`, cobertura) e domo NÃO entram.** |

## Fases
| Etapa | Entrega | Estado |
|---|---|---|
| N0 | este documento | ✅ 2026-12-03 |
| N1 | Core `Core/Renumerar/Renumerador.cs` (sem Revit): nomes = rotina (+ D1; `Fmt` = round() do Python, binário exato), conflitos (D5), marca automática (D3/D4); `RenumeradorTests` | ✅ 2026-12-03 |
| N2 | prova contra a rotina: 18 tipos usados do 30.352-01 lidos pela ponte (só leitura) + 5 variações cada → o **código original do .dyn** (`tests/gerar_golden_renumerar.py`) gera `tests/golden/renumerar_modelo.json` (108 casos); `RenumeradorRotinaTests`: nome e erro idênticos 108/108 | ✅ 2026-12-03 |
| N3 | Revit `Renumerar/` (LeitorRenumerar = get_double da rotina; GravadorRenumerar: marca + nome numa TransactionGroup, nomes em 2 passadas (temporário → final) para trocas A↔B, log "… Cassol renumerar.csv"; VmRenumerar/JanelaRenumerar: filtros, marca editável, nome novo ao vivo, repetidos em vermelho, preencher vazias / renumerar todas, Peças no modelo) + `Comandos/RenumerarCmd` e botão no painel **Modelo** da aba Cassol | ✅ 2026-12-03 |
| N4 | teste do usuário no Revit (corrigido: nome temporário com "~" é proibido no Revit → "cassol-tmp-…"; caractere proibido na marca vira erro na janela) | ✅ 2026-12-03 |
