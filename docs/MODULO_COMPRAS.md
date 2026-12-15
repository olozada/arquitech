# Módulo de Compras – App "Arquitectos"

> Documento para **Cursor**. Extiende la app que ya existe (`C:\Arquitectos\backend` en .NET 10 y `C:\Arquitectos\frontend` en React, `C:\Arquitectos\movil` en Flutter).
> Antes de empezar, lee `README.md`, `docs/ARQUITECTURA.md` y `docs/MOVIL.md`. Respeta sus convenciones: capas Domain / Application / Infrastructure / Api, `ResultadoX<T>` en los servicios, validadores en Application, migraciones **incrementales** con `dotnet-ef`, auditoría por `AuditoriaInterceptor`, menú por `MenuOpcionTipoUsuario`.
> **Objetivo:** cerrar el ciclo de compra de materiales: **lista de precios del proveedor → orden de compra → recepción en obra → factura (digitada o electrónica) → cruce a tres vías → costo**.

---

## 0. Resumen funcional

1. **Lista de precios.** El administrador carga el Excel del proveedor (`CargueProductosProveedor`). Cada archivo se acumula en el catálogo de ese proveedor y un producto repetido se unifica por `CodigoProveedor`. Se guarda historial de precios. El precio del proveedor no pisa `Insumo.PrecioBase`.
2. **Orden de compra (OC).** El administrador la crea con precios tomados de la lista vigente y la **emite**. No hay aprobación aparte. Al emitirla, los precios quedan fijos.
3. **Recepción.** Un perfil nuevo, **Almacenista**, registra en la obra lo recibido contra la OC con su soporte (remisión o factura). Solo cantidades, **sin precios**. Funciona en web y en la **app móvil sin conexión desde la primera fase**.
4. **Factura.** Dos vías que terminan en la misma `Factura`:
   - **A. Digitada**, como hoy en `TomaFacturas`, ahora ligada a OC.
   - **B. Electrónica**, leída de la vista `vw_FacturasElectronicas` (la tabla la arma otro componente del sistema; Arquitectos solo la lee).
   Una factura puede cubrir **varias OC** del mismo proveedor.
5. **Cruce a tres vías** por línea: OC (precio) – recepción (cantidad) – factura (cantidad y precio). Tolerancia de precio **por línea, configurable**, inicial **0 %**, administrada desde una pantalla por el administrador.
6. **Resultado:** Conciliada (automático) | Con diferencias → el administrador **aprueba con justificación** o **rechaza** (pide nota crédito). Solo Conciliada o Aprobada cuentan como costo.

```
Lista de precios ─► OC (Emitida) ─► Recepción(es) ─► Factura ─► Cruce ─┬─► Conciliada ─────────┐
   (Admin)          (Admin)         (Almacenista)    (Admin)          │                       ├─► costo
                                                      ▲               └─► Con diferencias ─┬─► Aprobada
                              vw_FacturasElectronicas ┘                                    └─► Rechazada
```

---

## 1. Qué existe hoy (no romperlo)

| Pieza | Dónde | Estado |
| --- | --- | --- |
| Precio por proveedor | `ProveedorMaterial (ProveedorId, InsumoId, Precio)` | Se sobrescribe, sin historial |
| Cargue de Excel | `Infrastructure/ProveedorMateriales/CargueProductosProveedor.cs`, mapeo en `Proveedor.MapeoProductos` (JSON) | Funciona; se extiende |
| Factura | `Factura`, `FacturaDetalle`, `FacturaServicio`, `FacturasController`, páginas `TomaFacturas`, `ListadoFacturas`, `ReporteFacturas` | Funciona; `OrdenCompra` es texto libre; sin IVA ni total de documento |
| Perfiles | `PerfilesUsuario` 1–4, `Perfiles`, `Politicas` | Se agrega Almacenista (5) |
| Parámetros | `ParametrosManoObra` | Precedente para `ParametroCompras` |
| Móvil | `SincronizacionMovil.cs` (operaciones de acta), `GeneradorPaqueteMovil`, `esquema_movil_v1.sql` | Se agrega recepción |
| Menú | `SemillaInicial.OpcionesMenu()`, ids usados hasta **27** | Nuevos ids desde **28** |

**Reglas de compatibilidad**

- `Factura.OrdenCompra` (texto) **se conserva** para facturas históricas. Las nuevas usan `FacturaOrdenCompra`.
- Las facturas existentes migran con `Origen = Manual`, `Estado = Aprobada`, `Subtotal = Total = suma de líneas`, `Iva = 0`. No se cruzan retroactivamente.
- `/api/proveedores/{id}/materiales` sigue funcionando igual.

---

## 2. Dominio (`Arquitectos.Domain/Entidades/Compras.cs`)

