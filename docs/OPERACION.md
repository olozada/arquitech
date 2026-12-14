# Operación

## Respaldos de ARQUITECTOS

La base ya se perdió una vez. Hace falta un respaldo completo cada día y un respaldo del registro de transacciones cada 15 minutos, en modo de recuperación FULL, y una copia de esos archivos fuera del servidor. Hay que probar la restauración en otra base antes de darlo por listo.

Quien opera SQL Server ejecuta estos scripts. No los corre la aplicación.

Si `WITH COMPRESSION` falla porque la edición no lo admite, quite esa palabra y deje `CHECKSUM`.

### 1. Carpeta y modo de recuperación

Cambie `D:\Respaldos\ARQUITECTOS` si el disco de datos es otro. La carpeta no debe estar en el mismo disco que los archivos de la base.

La cuenta del servicio de SQL Server necesita permiso de escritura en esa carpeta.

```sql
ALTER DATABASE [ARQUITECTOS] SET RECOVERY FULL;
```

Cree la carpeta en el servidor y haga el primer completo. A partir de ese archivo empieza la cadena de registros.

```sql
BACKUP DATABASE [ARQUITECTOS]
TO DISK = N'D:\Respaldos\ARQUITECTOS\ARQUITECTOS_full_inicial.bak'
WITH COMPRESSION, CHECKSUM, STATS = 10;

RESTORE VERIFYONLY
FROM DISK = N'D:\Respaldos\ARQUITECTOS\ARQUITECTOS_full_inicial.bak'
WITH CHECKSUM;
```

### 2. Completo diario

```sql
DECLARE @carpeta nvarchar(260) = N'D:\Respaldos\ARQUITECTOS\';
DECLARE @archivo nvarchar(400) =
    @carpeta + N'ARQUITECTOS_full_' + CONVERT(char(8), GETDATE(), 112) + N'.bak';

BACKUP DATABASE [ARQUITECTOS]
TO DISK = @archivo
WITH COMPRESSION, CHECKSUM, STATS = 10;

RESTORE VERIFYONLY FROM DISK = @archivo WITH CHECKSUM;
```

### 3. Registro cada 15 minutos

```sql
DECLARE @carpeta nvarchar(260) = N'D:\Respaldos\ARQUITECTOS\';
DECLARE @archivo nvarchar(400) =
    @carpeta + N'ARQUITECTOS_log_' +
    CONVERT(char(8), GETDATE(), 112) + N'_' +
    REPLACE(CONVERT(char(8), GETDATE(), 108), ':', '') + N'.trn';

BACKUP LOG [ARQUITECTOS]
TO DISK = @archivo
WITH COMPRESSION, CHECKSUM;
```

El registro solo es válido si existe el completo que abrió la cadena y no se ha cambiado la base a SIMPLE en medio.

### 4. Trabajos del Agente SQL Server

Ejecute esto una vez, conectado a la instancia con permiso para crear trabajos. El completo corre a las 23:00. El registro corre todo el día, cada 15 minutos.

