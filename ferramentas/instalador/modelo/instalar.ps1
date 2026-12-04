# Instala o add-in Cassol Dimensionamento para o usuário atual (sem administrador).
# Chamado pelo Instalar.bat. Destino: %AppData%\Autodesk\Revit\Addins\<versão>\
param(
    [string]$VersaoRevit = "2025"
)

$ErrorActionPreference = "Stop"
$origem = Join-Path $PSScriptRoot "arquivos"
$addins = Join-Path $env:APPDATA "Autodesk\Revit\Addins\$VersaoRevit"
$destino = Join-Path $addins "Cassol.Dimensionamento"

Write-Host ""
Write-Host "=== Cassol Dimensionamento - instalação (Revit $VersaoRevit) ===" -ForegroundColor Cyan
if (Test-Path (Join-Path $PSScriptRoot "versao.txt")) { Get-Content (Join-Path $PSScriptRoot "versao.txt") | Select-Object -Skip 1 | ForEach-Object { Write-Host "  $_" } }
Write-Host ""

if (-not (Test-Path (Join-Path $origem "Cassol.Dimensionamento.Revit.dll"))) {
    Write-Host "ERRO: pasta 'arquivos' não encontrada ao lado do instalador." -ForegroundColor Red
    Write-Host "Descompacte o ZIP inteiro antes (não rode de dentro do ZIP)." -ForegroundColor Red
    exit 1
}

if (Get-Process -Name "Revit" -ErrorAction SilentlyContinue) {
    Write-Host "ERRO: o Revit está aberto. Feche todas as janelas do Revit e rode o Instalar.bat de novo." -ForegroundColor Red
    exit 1
}

if (-not (Test-Path "C:\Program Files\Autodesk\Revit $VersaoRevit")) {
    Write-Host "Aviso: não encontrei 'C:\Program Files\Autodesk\Revit $VersaoRevit'. Instalando assim mesmo." -ForegroundColor Yellow
}

try {
    # arquivos baixados da internet/e-mail vêm "bloqueados" pelo Windows
    Get-ChildItem $PSScriptRoot -Recurse -File | Unblock-File -ErrorAction SilentlyContinue

    # remove a versão anterior (as configurações do usuário ficam em %AppData%\Cassol e são mantidas)
    if (Test-Path $destino) { Remove-Item (Join-Path $destino "*") -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $destino | Out-Null

    Get-ChildItem $origem -File | Where-Object { $_.Extension -ne ".addin" } | Copy-Item -Destination $destino -Force
    Copy-Item (Join-Path $origem "Cassol.Dimensionamento.addin") -Destination $addins -Force
}
catch {
    Write-Host "ERRO ao copiar: $_" -ForegroundColor Red
    Write-Host "Confira se o Revit está fechado e tente de novo." -ForegroundColor Red
    exit 1
}

Write-Host "Instalado em: $addins" -ForegroundColor Green
Write-Host "Abra o Revit ${VersaoRevit}: aba 'Cassol'. Na 1a vez o Revit pergunta se carrega o add-in -> 'Sempre carregar'." -ForegroundColor Green
exit 0
