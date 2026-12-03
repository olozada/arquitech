<#
  Instala SqlAugur (MCP de SQL Server, solo lectura) y crea su configuracion
  en %APPDATA%\sqlaugur\appsettings.json, fuera del repositorio.

  Uso:
    powershell -ExecutionPolicy Bypass -File configurar_sqlaugur.ps1
    powershell -ExecutionPolicy Bypass -File configurar_sqlaugur.ps1 -Servidor localhost -BaseDatos ARQUITECTOS

  Que hace:
    1. Revisa que exista el runtime de .NET 10.
    2. Instala o actualiza la herramienta global SqlAugur (dotnet tool).
    3. Pide servidor, base y usuario; prueba la conexion.
    4. Revisa que el usuario NO pueda escribir (si puede, avisa y pide confirmacion).
    5. Escribe appsettings.json (respaldando el anterior) y lo deja legible solo para usted.
#>
param(
  [string]$Servidor = '',
  [string]$BaseDatos = '',
  [string]$Respaldo = ''
)

$ErrorActionPreference = 'Stop'
function Ok($m)    { Write-Host "[OK]    $m" }
function Aviso($m) { Write-Host "[AVISO] $m" -ForegroundColor Yellow }
function Falla($m) { Write-Host "[ERROR] $m" -ForegroundColor Red }

Write-Host ''
Write-Host '=== SqlAugur: MCP de SQL Server (solo lectura) ==='

# ---------- 1. .NET 10 ----------
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
  Falla '.NET no esta en el PATH. Instale el SDK o runtime de .NET 10: https://dotnet.microsoft.com/download/dotnet/10.0'
  exit 1
}
$runtimes = (& dotnet --list-runtimes) -join "`n"
if ($runtimes -notmatch 'Microsoft\.NETCore\.App 10\.') {
  Falla 'SqlAugur requiere el runtime de .NET 10 (Microsoft.NETCore.App 10.x) y no se encontro.'
  exit 1
}
Ok 'Runtime de .NET 10 disponible'