```sql
USE msdb;

IF NOT EXISTS (SELECT 1 FROM dbo.sysjobs WHERE name = N'ARQUITECTOS completo diario')
BEGIN
    EXEC dbo.sp_add_job
        @job_name = N'ARQUITECTOS completo diario',
        @enabled = 1;

    EXEC dbo.sp_add_jobstep
        @job_name = N'ARQUITECTOS completo diario',
        @step_name = N'Respaldo completo',
        @subsystem = N'TSQL',
        @command = N'
DECLARE @carpeta nvarchar(260) = N''D:\Respaldos\ARQUITECTOS\'';
DECLARE @archivo nvarchar(400) =
    @carpeta + N''ARQUITECTOS_full_'' + CONVERT(char(8), GETDATE(), 112) + N''.bak'';
BACKUP DATABASE [ARQUITECTOS]
TO DISK = @archivo
WITH COMPRESSION, CHECKSUM, STATS = 10;
RESTORE VERIFYONLY FROM DISK = @archivo WITH CHECKSUM;',
        @database_name = N'master';

    EXEC dbo.sp_add_schedule
        @schedule_name = N'ARQUITECTOS diario 23:00',
        @freq_type = 4,
        @freq_interval = 1,
        @active_start_time = 230000;

    EXEC dbo.sp_attach_schedule
        @job_name = N'ARQUITECTOS completo diario',
        @schedule_name = N'ARQUITECTOS diario 23:00';

    EXEC dbo.sp_add_jobserver
        @job_name = N'ARQUITECTOS completo diario';
END;

IF NOT EXISTS (SELECT 1 FROM dbo.sysjobs WHERE name = N'ARQUITECTOS registro 15 min')
BEGIN
    EXEC dbo.sp_add_job
        @job_name = N'ARQUITECTOS registro 15 min',
        @enabled = 1;

    EXEC dbo.sp_add_jobstep
        @job_name = N'ARQUITECTOS registro 15 min',
        @step_name = N'Respaldo del registro',
        @subsystem = N'TSQL',
        @command = N'
DECLARE @carpeta nvarchar(260) = N''D:\Respaldos\ARQUITECTOS\'';
DECLARE @archivo nvarchar(400) =
    @carpeta + N''ARQUITECTOS_log_'' +
    CONVERT(char(8), GETDATE(), 112) + N''_'' +
    REPLACE(CONVERT(char(8), GETDATE(), 108), '':'', '''') + N''.trn'';
BACKUP LOG [ARQUITECTOS]
TO DISK = @archivo
WITH COMPRESSION, CHECKSUM;',
        @database_name = N'master';

    EXEC dbo.sp_add_schedule
        @schedule_name = N'ARQUITECTOS cada 15 minutos',
        @freq_type = 4,
        @freq_interval = 1,
        @freq_subday_type = 4,
        @freq_subday_interval = 15,
        @active_start_time = 0;

    EXEC dbo.sp_attach_schedule
        @job_name = N'ARQUITECTOS registro 15 min',
        @schedule_name = N'ARQUITECTOS cada 15 minutos';

    EXEC dbo.sp_add_jobserver
        @job_name = N'ARQUITECTOS registro 15 min';
END;
```

Revise el historial del Agente al día siguiente. Un error de permiso o de disco tiene que verse ahí, no solo en la aplicación.

### 5. Copia fuera del servidor

Un respaldo que se queda en el mismo equipo se pierde con el equipo. Copie la carpeta a otro servidor o a un disco que no esté en esta máquina. Ejemplo, en el servidor de SQL, después de cada respaldo:

```text
robocopy D:\Respaldos\ARQUITECTOS \\servidor-copias\ARQUITECTOS /E /Z /XO /R:2 /W:5
```

Cambie `\\servidor-copias\ARQUITECTOS` por la ruta real. Programe esa copia con una frecuencia que alcance a llevarse también los registros de 15 minutos.

Conserve fuera del servidor al menos 14 días de completos y todos los registros desde el completo más antiguo que todavía quiera poder restaurar.

### 6. Probar la restauración en otra base

No restaure encima de `ARQUITECTOS`. El ensayo crea `ARQUITECTOS_RESTAURACION` y al final se borra.

Anote los nombres lógicos actuales:

```sql
SELECT name, physical_name, type_desc
FROM sys.master_files
WHERE database_id = DB_ID(N'ARQUITECTOS');
```

En el archivo de respaldo pueden confirmarse así. Use el completo del día y, en orden de hora, los `.trn` posteriores.

```sql
RESTORE FILELISTONLY
FROM DISK = N'D:\Respaldos\ARQUITECTOS\ARQUITECTOS_full_AAAAMMDD.bak';
```

1. Restaure el completo sin poner la base en línea. Sustituya los nombres lógicos y las rutas de `MOVE` por los del paso anterior, apuntando a archivos nuevos.

```sql
RESTORE DATABASE [ARQUITECTOS_RESTAURACION]
FROM DISK = N'D:\Respaldos\ARQUITECTOS\ARQUITECTOS_full_AAAAMMDD.bak'
WITH MOVE N'ARQUITECTOS' TO N'D:\Datos\ARQUITECTOS_RESTAURACION.mdf',
     MOVE N'ARQUITECTOS_log' TO N'D:\Datos\ARQUITECTOS_RESTAURACION_log.ldf',
     NORECOVERY, CHECKSUM, STATS = 10;
```

2. Aplique cada registro, menos el último, con `NORECOVERY`.

```sql
RESTORE LOG [ARQUITECTOS_RESTAURACION]
FROM DISK = N'D:\Respaldos\ARQUITECTOS\ARQUITECTOS_log_AAAAMMDD_HHMMSS.trn'
WITH NORECOVERY, CHECKSUM;
```