```csharp
namespace Arquitectos.Domain.Entidades;

public enum EstadoOrdenCompra { Borrador = 1, Emitida = 2, RecibidaParcial = 3, Recibida = 4, Cerrada = 5, Anulada = 6 }

public enum TipoSoporteRecepcion { Remision = 1, Factura = 2 }

public enum MotivoRechazoRecepcion { Ninguno = 0, Dano = 1, Faltante = 2, NoCorresponde = 3, Otro = 4 }

public enum OrigenFactura { Manual = 1, Electronica = 2 }

public enum EstadoFactura { PendienteCruce = 1, Conciliada = 2, ConDiferencias = 3, Aprobada = 4, Rechazada = 5 }

public enum ResultadoCruceLinea { Ok = 1, DiferenciaPrecio = 2, FacturadoSinRecibir = 3, NoPedido = 4 }

public class ListaPrecioProveedor
{
    public int Id { get; set; }
    public int ProveedorId { get; set; }
    public DateOnly VigenteDesde { get; set; }
    public string Archivo { get; set; } = "";
    public int UsuarioId { get; set; }
    public DateTime FechaRegistro { get; set; }
    public int ProductosNuevos { get; set; }
    public int PreciosCambiados { get; set; }
    public Proveedor Proveedor { get; set; } = null!;
}

public class ProveedorMaterialHistorial
{
    public int Id { get; set; }
    public int ProveedorId { get; set; }
    public int InsumoId { get; set; }
    public decimal? PrecioAnterior { get; set; }
    public decimal PrecioNuevo { get; set; }
    public int ListaPrecioProveedorId { get; set; }
    public DateTime Fecha { get; set; }
}

public class OrdenCompra
{
    public int Id { get; set; }
    public int Numero { get; set; }                       // consecutivo; se muestra OC-000123
    public int ProveedorId { get; set; }
    public int ConstruccionId { get; set; }               // obra por defecto de las líneas
    public DateOnly Fecha { get; set; }
    public DateOnly? FechaEntrega { get; set; }
    public string? LugarEntrega { get; set; }
    public string? Observacion { get; set; }
    public EstadoOrdenCompra Estado { get; set; } = EstadoOrdenCompra.Borrador;
    public DateTime? EmitidaEn { get; set; }
    public int? EmitidaPorId { get; set; }
    public string? MotivoAnulacion { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public DateTime FechaRegistro { get; set; }
    public int? UsuarioRegistroId { get; set; }
    public DateTime? ModificadaEn { get; set; }
    public Proveedor Proveedor { get; set; } = null!;
    public Construccion Construccion { get; set; } = null!;
    public ICollection<OrdenCompraDetalle> Detalles { get; set; } = new List<OrdenCompraDetalle>();
    public ICollection<Recepcion> Recepciones { get; set; } = new List<Recepcion>();
}

public class OrdenCompraDetalle
{
    public int Id { get; set; }
    public int OrdenCompraId { get; set; }
    public int ConstruccionId { get; set; }
    public int InsumoId { get; set; }
    public int? UnidadMedidaId { get; set; }
    public decimal Cantidad { get; set; }
    public decimal PrecioPactado { get; set; }
    public decimal? PrecioLista { get; set; }             // ProveedorMaterial.Precio al momento de crear
    public string? MotivoPrecio { get; set; }             // obligatorio si PrecioPactado != PrecioLista
    public int? PresupuestoItemId { get; set; }
    public string Descripcion { get; set; } = "";
    public decimal Subtotal { get; set; }                 // Cantidad * PrecioPactado
    public OrdenCompra OrdenCompra { get; set; } = null!;
    public Construccion Construccion { get; set; } = null!;
    public Insumo Insumo { get; set; } = null!;
    public UnidadMedida? UnidadMedida { get; set; }
    public PresupuestoItem? PresupuestoItem { get; set; }
}

public class Recepcion
{
    public int Id { get; set; }
    public int OrdenCompraId { get; set; }
    public TipoSoporteRecepcion TipoSoporte { get; set; }
    public string NumeroSoporte { get; set; } = "";
    public DateOnly FechaSoporte { get; set; }
    public string? Adjunto { get; set; }                  // ruta relativa del archivo
    public string? Observacion { get; set; }
    public int UsuarioId { get; set; }
    public DateTime FechaRegistro { get; set; }
    public Guid? IdCliente { get; set; }                  // idempotencia desde el móvil (único, filtrado no nulo)
    public int? AjustaRecepcionId { get; set; }           // una corrección es otra recepción que referencia la original
    public OrdenCompra OrdenCompra { get; set; } = null!;
    public Usuario Usuario { get; set; } = null!;
    public ICollection<RecepcionDetalle> Detalles { get; set; } = new List<RecepcionDetalle>();
}

public class RecepcionDetalle
{
    public int Id { get; set; }
    public int RecepcionId { get; set; }
    public int? OrdenCompraDetalleId { get; set; }        // null = línea no pedida
    public int InsumoId { get; set; }
    public decimal CantidadConforme { get; set; }         // en un ajuste puede ser negativa
    public decimal CantidadRechazada { get; set; }
    public MotivoRechazoRecepcion MotivoRechazo { get; set; }
    public string? Observacion { get; set; }
    public Recepcion Recepcion { get; set; } = null!;
    public OrdenCompraDetalle? OrdenCompraDetalle { get; set; }
    public Insumo Insumo { get; set; } = null!;
}

public class FacturaOrdenCompra
{
    public int FacturaId { get; set; }
    public int OrdenCompraId { get; set; }
    public Factura Factura { get; set; } = null!;
    public OrdenCompra OrdenCompra { get; set; } = null!;
}

public class ParametroCompras
{
    public string Clave { get; set; } = "";               // PK
    public decimal Valor { get; set; }
    public string Descripcion { get; set; } = "";
    public int? ModificadoPorId { get; set; }
    public DateTime? ModificadoEn { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public class UsuarioConstruccion
{
    public int UsuarioId { get; set; }
    public int ConstruccionId { get; set; }
    public Usuario Usuario { get; set; } = null!;
    public Construccion Construccion { get; set; } = null!;
}
```

**Cambios a entidades existentes**

```csharp
// ProveedorMaterial
public string? CodigoProveedor { get; set; }   // índice único filtrado (ProveedorId, CodigoProveedor) WHERE CodigoProveedor IS NOT NULL
public bool Activo { get; set; } = true;       // false = no vino en la última lista
public DateTime? FechaPrecio { get; set; }

// Factura
public OrigenFactura Origen { get; set; } = OrigenFactura.Manual;
public string? Cufe { get; set; }              // índice único filtrado WHERE Cufe IS NOT NULL
public string? FacturaElectronicaRef { get; set; }
public decimal Subtotal { get; set; }
public decimal Iva { get; set; }
public decimal Total { get; set; }
public EstadoFactura Estado { get; set; } = EstadoFactura.PendienteCruce;
public decimal? ToleranciaAplicada { get; set; }    // valor de ToleranciaPrecioLinea usado en el último cruce
public string? JustificacionAprobacion { get; set; }
public int? AprobadaPorId { get; set; }
public DateTime? AprobadaEn { get; set; }
public ICollection<FacturaOrdenCompra> OrdenesCompra { get; set; } = new List<FacturaOrdenCompra>();
// índice único (ProveedorId, Numero)

// FacturaDetalle
public int? OrdenCompraDetalleId { get; set; }
public ResultadoCruceLinea? ResultadoCruce { get; set; }
public decimal? DiferenciaPrecio { get; set; }      // precio facturado - pactado
public decimal? DiferenciaCantidad { get; set; }    // facturado - disponible para facturar
public OrdenCompraDetalle? OrdenCompraDetalle { get; set; }
```

Configuraciones en `Infrastructure/Persistence/ConfiguracionCompras.cs` siguiendo `ConfiguracionFacturas.cs`: `decimal(18,4)` para cantidades y `decimal(18,2)` para dinero (usar lo que ya usan Acta y Factura), `RowVersion` como `IsRowVersion()`, `DeleteBehavior.NoAction` en FKs.

---

## 3. Perfil Almacenista

