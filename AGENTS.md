# Arquitectos – instrucciones para agentes

Sistema de control de obra: actas, presupuestos/APU, compras (OC → recepción → factura → cruce) y tablero.
Responde y escribe código, comentarios, mensajes y documentación **en español**.

## Estructura

| Carpeta | Qué es |
| --- | --- |
| `backend/` | .NET 10, EF Core 10, SQL Server. Capas `Domain` → `Application` → `Infrastructure` → `Api`. |
| `frontend/` | React 19 + Vite + React Query + react-bootstrap. Base publicada `/Web/`, API en `/api`. |
| `movil/` | Flutter offline-first (SQLCipher, outbox, paquete). Perfiles operativos y Almacenista. |
| `docs/` | Especificaciones vigentes. `docs/historico/` es solo referencia. |
| `Codigo_anterior/` | Sistema VB.NET viejo. **Solo lectura.** Nunca lo modifiques. |

Lee antes de tocar un módulo: `docs/ARQUITECTURA.md`, `docs/MOVIL.md`, `docs/CONTRATOS.md` y la especificación del módulo (`docs/MODULO_*.md`).

## Comandos

```bash
# Backend
dotnet build backend --configuration Release
dotnet test backend --configuration Release
dotnet-ef migrations add <Nombre> --project backend/src/Arquitectos.Infrastructure --startup-project backend/src/Arquitectos.Api --configuration Release
dotnet-ef migrations has-pending-model-changes -p backend/src/Arquitectos.Infrastructure -s backend/src/Arquitectos.Api --configuration Release

# Frontend (en frontend/)
npm run api:tipos      # regenera src/api/esquema.ts desde la API; nunca lo edites a mano
npm run lint && npm run build && npm test

# Móvil (en movil/)
dart format . && flutter analyze && flutter test
```

## Reglas que no se negocian

1. **Definición de terminado:** compila, las pruebas existentes pasan y cada cambio de comportamiento trae su prueba. Si no pudiste correr las pruebas, dilo explícitamente; no afirmes que pasan.
2. **Secretos:** no leas ni imprimas `.env`, `appsettings.Production.json` ni cadenas de conexión. No pongas claves en código, pruebas, logs ni documentos.
3. **Base de datos:** nunca ejecutes `database update`, `--reset`, `--seed-*` ni SQL de escritura contra una base que no sea la base de desarrollo (`ARQUITECTOS` en `localhost`, o una que termine en `_DEV`, `_E2E`, `_TEST` o `_QA`). Cualquier otro servidor o base se trata como el sitio. Las pruebas E2E no se corren contra la base del sitio.
4. **Migraciones:** solo incrementales. No edites ni borres una migración existente; crea una nueva.
5. **Contratos:** si cambias la API, el paquete móvil, la sincronización o una vista SQL compartida, sigue `docs/CONTRATOS.md` (versión, fixtures y pruebas de contrato en el mismo cambio).
6. **Permisos:** todo endpoint nuevo lleva política explícita. El Almacenista nunca recibe precios (API, PDF, paquete móvil, logs).
7. **Alcance:** cambia solo lo que pide la tarea. No subas versiones de paquetes fijadas en `docs/ARQUITECTURA.md` ("Versiones que se dejan quietas").
8. **Git:** no hagas `push --force`, `reset --hard` ni `clean -fd`. No hagas commit de archivos generados (`dist/`, `publish/`, `coverage/`, `*.zip`).

## Base de datos con el MCP `sqlserver` (SqlAugur)

- Para conocer el esquema real (tablas, columnas, índices, vistas, dependencias) usa el MCP `sqlserver` (`describe_table`, `get_schema_overview`, `get_object_definition`, `get_object_dependencies`) en lugar de suponer columnas.
- Solo lectura y solo contra la base de desarrollo configurada. Nunca intentes escribir con él; los cambios de esquema van por migración EF (`.cursor/rules/migraciones.mdc`).
- Consultas acotadas: `TOP`/filtros, sin `SELECT *` sobre tablas grandes. No copies datos personales de resultados a código, pruebas ni documentos.
- Antes de proponer un índice o reescribir una consulta lenta, muestra el plan con `get_query_plan`.
- Si el MCP no responde o no está configurado, dilo y sigue con `ArquitectosDbContextModelSnapshot.cs` como fuente del esquema.

## Skills del proyecto (`.cursor/skills/`)

| Skill | Cuándo |
| --- | --- |
| `planear-tarea` | Antes de una tarea de varios archivos o cuando piden un plan sin código |
| `escribir-especificacion` | Definir un módulo, flujo o corrección en `docs/` antes de programarlo |
| `implementar-especificacion` | Implementar un `docs/MODULO_*.md` o `docs/CORRECCIONES_*.md` |
| `verificar` | Antes de decir que algo está terminado (un solo comando para todo) |
| `revisar-cambios` | Revisar si lo desarrollado cumple la especificación y generar correcciones |
| `nueva-migracion` | Cambiar entidades, configuraciones EF, semilla o índices |
| `nuevo-endpoint` | Crear o cambiar una ruta `/api/*` |
| `cambio-contrato-movil` | Tocar sincronización, paquete o esquema móvil |
| `probar-en-navegador` | Probar un flujo web como usuario con Playwright, contra la base de desarrollo |
| `investigar-falla-ci` | Un workflow de GitHub Actions quedó en rojo |
| `diagnosticar-sincronizacion-movil` | Algo del celular no llegó, no se ve o pide actualizar |
| `actualizar-paquetes` | Vulnerabilidades o actualización de NuGet, npm o pub |
| `actualizar-documentacion` | Al cerrar un cambio, o si un documento contradice el código |
| `publicar-iis` | Solo con `/publicar-iis`: preparar una publicación |

Si una especificación contradice el código, detente y reporta la diferencia antes de inventar una solución.
