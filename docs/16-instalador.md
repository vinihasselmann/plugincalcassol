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

## Como gerar o pacote (no PC de desenvolvimento)
```powershell
.\ferramentas\instalador\gerar-instalador.ps1            # build Release + testes + pacote
.\ferramentas\instalador\gerar-instalador.ps1 -SemTestes
```
Saída: `dist\CassolDimensionamento-<versão>-<data>.zip` (`dist/` fora do git). Conteúdo:
`arquivos\` (DLLs, PDBs, JSONs, `.addin`), `Instalar.bat`, `Desinstalar.bat`, `instalar.ps1`, `desinstalar.ps1`,
`LEIA-ME.txt`, `versao.txt` (versão de `src/Directory.Build.props`, data, commit, se tem ícones).
- **Gerar no PC que tem a pasta de ícones** (`referencias/cassol-dimensionamento-icones-v2/`, fora do git); sem ela os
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
