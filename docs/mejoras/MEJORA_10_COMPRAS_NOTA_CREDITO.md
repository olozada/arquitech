# Mejora 10 – Nota crédito para facturas rechazadas

> Documento para **Cursor**. Extiende el paso 4–5 de `docs/MODULO_COMPRAS.md`.
> Objetivo: que una factura rechazada no quede abierta para siempre: se cierra cuando llega la nota crédito del proveedor (o una factura de reemplazo).

| Severidad | Falla | Archivos |
| --- | --- | --- |
| Media | `RechazarAsync` deja la factura `Rechazada` "pidiendo nota crédito", pero la nota crédito no existe en el modelo | `Domain/Entidades/Facturas.cs`, `Compras.cs`, `Infrastructure/Facturas/FacturaServicio.cs`, `Compras/FacturaElectronicaServicio.cs`, `FacturasController`, `TomaFacturas` |

## 0. Resumen funcional

```
Factura ConDiferencias ──rechazar──► Rechazada (pendiente de soporte)
                                         │
             ┌───────────────────────────┼───────────────────────────┐
     nota crédito total          nota crédito parcial          factura de reemplazo
             │                           │                           │
   Rechazada · Anulada          vuelve a cruce con valores     Rechazada · Reemplazada
                                neto (factura − nota)          (la nueva entra al cruce)
```

## 1. Dominio

```csharp
public enum SoporteRechazo : byte { Pendiente = 1, NotaCreditoTotal = 2, NotaCreditoParcial = 3, Reemplazada = 4 }

// Factura
public SoporteRechazo? SoporteRechazo { get; set; }      // solo si Estado == Rechazada
public int? ReemplazadaPorFacturaId { get; set; }

public class NotaCredito
{
    public int Id { get; set; }
    public int FacturaId { get; set; }
    public string Numero { get; set; } = "";
    public DateOnly Fecha { get; set; }
    public string? Cufe { get; set; }                        // único si viene
    public OrigenFactura Origen { get; set; }
    public decimal Subtotal { get; set; }
    public decimal Iva { get; set; }
    public decimal Total { get; set; }
    public DateTime FechaRegistro { get; set; }
    public int UsuarioRegistroId { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public Factura Factura { get; set; } = null!;
    public ICollection<NotaCreditoDetalle> Detalles { get; set; } = [];
}

public class NotaCreditoDetalle
{
    public int Id { get; set; }
    public int NotaCreditoId { get; set; }
    public int FacturaDetalleId { get; set; }
    public decimal Cantidad { get; set; }                  // ≥ 0
    public decimal Valor { get; set; }                     // ≥ 0, ajuste de precio
}
```

## 2. Reglas

- Al rechazar: `SoporteRechazo = Pendiente`.
- Registrar nota crédito: solo sobre facturas `Rechazada` (o `Aprobada`, si el proveedor la envía después). `(ProveedorId, Numero)` único; `Cufe` único.
- **Total:** Σ nota = total de la factura (tolerancia de redondeo de parámetros) → `SoporteRechazo = NotaCreditoTotal`; las cantidades facturadas vuelven a quedar "por facturar" en los saldos de la OC.
- **Parcial:** se vuelve a ejecutar el cruce con `Cantidad − nota.Cantidad` y `Precio − nota.Valor/Cantidad` por línea. Si concilia → `Conciliada`; si no → `ConDiferencias`.
- **Reemplazo:** se elige otra factura del mismo proveedor y las mismas OC → `Reemplazada`, `ReemplazadaPorFacturaId`.
- Electrónica: si `vw_FacturasElectronicas` trae notas crédito (verificar el contrato C4 y si existe un campo de tipo de documento), proponerlas en `GET /api/facturas-electronicas/pendientes` ligadas por `CufeReferencia`. Si la vista no lo trae, dejar solo la vía digitada y anotarlo en `docs/CONTRATOS.md`.
- Saldos de OC (`/api/ordenes-compra/{id}/saldos`): "facturado" descuenta notas crédito.

## 3. API