- `PerfilesUsuario.Almacenista = 5`, `Perfiles.Almacenista = "Almacenista"`, `SemillaInicial.TipoAlmacenistaId`.
- `HasData` de `TipoUsuario { Id = 5, Nombre = "Almacenista" }`.
- La pantalla `Usuarios` debe permitir crear Almacenistas y asignarles obras (`UsuarioConstruccion`, selector múltiple). Un Almacenista **no** se liga a una persona del catálogo (como sí hacen Arquitecto/Contratista/Revisor).
- Políticas nuevas en `Politicas.cs`:

```csharp
public const string RecepcionCompras = "RecepcionCompras";
public const string ConsultaCompras = "ConsultaCompras";

opciones.AddPolicy(RecepcionCompras, p => p.RequireRole(Perfiles.Administrador, Perfiles.Almacenista));
opciones.AddPolicy(ConsultaCompras, p => p.RequireRole(Perfiles.Administrador, Perfiles.Almacenista, Perfiles.Arquitecto, Perfiles.Revisor));
```

- `PerfilOperativo` incluye `Almacenista` para que pueda usar la app móvil (revisar `AuthMovilController` y `LoginMovilValidador`).
- Filtro por obra: Almacenista, Arquitecto y Revisor solo ven OC/recepciones de obras en `UsuarioConstruccion`. Centralizar en un helper `ObrasPermitidas(usuarioId)` en Infrastructure.
- **Sin precios para el Almacenista**: los DTOs de recepción y la vista de OC para ese perfil no incluyen `PrecioPactado`, `Subtotal` ni totales. Probarlo.

| Acción | Admin | Almacenista | Arquitecto | Revisor | Contratista |
| --- | --- | --- | --- | --- | --- |
| Cargar lista de precios | Sí | — | — | — | — |
| Crear / emitir / anular OC | Sí | — | — | — | — |
| Registrar recepción (web y móvil) | Sí | Sus obras | — | — | — |
| Registrar factura (digitada o importada) | Sí | — | — | — | — |
| Aprobar / rechazar factura con diferencias | Sí, con segregación y umbral | — | — | — | — |
| Parámetros de compras | Sí | — | — | — | — |
| Consultar OC y recepciones | Sí | Sus obras, sin precios | Sus obras | Sus obras | — |

---

## 4. Paso 1 – Lista de precios (extender `CargueProductosProveedor`)

La llave del producto es `(ProveedorId, CodigoProveedor)`, con el índice único filtrado `UX_ProveedorMateriales_Proveedor_CodigoProveedor`. El cargue hace upsert solo dentro de ese proveedor: un código nuevo crea el producto y su `Insumo`; un código que ya existe unifica descripción, unidad y precio (si el precio cambió, queda en `ProveedorMaterialHistorial`) y deja `Activo = true`. Los productos que no vienen en el archivo se conservan activos. No se busca el código del Excel en `Insumo.Codigo` ni en productos de otro proveedor, y el precio del proveedor no cambia `Insumo.PrecioBase` de un insumo que ya existía.

1. `MapeoProductosDto` agrega `CodigoProveedor` (columna opcional). `CompletarMapeo` sugiere por nombres: `"código proveedor"`, `"cod proveedor"`, `"referencia proveedor"`, `"sku"`. Si el archivo no trae columna de código, el cargue reconoce el producto por la descripción normalizada del mismo proveedor y, si no existe, genera el código (`HOMEC-0001`) y lo guarda en `CodigoProveedor`.
2. `PrevisualizarCargueAsync` clasifica cada fila con `Accion` (`Nuevo`, `ActualizaPrecio`, `SinCambio`, `Omitido`), más `PrecioAnterior`, `VariacionPct`, avisos (código repetido en el archivo, unidad que no está en Unidades de medida) y `TotalResultante` (cuántos productos quedarán). Un código repetido en el archivo cuenta una sola vez: gana la última fila.
3. `CargarProductosAsync` (confirmar):
   - Crea `ListaPrecioProveedor` con `VigenteDesde` (parámetro, por defecto hoy), el nombre del archivo y los conteos `ProductosNuevos`, `PreciosCambiados` y `Unificados`.
   - Por cada precio que cambia: inserta `ProveedorMaterialHistorial` y actualiza `ProveedorMaterial.Precio`, `FechaPrecio` y `CodigoProveedor`.
   - Los que no vienen siguen activos. No se borran.
   - Una unidad que no existe en Unidades de medida no rechaza la fila: el producto se carga y queda un aviso.
   - Todo en una transacción. Al empezarla toma `sp_getapplock` exclusivo de `CargueProductos:{proveedorId}` (30 s). Si no lo obtiene, responde 409 «Hay otro cargue de este proveedor en curso; intente de nuevo en unos segundos.». Si el índice único rechaza la escritura, responde 409 «Otro cargue cambió los productos de este proveedor; vuelva a cargar el archivo.».
4. El alta manual (`POST /api/proveedores/{id}/materiales`) exige `CodigoProveedor` y responde 409 si ese código ya existe en el proveedor. Si el `(proveedor, insumo)` está inactivo y sin código (quedó así al unificar), lo reactiva con el código y el precio nuevos y, si el precio cambió, lo anota en `ProveedorMaterialHistorial`. Si está activo, responde «El insumo ya está agregado al proveedor.».
5. Una OC en Borrador **no** cambia sola cuando cambia la lista; el editor de OC muestra un aviso "precio de lista cambió" con botón para actualizar la línea.

Endpoints (en `ProveedorMaterialesController`):

```
POST /api/proveedores/{id}/listas-precio/vista-previa   (multipart)  → VistaCargueDto extendida
POST /api/proveedores/{id}/listas-precio                 (multipart + mapeo + vigenteDesde)
GET  /api/proveedores/{id}/listas-precio                 → historial de cargues
GET  /api/proveedores/{id}/materiales/{insumoId}/historial
```

---

## 5. Paso 2 – Orden de compra

**Servicio:** `Infrastructure/Compras/OrdenCompraServicio.cs` (+ partials `CrearOrdenCompra`, `EditarOrdenCompra`, `EmitirOrdenCompra`, como en Actas).

Reglas:

