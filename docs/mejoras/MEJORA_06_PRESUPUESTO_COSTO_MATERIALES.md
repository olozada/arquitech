# Mejora 06 – Regla única de costo de materiales

> Documento para **Cursor**. **No implementar hasta que la sección "Decisiones abiertas" tenga respuesta.** Requiere la Mejora 01 (solo líneas aprobadas cuentan).
> Leer `Infrastructure/Presupuestos/SeguimientoPresupuesto.cs`, `Infrastructure/Dashboard/MetricasDashboard.cs`, `docs/MODULO_COMPRAS.md §8`.
> Objetivo: que el costo real de una obra salga de una sola regla, sin contar el material dos veces ni dejarlo por fuera.

## Hoy

| Fuente de costo | Dónde vive | ¿Liga presupuesto? | ¿Entra al seguimiento? |
| --- | --- | --- | --- |
| Línea de acta (`ActaDetalle`) con o sin `InsumoId` | Actas | `PresupuestoItemId` opcional | **Sí** (`SeguimientoPresupuesto` ~35, ~82, ~158) |
| Línea de factura Conciliada/Aprobada (`FacturaDetalle`) | Compras | Indirecto: `OrdenCompraDetalleId → OrdenCompraDetalle.PresupuestoItemId` | **No** |

`PresupuestoItem` ya separa `ValorMaterialUnitario` y `ValorManoObraUnitario`, pero el seguimiento compara la suma de ambos contra lo ejecutado en actas.

Consecuencias:
- Si el material se compra por OC **y** el contratista lo cobra en el acta (concepto de suministro con insumo), se cuenta dos veces en el tablero.
- Si el material solo se compra por OC, el seguimiento muestra la obra **más barata** de lo que va.

## Propuesta (opción A, recomendada)

**Material = compras; mano de obra y actividades = actas.**

1. Seguimiento por ítem con dos columnas de ejecutado:
   - **Material ejecutado** = Σ `FacturaDetalle.Subtotal` de facturas `Conciliada | Aprobada` cuya línea de OC tiene ese `PresupuestoItemId`. Se compara con `Cantidad × ValorMaterialUnitario`.
   - **Mano de obra ejecutada** = Σ subtotal de líneas de acta aprobadas del ítem. Se compara con `Cantidad × ValorManoObraUnitario`.
   - Avance físico: sigue saliendo de la cantidad en actas.
   - La proyección al cierre se calcula por separado para material y mano de obra y se suma.
2. Compras sin `PresupuestoItemId` en una obra con presupuesto aprobado → "Material no presupuestado" (nueva alerta **A9**, misma forma que A8).
3. Doble cobro: nueva alerta **A10** cuando en la misma obra y periodo hay línea de acta aprobada con `InsumoId` de tipo Material **y** factura conciliada del mismo insumo. Impacto = el menor de los dos valores.
4. Tablero: el KPI de costo total = mano de obra (actas) + material (compras conciliadas/aprobadas). Mostrar el desglose.

## Archivos

| Archivo | Cambio |
| --- | --- |
| `Infrastructure/Presupuestos/SeguimientoPresupuesto.cs` | Columnas material / mano de obra; consulta de facturas por `PresupuestoItemId` de la OC |
| `Application/Presupuestos/ContratosPresupuesto.cs` | DTO de seguimiento con los campos nuevos (C1) |
| `Infrastructure/Dashboard/MetricasDashboard.cs`, `AlertasDashboard.cs`, `Application/Dashboard/ReglasAlertas.cs` | KPI de costo combinado, A9, A10 |
| `frontend/src/presupuesto` (seguimiento) y `src/dashboard` | Columnas y alertas nuevas |
| `docs/ARQUITECTURA.md` | Sección "Costo de obra" con la regla elegida |

Sin migración si se elige A (los campos ya existen).

## Pruebas

- `SeguimientoPresupuestoTests.Material_SaleDeFacturasConciliadas`, `..._FacturaRechazadaNoCuenta`, `..._ManoObra_SaleDeActasAprobadas`.
- `ReglasAlertasTests.A9_CompraSinItem`, `A10_DobleCobroMaterial`.
- `DashboardServicioTests.CostoTotal_SumaAmbasFuentes`.

## Decisiones abiertas (bloqueantes)

1. ¿Opción **A** (material por compras, MO por actas), **B** (todo por actas; compras solo controla al proveedor) o **C** (todo lo que tenga ítem de presupuesto, venga de donde venga, con A10 como control)?
2. ¿Hay obras donde el **contratista** suministra el material y lo cobra en el acta? Si sí, la opción A necesita una marca por concepto: "suministro del contratista" cuenta en actas.
3. ¿El costo de material se reconoce con la **factura** (propuesto) o con la **recepción** conforme valorizada al precio pactado?

## Criterios de aceptación

- [ ] La regla elegida está escrita en `docs/ARQUITECTURA.md`.
- [ ] Ningún peso se cuenta dos veces en el tablero (prueba A10).
- [ ] El seguimiento muestra material y mano de obra por separado.
- [ ] `verificar` en verde.
