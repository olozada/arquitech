# Mejora 08 – Nueva versión del presupuesto: reasignar líneas de acta y de OC

> Documento para **Cursor**. Alcance: `NuevaVersionAsync` y la aprobación de una versión.
> Objetivo: que al aprobar la v2 el seguimiento no pierda lo ejecutado contra la v1 y que las líneas ligadas a la v1 se puedan seguir editando.

| Severidad | Falla | Archivos |
| --- | --- | --- |
| Alta | Al aprobar la v2, la v1 pasa a `Cerrado`; las líneas de acta y de OC quedan ligadas a ítems de la v1 | `Infrastructure/Presupuestos/VersionarPresupuesto.cs`, `AprobarPresupuesto.cs`, `SeguimientoPresupuesto.cs`, `Domain/Entidades/PresupuestoModulo.cs` |

## Hoy

- `NuevaVersionAsync` copia capítulos e ítems a un presupuesto nuevo y arma un `mapa` viejo→nuevo **en memoria** que no se guarda.
- `AprobarPresupuesto.cs` (~52–63) cierra el presupuesto aprobado anterior de la misma obra.
- `SeguimientoPresupuesto` filtra líneas de acta por los ítems **de ese** presupuesto (~35): lo ejecutado contra la v1 desaparece del seguimiento de la v2.
- `ValidadorLineaActa` exige que el ítem sea de un presupuesto `Aprobado`: si el contratista edita una línea ligada a la v1 ya cerrada, la edición **falla** con `MensajePresupuesto`.

## Debe ser

### Dominio

```csharp
// PresupuestoItem
public int? ItemOrigenId { get; set; }   // ítem de la versión anterior del que se copió
public PresupuestoItem? ItemOrigen { get; set; }
```

`NuevaVersionAsync`: al crear cada `nuevo`, guardar `nuevo.ItemOrigenId = item.Id`.

### Al aprobar una versión (dentro de la misma transacción de `AprobarPresupuesto`)

```csharp
// ids viejo → nuevo de la versión que se aprueba
var mapa = await _context.Set<PresupuestoItem>()
    .Where(i => i.Capitulo.PresupuestoId == presupuesto.Id && i.ItemOrigenId != null)
    .ToDictionaryAsync(i => i.ItemOrigenId!.Value, i => i.Id, cancellationToken);

await _context.ActaDetalles
    .Where(d => d.PresupuestoItemId != null && mapa.Keys.Contains(d.PresupuestoItemId.Value))
    .ExecuteUpdateAsync(...);   // PresupuestoItemId = mapa[viejo]
// igual para OrdenCompraDetalles
```

`ExecuteUpdate` no acepta diccionarios: hacerlo por lotes agrupando por id viejo, o cargar las filas y asignar. **No** cambia `RowVersion` de la cabecera del acta; sí la de la línea (es una escritura real). Registrar una sola entrada de auditoría por presupuesto: `"Reasignadas N líneas de acta y M de OC de la v{x} a la v{y}"`.

- Ítems de la v1 **eliminados** en la v2: sus líneas quedan ligadas al ítem viejo y el seguimiento de la v2 las muestra como "Ejecutado de ítems retirados" (bloque aparte, no como no presupuestado).
- `ValidadorLineaActa`: aceptar un ítem de presupuesto `Cerrado` **solo si** la línea ya lo tenía (edición sin cambiar el ítem).

### Seguimiento

Incluye las líneas de ítems retirados, con su valor, para que el total ejecutado de la obra no baje al aprobar una versión.

## Migración

`PresupuestoItemOrigen`: columna `ItemOrigenId` (FK a sí misma, `NoAction`) e índice. Datos: no se puede reconstruir el origen de versiones existentes con certeza; intentar por `(Capitulo.Numero, Codigo)` entre versiones consecutivas de la misma obra en un script de migración, y dejar `null` lo que no case.

## Pruebas (`PresupuestoServicioTests`, `SeguimientoPresupuestoTests`)

- `NuevaVersion_GuardaItemOrigen`.
- `AprobarV2_ReasignaLineasDeActaYOC`.
- `AprobarV2_ItemRetirado_SeMuestraAparte`.
- `EditarLinea_ItemDePresupuestoCerrado_SinCambiarItem_Permitido`.
- `Seguimiento_TotalEjecutado_NoBajaAlAprobarVersion`.

## Criterios de aceptación

- [x] Aprobar una versión no hace desaparecer lo ejecutado del seguimiento. Pruebas: `Seguimiento_TotalEjecutado_NoBajaAlAprobarVersion`, `DatosPrevios_LineaEnV1ConV2Aprobada_SeReasignaYSuma`. En la web, `seguimientoTotales.test.ts` comprueba que el total visible es la suma de ítems vigentes y de «Ejecutado de ítems retirados».
- [x] Las líneas existentes se pueden editar después de aprobar la v2. Prueba: `EditarLinea_ItemDePresupuestoCerrado_SinCambiarItem_Permitido`. Si el celular envía la versión anterior de la línea, `EditarLinea_ReasignadaTrasAprobarVersion_RespondeConflicto`.
- [x] Queda auditoría de la reasignación. Prueba: `AprobarV2_ReasignaLineasDeActaYOC`.
- [x] Aprobar la v3 también mueve las líneas que seguían en la v1. Prueba: `AprobarV3_ReasignaLineasQueSeguianEnV1`.
- [x] Los datos ya aprobados se reasignan sin volver a aprobar. Migración `ReasignarLineasVersionesCerradas` y prueba `DatosPrevios_LineaEnV1ConV2Aprobada_SeReasignaYSuma`.
- [x] Ninguna línea aprobada desaparece del seguimiento aunque no se haya podido reasignar. Pruebas: `LineaNoReasignada_EnItemOrigen_SumaEnItemVigente`, `LineaNoReasignada_SinDestino_SumaEnRetirados`. El diagnóstico `LineasSinReasignar_ListaSoloVersionesCerradas` y el aviso de `seguimientoTotales.test.ts`.
- [x] `verificar` en verde. Comando: `powershell -ExecutionPolicy Bypass -File .cursor/skills/verificar/scripts/verificar.ps1 -Backend -Frontend`.
- [x] **Móvil: conflicto por reasignación y retirados visibles.** `mensaje_conflicto.dart` y `sincronizador_movil_test.dart` (conflicto → Pendientes con `conflictoReasignacionPresupuesto` y `presupuesto_item_id` del servidor). Formulario: `itemPresupuestoFueraDePaquete` + `formulario_linea_item_test.dart` («Ítem de versión anterior»). Seguimiento: `presupuesto_modelos_test.dart`, `detalle_presupuesto_seguimiento_test.dart`. Documentado en `docs/MOVIL.md`. Verificación local 2026-12-04: `cd movil && dart format --set-exit-if-changed . && flutter analyze && flutter test --concurrency=1` → format OK, analyze sin avisos, **142 pruebas OK**. Salida en `movil/test/ultimo_flutter_test.txt`. El workflow `.github/workflows/movil.yml` corre lo mismo (más `--coverage` y APK debug).
