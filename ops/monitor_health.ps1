<#
.SYNOPSIS
  Comprueba /api/health/ready y envía un correo si la respuesta no es HTTP 200.
.DESCRIPTION
  Pensado para una tarea programada de Windows cada 5 minutos.
  La URL y los datos del correo salen de variables de entorno. No hay valores en este archivo.

  ARQUITECTOS_HEALTH_URL    URL completa (obligatoria)
  ARQUITECTOS_ALERTA_SMTP   servidor SMTP (obligatorio para avisar)
  ARQUITECTOS_ALERTA_PUERTO puerto SMTP; si falta, 25
  ARQUITECTOS_ALERTA_DE     remitente (obligatorio para avisar)
  ARQUITECTOS_ALERTA_PARA   destinatario (obligatorio para avisar)
  ARQUITECTOS_ALERTA_USUARIO usuario SMTP, solo si el servidor lo exige
  ARQUITECTOS_ALERTA_CLAVE  clave SMTP, solo si el servidor lo exige
#>
$ErrorActionPreference = 'Stop'

$url = $env:ARQUITECTOS_HEALTH_URL
if ([string]::IsNullOrWhiteSpace($url)) {
    Write-Error 'Falta la variable de entorno ARQUITECTOS_HEALTH_URL.'
    exit 2
}

$codigo = 0
try {
    $respuesta = Invoke-WebRequest -Uri $url -Method Get -UseBasicParsing -TimeoutSec 30
    $codigo = [int]$respuesta.StatusCode
}
catch {
    $http = $_.Exception.Response
    if ($null -ne $http -and $null -ne $http.StatusCode) {
        $codigo = [int]$http.StatusCode
    }
}

if ($codigo -eq 200) {
    exit 0
}

$smtp = $env:ARQUITECTOS_ALERTA_SMTP
$de = $env:ARQUITECTOS_ALERTA_DE
$para = $env:ARQUITECTOS_ALERTA_PARA
if ([string]::IsNullOrWhiteSpace($smtp) -or [string]::IsNullOrWhiteSpace($de) -or [string]::IsNullOrWhiteSpace($para)) {
    Write-Error "La comprobación respondió $codigo y faltan ARQUITECTOS_ALERTA_SMTP, ARQUITECTOS_ALERTA_DE o ARQUITECTOS_ALERTA_PARA."
    exit 1
}

$puerto = 25
if (-not [string]::IsNullOrWhiteSpace($env:ARQUITECTOS_ALERTA_PUERTO)) {
    $puerto = [int]$env:ARQUITECTOS_ALERTA_PUERTO
}

$mensaje = New-Object System.Net.Mail.MailMessage($de, $para)
$mensaje.Subject = 'Arquitectos: /api/health/ready no respondió 200'
$mensaje.Body = "La comprobación devolvió el código $codigo. Se esperaba 200. Fecha UTC: $([DateTime]::UtcNow.ToString('o'))."

$cliente = New-Object System.Net.Mail.SmtpClient($smtp, $puerto)
$usuario = $env:ARQUITECTOS_ALERTA_USUARIO
if (-not [string]::IsNullOrWhiteSpace($usuario)) {
    $cliente.Credentials = New-Object System.Net.NetworkCredential($usuario, $env:ARQUITECTOS_ALERTA_CLAVE)
    $cliente.EnableSsl = $true
}

$cliente.Send($mensaje)
exit 1
