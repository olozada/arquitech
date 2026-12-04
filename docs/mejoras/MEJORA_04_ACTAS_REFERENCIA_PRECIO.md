# Mejora 04 – Referencia de precio al digitar la línea

> Documento para **Cursor**. Alcance: aviso y justificación en la línea de acta. Leer `Application/Dashboard/ReglasAlertas.cs` y `OpcionesDashboard.cs`: se reutilizan las mismas referencias de A1, A2 y A6.
> Objetivo: que el sobreprecio se vea al digitar, no días después en el tablero.

| Severidad | Falla | Archivos |
| --- | --- | --- |
| Media | `ValidadorLineaActa` solo exige precio ≥ 0; el sobreprecio se detecta después con A1/A2/A6 | `Infrastructure/Actas/ValidadorLineaActa.cs`, `Application/Actas/ContratosActa.cs`, `ActasController`, `TomaActas` |

## Hoy

```csharp
// ValidadorLineaActa.ValidarAsync
if (decimal.Round(linea.Precio, 2, MidpointRounding.AwayFromZero) < 0)
    return CrearActaValidador.MensajePrecio;
```

## Debe ser

### Endpoint de referencia

`GET /api/actas/referencia-precio?construccionId&conceptoId&insumoId&presupuestoItemId&unidadMedidaId` — política `TomaActas`.

```csharp
public sealed record ReferenciaPrecioDto(
    decimal? PrecioPresupuesto,      // ValorMaterialUnitario + ValorManoObraUnitario del ítem, igual que A6 (AlertasDashboard ~239)
    decimal? PrecioMinimoLista,      // menor ProveedorMaterial.Precio activo del insumo (A2)
    decimal? PrecioPromedioReciente, // promedio de líneas aprobadas en VentanaReferenciaDias (A1), con MinObservacionesReferencia
    decimal? Referencia,             // la primera no nula en este orden: presupuesto, promedio, mínimo de lista
    decimal UmbralPct);              // UmbralDesvioPresupuestoPct si la referencia es el presupuesto; si no UmbralDesvioPrecioPct
```

Extraer el cálculo de A1, A2 y A6 a un servicio `IReferenciaPrecioServicio` en `Infrastructure/Dashboard`, usado por el endpoint **y** por `AlertasDashboard`, para que el aviso y la alerta den el mismo número.

> **Permisos:** el contratista **no** debe ver el precio presupuestado (costos sensibles, `MODULO_PRESUPUESTO.md §0.8`). Para el contratista el endpoint devuelve solo `Referencia` y `UmbralPct`, con los demás campos en `null`.

### Justificación

```csharp
// LineaActaSolicitud
public string? JustificacionPrecio { get; set; }
// ActaDetalle
public string? JustificacionPrecio { get; set; }   // nvarchar(300)
```

En `ValidadorLineaActa`, si `Referencia` existe y `Precio > Referencia × (1 + UmbralPct/100)` y `JustificacionPrecio` tiene menos de 10 caracteres → `"El precio supera la referencia en {pct:N1} %. Indique la justificación."` (constante `MensajeJustificacionPrecio` en `CrearActaValidador`).

### Frontend y móvil

- `TomaActas`: al elegir concepto/insumo/ítem se consulta la referencia; junto al precio se muestra "Ref. $X" y, si se supera, el campo de justificación en rojo.
- Móvil: el paquete agrega, por línea de presupuesto e insumo, la `Referencia` y el umbral (contrato C3). Sin conexión, el móvil valida con lo del paquete; el servidor valida de nuevo al sincronizar.
- El revisor ve la justificación y un ícono en las líneas que superaron la referencia.

## Migración

`ActaDetalleJustificacionPrecio`: columna nullable.

## Pruebas

- `ReferenciaPrecioServicioTests`: orden de prioridad, umbral, mínimo de observaciones.
- `ValidadorLineaActa`: sobre umbral sin justificación → mensaje; con justificación → ok; sin referencia → ok.
- `PoliticasAutorizacionTests`: el contratista no recibe `PrecioPresupuesto`.
- `DashboardServicioTests`: A1/A2/A6 dan el mismo resultado que antes (no regresión).

## Decisiones

1. Sobre el umbral se exige `JustificacionPrecio` de al menos 10 caracteres. No se bloquea el precio.
2. El contratista recibe solo `Referencia` y `UmbralPct`. `PrecioPresupuesto`, `PrecioMinimoLista` y `PrecioPromedioReciente` van en null. Arquitecto, revisor y administrador reciben todo.
3. Los datos de referencia del móvil se agregan al esquema v4 existente. No se crea v5, porque v4 no se ha publicado. `VersionMinimaApp` sigue en 1.3.0.

## Diferencias

- El promedio reciente y el histórico de A1 usan solo líneas con `Aprobado == true`. Una pendiente o rechazada no mueve la referencia ni la alerta.
- `ParaPaqueteAsync` no consulta por línea. Carga una vez los mínimos de lista, los precios de presupuesto de los ítems pedidos y el histórico de los conceptos en la ventana, y calcula en memoria. `MinimoListaAsync` consulta solo el insumo del endpoint.
- La web compara el umbral con enteros (`BigInt`) para no depender de la coma flotante. El precio va a centavos y la referencia a micro-unidades.

## Criterios de aceptación

- [x] La pantalla web muestra la referencia al digitar. `referenciaPrecio.test.ts`.
- [x] El móvil muestra «Ref. $X» al digitar, exige justificación de 10 a 300 caracteres solo sobre el umbral y, si el servidor rechaza la justificación, deja la operación en Pendientes con su mensaje. `referencia_precio_test`, `consultas_test.la_referencia_prioriza_el_item_y_si_no_la_combinacion`, `formulario_linea_referencia_test`, `sincronizador_movil_test.rechazo_por_justificacion_queda_en_Pendientes`, `contrato_movil_test` e `importador_test.el_paquete_v4_conserva_referencias_precio`. En el detalle, ícono si supera la referencia local y la justificación visible para el revisor (`detalle_acta_test`).
- [x] Una línea sobre el umbral no se guarda sin justificación en la API, en la edición del administrador y en la sincronización. `ValidadorLineaActaTests.Sobre_el_umbral_exige_justificacion_y_sin_referencia_no` y `SincronizacionMovilTests.AgregarLinea_sobre_el_umbral_sin_justificacion_se_rechaza`.
- [x] El contratista no ve el precio presupuestado. `PoliticasAutorizacionTests` (`ParaPerfil`) y `ReferenciaPrecioServicioTests`.
- [x] `verificar -Backend` en verde.
