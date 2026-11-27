<#
.SYNOPSIS
  Compila e instala a ponte MCP própria da Cassol (Cassol.RevitMcp) no Revit 2025 e instala o SDK MCP no .venv.
  Independente do add-in de dimensionamento (build.ps1) — não mexe nele.

.EXAMPLE
  .\ferramentas\revit-mcp\instalar.ps1        # com o Revit FECHADO
#>
param([string]$VersaoRevit = "2025")
$ErrorActionPreference = "Stop"
$aqui = $PSScriptRoot
$raiz = Resolve-Path (Join-Path $aqui "..\..")
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"; $env:DOTNET_NOLOGO = "1"

Write-Host "== Build Cassol.RevitMcp" -ForegroundColor Cyan
dotnet build (Join-Path $aqui "Cassol.RevitMcp\Cassol.RevitMcp.csproj") -c Release --nologo
if ($LASTEXITCODE -ne 0) { throw "Falha no build." }

$saida = Join-Path $aqui "Cassol.RevitMcp\bin\Release\net8.0-windows"
$addins = Join-Path $env:APPDATA "Autodesk\Revit\Addins\$VersaoRevit"
$destino = Join-Path $addins "Cassol.RevitMcp"
Write-Host "== Instalando em $addins" -ForegroundColor Cyan
New-Item -ItemType Directory -Force -Path $destino | Out-Null
try {
    Get-ChildItem $saida -File | Where-Object { $_.Extension -in ".dll", ".pdb", ".json" } | Copy-Item -Destination $destino -Force
    Copy-Item (Join-Path $saida "Cassol.RevitMcp.addin") -Destination $addins -Force
}
catch { throw "Não foi possível copiar (Revit aberto?). Feche o Revit e rode de novo. Detalhe: $_" }

$py = Join-Path $raiz ".venv\Scripts\python.exe"
if (-not (Test-Path $py)) { throw "Crie o .venv antes: python -m venv .venv (na raiz do projeto)" }
Write-Host "== SDK MCP no .venv" -ForegroundColor Cyan
# pip escreve avisos no stderr; no PowerShell 5.1 isso vira erro com "Stop" — vale o código de saída
$ErrorActionPreference = "Continue"
& $py -m pip install -q --disable-pip-version-check -r (Join-Path $aqui "requirements.txt") 2>$null
$codigo = $LASTEXITCODE
$ErrorActionPreference = "Stop"
if ($codigo -ne 0) { throw "Falha ao instalar o SDK MCP." }

Write-Host "OK. Abra o Revit $VersaoRevit e reinicie a sessão do Claude Code (o servidor 'cassol-revit' está no .mcp.json)." -ForegroundColor Green
