<#
.SYNOPSIS
  Gera o pacote de instalação do add-in Cassol Dimensionamento para outros computadores (etapa 10, docs/16-instalador.md).

.DESCRIPTION
  Compila em Release, roda os testes e monta dist\CassolDimensionamento-<versão>-<data>.zip com:
    arquivos\        DLLs + JSONs + Cassol.Dimensionamento.addin
    Instalar.bat     duplo clique: instala para o usuário atual (sem administrador)
    Desinstalar.bat  remove o add-in
    LEIA-ME.txt, versao.txt
  Gere no PC que tem a pasta de ícones (referencias\cassol-dimensionamento-icones-v2); sem ela os botões saem com letras.

.EXAMPLE
  .\ferramentas\instalador\gerar-instalador.ps1
  .\ferramentas\instalador\gerar-instalador.ps1 -SemTestes
#>
param(
    [switch]$SemTestes
)

$ErrorActionPreference = "Stop"
$raiz = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$sln = Join-Path $raiz "src\Cassol.Dimensionamento.sln"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_NOLOGO = "1"

Write-Host "== Build (Release)" -ForegroundColor Cyan
dotnet build $sln -c Release --nologo
if ($LASTEXITCODE -ne 0) { throw "Falha no build." }

if (-not $SemTestes) {
    Write-Host "== Testes" -ForegroundColor Cyan
    dotnet test $sln -c Release --no-build --nologo
    if ($LASTEXITCODE -ne 0) { throw "Falha nos testes - pacote NAO gerado." }
}

# versão (src\Directory.Build.props) + commit
$props = [xml](Get-Content (Join-Path $raiz "src\Directory.Build.props") -Raw)
$versao = ($props.Project.PropertyGroup | ForEach-Object { $_.Version } | Where-Object { $_ } | Select-Object -First 1)
if (-not $versao) { $versao = "0.0.0" }
$data = Get-Date -Format "yyyy-MM-dd"
$commit = (git -C $raiz rev-parse --short HEAD 2>$null)
$sujo = (git -C $raiz status --porcelain 2>$null)
if ($sujo) { $commit = "$commit (com alteracoes locais nao commitadas)" }
$temIcones = Test-Path (Join-Path $raiz "referencias\cassol-dimensionamento-icones-v2")

$nome = "CassolDimensionamento-$versao-$data"
$dist = Join-Path $raiz "dist"
$pacote = Join-Path $dist $nome
$arquivos = Join-Path $pacote "arquivos"
if (Test-Path $pacote) { Remove-Item $pacote -Recurse -Force }
New-Item -ItemType Directory -Force -Path $arquivos | Out-Null

Write-Host "== Montando $nome" -ForegroundColor Cyan
$saida = Join-Path $raiz "src\Cassol.Dimensionamento.Revit\bin\Release\net8.0-windows"
Get-ChildItem $saida -File | Where-Object { $_.Extension -in ".dll", ".pdb", ".json" } |
    Copy-Item -Destination $arquivos -Force
Copy-Item (Join-Path $saida "Cassol.Dimensionamento.addin") -Destination $arquivos -Force

$modelo = Join-Path $PSScriptRoot "modelo"
Get-ChildItem $modelo -File | Copy-Item -Destination $pacote -Force

$info = @(
    "Cassol Dimensionamento (add-in Revit 2025)",
    "Versao:  $versao",
    "Gerado:  $(Get-Date -Format 'yyyy-MM-dd HH:mm')",
    "Commit:  $commit",
    "Icones:  $(if ($temIcones) { 'sim' } else { 'NAO (botoes com letras)' })"
)
$utf8Bom = New-Object System.Text.UTF8Encoding($true)
[System.IO.File]::WriteAllLines((Join-Path $pacote "versao.txt"), $info, $utf8Bom)

$zip = Join-Path $dist "$nome.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path $pacote -DestinationPath $zip -CompressionLevel Optimal

if (-not $temIcones) {
    Write-Warning "Pasta de icones ausente (referencias\cassol-dimensionamento-icones-v2): os botoes do pacote vao sair com letras."
}
Write-Host "OK: $zip" -ForegroundColor Green
Write-Host "Nos outros PCs: descompactar o ZIP e dar duplo clique em Instalar.bat (com o Revit fechado)." -ForegroundColor Green
