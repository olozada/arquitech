<#
.SYNOPSIS
  Copia la carpeta datos del sitio publicado hacia Almacenamiento:RutaBase sin borrar el origen.
.PARAMETER Origen
  Carpeta datos junto a la API (por defecto .\datos en el directorio actual).
.PARAMETER Destino
  Ruta absoluta de Almacenamiento:RutaBase (obligatorio).
.EXAMPLE
  .\mover_datos_publicacion.ps1 -Destino D:\ArquitectosDatos -Origen C:\inetpub\wwwroot\arquitectos\api\datos
#>
param(
    [Parameter(Mandatory = $true)]
    [string]$Destino,
    [string]$Origen = (Join-Path (Get-Location).Path 'datos')
)

$ErrorActionPreference = 'Stop'

if (-not [System.IO.Path]::IsPathRooted($Destino)) {
    throw 'Destino debe ser una ruta absoluta (la misma que Almacenamiento__RutaBase en IIS).'
}

$origenResuelto = [System.IO.Path]::GetFullPath($Origen)
$destinoResuelto = [System.IO.Path]::GetFullPath($Destino)

if (-not (Test-Path -LiteralPath $origenResuelto)) {
    Write-Host "No existe el origen $origenResuelto; nada que copiar."
    exit 0
}

New-Item -ItemType Directory -Force -Path $destinoResuelto | Out-Null

$archivos = Get-ChildItem -LiteralPath $origenResuelto -Recurse -File
$copiados = 0
$bytes = 0L

foreach ($archivo in $archivos) {
    $relativo = $archivo.FullName.Substring($origenResuelto.Length).TrimStart('\', '/')
    $destinoArchivo = Join-Path $destinoResuelto $relativo
    $carpetaDestino = Split-Path -Parent $destinoArchivo
    if (-not (Test-Path -LiteralPath $carpetaDestino)) {
        New-Item -ItemType Directory -Force -Path $carpetaDestino | Out-Null
    }
    if (-not (Test-Path -LiteralPath $destinoArchivo)) {
        Copy-Item -LiteralPath $archivo.FullName -Destination $destinoArchivo
        $copiados++
        $bytes += $archivo.Length
    }
}

Write-Host "Origen:  $origenResuelto"
Write-Host "Destino: $destinoResuelto"
Write-Host "Archivos copiados: $copiados (sin sobrescribir existentes)."
Write-Host ("Tamaño copiado: {0:N0} bytes" -f $bytes)
Write-Host 'El origen no se eliminó. Tras verificar el sitio puede retirar la carpeta datos del directorio publicado.'