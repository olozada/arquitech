---
name: cambio-contrato-movil
description: Cambia la sincronización o el paquete de la app móvil manteniendo alineados servidor y Flutter (esquema SQL en dos copias, versión de esquema, versión mínima de app, fixtures y modelos C#/Dart). Usar al tocar SincronizacionMovil, GeneradorPaqueteMovil, esquema_movil_v*.sql o lib/sincronizacion.
paths: backend/src/Arquitectos.Infrastructure/Movil/**, backend/src/Arquitectos.Application/Movil/**, movil/lib/sincronizacion/**, movil/lib/core/db/**, movil/assets/**
---

# Cambio en el contrato móvil

## 1. Clasificar el cambio (ver `docs/CONTRATOS.md` §C2)
| Cambio | Versión |
| --- | --- |
| Campo opcional nuevo en solicitud o respuesta de sincronización | Igual |
| Tipo de operación nuevo | Igual (el servidor rechaza lo que no conoce) |
| Columna o tabla nueva o cambiada en el paquete, campo obligatorio, renombre, cambio de tipo | **Nueva versión de esquema** |

## 2. Si es nueva versión de esquema (vN → vN+1)
1. Copia `esquema_movil_vN.sql` a `esquema_movil_vN+1.sql` en **las dos** ubicaciones y aplica el cambio en ambas, idéntico:
   - `backend/src/Arquitectos.Infrastructure/Movil/`
   - `movil/assets/`
2. Borra las vN. Actualiza `EsquemaPaqueteMovil.Recurso`, el `.csproj` (recurso embebido), `pubspec.yaml` (`assets`) y las constantes de versión de esquema en servidor y app.
3. Sube la versión mínima de app en `appsettings.json` (sección `Movil`) y `version` en `pubspec.yaml` a la misma versión.
4. Si la base de pendientes cambia, crea `esquema_pendientes_vN+1.sql` y migra en `PendientesDb.abrirDb` con `CREATE TABLE IF NOT EXISTS` / `ALTER TABLE` (esa base sobrevive al reemplazo del paquete; no se recrea).
5. Copia `contratos/movil/vN/` a `vN+1/` y ajusta los fixtures.

## 3. En todos los casos
1. Modelo C# (`Application/Movil/SincronizacionMovil.cs`) y modelo Dart (`movil/lib/sincronizacion/modelos.dart`) cambian en el mismo commit.
2. Fixture en `contratos/movil/vN/` con el campo nuevo, con valor.
3. La lógica de negocio reutiliza el servicio web; el sincronizador solo traduce.
4. Sin precios en lo que recibe el Almacenista.

## 4. Verificar
```bash
node .cursor/skills/cambio-contrato-movil/scripts/verificar-contrato-movil.mjs
dotnet test backend --configuration Release --filter "FullyQualifiedName~Movil|FullyQualifiedName~Contrato"
cd movil && dart format . && flutter analyze && flutter test
```
Reporta la versión de esquema y la versión mínima de app resultantes.
