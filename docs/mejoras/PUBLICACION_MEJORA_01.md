# Publicación – Mejora 01 (línea pendiente + esquema móvil v3)

Lista para quien despliega en IIS. No ejecutar SQL ni copiar archivos al servidor desde el agente.

## Requisitos previos

- Respaldo completo de la base del sitio.
- SDK .NET 10 en la máquina de build.
- Node/npm para el frontend.

## 1. Verificar en build

```powershell
dotnet test backend --configuration Release
dotnet-ef migrations has-pending-model-changes -p backend/src/Arquitectos.Infrastructure -s backend/src/Arquitectos.Api --configuration Release
cd frontend
npm ci
npm run lint
npm run build
npm test
cd ..\movil
dart format .
flutter analyze
flutter test
```

## 2. Script SQL

Generar desde la última migración aplicada en el sitio hasta `20261204121919_ActaDetalleRevisionPendiente`:

```powershell
dotnet-ef migrations script <UltimaMigracionEnSitio> 20261204121919_ActaDetalleRevisionPendiente --idempotent -p backend/src/Arquitectos.Infrastructure -s backend/src/Arquitectos.Api -o deploy/Mejora01_ActaDetalleRevisionPendiente.sql
```

La migración pone `ActaDetalles.Aprobado` en `NULL` para líneas de actas **abiertas** que estaban en `1` (opción A del documento).

## 3. Build de artefactos

```powershell
dotnet publish backend/src/Arquitectos.Api -c Release -o backend/publish/api
cd frontend
npm run build
```

Conservar en el servidor `appsettings.Production.json` y la carpeta `datos/` (no sobrescribir adjuntos ni recepciones).

## 4. Orden en el sitio

1. Modo mantenimiento o detener el sitio.
2. Ejecutar el script SQL en la base del sitio (revisado por DBA).
3. Copiar `backend/publish/api` y el `dist` del frontend (`/Web/`).
4. Iniciar el sitio.
5. Comprobar `GET /api/health/ready` e ingreso web.

## 5. App móvil

- API exige `VersionMinimaApp` **1.2.0** y paquete esquema **v3**.
- Publicar o distribuir build **1.2.0+3** antes o junto con la API.
- Clientes en 1.1.x verán «Actualice la aplicación».

## 6. Prueba rápida

1. Contratista agrega una línea → queda **Pendiente**; no suma en tablero «costo» ni en seguimiento ejecutado.
2. Revisor aprueba → aparece en total aprobado y KPI «Por revisar» baja.
3. Móvil: misma línea con badge Pendiente y total pendiente en el acta.

## Reversión

Restaurar respaldo de base y carpetas anteriores de API y frontend. La app 1.2.0 no debe usarse contra API antigua sin v3.