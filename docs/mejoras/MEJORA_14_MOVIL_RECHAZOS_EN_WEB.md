# Mejora 14 – Operaciones móviles rechazadas visibles en la web

> Documento para **Cursor**. Alcance: consulta y pantalla web sobre la tabla existente `OperacionesMovil`. Sin cambios al contrato móvil (C2).
> Objetivo: que un cobro o una recepción hechos en obra y rechazados al sincronizar (acta cerrada, conflicto, permiso) no dependan de que el usuario mire "Pendientes" en su celular.

| Severidad | Falla | Archivos |
| --- | --- | --- |
| Media | El rechazo queda solo en el celular; en el servidor se guarda en `OperacionesMovil.ResultadoJson` y se registra en el log con conteos, pero nadie lo ve | `Infrastructure/Movil/SincronizadorMovil.cs`, controlador nuevo, frontend |

## Decisiones

1. Solo entran a la lista las operaciones con `Estado` **Rechazada** o **Conflicto** (las **Aplicada** no aparecen).
2. **Atender** no reaplica la operación: el administrador corrige por la vía normal (reabrir acta, crear línea, ajustar recepción) y deja una nota de 10–300 caracteres.
3. Para el **Almacenista** no se muestran precios en el detalle (sus operaciones no los llevan; no enriquecer desde otras tablas).

## Hoy

`SincronizadorMovil` guarda cada operación con su `ResultadoJson` (`Aplicada | Rechazada | Conflicto`, mensaje) y escribe en el log: `"Aplicadas {Aplicadas}, rechazadas {Rechazadas}, conflictos {Conflictos}"`.

## Debe ser

### Datos

Columnas en `OperacionMovil` (además de las ya existentes `Estado`, `Tipo`, `NumeroActa`): `Mensaje`, `OrdenCompraId`, `AtendidaPorId`, `AtendidaEn`, `NotaAtencion`, **`SolicitudJson`** (serialización camelCase de `OperacionMovilSolicitud` para mostrar lo que el usuario intentó registrar). Se rellenan en el mismo punto donde hoy se escribe `ResultadoJson`. Índice `(Estado, AtendidaEn)`.

Migración `OperacionMovilEstado`: backfill de filas existentes con `JSON_VALUE` sobre `ResultadoJson` (`estado`, `mensaje`) y normalización de mayúsculas; `OrdenCompraId` desde `SolicitudJson` cuando exista. Menú id **40** «Sincronización móvil» (`/admin/sincronizacion-movil`), solo administrador.

> **Nota:** los rechazos registrados **antes** de esa migración no tienen `SolicitudJson`; en la web aparecen en la lista con mensaje y datos básicos, pero el detalle de contenido muestra «Sin detalle de la operación».

### API

| Método | Ruta | Política |
| --- | --- | --- |
| GET | `/api/movil/operaciones-rechazadas?desde&hasta&usuarioId&tipo&atendidas&pagina&tamano` | `SoloAdministrador` |
| POST | `/api/movil/operaciones-rechazadas/{id}/atender` `{ nota }` | `SoloAdministrador` |

Respuesta por fila: fecha, usuario y perfil, dispositivo, tipo, acta u OC, mensaje del servidor y contenido leído de `SolicitudJson` (concepto, cantidad, precio si no es Almacenista, justificación, ítem/No presupuestado; para `RegistrarRecepcion`: insumo y cantidades conforme/rechazada, sin precios).

### Frontend (fuera de este entregable backend)

Página «Sincronización móvil» en el menú del administrador. Lista filtrable, detalle y «Marcar atendida» con nota. Tablero: KPI **K13** «Rechazos del celular sin atender».

## Pruebas

| Prueba | Archivo |
| --- | --- |
| Rechazo guarda `Estado`, `Mensaje`, `Tipo`, `NumeroActa`, `SolicitudJson`; aplicada no lista | `SincronizacionMovilTests` |
| Filtros, paginación, 403 no admin, atender, 409 segunda vez, nota corta 400 | `OperacionesRechazadasMovilTests` |
| Recepción rechazada sin precios en contenido | `OperacionesRechazadasMovilTests` |
| Backfill desde `ResultadoJson` | `OperacionesRechazadasMovilTests` |
| KPI K13 tablero | `OperacionesRechazadasMovilTests` |
| Menú id 40 sin colisión | `OperacionesRechazadasMovilTests` |

## Criterios de aceptación (backend)

- [x] Rechazos/conflictos persisten columnas denormalizadas y `SolicitudJson` al sincronizar — `SincronizacionMovilTests`
- [x] GET lista solo Rechazada/Conflicto con contenido y filtros — `OperacionesRechazadasMovilTests`
- [x] POST atender registra quién, cuándo y nota; 409 si ya atendida — `OperacionesRechazadasMovilTests`
- [x] KPI K13 en tablero (solo política Tablero = administrador) — `OperacionesRechazadasMovilTests`
- [x] Migración `OperacionMovilEstado` + menú 40 — migración + prueba menú
- [x] Pantalla web: lista filtrable, detalle y marcar atendida con nota; KPI K13 enlaza a la página. `rechazosMovil.test.ts`.
- [x] `verificar` en verde (backend)