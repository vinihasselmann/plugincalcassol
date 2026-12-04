# Instalador para outros computadores (etapa 10)

Criado 2026-12-04 (PC de casa), a pedido do usuário: distribuir o add-in para outros PCs sem Visual Studio/.NET SDK.

## Decisões
- **Pacote ZIP + `Instalar.bat`** (sem Inno Setup/NSIS: não há nesses PCs e o add-in são só 2 DLLs + JSONs).
- Instala **por usuário** em `%AppData%\Autodesk\Revit\Addins\2025\` — sem administrador (mesmo destino do `build.ps1`).
- Atualizar = rodar o `Instalar.bat` do pacote novo: apaga a pasta `Cassol.Dimensionamento` antiga e copia a nova.
  Configurações pessoais (`%AppData%\Cassol\Dimensionamento`, ex. `limites_taxas.json`) **não** são tocadas.
- Recusa instalar com o Revit aberto (as DLLs ficam travadas). Desbloqueia os arquivos (`Unblock-File`) vindos de e-mail/internet.
- Só Revit 2025 (`.NET 8`). `instalar.ps1 -VersaoRevit 2026` existe como parâmetro, mas **não testado** em outra versão.
- Add-in não assinado: na 1ª abertura o Revit pergunta → "Sempre carregar".

## .exe (2026-12-04, pedido do usuário: "instalador .exe pra mandar pra alguém")
- `dist\InstalarCassolDimensionamento-<versão>-<data>.exe` — **um arquivo só**, é o que se manda. Duplo clique → pergunta
  "Instalar?"; se já instalado: Sim = atualizar, Não = desinstalar. Se o Revit estiver aberto, pede para fechar (Repetir).
- Fonte `ferramentas/instalador/exe/Instalador.cs` (C# 5) compilado pelo `csc` do **.NET Framework 4.8** que vem no Windows
  (nada a instalar); arquivos do add-in embutidos (`payload.zip`, `versao.txt`). `app.manifest` = `asInvoker` (sem UAC).
- Linha de comando: `/s` (silencioso, código de saída 0 ok · 1 erro · 2 Revit aberto) e `/desinstalar`.
- Não é assinado digitalmente: ao baixar de e-mail/internet o Windows (SmartScreen) pode mostrar "O Windows protegeu o
  computador" → "Mais informações" → "Executar assim mesmo". Antivírus corporativo pode pedir liberação.
- Testado 2026-12-04: `/desinstalar /s` e `/s` → 13 arquivos + `.addin` idênticos ao build, sem UAC.

## Como gerar o pacote (no PC de desenvolvimento)
```powershell
.\ferramentas\instalador\gerar-instalador.ps1            # build Release + testes + pacote
.\ferramentas\instalador\gerar-instalador.ps1 -SemTestes
```
Saída: o `.exe` acima e `dist\CassolDimensionamento-<versão>-<data>.zip` (`dist/` fora do git). Conteúdo:
`arquivos\` (DLLs, PDBs, JSONs, `.addin`), `Instalar.bat`, `Desinstalar.bat`, `instalar.ps1`, `desinstalar.ps1`,
`LEIA-ME.txt`, `versao.txt` (versão de `src/Directory.Build.props`, data, commit, se tem ícones).
- Ícones: `referencias/cassol-dimensionamento-icones-v2/` (no git desde 2026-12-04); se a pasta faltar, os
  botões saem com letras (o script avisa).
- Gerar a partir de um commit limpo: senão `versao.txt` registra "com alterações locais não commitadas".
- Subir a versão: `<Version>` em `src/Directory.Build.props` (hoje 0.1.0).

## Nos outros PCs
Fechar o Revit → descompactar o ZIP inteiro → duplo clique em `Instalar.bat` → abrir o Revit 2025 (aba "Cassol").
Remover: `Desinstalar.bat`.

## Testes (2026-12-04, PC de casa)
Pacote gerado (799 xUnit ✅); descompactado em pasta temporária; `Instalar.bat` → 13 arquivos instalados idênticos (hash)
aos do build; `Desinstalar.bat` → pasta e `.addin` removidos; reinstalado. 🔶 Falta: instalar num PC sem o projeto
(ex. outro usuário da empresa) e abrir o Revit.
