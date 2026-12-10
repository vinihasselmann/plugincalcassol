# Ajuste manual da solução (vigas e pilares) — plano (2026-12-10)

Pedido do usuário: o projetista pode **escolher outra seção e digitar a armadura** (vigas) ou **só a seção** (pilares),
mesmo que não seja o mínimo calculado; as taxas recalculam sozinhas. Ex.: R 25x85 (plugin) → 30x85 com mais protensão e
passiva; P3 30x60 (plugin) → 50x50.

## Decisões (usuário, 2026-12-10)
| # | Decisão |
|---|---|
| AM1 | Combinação manual que **não passa** (verificação, faixa σ, MRU/Msd, teto de taxa) **grava com aviso** (vermelho na janela, marcado "MANUAL — NÃO PASSA" no log e no memorial). |
| AM2 | **Regras de detalhamento continuam obrigatórias** (R3 limite por camada compartilhado e camada seguinte só com a anterior completa; R4 nunca 1 cordoalha/1 barra, barras pares, cam 1 ≥ 2 barras; R5 Ø12,7 e Ø barras ∈ {10; 12,5; 16; 20; 25}; R6 superior 2 Ø9,5 com protensão + 2 Ø10; R7 ys) — a janela não deixa digitar fora delas. |
| AM3 | Seção: **L/T/I só do catálogo** (lista da tipologia); **R, J/U livres** (medidas digitadas). |
| AM4 | Escolha manual **gravada no .rvt** (Extensible Storage, como P1) — reabre e o "Gerar memoriais" usa ela; botão **"Voltar ao automático"**. |
| AM5 | Pilares: trocar a seção **recalcula o pórtico da linha** (rigidez muda os momentos) → P-Calc arma a seção → TAXA. Entra na janela P-Calc (PI6b). |
| AM6 | Seção manual do pilar: **lista de 10 em 10** (como as candidatas, PQ25). |
| AM7 | λ ≤ 140 e proporção ≤ 2 numa seção manual de pilar: **só aviso** (como AM1). |

## Princípio
O manual **não muda motor nenhum**: monta a entrada com a seção/armadura escolhida e chama o motor da tipologia (o mesmo
que o otimizador usa para avaliar cada candidata). VP-L: só código novo em volta do `MotorVPL` (trava `test_vpl_intocavel`).
Teste-chave: escolher manualmente **exatamente** a solução do otimizador → resultado idêntico (todos os goldens de otimizador).

## Fases
| Fase | O quê |
|---|---|
| AM-V0 | Core: `AvaliadorManual{L,T,I,R,J,U}` (arquivos novos) — entrada da marca + seção + arranjo → motor → verificações, taxas, passa/motivos; validador R3–R7 (AM2). Paridade com os goldens dos otimizadores. |
| AM-V1 | Listas de seção: catálogo L/T/I (mesma laje/capa; L estendida até 120 como R10), R/J/U livres. |
| AM-V2 | Janela: "Ajustar…" por marca em cada aba — seção, cordoalhas por camada, barras (nº + Ø) por camada, superior; recálculo ao vivo; aviso vermelho (AM1); "Voltar ao automático". |
| AM-V3 | Persistência (AM4) + Aplicar (tipo novo com a seção escolhida, taxas) + memorial + log "MANUAL". |
| AM-V4 | Teste no Revit (ex.: R 25x85 → 30x85). |
| AM-P1 | Core pilares: seção forçada por pilar → pórtico da linha de novo → P-Calc automático na seção → TAXA; avisos (AM7). |
| AM-P2 | Na janela P-Calc (PI6b): escolher a seção; persistência; gravação junto com a PI6c. |

## AM-V0 ✅ (2026-12-10) — `Core/Vigas/Manual/`
- `ArmaduraManual` (cordoalhas e barras nº + Ø nas 3 camadas; superior fixa pela config — R6) e
  `AvaliacaoManual<TRes>` (`Resultado` = o mesmo objeto do otimizador da tipologia, com `Passou` = aprovação completa;
  `ErrosDetalhamento` (AM2, impedem gravar); `Motivos` (AM1); `TaxaPassiva`/`TaxaProtendida`).
- `RegrasDetalhamento`: mensagens legíveis de R3–R5 **e** a regra que vale = o arranjo tem de estar na lista que o otimizador
  gera para a largura (`Layouts`, em cache) — idêntica por construção.
- `ManualVPL` / `ManualVPT` / `ManualVPI`: `Secoes(b)` = candidatas do otimizador (catálogo do bw modelado + modelada; L estendida
  na L) + o resto do catálogo da tipologia (L: o catálogo só tem bw 40; T: 25/30/40/50; I: b com limite de camada), por bw e h;
  `Avaliar(b, seção, armadura)` = `Montar` + motor + `Aprovado`/`MotivosReprovacao` do otimizador. T: capa simbólica sem laje (SL-e).
- `ManualVPR`: seção livre (bw com limite de camada 15…50; protensão só com bw ≥ 25; só barras → aprovação relaxada RR2;
  fora da faixa do otimizador = aviso). `ManualVPJ` (J e U): bw/h livres, lado maior acompanha; canal que não cabe = erro,
  abaixo do mínimo QC14 = aviso; `Motivos` próprio (a J não tinha).
- Resultado marcado: `Mensagem` "MANUAL: seção … (modelada …)[ — NÃO PASSA]" e aviso "MANUAL — NÃO PASSA: motivos".
- Nada das tipologias alterado (só código novo; `test_vpl_intocavel` ok). `AjusteManualTests` (105): a solução de **todos** os
  goldens de otimizador (L 20, T 20+3 sem laje, I 22+sem laje, R 12, J 13) digitada à mão dá o mesmo cálculo e o mesmo
  passa/não passa; regras obrigatórias (8 violações); manual que não passa; R mais larga com mais armadura → taxas mudam;
  listas de seção. **1 828 xUnit.**
