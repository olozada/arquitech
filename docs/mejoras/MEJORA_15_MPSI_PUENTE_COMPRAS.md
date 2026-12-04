# Mejora 15 – Puente del catálogo homologado (MPSI) hacia compras

> Documento para **Cursor**. **Diseño para después del piloto**: no implementar mientras `MODULO_MPSI.md` mantenga "Integración con órdenes de compra o presupuestos" fuera de alcance. Requiere MPSI hasta la Fase 4 (comparador).
> Objetivo: que el valor de la homologación llegue a quien compra: al armar la OC, ver el precio comparable de los otros proveedores del mismo producto.

## Hoy

| Pieza | Dónde | Relación |
| --- | --- | --- |
| `Insumo`, `ProveedorMaterial (ProveedorId, InsumoId)`, `CodigoProveedor` | esquema `dbo` | Lo que usan compras y presupuesto |
| `mpsi.Product`, `SupplierProduct`, `ProductMapping`, `ProductPrice` | esquema `mpsi` | Sin FK hacia `dbo` (riesgo 1 de `docs/MPSI_FASE0.md`) |
| Ayuda de precio en la línea de OC | `OrdenCompraServicio` | `PrecioMinimoOtroProveedor` por **mismo `InsumoId`** (A2) |

El "mínimo de otro proveedor" de hoy solo funciona si dos proveedores venden exactamente el mismo `InsumoId`. Con listas reales cada proveedor crea su propio insumo y la comparación no aparece.

## Propuesta

### Enlace explícito, nunca automático

```csharp
// dbo, tabla nueva
public class InsumoProductoMpsi
{
    public int InsumoId { get; set; }          // PK compuesta
    public long ProductId { get; set; }        // mpsi.Product.Id (tipo según la Fase 1)
    public decimal FactorConversion { get; set; } = 1;   // unidad del insumo → unidad económica del producto
    public int CreadoPorId { get; set; }
    public DateTime CreadoEn { get; set; }
}
```

- Lo crea un usuario con `MPSI.Approver` desde la pantalla de homologación ("Ligar a insumo de obra"), solo para productos `Active` y mappings `Approved`.
- Sin FK cruzada de base: validación en servicio. Si el producto pasa a `Deprecated`, el enlace queda marcado inválido y no se usa.

### Uso en compras

- `OrdenCompraServicio`, al armar la ayuda de la línea: si el insumo tiene enlace, traer de `ProductPrice` el menor precio **normalizado** vigente de otros proveedores, convertido con `FactorConversion`, y devolverlo como `PrecioReferenciaHomologado` con el proveedor y la fecha del precio.
- La alerta A2 usa el mismo valor cuando exista.
- **Nunca** con precios simulados: solo `ProductPrice` de lotes reales. Agregar a `ImportBatch` un indicador `EsSimulado` y excluirlo.

### Permisos

Almacenista sin acceso (`contratos/permisos.json`). Las pruebas de 403 de MPSI se extienden al endpoint de enlace.

## Decisiones abiertas

1. ¿Quién liga insumos a productos: el comprador (admin) o un rol de catálogo?
2. ¿La referencia homologada solo **informa** o también exige motivo si el precio pactado la supera (como `MotivoPrecio`)?
3. Fecha objetivo para sacar la integración de "fuera de alcance" en `MODULO_MPSI.md`.

## Criterios de aceptación (cuando se implemente)

- [ ] Un insumo ligado muestra al crear la OC el mejor precio homologado de otro proveedor, con fecha.
- [ ] Ningún precio simulado llega a compras (prueba).
- [ ] `verificar` en verde.