3. El último registro deja la base lista.

```sql
RESTORE LOG [ARQUITECTOS_RESTAURACION]
FROM DISK = N'D:\Respaldos\ARQUITECTOS\ARQUITECTOS_log_AAAAMMDD_HHMMSS.trn'
WITH RECOVERY, CHECKSUM;
```

Si solo quiere comprobar el completo, use `WITH RECOVERY` en el `RESTORE DATABASE` y no aplique registros.

4. Compruebe que responde y que tiene datos. Por ejemplo:

```sql
SELECT COUNT(*) AS usuarios FROM ARQUITECTOS_RESTAURACION.dbo.Usuarios;
SELECT COUNT(*) AS actas FROM ARQUITECTOS_RESTAURACION.dbo.Actas;
```

5. Borre la base de ensayo cuando el conteo sea el esperado.

```sql
ALTER DATABASE [ARQUITECTOS_RESTAURACION] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
DROP DATABASE [ARQUITECTOS_RESTAURACION];
```

### Pendiente de quien opera el servidor

- Dejar `ARQUITECTOS` en recuperación FULL y crear los dos trabajos del Agente.
- Copiar `D:\Respaldos\ARQUITECTOS` fuera del servidor.
- Restaurar en `ARQUITECTOS_RESTAURACION`, revisar los conteos y borrar esa base.

## Archivos de la aplicación (fuera del sitio IIS)

Desde la mejora 14, el administrador consulta rechazos de sincronización móvil en la web (`/admin/sincronizacion-movil`, API `GET/POST /api/movil/operaciones-rechazadas`). El KPI **K13** del tablero muestra cuántos quedan sin atender.

Desde la mejora 16, los adjuntos de recepciones, los Excel originales de importación MPSI y los temporales de paquetes móvil **no** viven en la carpeta publicada de la API. La ruta se configura con `Almacenamiento:RutaBase`. En el servidor use una carpeta absoluta, por ejemplo `D:\ArquitectosDatos`, mediante la variable de entorno del grupo de aplicaciones **`Almacenamiento__RutaBase`**. No la escriba en `appsettings.Production.json`.

En desarrollo puede quedar `datos` relativa al directorio de la API.

### Orden al publicar la versión con rutas relativas (Mejora 16)

1. Cree la carpeta destino (p. ej. `D:\ArquitectosDatos`) y conceda **modificar** al usuario del grupo de aplicaciones de IIS.
2. Defina **`Almacenamiento__RutaBase`** en IIS apuntando a esa carpeta.
3. **Copie** el contenido actual sin borrar el origen:

```powershell
.\mover_datos_publicacion.ps1 -Destino D:\ArquitectosDatos -Origen C:\ruta\al\sitio\api\datos
```