- Solo Borrador es editable. Emitida en adelante es inmutable (salvo cerrar o anular).
- Al agregar una línea: `PrecioLista = ProveedorMaterial.Precio` del (proveedor, insumo) activo; `PrecioPactado = PrecioLista` por defecto. Si el insumo no está en la lista del proveedor: permitido, `PrecioLista = null`, `MotivoPrecio` obligatorio.
- `PrecioPactado != PrecioLista` → `MotivoPrecio` obligatorio (validador).
- Ayuda en la respuesta de cada línea: `PrecioMinimoOtroProveedor` y su proveedor (misma lógica que la alerta A2), y saldo del `PresupuestoItem` si viene.
- `Numero`: consecutivo con secuencia SQL (`CREATE SEQUENCE OrdenCompraNumero`), no `MAX()+1`.
- **Emitir** (`Borrador → Emitida`): valida al menos una línea, cantidades > 0, proveedor activo. Guarda `EmitidaEn`, `EmitidaPorId`. No hay paso de aprobación.
- **Anular**: solo si no tiene recepciones; motivo obligatorio.
- **Cerrar**: desde `RecibidaParcial` con motivo (saldo que no llegará).
- Estado de recepción se recalcula tras cada recepción:

```csharp
static EstadoOrdenCompra EstadoPorRecepcion(IEnumerable<(decimal pedido, decimal conforme)> lineas)
{
    var l = lineas.ToList();
    if (l.All(x => x.conforme <= 0)) return EstadoOrdenCompra.Emitida;
    return l.All(x => x.conforme >= x.pedido) ? EstadoOrdenCompra.Recibida : EstadoOrdenCompra.RecibidaParcial;
}
```

- PDF con QuestPDF reutilizando `Informes/FormatoDocumentoObra.cs` (mismo encabezado que actas y facturas).
- Concurrencia con `RowVersion` como en `Acta`.

Endpoints (`OrdenesCompraController`, `[Authorize]`, escritura con `SoloAdministrador`):

```
GET    /api/ordenes-compra?proveedorId&construccionId&estado&desde&hasta&pagina&tamano
GET    /api/ordenes-compra/{id}
POST   /api/ordenes-compra
PUT    /api/ordenes-compra/{id}
DELETE /api/ordenes-compra/{id}                 (solo Borrador)
POST   /api/ordenes-compra/{id}/emitir
POST   /api/ordenes-compra/{id}/anular          { motivo }
POST   /api/ordenes-compra/{id}/cerrar          { motivo }
GET    /api/ordenes-compra/{id}/pdf
GET    /api/ordenes-compra/{id}/saldos          → por línea: pedido, conforme, rechazado, facturado, por recibir, por facturar
```

---

## 6. Paso 3 – Recepción

**Servicio:** `Infrastructure/Compras/RecepcionServicio.cs`. Lo usan el controlador web y el sincronizador móvil (misma lógica, una sola implementación).

Reglas:

- Solo sobre OC `Emitida` o `RecibidaParcial`, de una obra permitida al usuario.
- `NumeroSoporte` y `FechaSoporte` obligatorios. `Adjunto` opcional (imagen o PDF, máx. 10 MB, guardado fuera de `wwwroot`, servido por endpoint autenticado).
- Por línea: `CantidadConforme >= 0`, `CantidadRechazada >= 0`, suma > 0. Rechazada > 0 → `MotivoRechazo` obligatorio.
- `CantidadConforme` acumulada **puede** superar lo pedido (llegó de más): se acepta y se marca; el cruce lo maneja.
- Línea no pedida: `OrdenCompraDetalleId = null`, se permite; queda visible para el administrador.
- Una recepción confirmada **no se edita ni se borra**. Corrección = nueva recepción con `AjustaRecepcionId`, solo Administrador, cantidades pueden ser negativas, justificación en `Observacion`.
- `IdCliente` único: si llega repetido desde el móvil, devolver el resultado ya registrado (idempotente).
- Tras guardar: recalcular `OrdenCompra.Estado`.
- DTO para el Almacenista **sin** precios.

Endpoints (`RecepcionesController`):

```
GET  /api/ordenes-compra/pendientes-recepcion          (RecepcionCompras; filtrado por obras)
GET  /api/ordenes-compra/{id}/recepciones              (ConsultaCompras)
POST /api/ordenes-compra/{id}/recepciones              (RecepcionCompras)   multipart: datos + adjunto
POST /api/recepciones/{id}/ajuste                      (SoloAdministrador)
GET  /api/recepciones/{id}/adjunto                     (ConsultaCompras)
```

---

## 7. Paso 4 – Factura

### 7.1 Cambios comunes

- `CrearFacturaSolicitud` agrega `List<int> OrdenesCompraIds`, `Subtotal`, `Iva`, `Total`; `LineaFacturaSolicitud` agrega `OrdenCompraDetalleId?`.
- Validaciones nuevas: todas las OC del mismo `ProveedorId` de la factura y en estado `Emitida | RecibidaParcial | Recibida`; `(ProveedorId, Numero)` único.
- `GET /api/facturas/precarga?ordenesCompraIds=1,2` → líneas con lo **recibido conforme y no facturado** de esas OC, con precio pactado, para precargar `TomaFacturas`.
- Al guardar (crear o editar): ejecutar el cruce (sección 8) y fijar `Estado`.
- Una factura `Aprobada`, `Conciliada` o `Rechazada` no se edita.

### 7.2 Vía A – Digitada

`TomaFacturas.tsx`: reemplazar el input de texto `OrdenCompra` por un selector múltiple de OC del proveedor; botón "Traer lo recibido" que llama a `precarga`; campos Subtotal / IVA / Total del documento; columna de resultado del cruce por línea (badge) y resumen arriba. `Origen = Manual`.

### 7.3 Vía B – Electrónica

La tabla la arma **otro componente del sistema**. Arquitectos depende solo de un contrato de lectura: dos vistas en la base de Arquitectos (o sinónimos a la base origen). Mientras ese componente no exista, crear las vistas sobre tablas vacías de prueba para poder desarrollar y testear.

```sql
-- Contrato mínimo. El otro componente debe exponer estas columnas con estos nombres.
CREATE VIEW dbo.vw_FacturasElectronicas AS
SELECT
    CAST(NULL AS varchar(100))  AS Referencia,      -- id estable de la fila origen
    CAST(NULL AS varchar(96))   AS Cufe,
    CAST(NULL AS varchar(20))   AS NitEmisor,       -- sin dígito de verificación ni puntos
    CAST(NULL AS varchar(200))  AS RazonSocialEmisor,
    CAST(NULL AS varchar(40))   AS Numero,          -- prefijo + consecutivo
    CAST(NULL AS date)          AS Fecha,
    CAST(NULL AS decimal(18,2)) AS Subtotal,
    CAST(NULL AS decimal(18,2)) AS Iva,
    CAST(NULL AS decimal(18,2)) AS Total,
    CAST(NULL AS varchar(40))   AS OrdenCompraReferida  -- si el proveedor la incluye
WHERE 1 = 0;
GO
CREATE VIEW dbo.vw_FacturasElectronicasDetalle AS
SELECT
    CAST(NULL AS varchar(100))  AS Referencia,
    CAST(NULL AS int)           AS Linea,
    CAST(NULL AS varchar(60))   AS CodigoProducto,  -- código en el catálogo del proveedor
    CAST(NULL AS varchar(500))  AS Descripcion,
    CAST(NULL AS decimal(18,4)) AS Cantidad,
    CAST(NULL AS varchar(20))   AS Unidad,
    CAST(NULL AS decimal(18,4)) AS PrecioUnitario,
    CAST(NULL AS decimal(18,2)) AS PorcentajeIva,
    CAST(NULL AS decimal(18,2)) AS Subtotal
WHERE 1 = 0;
```

