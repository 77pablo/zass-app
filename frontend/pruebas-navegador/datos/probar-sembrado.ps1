# JQ-6. Prueba que sembrar-demo.sql es IDEMPOTENTE: lo corre dos veces seguidas sobre la base de
# desarrollo `zass` (127.0.0.1:5433) y compara la huella de las filas demo (huella-demo.sql).
# Sale con 0 si las dos huellas son iguales y con 1 si no (o si el sembrado falla).
#
# SOLO DESARROLLO: el sembrado mismo aborta en cualquier otra base. Este guion no lee ni pide la
# clave: usa lo que libpq ya sepa (PGPASSWORD o pgpass.conf, ver CONTRIBUIR.md). Si no la sabe,
# psql falla con «no password supplied» y no se hizo nada.
#
# Uso (PowerShell, desde la raiz del worktree):
#   powershell -NoProfile -File frontend\pruebas-navegador\datos\probar-sembrado.ps1
#   ... -Psql C:\Users\<tu-usuario>\zass-app\herramientas\pgsql\bin\psql.exe   (si psql esta en otro lado)
param(
    [string]$Psql = (Join-Path $PSScriptRoot '..\..\..\herramientas\pgsql\bin\psql.exe')
)
$ErrorActionPreference = 'Stop'

if (-not (Test-Path $Psql)) {
    $principal = Join-Path $env:USERPROFILE 'zass-app\herramientas\pgsql\bin\psql.exe'
    if (Test-Path $principal) { $Psql = $principal } else { throw "No encuentro psql.exe. Pasalo con -Psql." }
}

$sembrado = Join-Path $PSScriptRoot 'sembrar-demo.sql'
$huella = Join-Path $PSScriptRoot 'huella-demo.sql'
$base = @('-w', '-h', '127.0.0.1', '-p', '5433', '-U', 'zass', '-d', 'zass', '-X', '-v', 'ON_ERROR_STOP=1')

function Invoke-Sembrado([int]$vez) {
    Write-Host "Corrida $vez del sembrado..."
    & $Psql @base -q -f $sembrado | Out-Null
    if ($LASTEXITCODE -ne 0) { Write-Host "FALLO: el sembrado termino con codigo $LASTEXITCODE en la corrida $vez."; exit 1 }
}

function Get-Huella {
    $lineas = & $Psql @base -A -t -f $huella
    if ($LASTEXITCODE -ne 0) { Write-Host 'FALLO: no se pudo leer la huella.'; exit 1 }
    return @($lineas | Where-Object { $_ -ne '' })
}

Invoke-Sembrado 1
$primera = Get-Huella
Invoke-Sembrado 2
$segunda = Get-Huella

$distintas = Compare-Object $primera $segunda
Write-Host ''
Write-Host 'Huella (tabla, filas demo, md5):'
$primera | ForEach-Object { Write-Host "  $_" }
if ($distintas) {
    Write-Host ''
    Write-Host 'NO ES IDEMPOTENTE. Cambio entre la corrida 1 (<=) y la 2 (=>):'
    $distintas | ForEach-Object { Write-Host "  $($_.SideIndicator) $($_.InputObject)" }
    exit 1
}
Write-Host ''
Write-Host 'OK: dos corridas seguidas dejan exactamente lo mismo.'
exit 0
