# Compatibilizar altura do assento (prefixo CA)

Pedido do usuário 2026-12-04. Quando a LP de uma laje muda (troca aceita no "Dimensionar lajes" — J17 — ou feita à
mão), ajustar o apoio das vigas que a recebem para **espessura da LP + capa** e redimensionar as vigas.

## Decisões do usuário (2026-12-04)
| # | Decisão |
|---|---|
| CA1 | **Onde:** nos dois lugares — botão próprio no painel de vigas **e** passo a mais no "Dimensionar lajes" (após Aplicar com troca de LP). |
| CA2 | **O que muda:** **L** → `ASSENTO-Altura`; **T** e **I** → `SOLIDARIZAÇÃO-Altura`; **R** → nada. |
| CA3 | **Altera o tipo atual** (como a J17), não cria tipo novo. |
| CA4 | **Encadeia** com o redimensionamento: depois de compatibilizar, as vigas são redimensionadas ("Dimensionar vigas"). |
| CA5 | Viga com lajes diferentes nos dois lados (ex.: esq. LP20 SC500 / dir. LP26,5 SC1000): o cálculo segue o motor já implementado (a planilha já contempla). Na modelagem, esses casos serão resolvidos no futuro com **vigas de aba dupla** (fora do escopo da CA). |
| CA6 | Pode **reutilizar** o que já funciona (DetectorPisos, LeitorPisos, LeitorLajes, DimensionarTodasCmd…) mas **sem alterar** nada disso — código novo em arquivos próprios (`Revit/Compatibilizar/`, `Core/Compatibilizar/`). Nos comandos existentes, só o gancho mínimo para chamar o passo novo. |
| CA7 | ✅ **(usuário, 2026-12-04, após o 1º teste — "funcionou")** `SOLIDARIZAÇÃO-Largura` tem que ser **sempre = alma**: **T → bw** (ALMA-Largura), **I → ba** (ALMA-Largura). Conferida desde o início: (a) **Dimensionar vigas** — aviso nas entradas da marca quando difere (`AgrupadorVigasT/I`) e o **Aplicar ajusta** a largura nos tipos gravados (novos ou mantidos) via `Revit/Leitura/SolidarizacaoLargura.cs` (tipo sem o parâmetro: ignorado; somente leitura: aviso); (b) **Compatibilizar assento** — colunas "Larg. solid. atual/nova", grava junto com a altura (a largura sozinha não dispara o redimensionamento: não entra no cálculo). Campo `solidarizacao_largura` nos mapeamentos da T e da I. L e R: nada. |

Outras: J13/J14 continuam em standby; J4 dado como resolvido pelo usuário (2026-12-04).

## Funcionamento (implementado)
1. Vigas L/T/I (seleção ou modelo inteiro) → `DetectorPisos` (mesma detecção das vigas) → lajes de cada lado.
2. Altura exigida por lado = **camada estrutural do piso + capa** (espessura física, como P19). Por viga = maior dos
   dois lados (CA5: o apoio físico precisa acomodar a laje mais alta; aba dupla fica para depois).
3. Por **tipo** (CA3 altera o tipo, que vale para todas as peças dele) = maior valor entre as peças; se as peças
   divergirem → aviso (pior caso).
4. Janela: tipo · marca · valor atual · valor novo · lajes encontradas · avisos; só linhas com diferença marcadas.
   Aplicar → grava o parâmetro do tipo numa TransactionGroup + log CSV ao lado do .rvt.
5. Ao final: "Redimensionar as vigas alteradas agora?" → abre o "Dimensionar vigas" com essas peças selecionadas.
6. No "Dimensionar lajes": após Aplicar com troca de LP, pergunta "Compatibilizar o assento das vigas de apoio?" →
   mesmo fluxo, restrito às vigas que apoiam os pisos alterados.

## Respostas CA-a…c (usuário, 2026-12-04)
- **CA-a ✅** L: **mantém a altura total** (`SEÇÃO-Altura`); muda só `ASSENTO-Altura` (o hinf = h − assento muda).
- **CA-b ✅** o nome do tipo fica desatualizado até rodar o **Renumerar** (como na J17).
- **CA-c ✅** compatibiliza **nos dois sentidos** (aumenta quando falta altura, reduz quando sobra).

## Fases
| Etapa | Entrega | Estado |
|---|---|---|
| CA0 | este plano + respostas CA-a…c | ✅ 2026-12-04 |
| CA1 | Core `Core/Compatibilizar/Compatibilizador.cs` (regra do valor alvo por tipo, avisos) + `CompatibilizadorTests` (13) | ✅ 2026-12-04 |
| CA2 | Revit `Revit/Compatibilizar/` (LeitorCompatibilizar, VmCompatibilizar/JanelaCompatibilizar, GravadorCompatibilizar, log "… Cassol assento.csv") + `Comandos/CompatibilizarAssentoCmd` (botão "Compatibilizar assento", painel Vigas; ícone de letras "CA" até haver PNG) | ✅ código 2026-12-04 |
| CA3 | ganchos: `DimensionarLajesCmd` guarda os tipos de piso com LP trocada (J17) e pergunta → `FluxoCompatibilizar` filtrado a esses pisos; CA → seleciona as peças alteradas e chama `DimensionarTodasCmd` como está | ✅ código 2026-12-04 |
| CA4 | teste do usuário no Revit | ✅ 2026-12-04 ("funcionou") |
| CA5 | CA7 — largura da solidarização = alma (T bw, I ba) no dimensionamento e na compatibilização; testes (Compatibilizador +2, Leitura T/I +2) | ✅ 2026-12-04 (testada no Revit pelo usuário) |
