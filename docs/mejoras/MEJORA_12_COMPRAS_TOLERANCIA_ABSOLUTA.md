# Mejora 12 – Tolerancia absoluta por línea en el cruce

> Documento para **Cursor**. Alcance: `CruceFactura` y parámetros de compras.
> Objetivo: que diferencias de centavos (redondeo de facturas electrónicas) no manden facturas a "Con diferencias" cuando la tolerancia porcentual es 0 %.

| Severidad | Falla | Archivos |
| --- | --- | --- |
| Baja | La línea solo tolera un porcentaje (`toleranciaPrecioPct`, hoy 0). La tolerancia de redondeo existe pero solo para los **totales** del documento | `Application/Compras/CruceFactura.cs`, `Infrastructure/Compras/ParametroComprasServicio.cs`, `FacturaServicio.cs` (llamada al cruce), pantalla de parámetros |

## Decisiones de implementación

1. **Valor inicial** de `ToleranciaPrecioValor` = `0` (comportamiento idéntico al actual hasta que el administrador lo cambie).
2. El **límite por línea** es el mayor entre porcentaje y valor absoluto: `max(|PrecioPactado| × pct/100, ToleranciaPrecioValor)`.
3. Las **facturas ya cruzadas** no cambian hasta que se vuelvan a cruzar (`ToleranciaAplicada` y `ToleranciaAplicadaValor` se fijan en cada ejecución de cruce).

## Comportamiento

```csharp
var limite = Math.Max(
    Math.Abs(loc.PrecioPactado) * toleranciaPrecioPct / 100m,
    toleranciaPrecioValor);
```

- `ToleranciasAsync` devuelve `(Precio, PrecioValor, Redondeo)`.
- `Factura.ToleranciaAplicada` (porcentaje) y `Factura.ToleranciaAplicadaValor` (pesos/unidad).
- Pantalla de parámetros: ayuda «Diferencia de precio por unidad que se acepta sin revisión, además del porcentaje».
- QA: `docs/GUIA_QA_COMPRAS.md` (sección «Tolerancia absoluta»).

## Migración

`ToleranciaPrecioValor`: fila de parámetro y columna `Facturas.ToleranciaAplicadaValor decimal(18,2) NULL` (migración `ToleranciaPrecioValor`).

## Pruebas

| Caso | Prueba |
| --- | --- |
| $0,40 con 0 % y $1 → Ok | `CruceFacturaTests.Diferencia_de_cuarenta_centavos_con_un_peso_tolerado_QuedaOk` |
| $5 con 0 % y $1 → DiferenciaPrecio | `CruceFacturaTests.Diferencia_de_cinco_pesos_con_tolerancia_de_uno_MarcaDiferenciaPrecio` |
| 1 % / $1.000 y $5 → límite $10 | `CruceFacturaTests.UnPorCiento_sobre_mil_supera_tolerancia_absoluta_de_cinco` |
| 0 % y 0 valor | `CruceFacturaTests.Cero_por_ciento_y_cero_valor_se_comporta_como_antes` |
| Persistencia en cruce | `FacturaServicioTests.CruzarAsync_guarda_tolerancia_aplicada_y_valor` |
| Re-cruce nota parcial | `NotaCreditoServicioTests.Nota_parcial_re_cruce_guarda_tolerancia_valor_vigente` |
| Parámetro inválido | `ParametroComprasServicioTests.ToleranciaPrecioValor_rechaza_valores_fuera_de_rango` |
| Sin re-cruce automático | `ParametroComprasServicioTests.Una_factura_conciliada_no_cambia_al_mover_la_tolerancia` |

## Criterios de aceptación

- [x] La tolerancia absoluta es configurable y se guarda en cada factura cruzada (backend).
- [x] Con valor 0 el comportamiento es idéntico al actual (backend).
- [x] `verificar` en verde (backend).
- [x] La web muestra el parámetro con validación 0–100.000, la ayuda junto al porcentaje y el umbral, y en la factura el texto de tolerancia aplicada (solo % si `toleranciaAplicadaValor` es null). `toleranciaPrecio.test.ts`.