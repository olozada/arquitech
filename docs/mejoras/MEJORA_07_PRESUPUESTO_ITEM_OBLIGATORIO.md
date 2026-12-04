# Mejora 07 – Ítem de presupuesto obligatorio en obras con presupuesto

> Documento para **Cursor**. Alcance: validación de línea de acta y de línea de OC.
> Objetivo: que lo ejecutado se ligue al presupuesto, y que "no presupuestado" sea una decisión explícita y no un olvido.

| Severidad | Falla | Archivos |
| --- | --- | --- |
| Media | `PresupuestoItemId` es opcional siempre; en una obra con presupuesto aprobado la línea sin ítem solo dispara A8 | `Infrastructure/Actas/ValidadorLineaActa.cs`, `Application/Actas/ContratosActa.cs`, `Domain/Entidades/Actas.cs`, `Infrastructure/Compras/OrdenCompraServicio.cs` |

## Hoy

```csharp
// ValidadorLineaActa.ValidarAsync
if (linea.PresupuestoItemId is > 0) { /* valida que sea del presupuesto aprobado de la obra */ }
// sin ítem: no valida nada
```

## Debe ser

```csharp
// LineaActaSolicitud y ActaDetalle
public bool NoPresupuestado { get; set; }
public string? MotivoNoPresupuestado { get; set; }   // nvarchar(300)
```

En `ValidadorLineaActa`, después de validar el ítem:

```csharp
var obraConPresupuesto = await context.Set<Presupuesto>().AnyAsync(
    p => p.ConstruccionId == linea.ConstruccionId && p.Estado == EstadoPresupuesto.Aprobado && !p.EsPlantilla,
    cancellationToken);

if (obraConPresupuesto && linea.PresupuestoItemId is not > 0)
{
    if (!linea.NoPresupuestado)
        return CrearActaValidador.MensajeItemPresupuestoRequerido;
        // "La obra tiene presupuesto aprobado. Seleccione el ítem o marque la línea como no presupuestada."
    if ((linea.MotivoNoPresupuestado ?? "").Trim().Length < 10)
        return CrearActaValidador.MensajeMotivoNoPresupuestado;
        // "Indique por qué la línea no está en el presupuesto."
}
```

- Si viene `PresupuestoItemId`, `NoPresupuestado` se guarda en `false` y el motivo en `null`.
- Aplicar la misma regla a `OrdenCompraDetalle` al **emitir** la OC (no al guardar el borrador), en `OrdenCompraServicio`.
- **Ayuda en pantalla:** al elegir concepto, proponer los ítems del presupuesto con ese `ConceptoId` primero.
- A8 pasa a listar solo las líneas marcadas `NoPresupuestado`, con el motivo.
- Líneas existentes: no se tocan; la validación aplica solo al crear o editar.

## Contratos

C1 y C3: campos nuevos en la línea. Verificar en `GeneradorPaqueteMovil` si el contratista recibe los ítems de presupuesto que necesita; hoy `presupuestos` va solo para el arquitecto (`docs/MOVIL.md`). Si el contratista no los tiene, el paquete debe incluirle código, descripción y unidad de los ítems de sus obras **sin valores** (costos sensibles). Esquema según `cambio-contrato-movil`.

## Migración

`LineaNoPresupuestada`: columnas en `ActaDetalles` y `OrdenCompraDetalles`.

## Pruebas

- `ValidadorLineaActa`: obra con presupuesto sin ítem y sin marca → error; con marca sin motivo → error; con motivo → ok; obra sin presupuesto → ok.
- `ComprasServicioTests.Emitir_LineaSinItemEnObraConPresupuesto_Falla`.
- `PaqueteMovilTests.Contratista_RecibeItemsSinValores`.

## Criterios de aceptación

- [ ] En obra con presupuesto aprobado ninguna línea nueva queda sin ítem o sin motivo.
- [ ] El contratista no recibe valores del presupuesto.
- [ ] `verificar` en verde.