# ---------- 2. Instalar o actualizar ----------
# 'dotnet tool update -g' instala si no existe y actualiza si ya esta.
Write-Host '        Instalando/actualizando SqlAugur (dotnet tool, global)...'
$salida = & dotnet tool update -g SqlAugur 2>&1
if ($LASTEXITCODE -ne 0) {
  Falla 'No se pudo instalar SqlAugur:'
  $salida | ForEach-Object { Write-Host "        $_" }
  exit 1
}
$exe = Join-Path $env:USERPROFILE '.dotnet\tools\sqlaugur.exe'
if (-not (Test-Path $exe)) {
  Falla "No se encontro $exe despues de instalar."
  exit 1
}
Ok "SqlAugur instalado en $exe"
$rutaTools = Join-Path $env:USERPROFILE '.dotnet\tools'
$pathUsuario = [Environment]::GetEnvironmentVariable('Path', 'User') + ';' + [Environment]::GetEnvironmentVariable('Path', 'Machine')
if (($pathUsuario -split ';') -notcontains $rutaTools) {
  Aviso "$rutaTools no esta en el PATH. Cursor no encontrara 'sqlaugur'."
  Aviso "Agreguelo con: setx PATH `"%PATH%;$rutaTools`"  y reinicie Cursor."
}

# ---------- 3. Datos de conexion ----------
$dirConfig = Join-Path $env:APPDATA 'sqlaugur'
$archivo = Join-Path $dirConfig 'appsettings.json'
if (Test-Path $archivo) {
  Aviso "Ya existe $archivo"
  $r = Read-Host '        Reemplazarlo? (S/N)'
  if ($r -notmatch '^[sS]') { Ok 'Se conserva la configuracion existente.'; exit 0 }
}

Write-Host ''
Write-Host 'Datos de la base de DESARROLLO (nunca la del sitio):'
if (-not $Servidor)  { $Servidor  = Read-Host '  Servidor   [localhost]'; if (-not $Servidor) { $Servidor = 'localhost' } }
if (-not $BaseDatos) { $BaseDatos = Read-Host '  Base       [ARQUITECTOS]'; if (-not $BaseDatos) { $BaseDatos = 'ARQUITECTOS' } }

# Base de desarrollo del proyecto: ARQUITECTOS en esta maquina (o nombres terminados en _DEV/_E2E/_TEST/_QA).
$host0 = ($Servidor -split '[\\,]')[0]
$esLocal = @('localhost', '.', '(local)', '127.0.0.1', $env:COMPUTERNAME) -contains $host0.ToLower() -or $host0 -ieq $env:COMPUTERNAME
if (-not (($BaseDatos -ieq 'ARQUITECTOS' -and $esLocal) -or $BaseDatos -match '(_DEV|_E2E|_TEST|_QA)$')) {
  Aviso "'$BaseDatos' en '$Servidor' no es la base de desarrollo (ARQUITECTOS en localhost)."
  $r = Read-Host '        Escriba SI para continuar de todas formas'
  if ($r -cne 'SI') { Falla 'Cancelado.'; exit 1 }
}

[string]$usuario = Read-Host '  Usuario SQL [mcp_lectura] (escriba windows para autenticacion de Windows)'
if ($usuario -eq '') { $usuario = 'mcp_lectura' }
if ($usuario -eq 'windows') {
  Aviso 'Con autenticacion de Windows su cuenta suele tener permisos de escritura.'
  $usuario = ''
}

$builder = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
$builder.DataSource = [string]$Servidor
$builder.InitialCatalog = [string]$BaseDatos
$builder.Encrypt = $true
$builder.TrustServerCertificate = $true
$builder.ApplicationName = 'SqlAugur-MCP'
if ($usuario -ne '') {
  $seg = Read-Host "  Clave de $usuario" -AsSecureString
  $clave = [Runtime.InteropServices.Marshal]::PtrToStringBSTR([Runtime.InteropServices.Marshal]::SecureStringToBSTR($seg))
  $builder.UserID = [string]$usuario
  $builder.Password = [string]$clave
} else {
  $builder.IntegratedSecurity = $true
}
$cadena = [string]$builder.ConnectionString

# ---------- 4. Probar conexion y permisos ----------
$sql = @"
SELECT DB_NAME() AS Base,
       SUSER_SNAME() AS Login,
       IS_SRVROLEMEMBER('sysadmin') AS SysAdmin,
       IS_ROLEMEMBER('db_owner') AS DbOwner,
       IS_ROLEMEMBER('db_datawriter') AS DataWriter,
       IS_ROLEMEMBER('db_ddladmin') AS DdlAdmin,
       HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'INSERT') AS PuedeInsertar,
       HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'ALTER') AS PuedeAlterar,
       HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'SHOWPLAN') AS Showplan,
       HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'VIEW DEFINITION') AS VerDefinicion
"@
try {
  $cn = New-Object System.Data.SqlClient.SqlConnection $cadena
  $cn.Open()
  $cmd = $cn.CreateCommand(); $cmd.CommandText = $sql; $cmd.CommandTimeout = 15
  $rd = $cmd.ExecuteReader(); [void]$rd.Read()
  $p = @{}; for ($i = 0; $i -lt $rd.FieldCount; $i++) { $p[$rd.GetName($i)] = $rd.GetValue($i) }
  $rd.Close(); $cn.Close()
} catch {
  Falla "No se pudo conectar: $($_.Exception.Message)"
  Write-Host '        Revise servidor, base, usuario y clave. El script SQL para crear el usuario esta en sql\crear_usuario_mcp_lectura.sql'
  exit 1
}
Ok "Conexion a $($p.Base) como $($p.Login)"

$escribe = @()
if ($p.SysAdmin -eq 1)      { $escribe += 'sysadmin' }
if ($p.DbOwner -eq 1)       { $escribe += 'db_owner' }
if ($p.DataWriter -eq 1)    { $escribe += 'db_datawriter' }
if ($p.DdlAdmin -eq 1)      { $escribe += 'db_ddladmin' }
if ($p.PuedeInsertar -eq 1) { $escribe += 'INSERT' }
if ($p.PuedeAlterar -eq 1)  { $escribe += 'ALTER' }
if ($escribe.Count -gt 0) {
  Aviso "El login PUEDE escribir ($($escribe -join ', ')). SqlAugur filtra las consultas, pero la proteccion real es un usuario de solo lectura."
  $r = Read-Host '        Escriba SI para continuar de todas formas'
  if ($r -cne 'SI') { Falla 'Cancelado. Cree el usuario con sql\crear_usuario_mcp_lectura.sql'; exit 1 }
} else {
  Ok 'El login no tiene permisos de escritura'
}
if ($p.Showplan -ne 1)      { Aviso 'Sin SHOWPLAN: get_query_plan no va a funcionar.' }
if ($p.VerDefinicion -ne 1) { Aviso 'Sin VIEW DEFINITION: no vera el codigo de vistas y procedimientos.' }

# ---------- 5. Escribir appsettings.json ----------
New-Item -ItemType Directory -Force -Path $dirConfig | Out-Null
if (Test-Path $archivo) {
  $ts = Get-Date -Format yyyyMMdd_HHmmss
  $dest = if ($Respaldo) { Join-Path $Respaldo 'sqlaugur_appsettings.json' } else { "$archivo.$ts.bak" }
  New-Item -ItemType Directory -Force -Path (Split-Path $dest) | Out-Null
  Copy-Item $archivo $dest -Force
  Ok "Respaldo de la configuracion anterior: $dest"
}

$nombre = ($BaseDatos.ToLower() -replace '[^a-z0-9]+', '-').Trim('-')
$config = [ordered]@{
  SqlAugur = [ordered]@{
    Servers = [ordered]@{
      $nombre = [ordered]@{ ConnectionString = $cadena }
    }
  }
}
$json = $config | ConvertTo-Json -Depth 6
[IO.File]::WriteAllText($archivo, $json, (New-Object Text.UTF8Encoding $false))

# Solo el usuario actual puede leer el archivo (contiene la clave).
& icacls $archivo /inheritance:r /grant:r "$($env:USERDOMAIN)\$($env:USERNAME):(R,W)" | Out-Null
Ok "Configuracion escrita en $archivo (servidor '$nombre', solo legible por $env:USERNAME)"

Write-Host ''
Write-Host 'Siguiente: reinicie Cursor, active "sqlserver" en Settings > MCP y pruebe:'
Write-Host '  "lista los servidores de sqlserver y describe la tabla OrdenCompra"'
exit 0
