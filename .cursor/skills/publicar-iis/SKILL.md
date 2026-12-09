---
name: publicar-iis
description: Prepara una publicación al servidor IIS (scripts SQL idempotentes, build de API y frontend, lista de pasos manuales). Solo se usa cuando el usuario la invoca con /publicar-iis.
disable-model-invocation: true
---

# Preparar publicación a IIS

El agente **prepara**; una persona publica. No copies archivos al servidor ni ejecutes SQL contra la base del sitio.

1. **Estado limpio:** `git status` sin cambios pendientes y rama actualizada. Si hay cambios, detente.
2. **Verificaciones completas:**
   ```bash
   dotnet test backend --configuration Release
   dotnet-ef migrations has-pending-model-changes -p backend/src/Arquitectos.Infrastructure -s backend/src/Arquitectos.Api --configuration Release
   cd frontend && npm ci && npm run lint && npm run build && npm test
   ```
3. **SQL:** identifica la última migración aplicada en el sitio (pregúntala si no está en `backend/publish/`). Genera el script idempotente desde ella hasta la última (skill `nueva-migracion`, paso 4). Lista los scripts manuales de `backend/scripts/` que deben correrse antes (duplicados, vistas, cargas iniciales) en el orden correcto.
4. **Build:**
   ```bash
   dotnet publish backend/src/Arquitectos.Api -c Release -o backend/publish/api
   cd frontend && npm run build   # base /Web/
   ```
5. **Móvil:** si cambió la versión mínima de app o el esquema del paquete, avisa que hay que publicar la app antes o al mismo tiempo que la API.
6. **Almacenamiento de archivos (`Almacenamiento:RutaBase`):**
   - Comprobar que la carpeta configurada en `Almacenamiento__RutaBase` existe y es **absoluta** (fuera de la carpeta publicada de la API).
   - Comprobar que el usuario del grupo de aplicaciones de IIS tiene permiso de **escritura** en esa carpeta.
   - Si el sitio aún tiene `datos\` junto a la API, ejecutar `mover_datos_publicacion.ps1` **antes** de copiar la nueva API (ver `docs/OPERACION.md`).
   - Confirmar que esa carpeta entra en el **respaldo de archivos** del servidor.
7. **Entrega:** una lista de pasos para quien publica:
   - respaldo de la base **y** de `Almacenamiento:RutaBase`;
   - scripts SQL en orden;
   - migrar `datos\` si aplica;
   - detener el sitio;
   - copiar `api` y `dist` conservando `appsettings.Production.json` (no sobrescribir `Almacenamiento__RutaBase` en IIS);
   - iniciar el sitio;
   - verificar `/api/health/ready` y el ingreso.

   Incluye la reversión: restaurar el respaldo y la carpeta anterior.