- Mapear con `ToView("vw_FacturasElectronicas")` y `HasNoKey()` (entidades `FacturaElectronicaVista`, `FacturaElectronicaDetalleVista`), **excluidas de migraciones** (`ExcludeFromMigrations`). El script de las vistas va en `backend/scripts/vistas_facturas_electronicas.sql`.
- El login `arquitectos_app` solo necesita `SELECT` sobre las vistas.
- En pruebas (SQLite) sembrar filas en tablas equivalentes.

Flujo (`FacturaElectronicaServicio`):

1. `GET /api/facturas-electronicas/pendientes` → filas cuyo `NitEmisor` normalizado coincide con `Proveedor.Nit` normalizado y cuyo `Cufe` no existe en `Factura`. Muestra proveedor, número, fecha, total, y OC sugeridas.
2. OC sugeridas: del mismo proveedor con saldo recibido no facturado; si `OrdenCompraReferida` coincide con un `Numero`, esa primero.
3. `GET /api/facturas-electronicas/{referencia}` → líneas con insumo propuesto: `ProveedorMaterial.CodigoProveedor == CodigoProducto` del mismo proveedor. Las que no casan quedan `InsumoId = null`.
4. `POST /api/facturas-electronicas/{referencia}/importar` `{ ordenesCompraIds, lineas: [{ linea, insumoId, ordenCompraDetalleId?, construccionId }] }`:
   - Exige insumo en todas las líneas.
   - Si el usuario asignó un insumo a un código sin relación, guarda `ProveedorMaterial.CodigoProveedor` para ese (proveedor, insumo) — así la siguiente factura casa sola. Si el (proveedor, insumo) no existe, lo crea con `Precio` = precio de la factura y `Activo = true`.
   - Crea la `Factura` con `Origen = Electronica`, `Cufe`, `FacturaElectronicaRef`, valores **tal como vienen** (no editables), y corre el cruce.
   - `Cufe` único: si ya existe → `Conflicto`.

Normalizar NIT: quitar todo lo que no sea dígito y el dígito de verificación si viene separado por guion.

---

## 8. Paso 5 – Cruce a tres vías

Implementar como **función pura** en `Application/Compras/CruceFactura.cs` (fácil de probar), y un servicio en Infrastructure que carga los datos y persiste el resultado.

```csharp
namespace Arquitectos.Application.Compras;

public sealed record LineaOcCruce(int OrdenCompraDetalleId, int InsumoId, decimal PrecioPactado,
    decimal RecibidoConforme, decimal FacturadoEnOtrasFacturas);

public sealed record LineaFacturaCruce(int Indice, int InsumoId, int? OrdenCompraDetalleId,
    decimal Cantidad, decimal Precio);

public sealed record ResultadoLineaCruce(int Indice, int? OrdenCompraDetalleId, ResultadoCruceLinea Resultado,
    decimal? DiferenciaPrecio, decimal? DiferenciaCantidad);

public sealed record ResultadoCruce(IReadOnlyList<ResultadoLineaCruce> Lineas, bool TotalCuadra, EstadoFactura Estado);

public static class CruceFactura
{
    /// toleranciaPrecioPct: 0 = precio exacto; 1.5 = 1,5 %.
    public static ResultadoCruce Cruzar(
        IReadOnlyList<LineaOcCruce> oc,
        IReadOnlyList<LineaFacturaCruce> factura,
        decimal subtotalDocumento, decimal ivaDocumento, decimal totalDocumento,
        decimal toleranciaPrecioPct, decimal toleranciaRedondeo)
    {
        var disponible = oc.ToDictionary(l => l.OrdenCompraDetalleId,
            l => l.RecibidoConforme - l.FacturadoEnOtrasFacturas);
        var resultados = new List<ResultadoLineaCruce>();

        foreach (var lf in factura)
        {
            var loc = lf.OrdenCompraDetalleId is int id
                ? oc.FirstOrDefault(l => l.OrdenCompraDetalleId == id)
                : oc.FirstOrDefault(l => l.InsumoId == lf.InsumoId && disponible[l.OrdenCompraDetalleId] > 0)
                  ?? oc.FirstOrDefault(l => l.InsumoId == lf.InsumoId);

            if (loc is null)
            {
                resultados.Add(new(lf.Indice, null, ResultadoCruceLinea.NoPedido, null, null));
                continue;
            }

            var difPrecio = lf.Precio - loc.PrecioPactado;
            var limite = Math.Abs(loc.PrecioPactado) * toleranciaPrecioPct / 100m;
            var resto = disponible[loc.OrdenCompraDetalleId];
            var difCantidad = lf.Cantidad - resto;
            disponible[loc.OrdenCompraDetalleId] = resto - lf.Cantidad;

            var r = difCantidad > 0 ? ResultadoCruceLinea.FacturadoSinRecibir
                  : Math.Abs(difPrecio) > limite ? ResultadoCruceLinea.DiferenciaPrecio
                  : ResultadoCruceLinea.Ok;

            resultados.Add(new(lf.Indice, loc.OrdenCompraDetalleId, r,
                difPrecio == 0 ? null : difPrecio, difCantidad > 0 ? difCantidad : null));
        }

        var sumaLineas = factura.Sum(l => Math.Round(l.Cantidad * l.Precio, 2));
        var totalCuadra = Math.Abs(sumaLineas - subtotalDocumento) <= toleranciaRedondeo
                       && Math.Abs(subtotalDocumento + ivaDocumento - totalDocumento) <= toleranciaRedondeo;

        var estado = totalCuadra && resultados.All(x => x.Resultado == ResultadoCruceLinea.Ok)
            ? EstadoFactura.Conciliada
            : EstadoFactura.ConDiferencias;

        return new(resultados, totalCuadra, estado);
    }
}
```

