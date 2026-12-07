# Mejora 12 – Tolerancia absoluta por línea en el cruce

> Documento para **Cursor**. Alcance: `CruceFactura` y parámetros de compras.
> Objetivo: que diferencias de centavos (redondeo de facturas electrónicas) no manden facturas a "Con diferencias" cuando la tolerancia porcentual es 0 %.

| Severidad | Falla | Archivos |
| --- | --- | --- |
| Baja | La línea solo tolera un porcentaje (`toleranciaPrecioPct`, hoy 0). La tolerancia de redondeo existe pero solo para los **totales** del documento | `Application/Compras/CruceFactura.cs`, `Infrastructure/Compras/ParametroComprasServicio.cs`, `FacturaServicio.cs` (llamada al cruce), pantalla de parámetros |

## Hoy

```csharp
// CruceFactura
var limite = Math.Abs(loc.PrecioPactado) * toleranciaPrecioPct / 100m;
// ParametroComprasServicio.ToleranciasAsync → (Precio, Redondeo); Redondeo se usa solo en TotalCuadra
```

## Debe ser

Nuevo parámetro `ToleranciaPrecioValor` (pesos por unidad, inicial `0`, rango 0–100.000). El límite por línea es el **mayor** de los dos:

```csharp
var limite = Math.Max(
    Math.Abs(loc.PrecioPactado) * toleranciaPrecioPct / 100m,
    toleranciaPrecioValor);
```

- `ToleranciasAsync` devuelve `(Precio, PrecioValor, Redondeo)`.
- La factura guarda la tolerancia usada: hoy `ToleranciaAplicada` es un decimal; agregar `ToleranciaAplicadaValor` para que el cruce sea reproducible.
- Pantalla de parámetros: campo nuevo con ayuda "Diferencia de precio por unidad que se acepta sin revisión, además del porcentaje".
- Antes de fijar el valor en producción: correr en QA el cruce de las facturas electrónicas existentes con valores 0, 1, 10 y 100 y anotar cuántas cambian de estado (tabla en `docs/GUIA_QA_COMPRAS.md`).

## Migración

`ToleranciaPrecioValor`: fila de parámetro en la semilla y columna `Facturas.ToleranciaAplicadaValor decimal(18,2) NULL`.

## Pruebas (`CruceFacturaTests`)

- Diferencia de $0,40 con 0 % y $1 → `Ok`.
- Diferencia de $5 con 0 % y $1 → `DiferenciaPrecio`.
- 1 % sobre $1.000 y valor $5 → límite $10.
- Facturas ya cruzadas no cambian hasta que se vuelvan a cruzar.

## Criterios de aceptación

- [ ] La tolerancia absoluta es configurable y se guarda en cada factura cruzada.
- [ ] Con valor 0 el comportamiento es idéntico al actual.
- [ ] `verificar` en verde.
- [x] La web muestra el parámetro con validación 0–100.000, la ayuda junto al porcentaje y el umbral, y en la factura el texto de tolerancia aplicada (solo % si `toleranciaAplicadaValor` es null). `toleranciaPrecio.test.ts`.