4. **Publique la API** (aplica la migración `AdjuntosRutaRelativa`, que convierte en `Recepciones.Adjunto` las rutas absolutas antiguas a relativas cortando desde `\datos\` o `/datos/`).
5. Verifique `/api/health/ready`.
6. Abra una **recepción antigua con foto** en la web y confirme que el soporte se descarga o se ve.

Antes de publicar, en la base del sitio puede comprobar cuántas filas **no** siguen el patrón (quedarán con la ruta intacta hasta revisión manual):

```sql
SELECT COUNT(*) AS AdjuntosSinPatronDatos
FROM dbo.Recepciones
WHERE Adjunto IS NOT NULL
  AND (Adjunto LIKE '%:%' OR Adjunto LIKE '%\%')
  AND Adjunto NOT LIKE '%\datos\%'
  AND Adjunto NOT LIKE '%/datos/%';
```

### Respaldo

Incluya `Almacenamiento:RutaBase` en el **respaldo de archivos** del servidor (junto con la base de datos). Si solo se respalda la carpeta del sitio, se pierden adjuntos e importaciones MPSI.

## Checklist antes de producción de Compras

Tareas humanas de la Mejora 17 (S3–S12). No anote contraseñas, claves ni cadenas de conexión en esta tabla ni en el repositorio.

| Tarea | Responsable | Fecha | Hecho |
| --- | --- | --- | --- |
| S3. Rotar la contraseña de `arquitectos_app` y `arquitectos_migraciones` en SQL Server y actualizar la variable `ConnectionStrings__Arquitectos` en IIS | Humano | | [ ] |
| S4. Generar `Jwt__Key` nueva (64 caracteres o más) en IIS. Los usuarios móviles vuelven a iniciar sesión | Humano | | [ ] |
| S5. Pasar el sitio de `appsettings.Production.json` a variables de entorno de IIS y después borrar ese archivo del servidor (README, «Secretos en el servidor») | Humano | | [ ] |
| S6. Rotar las credenciales del sistema VB.NET (`Codigo_anterior`) y, si ya no se usa, deshabilitar su login | Humano | | [ ] |
| S8. Respaldo completo diario y registro cada 15 minutos de `ARQUITECTOS`, según este documento | Humano | | [ ] |
| S9. Restauración de prueba sobre `ARQUITECTOS_QA` y registro abajo (fecha, respaldo, duración, resultado, responsable) | Humano | | [ ] |
| S10. Incluir la carpeta `Almacenamiento:RutaBase` (Mejora 16) en el respaldo de archivos | Humano | | [ ] |
| S11. Monitoreo de `/api/health/ready` cada 5 minutos con alerta por correo. Procedimiento en la sección siguiente. Script: `ops/monitor_health.ps1` | Humano | | [ ] |
| S12. Confirmar la licencia de QuestPDF para los ingresos de Celuweb o del cliente | Humano | | [ ] |

### Registro de la restauración de prueba (S9)

| Fecha | Respaldo | Duración | Resultado | Responsable |
| --- | --- | --- | --- | --- |
| | | | | |

### S11 – Comprobación de `/api/health/ready` cada 5 minutos

`ops/monitor_health.ps1` llama la URL y, si la respuesta no es HTTP 200, envía un correo. Los datos del correo y la URL son variables de entorno del equipo. No los escriba en el repositorio.

| Variable | Uso |
| --- | --- |
| `ARQUITECTOS_HEALTH_URL` | URL completa del listo, por ejemplo `https://<sitio>/api/health/ready` |
| `ARQUITECTOS_ALERTA_SMTP` | Servidor SMTP |
| `ARQUITECTOS_ALERTA_PUERTO` | Puerto SMTP. Si falta, el script usa 25 |
| `ARQUITECTOS_ALERTA_DE` | Remitente |
| `ARQUITECTOS_ALERTA_PARA` | Destinatario |
| `ARQUITECTOS_ALERTA_USUARIO` | Usuario SMTP, solo si el servidor lo exige |
| `ARQUITECTOS_ALERTA_CLAVE` | Clave SMTP, solo si el servidor lo exige |

Defina las variables a nivel de equipo (la tarea corre como SYSTEM y no hereda las del usuario). Sustituya cada valor en el servidor; no lo copie al repositorio:

```powershell
[Environment]::SetEnvironmentVariable('ARQUITECTOS_HEALTH_URL', '<url>', 'Machine')
[Environment]::SetEnvironmentVariable('ARQUITECTOS_ALERTA_SMTP', '<smtp>', 'Machine')
[Environment]::SetEnvironmentVariable('ARQUITECTOS_ALERTA_DE', '<remitente>', 'Machine')
[Environment]::SetEnvironmentVariable('ARQUITECTOS_ALERTA_PARA', '<destinatario>', 'Machine')
```

Programe la tarea cada 5 minutos, con la ruta real del script en el servidor:

```powershell
schtasks /Create /TN "Arquitectos-Health-Ready" /SC MINUTE /MO 5 /RU SYSTEM /RL HIGHEST /TR "powershell.exe -NoProfile -ExecutionPolicy Bypass -File C:\ruta\ops\monitor_health.ps1"
```

Si cambia las variables después de crear la tarea y el script no las ve, reinicie el servicio Programador de tareas para que los procesos nuevos tomen el entorno del equipo.

## Iconos del menú

La migración `IconosLucide` cambia `MenuOpciones.Icono`: deja de guardar la clase de Font Awesome y guarda el nombre del ícono de Lucide. Aplique `backend/scripts/actualizar_local.sql` junto con la publicación del frontend nuevo. El frontend nuevo todavía dibuja el ícono si la columna conserva la clase anterior. El frontend publicado no entiende los nombres de Lucide, así que no aplique esa parte del script antes de copiar el frontend.