> `EstadoFactura` y `ResultadoCruceLinea` viven en Domain; Application ya referencia Domain.

Reglas adicionales:

- El cruce lee `ToleranciaPrecioLinea`, `ToleranciaPrecioValor` y `ToleranciaRedondeo` **vigentes** de `ParametroCompras` y guarda el porcentaje y el valor en pesos por unidad aplicados en `Factura.ToleranciaAplicada` y `Factura.ToleranciaAplicadaValor`. El límite por línea es `max(|PrecioPactado| × pct/100, ToleranciaPrecioValor)` (`CruceFactura`). Una factura ya conciliada o con diferencias no se recalcula al cambiar los parámetros; solo al volver a cruzar.
- Una factura `Conciliada`, `Aprobada` o `Rechazada` **no se recalcula** cuando cambian los parámetros. `POST /api/facturas/{id}/cruce` solo aplica a `PendienteCruce | ConDiferencias`.
- **Aprobar con diferencias** (`ConDiferencias → Aprobada`): justificación obligatoria (mín. 10 caracteres), guarda `AprobadaPorId`, `AprobadaEn`. La diferencia (`DiferenciaAprobacionFactura`) suma `|DiferenciaPrecio × Cantidad|` y `|DiferenciaCantidad × PrecioPactado|`. Una línea `NoPedido` suma su valor completo. `FacturadoSinRecibir` usa la cantidad no recibida por el mayor entre el precio pactado y el facturado. Si el subtotal no cuadra con las líneas, o el total no cuadra con subtotal más IVA, fuera de `ToleranciaRedondeo`, se suma ese descuadre. Si hay más de un administrador activo, no aprueba quien registró la factura ni quien emitió una OC ligada, y si la diferencia es mayor o igual que `UmbralAprobacionDiferencia` solo aprueba quien tiene `Usuario.PuedeAprobarCompras`. Con un solo administrador activo se permite y queda `AprobacionSinSegregacion`. La auditoría es `AccionAuditoria.Aprobar` sobre `Factura`, con diferencia, umbral, justificación y si fue sin segregación. `FacturaDto` trae la diferencia, el nombre de quien registró, la marca y `PuedeAprobar` / `MotivoNoPuedeAprobar` del usuario que consulta.
- **Rechazar** (`ConDiferencias → Rechazada`): motivo obligatorio. Cualquier administrador puede rechazar. Queda `SoporteRechazo = Pendiente` y en auditoría (`AccionAuditoria.Rechazar`) con la diferencia. Mientras está `Rechazada` con soporte `Pendiente`, las cantidades siguen contando como facturadas en los saldos de la OC hasta que llegue nota crédito total, reemplazo o una nota parcial que la saque de `Rechazada`.
- **Nota crédito** (solo administrador): `POST/GET /api/facturas/{id}/notas-credito`. Tablas `NotasCredito` / `NotaCreditoDetalles`. No altera `Factura.UsuarioRegistroId`. Único `(ProveedorId, Numero)` y `Cufe` si viene. **Total** sobre rechazada → `SoporteRechazo = NotaCreditoTotal`; sobre aprobada/conciliada → `FacturaDto.NotaCreditoTotalSobreAprobada` (etiqueta de anulación en web). **Parcial** → re-cruce con cantidades/valores netos (también sobre aprobada/conciliada); puede volver a `ConDiferencias` y rigen la §8 de aprobación, incluido no aprobar quien registró la factura, emitió la OC o registró una nota crédito. **Reemplazo** → `POST /api/facturas/{id}/reemplazar` con otra factura del mismo proveedor y las mismas OC (`SoporteRechazo = Reemplazada`, `ReemplazadaPorFacturaId`). Los saldos de OC y la precarga descuentan las notas crédito.
- `FacturadoEnOtrasFacturas` usa cantidades netas (facturado menos notas crédito), con la regla de rechazo pendiente arriba.
- Tablero e informes de facturas (`InformesActa`, `MetricasDashboard`, `ReporteFacturas`, seguimiento de presupuesto) solo suman facturas `Conciliada | Aprobada` (las históricas migran como `Aprobada`).

Endpoints (en `FacturasController`):

```
POST /api/facturas/{id}/cruce        (SoloAdministrador)
POST /api/facturas/{id}/aprobar      (SoloAdministrador) { justificacion }
POST /api/facturas/{id}/rechazar     (SoloAdministrador) { motivo }
POST /api/facturas/{id}/notas-credito   (SoloAdministrador)
GET  /api/facturas/{id}/notas-credito   (SoloAdministrador)
POST /api/facturas/{id}/reemplazar      (SoloAdministrador) { facturaNuevaId }
GET  /api/facturas?sinSegregacion=true   filtra las aprobadas sin segregación
GET  /api/facturas?soporteRechazo=1      rechazadas pendientes de soporte
```

---

## 9. Parámetros de compras (administrables)

- Tabla `ParametroCompras`, semilla con `HasData`:

| Clave | Valor inicial | Descripción |
| --- | --- | --- |
| `ToleranciaPrecioLinea` | `0` | % de diferencia permitida entre precio facturado y pactado, por línea |
| `ToleranciaRedondeo` | `100` | Pesos de diferencia permitida en subtotal y total del documento |
| `ToleranciaPrecioValor` | `0` | Pesos de diferencia de precio por unidad aceptados sin revisión, además del porcentaje (rango 0–100.000) |
| `UmbralAprobacionDiferencia` | `500000` | Pesos de diferencia desde los cuales solo aprueba un usuario con `PuedeAprobarCompras` |

Los plazos de las alertas de compras en el tablero (A11–A15, ver `docs/mejoras/MEJORA_11_COMPRAS_ALERTAS.md`) **no** están en esta tabla: se configuran en `OpcionesDashboard` / sección `Dashboard` de `appsettings` (`DiasOcSinRecepcion`, `DiasEntregaSinFecha`, `DiasRecibidoSinFacturar`, `DiasFacturaSinDecidir`, `DiasParcialDetenida`, `DiasReposicion`).

- Servicio `ParametroComprasServicio` con caché en memoria invalidada al guardar.
- Validación: tolerancias entre 0 y 100; días entre 1 y 365; `UmbralAprobacionDiferencia` mayor o igual que 0. Concurrencia con `RowVersion`.
- Cada cambio queda en auditoría (el interceptor ya registra valor anterior y nuevo; verificar que la entidad no esté excluida).
- Endpoints (`ParametrosComprasController`, `SoloAdministrador`):

