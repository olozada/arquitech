# Mejora 02 – Editar una línea revisada la devuelve a pendiente

> Documento para **Cursor**. Alcance: solo esta corrección. **Requiere la Mejora 01** (`Aprobado` es `bool?`).
> Objetivo: que nadie cambie cantidad o precio de una línea ya aprobada sin que el revisor la vuelva a ver.

| Severidad | Falla | Archivos |
| --- | --- | --- |
| Alta | `EditarAsync` copia cantidad y precio nuevos y la línea conserva `Aprobado = true` | `Infrastructure/Actas/OperacionesLineaActa.cs`, `LineaActaMapeo.cs`, `EditarActa.cs` |

## Hoy

```csharp
// OperacionesLineaActa.EditarAsync (~línea 93)
LineaActaMapeo.Copiar(detalle, linea);   // no toca Aprobado
Marcar(acta);
await _context.SaveChangesAsync(cancellationToken);
```

El mismo patrón está en la ruta de guardado completo de `EditarActa.cs` (`ActualizarPerfilAsync`) y en la sincronización móvil (`EditarLinea` usa `EditarAsync`).

## Debe ser

Campos que reabren la revisión: `ConstruccionId`, `ConceptoId`, `UnidadMedidaId`, `InsumoId`, `PresupuestoItemId`, `Cantidad`, `Precio`. La descripción sola **no** reabre.

```csharp
// LineaActaMapeo
public static bool CambiaValor(ActaDetalle detalle, LineaActaSolicitud linea) =>
    detalle.ConstruccionId != linea.ConstruccionId ||
    detalle.ConceptoId != linea.ConceptoId ||
    detalle.UnidadMedidaId != (linea.UnidadMedidaId is > 0 ? linea.UnidadMedidaId : null) ||
    detalle.InsumoId != (linea.InsumoId is > 0 ? linea.InsumoId : null) ||
    detalle.PresupuestoItemId != (linea.PresupuestoItemId is > 0 ? linea.PresupuestoItemId : null) ||
    detalle.Cantidad != decimal.Round(linea.Cantidad, 4, MidpointRounding.AwayFromZero) ||
    detalle.Precio != decimal.Round(linea.Precio, 2, MidpointRounding.AwayFromZero);
```

```csharp
// OperacionesLineaActa.EditarAsync, antes de Copiar
var reabre = detalle.Aprobado is not null && LineaActaMapeo.CambiaValor(detalle, linea);
if (reabre)
{
    await _auditoria.RegistrarAsync(
        "ActaDetalle", detalle.Id.ToString(), AccionAuditoria.Modificar, actor.UsuarioId,
        CambiosAuditoria.Json(
            ("Aprobado", EstadoRevisionLinea.Texto(detalle.Aprobado), "Pendiente"),
            ("Cantidad", detalle.Cantidad, linea.Cantidad),
            ("Precio", detalle.Precio, linea.Precio)),
        cancellationToken);
    detalle.Aprobado = null;
    detalle.RevisadaPorId = null;
    detalle.RevisadaEn = null;
}
LineaActaMapeo.Copiar(detalle, linea);
```

- Si `CambiosAuditoria.Json` no acepta varias tuplas, agregar la sobrecarga en el mismo cambio, con prueba.
- Una línea **rechazada** que el autor corrige también vuelve a pendiente: es la forma de "reenviar".
- Aplicar la misma regla en `EditarActa.ActualizarPerfilAsync` llamando al mismo método; no duplicar la condición.
- La respuesta de la edición (`LineaAplicadaDto`) devuelve `Aprobado = null` para que el móvil actualice su badge.

## Pruebas (`OperacionesLineaActaTests`)

- `EditarPrecio_LineaAprobada_VuelveAPendiente` y queda auditoría con precio anterior y nuevo.
- `EditarDescripcion_LineaAprobada_SigueAprobada`.
- `EditarLineaRechazada_VuelveAPendiente`.
- `SincronizacionMovilTests.EditarLinea_Aprobada_DevuelvePendiente`.

## Criterios de aceptación

- [x] Cambiar cantidad, precio, insumo, concepto, obra, unidad o ítem de presupuesto de una línea revisada la deja pendiente. La regla está en `OperacionesLineaActa.ReabrirSiCambiaValorAsync` (`LineaActaMapeo.CambiaValor`). La usan `EditarAsync` (y por ahí `ActualizarPerfilAsync` y `EditarLinea`) y el `foreach` del administrador en `ActualizarAsync`. Verificado con `EditarPrecio_LineaAprobada_VuelveAPendiente`, `EditarLineaRechazada_VuelveAPendiente`, `EditarLinea_Aprobada_DevuelvePendiente` y `AdministradorEditaPrecio_LineaAprobada_VuelveAPendiente`. La descripción no reabre: `EditarDescripcion_LineaAprobada_SigueAprobada`.
- [x] La auditoría guarda el valor anterior y el nuevo. `EditarPrecio_LineaAprobada_VuelveAPendiente` exige el precio 100 y el 150, y el texto Pendiente.
- [x] Web y móvil muestran el nuevo estado sin recargar. La web usa `reabreRevision` al guardar la línea; el móvil usa la misma regla al editar en local (`reabre_revision.dart` / cola) y confirma con `aprobado` de la respuesta al sincronizar.
- [x] `verificar` de backend en verde para la rama del administrador (`ReabrirSiCambiaValorAsync` en `ActualizarAsync`). El CI y el móvil citados antes no incluyen este cambio: hay que volver a correrlos al publicarlo. Contrato v3: `sincronizar-*-editar-linea*.json` en `ContratoMovilTests` y `contrato_movil_test.dart`. `flutter test` local: 136 pruebas OK (`movil/test/ultimo_flutter_test.txt`).
