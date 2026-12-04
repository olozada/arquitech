# Mejora 14 – Operaciones móviles rechazadas visibles en la web

> Documento para **Cursor**. Alcance: consulta y pantalla web sobre la tabla existente `OperacionesMovil`. Sin cambios al contrato móvil.
> Objetivo: que un cobro o una recepción hechos en obra y rechazados al sincronizar (acta cerrada, conflicto, permiso) no dependan de que el usuario mire "Pendientes" en su celular.

| Severidad | Falla | Archivos |
| --- | --- | --- |
| Media | El rechazo queda solo en el celular; en el servidor se guarda en `OperacionesMovil.ResultadoJson` y se registra en el log con conteos, pero nadie lo ve | `Infrastructure/Movil/SincronizadorMovil.cs`, controlador nuevo, frontend |

## Hoy

`SincronizadorMovil` guarda cada operación con su `ResultadoJson` (`Aplicada | Rechazada | Conflicto`, mensaje) y escribe en el log: `"Aplicadas {Aplicadas}, rechazadas {Rechazadas}, conflictos {Conflictos}"`.

## Debe ser

### Datos

Para consultar sin deserializar JSON, agregar a `OperacionMovil` columnas `Estado varchar(20)`, `Mensaje nvarchar(300)`, `Tipo varchar(40)`, `NumeroActa int NULL`, `OrdenCompraId int NULL`, `AtendidaPorId int NULL`, `AtendidaEn datetime2 NULL`, `NotaAtencion nvarchar(300) NULL`, llenadas en el mismo punto donde hoy se escribe `ResultadoJson`. Índice `(Estado, AtendidaEn)`.

Migración `OperacionMovilEstado` con script que llena `Estado`, `Mensaje` y `Tipo` desde `ResultadoJson` de las filas existentes (`JSON_VALUE`).

### API

| Método | Ruta | Política |
| --- | --- | --- |
| GET | `/api/movil/operaciones-rechazadas?desde&hasta&usuarioId&tipo&atendidas&pagina&tamano` | `SoloAdministrador` |
| POST | `/api/movil/operaciones-rechazadas/{id}/atender` `{ nota }` | `SoloAdministrador` |

Respuesta por fila: fecha, usuario y perfil, dispositivo, tipo de operación, acta u OC, mensaje del servidor y **el contenido de la operación** (concepto, cantidad, precio; para recepciones, insumo y cantidades) leído del JSON guardado. Para el Almacenista no hay precios que mostrar (la operación no los lleva).

### Frontend

Página "Sincronización móvil" en el menú del administrador (id de menú que continúe la numeración; revisar `SemillaInicial` y el riesgo 6 de `docs/MPSI_FASE0.md`: los ids ≤ 34 están tomados). Lista filtrable, detalle de la operación y botón "Marcar atendida" con nota. El tablero muestra el contador de no atendidas.

### Reglas

- "Atender" no reaplica la operación: el administrador corrige por la vía normal (reabrir acta, crear línea, ajustar recepción) y deja la nota.
- Solo `Rechazada` y `Conflicto` entran a la lista.

## Pruebas

`SincronizacionMovilTests`: una operación rechazada guarda `Estado`, `Mensaje`, `Tipo` y `NumeroActa`. Controlador: filtro, paginación, 403 para perfiles no administradores, atender guarda quién y cuándo. Frontend: lista y acción.

## Criterios de aceptación

- [ ] Todo rechazo de sincronización aparece en la web con lo que el usuario intentó registrar.
- [ ] El administrador lo marca atendido con nota.
- [ ] `verificar` en verde.