```
GET /api/parametros/compras
PUT /api/parametros/compras/{clave}   { valor, rowVersion }
```

- Frontend: página `ParametrosCompras.tsx` en **Administración › Parámetros de compras**: tabla con clave, descripción, valor editable, última modificación (usuario y fecha) y botón guardar por fila.

---

## 10. Frontend

Rutas nuevas en `App.tsx` (lazy, como las existentes):

```tsx
<Route path="compras/ordenes" element={<ListadoOrdenesCompra />} />
<Route path="compras/ordenes/nueva" element={<EditorOrdenCompra />} />
<Route path="compras/ordenes/:id" element={<EditorOrdenCompra />} />
<Route path="compras/recepciones" element={<PendientesRecepcion />} />
<Route path="compras/recepciones/:ordenId" element={<TomaRecepcion />} />
<Route path="compras/facturas-electronicas" element={<FacturasElectronicas />} />
<Route path="compras/facturas-electronicas/:referencia" element={<ImportarFacturaElectronica />} />
<Route path="admin/parametros-compras" element={<ParametrosCompras />} />
<Route path="admin/listas-precio" element={<ListasPrecio />} />
```

Pantallas:

| Página | Contenido |
| --- | --- |
| `ListadoOrdenesCompra` | Filtros (proveedor, obra, estado, fechas), columnas número, proveedor, obra, fecha, estado, total, % recibido |
| `EditorOrdenCompra` | Cabecera + grilla de líneas (insumo con autocompletar del proveedor, cantidad, precio de lista, precio pactado, motivo si difiere, ítem de presupuesto). Panel de saldos por línea. Botones Guardar, Emitir, Anular, Cerrar, PDF |
| `PendientesRecepcion` | OC emitidas de mis obras con saldo por recibir. **Sin precios** |
| `TomaRecepcion` | Soporte (tipo, número, fecha, adjunto), grilla pedido / ya recibido / saldo / conforme / rechazado / motivo, agregar línea no pedida, confirmar |
| `FacturasElectronicas` | Pendientes por importar |
| `ImportarFacturaElectronica` | Cabecera de la factura, selector de OC, grilla con insumo propuesto (editable si no casó), resultado de cruce previo, importar |
| `TomaFacturas` (cambia) | Selector de OC, "Traer lo recibido", subtotal/IVA/total, badges de cruce, diferencia total, quién registró, botones Aprobar/Rechazar si `ConDiferencias`. Aprobar queda deshabilitado con `motivoNoPuedeAprobar`. Si `aprobacionSinSegregacion`, etiqueta «Aprobada sin segregación». Si está `Rechazada`, bloque «Soporte del rechazo» para registrar nota crédito o marcar reemplazo. El listado filtra con `sinSegregacion=true`. |
| `ListadoFacturas` (cambia) | Columna Estado, Origen y Soporte; filtros por estado, sin segregación y rechazadas sin soporte |
| `ListasPrecio` | Historial de cargues por proveedor; reutiliza el flujo de `CargueProductos` con la vista previa ampliada |
| `ParametrosCompras` | Sección 9 |

Menú (`SemillaInicial`, nuevos ids desde 28):

```csharp
new() { Id = 28, Descripcion = "Compras", Icono = "shopping-cart", Orden = 3 },
new() { Id = 29, PadreId = 28, Descripcion = "Órdenes de compra", Url = "/compras/ordenes", Icono = "clipboard-list", Orden = 1 },
new() { Id = 30, PadreId = 28, Descripcion = "Recepciones", Url = "/compras/recepciones", Icono = "package-check", Orden = 2 },
new() { Id = 31, PadreId = 28, Descripcion = "Facturas electrónicas", Url = "/compras/facturas-electronicas", Icono = "file-down", Orden = 3 },
new() { Id = 32, PadreId = 1,  Descripcion = "Parámetros de compras", Url = "/admin/parametros-compras", Icono = "sliders-horizontal", Orden = 12 },
new() { Id = 33, PadreId = 28, Descripcion = "Listas de precios", Url = "/admin/listas-precio", Icono = "list-ordered", Orden = 8 },
```

Permisos: Administrador → todas. Almacenista → 28, 30, 16. Arquitecto y Revisor → 28, 29 (solo lectura). Ajustar el `Orden` de Facturas/Informes/Presupuestos para que Compras quede después de Actas.

Los iconos son de `lucide-react`; validar que existan (ver `docs/OPERACION.md`, sección Iconos del menú).

---

## 11. App móvil (primera fase)

Perfil Almacenista en la app Flutter. Pantallas: **Pendientes de recepción** y **Tomar recepción** (con cámara para el soporte).

Backend:

- `GeneradorPaqueteMovil`: si el usuario es Almacenista, el paquete incluye `ordenes_compra` y `orden_compra_detalles` (emitidas o recibidas parcial, de sus obras, **sin precios**), `recepciones` ya hechas sobre ellas, e insumos/unidades necesarios. No incluye actas ni presupuestos.
- Esquema del paquete: subir a `esquema_movil_v2.sql` (copiar en `movil/assets/` y actualizar el recurso embebido; el test que compara ambos debe seguir pasando). Tablas nuevas:

```sql
CREATE TABLE ordenes_compra (id INTEGER PRIMARY KEY, numero INTEGER NOT NULL, proveedor TEXT NOT NULL,
  construccion_id INTEGER NOT NULL, fecha TEXT NOT NULL, fecha_entrega TEXT, estado INTEGER NOT NULL);
CREATE TABLE orden_compra_detalles (id INTEGER PRIMARY KEY, orden_compra_id INTEGER NOT NULL,
  insumo_id INTEGER NOT NULL, descripcion TEXT NOT NULL, unidad TEXT, cantidad TEXT NOT NULL,
  recibido_conforme TEXT NOT NULL);
CREATE TABLE recepciones (id INTEGER, id_cliente TEXT PRIMARY KEY, orden_compra_id INTEGER NOT NULL,
  tipo_soporte INTEGER NOT NULL, numero_soporte TEXT NOT NULL, fecha_soporte TEXT NOT NULL,
  pendiente INTEGER NOT NULL DEFAULT 1);
CREATE TABLE recepcion_detalles (id_cliente_recepcion TEXT NOT NULL, orden_compra_detalle_id INTEGER,
  insumo_id INTEGER NOT NULL, cantidad_conforme TEXT NOT NULL, cantidad_rechazada TEXT NOT NULL,
  motivo_rechazo INTEGER NOT NULL, observacion TEXT);
```

