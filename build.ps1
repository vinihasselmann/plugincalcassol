<#
.SYNOPSIS
  Compila e testa a solução Cassol Dimensionamento e instala o add-in no Revit 2025.

.EXAMPLE
  .\build.ps1                 # Release: build + testes + instala
  .\build.ps1 -SemInstalar    # só build + testes
  .\build.ps1 -Configuracao Debug
#>
param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuracao = "Release",
    [switch]$SemInstalar,
    [string]$VersaoRevit = "2025"
)

$ErrorActionPreference = "Stop"
$raiz = $PSScriptRoot
$sln = Join-Path $raiz "src\Cassol.Dimensionamento.sln"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_NOLOGO = "1"

Write-Host "== Build ($Configuracao)" -ForegroundColor Cyan
dotnet build $sln -c $Configuracao --nologo
if ($LASTEXITCODE -ne 0) { throw "Falha no build." }

Write-Host "== Testes" -ForegroundColor Cyan
dotnet test $sln -c $Configuracao --no-build --nologo
if ($LASTEXITCODE -ne 0) { throw "Falha nos testes." }

if ($SemInstalar) { Write-Host "Instalação pulada (-SemInstalar)."; return }

$saida = Join-Path $raiz "src\Cassol.Dimensionamento.Revit\bin\$Configuracao\net8.0-windows"
$addins = Join-Path $env:APPDATA "Autodesk\Revit\Addins\$VersaoRevit"
$destino = Join-Path $addins "Cassol.Dimensionamento"

Write-Host "== Instalando em $addins" -ForegroundColor Cyan
New-Item -ItemType Directory -Force -Path $destino | Out-Null
try {
    Get-ChildItem $saida -File | Where-Object { $_.Extension -in ".dll", ".pdb", ".json" } |
        Copy-Item -Destination $destino -Force
    Copy-Item (Join-Path $saida "Cassol.Dimensionamento.addin") -Destination $addins -Force
}
catch {
    throw "Não foi possível copiar (o Revit ${VersaoRevit} está aberto com o add-in carregado?). Feche o Revit e rode de novo. Detalhe: $_"
}
Write-Host "OK. Abra (ou reabra) o Revit ${VersaoRevit}: aba 'Cassol' > 'Dimensionar vigas'." -ForegroundColor Green