- Próxima: **AM-V1/AM-V2** (listas na janela + editor "Ajustar…" por marca em cada aba).

## AM-V1 / AM-V2 código ✅ (2026-12-10) → 🔶 teste no Revit (AM-V4)
- **AM-V1** `Core/Vigas/Manual/GrupoManual.cs`: listas de seção por marca (`SecoesL/T/I`: sequência do otimizador + resto do
  catálogo da mesma laje/capa; R e J/U livres) e avaliação no **grupo**: a solução manual roda em todos os cenários da marca
  (lajes/capas diferentes) e o resultado do grupo é o cenário **mais exigente** (`CompararExigencia`, mesmo critério do pior
  caso automático). Avisos: "MANUAL — seção e armadura escolhidas pelo projetista", cenários que a solução não atende.
- **AM-V2** `Revit/UI/Manual/`: janela **"Ajustar seção / armadura…"** (`JanelaAjusteManual`, `VmAjusteManual`) — seção
  (lista L/T/I; bw × h digitados em R e J/U — na J/U o lado maior acompanha o do modelo e o canal é o do modelo), cordoalhas e
  barras (nº + Ø) por camada, superior fixa (R6, só texto), limite por camada; **recalcula a cada mudança** (status PASSA /
  NÃO PASSA (grava com aviso) / INVÁLIDA, taxas CA/CP, MRU/Msd, erros R3–R5 e motivos). "Usar esta solução" só com combinação
  válida. Adaptadores por tipologia em `FontesManual.cs`.
- Nas 5 abas (L, T, I, R, J): botões **"Ajustar seção / armadura…"** e **"Voltar ao automático"** acima do detalhe da marca;
  a coluna de aviso mostra **"MANUAL · "**. Cada linha guarda a solução (`EstadoManual`) e o resultado automático que ela
  substituiu (Voltar = restaura sem recalcular; se as entradas mudaram, volta a "pendente"). **Dimensionar** com a marca em
  manual **reavalia a solução digitada** (não otimiza); entradas alteradas mantêm a solução manual.
- Ainda **não** (AM-V3): gravar no .rvt a escolha (Extensible Storage), Aplicar de solução manual que **não passa** (hoje o
  `PlanoGravacao*` só grava o que passa — a linha fica NÃO PASSA e sem "aplicar"), memorial/log "MANUAL".
- A tela da L mexe em `Revit/UI/VmDimensionamento.cs` (arquivo na trava `test_vpl_intocavel.py`): só UI — sem a marca em
  manual o caminho é o mesmo (`SemProtensaoL.DimensionarGrupo`). Hash atualizado com aprovação do usuário (2026-12-10).

## AM-V3 código ✅ (2026-12-10) → 🔶 teste no Revit (AM-V4)
- **Aplicar com aviso (AM1)** — `Core/Vigas/Manual/GravacaoManual.cs`: `PlanoL/T/I/R/J` montam o plano pelos próprios
  `PlanoGravacao*` (intocados; só gravam o que passa) sobre uma **cópia** do resultado marcada aprovada quando a solução
  manual não passa. O resultado exibido continua NÃO PASSA. A seção no plano e no log CSV sai com **"[MANUAL]"** ou
  **"[MANUAL — NÃO PASSA]"**. Na janela, `PodeAplicar` vale também para marca manual que não passa (`ManualNaoPassa`); a
  confirmação do Aplicar lista as marcas manuais e, em ⚠, as que não passam (ícone de alerta).
- **Gravado no .rvt (AM4)** — mesmo armazenamento do P1 (`DocEntradasSalvas`), grupo `manual:L|T|I|R|J`, chave = marca,
  JSON da `SolucaoManual` (seção, bw, h, cordoalhas/barras/Ø por camada). `Revit/Persistencia/RastreadorManual.cs`; a sessão
  ganhou `AdicionarERestaurar` (as linhas só existem depois de `CriarDimensionamento`). Ao reabrir, a marca volta **em
  manual (pendente)** e o Dimensionar reavalia a solução; "Voltar ao automático" apaga do projeto ao fechar a janela.
- **Memorial**: a marca manual sai com a solução manual (mensagem "MANUAL: seção X…" e aviso MANUAL nas observações/avisos da
  aba Plugin). "Gerar memoriais" também reaplica as soluções manuais salvas.
- Testes: `GravacaoManualTests` (manual = automático → mesmo plano + "[MANUAL]"; manual que não passa → plano com aviso,
  resultado exibido intocado; ida e volta do JSON). 1 831 xUnit; trava da L 41/41.
- Próxima: **AM-V4** (teste no Revit pelo usuário) e pilares **AM-P1/P2** (junto da PI6b).

## AM-P1 / AM-P2 código ✅ (2026-12-10, junto da PI6b) → 🔶 teste no Revit
- Detalhes em docs/21 §PI6b. Core: `OtimizadorPilar.DimensionarPortico(..., forcadas:)`, `OtimizadorPilar.Manual`,
  `AvisosSecaoManual` (AM7 = aviso), `ListaManual` (AM6 = 10 em 10). Janela "Dimensionar pilares": seção manual por pilar
  (pórtico recalculado) e arranjo escolhido no P-Calc; gravados no projeto (`pilar:manual`). Gravar no modelo = PI6c.