- Sincronización: nuevo `Tipo = "RegistrarRecepcion"` en `OperacionMovilSolicitud`, con un campo nuevo `Recepcion` (`RecepcionMovilSolicitud`: `IdCliente`, `OrdenCompraId`, soporte, líneas). `NumeroActa` deja de ser obligatorio cuando `Tipo` no es de acta (ajustar `SincronizacionMovilValidador`).
- `SincronizadorMovil` delega en `RecepcionServicio` (misma validación que la web). Idempotencia por `IdCliente`. Resultado por operación como hoy (`ResultadoLineaMovil` → generalizar a `ResultadoOperacionMovil` o agregar `RecepcionId`).
- Adjunto: `POST /api/movil/v1/recepciones/{idCliente}/adjunto` después de que la operación quede aplicada; si falla, reintenta en la siguiente sincronización (cola aparte en el dispositivo).
- Una recepción enviada y aceptada no se edita en el dispositivo.

Flutter (`movil/lib/funciones/recepciones/`): lista de pendientes, formulario de recepción, comando `RegistrarRecepcion` en el `outbox`, misma política de reemplazo de paquete que hoy. Sin precios en ninguna pantalla.

---

## 12. Migraciones

Una migración por fase, con `dotnet-ef` (ver README). Nombres sugeridos:

1. `ComprasListaPrecios` – `ProveedorMaterial` (CodigoProveedor, Activo, FechaPrecio), `ListaPrecioProveedor`, `ProveedorMaterialHistorial`.
2. `ComprasOrdenesRecepciones` – `OrdenCompra`, `OrdenCompraDetalle`, secuencia `OrdenCompraNumero`, `Recepcion`, `RecepcionDetalle`, `UsuarioConstruccion`, `TipoUsuario` 5, `ParametroCompras` + semilla, menú 28–33 y permisos.
3. `ComprasFacturas` – columnas nuevas de `Factura` y `FacturaDetalle`, `FacturaOrdenCompra`, índices únicos `(ProveedorId, Numero)` y `Cufe` filtrado. **Data migration**: facturas existentes → `Origen = 1`, `Estado = 4 (Aprobada)`, `Subtotal = Total = SUM(Subtotal)`, `Iva = 0`.

Antes del índice único `(ProveedorId, Numero)`, revisar duplicados en la base del sitio y dejar el script de limpieza en `backend/scripts/`. Generar el script idempotente para producción (`dotnet-ef migrations script --idempotent`) y dejarlo en `backend/publish/` como los anteriores.

---

## 13. Pruebas

Backend (xUnit, SQLite en memoria, como las existentes):

- `CruceFacturaTests` (función pura): precio exacto con tolerancia 0; diferencia de 1 peso con tolerancia 0 → `DiferenciaPrecio`; dentro de 1 % con tolerancia 1 → Ok; facturado > recibido → `FacturadoSinRecibir`; insumo sin OC → `NoPedido`; dos facturas sobre la misma línea de OC; varias OC; total que no cuadra; redondeo dentro de tolerancia.
- `OrdenCompraServicioTests`: no se edita emitida; motivo obligatorio si cambia precio; anular con recepciones falla; estado tras recepciones parciales y totales.
- `RecepcionServicioTests`: obra no permitida → prohibido; rechazo sin motivo → inválido; `IdCliente` repetido → mismo resultado sin duplicar; DTO del Almacenista sin precios.
- `FacturaElectronicaServicioTests`: NIT normalizado; CUFE repetido → conflicto; casado por `CodigoProveedor`; asignación manual guarda el código.
- `ParametroComprasTests`: solo administrador; rango; cambio auditado; factura conciliada no se recalcula al cambiar la tolerancia.
- `SincronizadorMovilTests`: `RegistrarRecepcion` aplicada, repetida e inválida.
- Migración: las facturas existentes quedan `Aprobada` y siguen sumando igual en el tablero (comparar totales antes y después).

Frontend (Vitest): `EditorOrdenCompra` (motivo obligatorio), `TomaRecepcion` (sin columnas de precio), `TomaFacturas` (badges de cruce).

E2E (Playwright, `recorrido.spec.ts`): carga lista → crea y emite OC → Almacenista recibe parcial → admin digita factura → queda Conciliada; segunda factura con precio distinto → Con diferencias → aprobar con justificación. Ampliar `--seed-demo` con un Almacenista, una OC emitida y filas en las vistas de facturas electrónicas de prueba.

Móvil: test de integración en `movil/integration_test/` con el simulador de API: recepción sin conexión → sincroniza → paquete nuevo con la OC en `Recibida`.

---

## 14. Orden de entrega

| Fase | Entrega | Depende de |
| --- | --- | --- |
| 1 | Lista de precios con historial y código del proveedor | — |
| 2 | Perfil Almacenista, `UsuarioConstruccion`, parámetros de compras | — |
| 3 | Órdenes de compra (web + PDF) | 1 |
| 4 | Recepción web | 2, 3 |
| 5 | Recepción en móvil | 4 |
| 6 | Factura ligada a OC + cruce + aprobar/rechazar (digitada) | 3, 4 |
| 7 | Facturas electrónicas por vista | 6 |
| 8 | Tablero: filtro por estado de factura y alertas de compras | 6 |

Cada fase deja `dotnet test`, `npm test`, `npm run build`, `npm run lint` y `flutter test` en verde.

---

## 15. Criterios de aceptación

- [ ] Cargar un Excel de un proveedor deja historial de precios y no borra productos ausentes.
- [ ] Una OC emitida no se puede editar y su PDF sale con el formato de documento de obra.
- [ ] El Almacenista solo ve OC de sus obras y en ninguna pantalla, API ni paquete móvil ve precios.
- [ ] Una recepción hecha sin conexión se sincroniza una sola vez aunque se reintente.
- [ ] Una factura digitada que coincide con lo recibido y con el precio pactado queda Conciliada sin intervención.
- [ ] Con tolerancia 0, una diferencia de 1 peso en el precio de una línea deja la factura Con diferencias.
- [ ] Cambiar la tolerancia desde **Parámetros de compras** queda en auditoría y no altera facturas ya conciliadas.
- [ ] Una factura electrónica no se puede importar dos veces (CUFE).
- [ ] Una factura puede cubrir dos OC del mismo proveedor y el cruce consume los saldos de ambas.
- [ ] Los totales del tablero de facturas existentes no cambian después de la migración.
