# Remove o add-in Cassol Dimensionamento do usuário atual. Chamado pelo Desinstalar.bat.
param(
    [string]$VersaoRevit = "2025"
)

$ErrorActionPreference = "Stop"
$addins = Join-Path $env:APPDATA "Autodesk\Revit\Addins\$VersaoRevit"
$destino = Join-Path $addins "Cassol.Dimensionamento"
$manifesto = Join-Path $addins "Cassol.Dimensionamento.addin"

if (Get-Process -Name "Revit" -ErrorAction SilentlyContinue) {
    Write-Host "ERRO: o Revit está aberto. Feche o Revit e rode o Desinstalar.bat de novo." -ForegroundColor Red
    exit 1
}

if (-not (Test-Path $destino) -and -not (Test-Path $manifesto)) {
    Write-Host "O add-in não está instalado para o Revit $VersaoRevit." -ForegroundColor Yellow
    exit 0
}

try {
    if (Test-Path $manifesto) { Remove-Item $manifesto -Force }
    if (Test-Path $destino) { Remove-Item $destino -Recurse -Force }
}
catch {
    Write-Host "ERRO ao remover: $_" -ForegroundColor Red
    exit 1
}
Write-Host "Add-in removido do Revit $VersaoRevit." -ForegroundColor Green
Write-Host "(Configurações do usuário em %AppData%\Cassol\Dimensionamento foram mantidas.)"
exit 0
