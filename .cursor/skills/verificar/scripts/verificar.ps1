<#
.SYNOPSIS
  Verificación única de Arquitectos: compila, prueba y analiza backend, frontend y móvil.
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File .cursor/skills/verificar/scripts/verificar.ps1 -Backend -Filtro Compras
  powershell -ExecutionPolicy Bypass -File .cursor/skills/verificar/scripts/verificar.ps1 -Todo
#>
param(
  [switch]$Backend,
  [switch]$Frontend,
  [switch]$Movil,
  [switch]$Todo,
  [string]$Filtro = ''
)

$ErrorActionPreference = 'Stop'
$raiz = (git rev-parse --show-toplevel 2>$null)
if (-not $raiz) { $raiz = (Get-Location).Path }
Set-Location $raiz

if ($Todo) { $Backend = $true; $Frontend = $true; $Movil = $true }
if (-not ($Backend -or $Frontend -or $Movil)) {
  Write-Host 'Indique -Backend, -Frontend, -Movil o -Todo.' -ForegroundColor Yellow
  exit 2
}

$resultados = New-Object System.Collections.Generic.List[object]

function Paso([string]$nombre, [string]$carpeta, [string]$comando) {
  $inicio = Get-Date
  Push-Location (Join-Path $raiz $carpeta)
  $prefAnterior = $ErrorActionPreference
  $ErrorActionPreference = 'Continue'
  try {
    $global:LASTEXITCODE = 0
    $salida = Invoke-Expression "$comando 2>&1" | ForEach-Object { "$_" }
    $codigo = $LASTEXITCODE
  } catch {
    $salida = @("$_")
    $codigo = 1
  } finally {
    $ErrorActionPreference = $prefAnterior
    Pop-Location
  }
  $segundos = [math]::Round(((Get-Date) - $inicio).TotalSeconds, 1)
  $ok = ($codigo -eq 0)
  $resultados.Add([pscustomobject]@{ Paso = $nombre; Resultado = $(if ($ok) { 'OK' } else { 'FALLA' }); Segundos = $segundos; Comando = "cd $carpeta; $comando" })
  if (-not $ok) {
    Write-Host "`n=== FALLA: $nombre ===" -ForegroundColor Red
    $errores = $salida | Where-Object { $_ -match '(error|Error|ERROR|FAIL|Failed|failed|Exception)' } | Select-Object -First 40
    if (-not $errores) { $errores = $salida | Select-Object -Last 40 }
    $errores | ForEach-Object { Write-Host $_ }
    Resumen
    exit 1
  }
}

function Resumen {
  Write-Host "`n=== RESUMEN ===" -ForegroundColor Cyan
  $resultados | Format-Table Paso, Resultado, Segundos -AutoSize | Out-String | Write-Host
  $falla = $resultados | Where-Object Resultado -eq 'FALLA' | Select-Object -First 1
  if ($falla) { Write-Host "Repetir solo el paso: $($falla.Comando)" -ForegroundColor Yellow }
}

if ($Backend) {
  Paso 'backend: build' '.' 'dotnet build backend --configuration Release --nologo -v q'
  if ($Filtro) {
    Paso "backend: pruebas $Filtro" '.' "dotnet test backend --configuration Release --no-build --nologo -v q --filter FullyQualifiedName~$Filtro"
  }
  Paso 'backend: pruebas' '.' 'dotnet test backend --configuration Release --no-build --nologo -v q --filter FullyQualifiedName!~VolumenAlertasTests'
  Paso 'backend: migraciones' '.' 'dotnet-ef migrations has-pending-model-changes -p backend/src/Arquitectos.Infrastructure -s backend/src/Arquitectos.Api --configuration Release --no-build'
}

if ($Frontend) {
  if ($Backend) {
    Paso 'frontend: tipos de API' 'frontend' 'npm run api:tipos'
  }
  Paso 'frontend: lint' 'frontend' 'npm run lint'
  Paso 'frontend: build' 'frontend' 'npm run build'
  Paso 'frontend: pruebas' 'frontend' 'npm test'
}

if ($Movil) {
  if (Test-Path (Join-Path $raiz '.cursor/skills/cambio-contrato-movil/scripts/verificar-contrato-movil.mjs')) {
    Paso 'movil: contrato' '.' 'node .cursor/skills/cambio-contrato-movil/scripts/verificar-contrato-movil.mjs'
  }
  Paso 'movil: formato' 'movil' 'dart format --output=none --set-exit-if-changed .'
  Paso 'movil: analisis' 'movil' 'flutter analyze --no-pub'
  Paso 'movil: pruebas' 'movil' 'flutter test --no-pub'
}

Resumen
if ($Frontend -and $Backend) {
  $cambios = git status --porcelain -- frontend/src/api/esquema.ts contratos/api/openapi.json 2>$null
  if ($cambios) { Write-Host 'Aviso: los tipos de API cambiaron. Revise el diff de esquema.ts y openapi.json.' -ForegroundColor Yellow }
}
exit 0
