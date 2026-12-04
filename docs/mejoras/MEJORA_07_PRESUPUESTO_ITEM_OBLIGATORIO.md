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
- A8 lista las líneas con `NoPresupuestado == true` mostrando el motivo. Las líneas viejas sin ítem y sin marca siguen saliendo como «sin ítem (anterior a la regla)».
- Líneas existentes: no se tocan; la validación aplica solo al crear o editar.

## Contratos

C1 y C3: campos nuevos en la línea. Verificar en `GeneradorPaqueteMovil` si el contratista recibe los ítems de presupuesto que necesita; hoy `presupuestos` va solo para el arquitecto (`docs/MOVIL.md`). Si el contratista no los tiene, el paquete debe incluirle código, descripción y unidad de los ítems de sus obras **sin valores** (costos sensibles). Esquema según `cambio-contrato-movil`.

## Migración

`LineaNoPresupuestada`: columnas en `ActaDetalles` y `OrdenCompraDetalles`.

## Pruebas

- `ValidadorLineaActa`: obra con presupuesto sin ítem y sin marca → error; con marca sin motivo → error; con motivo → ok; obra sin presupuesto → ok.
- `ComprasServicioTests.Emitir_LineaSinItemEnObraConPresupuesto_Falla`.
- `PaqueteMovilTests.Contratista_RecibeItemsSinValores`.

## Decisiones

1. Los campos del móvil van en el esquema v4. No se crea v5 y no cambia `VersionMinimaApp`.
2. Una obra tiene presupuesto si tiene uno con estado Aprobado y que no es plantilla.
3. El móvil decide la obligatoriedad con `obras_con_presupuesto`.

## Criterios de aceptación

- [x] En obra con presupuesto aprobado, crear o editar una línea sin ítem exige la marca y un motivo de al menos 10 caracteres. Con ítem, la marca queda en false y el motivo en null. La marca no reabre la revisión. `ConPresupuesto_SinItemNiMarca_Falla`, `ConPresupuesto_MarcaSinMotivo_Falla`, `ConPresupuesto_ConMotivo_Pasa`, `SinPresupuesto_SinItem_Pasa`, `EdicionDeLineaVieja_SinItem_ExigeMarcaOItem`, `ConItem_LaMarcaSeBorra_YNoReabreLaRevision`. La sincronización usa el mismo validador: `AgregarLinea_SinItemEnObraConPresupuesto_Rechazada`.
- [x] La orden de compra en borrador se guarda sin ítem. Emitirla en una obra con presupuesto falla, con mensaje por línea, si falta la marca o el motivo. `BorradorSinItem_SeGuarda`, `Emitir_LineaSinItemEnObraConPresupuesto_Falla`.
- [x] A8 muestra el motivo de la línea marcada y «sin ítem (anterior a la regla)» en la línea vieja. El seguimiento incluye el motivo. `A8_MarcadaMuestraElMotivo_YLaViejaSigueSinItem`.
- [x] El paquete trae, en una consulta y sin precio, los ítems de las obras de `construcciones` (las que el formulario móvil puede elegir), no solo las que ya tienen líneas. `obras_con_presupuesto` lista esas obras con presupuesto aprobado y no plantilla, aunque no tengan ítems. El contratista no recibe valores. `Items_SoloObrasDelUsuario_SinPrecio`, `Contratista_ObraNuevaSinLineas_RecibeSusItems`, `ObrasConPresupuesto_CoincidenConConstrucciones`.
- [x] La web exige el ítem cuando la obra tiene presupuesto, salvo la marca «No presupuestado» con motivo de 10 a 300 caracteres. Al elegir concepto, los ítems de ese concepto quedan primero. La tabla, el seguimiento y A8 muestran el motivo. La orden de compra usa el mismo control y, al emitir, marca la línea que el servidor rechaza. `itemPresupuesto.test.ts`.
- [x] La app móvil muestra la marca, el motivo y el selector de ítem. El ítem es obligatorio si la obra está en `obras_con_presupuesto`, aunque no haya ítems; con la marca exige el motivo; un ítem de versión anterior sigue válido. `formulario_linea_presupuesto_test` (incluye `obra_en_obras_con_presupuesto_sin_items_exige_la_marca`), `detalle_acta_test.la_linea_no_presupuestada_muestra_la_etiqueta_y_el_motivo`, `sincronizador_movil_test.rechazo_por_item_de_presupuesto_queda_en_Pendientes`, `contrato_movil_test`, `importador_test.el_paquete_v4_conserva_referencias_precio` e `importador_test.el_paquete_v4_conserva_obras_con_presupuesto`.
- [x] `verificar -Backend` en verde (build, pruebas, migraciones).