| Método | Ruta | Política |
| --- | --- | --- |
| POST | `/api/facturas/{id}/notas-credito` | `SoloAdministrador` |
| GET | `/api/facturas/{id}/notas-credito` | `SoloAdministrador` |
| POST | `/api/facturas/{id}/reemplazar` `{ facturaNuevaId }` | `SoloAdministrador` |
| GET | `/api/facturas?soporteRechazo=1` | filtro nuevo en el listado |

## 4. Frontend

Detalle de factura rechazada: bloque "Soporte del rechazo" con el estado (Pendiente, Nota crédito total, parcial o Reemplazada) y las acciones Registrar nota crédito / Marcar reemplazo. La nota pide número, fecha, CUFE opcional y, por línea, cantidad y valor sin superar lo facturado; los totales se calculan en el cliente. Al guardar se muestra el estado nuevo (Conciliada, Con diferencias o Rechazada · Nota crédito total). Si queda Con diferencias, siguen los controles de aprobación de la Mejora 09. El reemplazo elige otra factura del mismo proveedor y las mismas órdenes de compra. Los mensajes de conflicto (número, CUFE) y de nota que supera lo facturado se ven en el formulario. Listado: filtro "Rechazadas sin soporte" (`soporteRechazo = 1`) y columna de soporte. Si `notaCreditoTotalSobreAprobada`, la columna dice «Anulada por nota crédito».

## 5. Migración

`NotasCredito`: tablas, columnas nuevas en `Facturas`, índices únicos. Facturas rechazadas existentes → `SoporteRechazo = Pendiente`.

## 6. Pruebas

`FacturaServicioTests`: rechazar marca pendiente; nota total cierra y libera saldo de OC; nota parcial re-cruza a Conciliada y a ConDiferencias; reemplazo; número y CUFE duplicados → conflicto. `CruceFacturaTests`: cruce con valores netos.

## Decisiones (implementación backend)

1. Registrar o aplicar una nota crédito solo un **administrador** (`SoloAdministrador`). La nota **no** cambia `Factura.UsuarioRegistroId`. Si una nota parcial deja la factura en `ConDiferencias`, rigen las reglas de la Mejora 09 (umbral y segregación); además de quien registró la factura y quien emitió las OC, **no puede aprobar quien registró cualquier nota crédito** de esa factura (`NotaCredito.UsuarioRegistroId`).
2. El contrato C4 (`vw_FacturasElectronicas`) **no** expone tipo de documento ni CUFE de referencia para notas crédito; en esta entrega solo existe la vía digitada (sin proponer notas en pendientes electrónicas).
3. Una **nota parcial** sobre una factura **Aprobada** o **Conciliada** la vuelve a cruzar con valores netos y puede dejarla otra vez en `ConDiferencias`, con aprobación sujeta a la Mejora 09.
4. Si una factura **Aprobada** o **Conciliada** acumula notas que igualan su total (tolerancia de redondeo), `FacturaDto.NotaCreditoTotalSobreAprobada` es verdadero para mostrar en web como anulada por nota crédito (sin cambiar el estado histórico a `Rechazada`).

## Criterios de aceptación

- [x] Ninguna factura rechazada queda sin estado de soporte (backend: `Rechazar_marca_soporte_pendiente`, migración con `SoporteRechazo = Pendiente` en rechazadas existentes).
- [x] Los saldos de OC reflejan las notas crédito (`Nota_total_cierra_soporte_y_libera_saldo_de_oc`, `Saldos_de_oc_descuentan_nota_parcial`).
- [x] La web muestra el soporte del rechazo, registra la nota crédito y el reemplazo, filtra las rechazadas sin soporte y, si la nota parcial deja la factura con diferencias, muestra los controles de aprobación. `notaCredito.test.ts`.
- [x] La alerta A13 de la Mejora 11 lista las rechazadas sin soporte (`DashboardServicioTests.Compras_A13_no_lista_rechazada_con_soporte_cerrado`; en el tablero el enlace abre `#soporte-rechazo`).
- [x] `verificar -Backend` en verde (build, pruebas, migraciones).
