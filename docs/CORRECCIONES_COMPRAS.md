# Correcciones del módulo de Compras – App "Arquitectos"

> Documento para **Cursor**. Corrige lo encontrado en la revisión del módulo de compras ya implementado (migración `20261202151106_Compras`).
> Referencia funcional: `docs/MODULO_COMPRAS.md`. Convenciones: `README.md` y `docs/ARQUITECTURA.md`.
> **Alcance:** solo estas 6 correcciones. No agregar funcionalidad nueva. La app móvil va en `docs/MODULO_COMPRAS_MOVIL.md`.
> Cada corrección trae su prueba. Al terminar: `dotnet test backend --configuration Release`, `npm test`, `npm run build`, `npm run lint` en verde.

| # | Severidad | Corrección | Archivos |
| --- | --- | --- | --- |
| F1 | Alta | Una factura sin OC se aprueba sola y se salta el cruce | `Infrastructure/Facturas/FacturaServicio.cs` |
| F2 | Alta | El PDF de la OC muestra precios al Almacenista | `Api/Controllers/ComprasControllers.cs`, `Infrastructure/Compras/OrdenCompraServicio.cs` |
| F3 | Alta | PDF, saldos y adjunto no validan la obra del usuario | `OrdenCompraServicio.cs`, `RecepcionServicio.cs`, `ComprasControllers.cs` |
| F4 | Media | Arquitecto y Revisor no pueden tener obras asignadas y no ven ninguna OC | `Infrastructure/Seguridad/UsuarioServicio.cs`, `frontend/src/paginas/Usuarios.tsx`, script SQL |
| D1 | Media | En la factura digitada el total del documento se calcula, así que el cuadre de total nunca falla | `FacturaServicio.cs`, `frontend/src/paginas/TomaFacturas.tsx` |
| D2 | Baja | La recepción idempotente devuelve la recepción previa antes de validar acceso | `Infrastructure/Compras/RecepcionServicio.cs` |
| D3 | Baja | El adjunto PNG/WEBP se sirve como `image/jpeg` | `RecepcionServicio.cs` |

---

## F1 – Factura sin orden de compra

**Hoy** (`FacturaServicio.cs`, método que asigna OC, ~línea 723):

```csharp
factura.OrdenesCompra.Clear();
if (solicitud.OrdenesCompraIds.Count == 0)
{
    factura.Estado = EstadoConciliacionFactura.Aprobada;   // ← se salta el cruce
    return null;
}
```

**Debe ser:** sin OC, la factura también se cruza. Con una lista de OC vacía, `CruceFactura.Cruzar` marca cada línea `NoPedido` y la factura queda `ConDiferencias`. El administrador la aprueba con justificación o la rechaza, como cualquier otra.

```csharp
factura.OrdenesCompra.Clear();
if (solicitud.OrdenesCompraIds.Count > 0)
{
    var ids = solicitud.OrdenesCompraIds.Distinct().ToArray();
    // … validaciones actuales de proveedor y estado de las OC, sin cambios …
    foreach (var orden in ordenes)
    {
        factura.OrdenesCompra.Add(new FacturaOrdenCompra { OrdenCompraId = orden.Id, OrdenCompra = orden });
    }
}

await EjecutarCruceAsync(factura, cancellationToken);
return null;
```

- `EjecutarCruceAsync` debe funcionar con `ids` vacío: la consulta de líneas de OC devuelve vacía y no falla. Verificarlo.
- Las facturas históricas (migradas como `Aprobada`) no se tocan: ya no son editables por la regla existente (~línea 132).
- En `TomaFacturas.tsx`, cuando no se elige OC, mostrar aviso antes de guardar: *"La factura no está ligada a una orden de compra. Quedará con diferencias y deberá aprobarse con justificación."*

**Pruebas** (`ComprasServicioTests` o `FacturaServicioTests`):
- Crear factura sin OC → `Estado = ConDiferencias`, todas las líneas `ResultadoCruce = NoPedido`.
- Aprobarla con justificación → `Aprobada`, `AprobadaPorId` y `JustificacionAprobacion` guardados.

---

## F2 – PDF de la OC sin precios para el Almacenista

**Hoy:** `GET /api/ordenes-compra/{id}/pdf` usa la política `ConsultaCompras` (incluye Almacenista) y `PdfAsync` carga con `CargarAsync(id, true, …)`: siempre con precios.

**Debe ser:**

```csharp
// OrdenCompraServicio
public async Task<ResultadoCompra<byte[]>> PdfAsync(int id, int usuarioId, bool verPrecios, CancellationToken cancellationToken)
{
    if (!await PuedeVerAsync(id, usuarioId, cancellationToken))        // F3
    {
        return ResultadoCompra<byte[]>.Prohibido("No tiene acceso a esta obra.");
    }

    var orden = await CargarAsync(id, verPrecios, cancellationToken);
    return orden is null
        ? ResultadoCompra<byte[]>.NoEncontrado("La orden de compra no está disponible.")
        : ResultadoCompra<byte[]>.Ok(GenerarPdf(orden, verPrecios));
}
```

- `GenerarPdf(OrdenCompraDto orden, bool verPrecios)`:
  - `verPrecios = true`: como hoy (Descripción, Cantidad, Precio, Subtotal, Valor total).
  - `verPrecios = false`: columnas **Descripción, Unidad, Cantidad**; sin `ValorTotal`. Título igual.
- Controlador: `await _servicio.PdfAsync(id, UsuarioId(), VerPrecios(), cancellationToken)` (`VerPrecios()` ya existe en `ComprasControllers.cs`, ~línea 183).
- Revisar que ningún otro endpoint con `ConsultaCompras` o `RecepcionCompras` devuelva `PrecioPactado`, `PrecioLista`, `Subtotal` o `Total` al Almacenista (listado, detalle, saldos, recepciones).

**Pruebas:**
- Almacenista con obra asignada descarga PDF → el texto extraído no contiene el precio de la línea ni la palabra "Subtotal" (usar `PdfPig` si ya está en el proyecto de pruebas; si no, generar con `verPrecios=false` y validar que `CargarAsync` devuelve precios nulos).
- Administrador → PDF con precios, como hoy.

---

## F3 – Validar obra en PDF, saldos y adjunto

**Hoy:**
- `PdfAsync(id)` y `SaldosAsync(id)` en `OrdenCompraServicio` no reciben `usuarioId`.
- `AdjuntoAsync(id)` en `RecepcionServicio` no recibe `usuarioId`.
- Cualquier perfil de `ConsultaCompras` accede a OC y soportes de otras obras con solo cambiar el número en la URL.

**Debe ser:** todos reciben `usuarioId` y validan la obra con la misma regla que ya usa `ObtenerAsync` (helper existente en `OrdenCompraServicio`, ~línea 377) y `RecepcionServicio.PuedeAsync`.

```csharp
public async Task<ResultadoCompra<IReadOnlyList<SaldoLineaDto>>> SaldosAsync(int id, int usuarioId, CancellationToken cancellationToken)
{
    if (!await _context.OrdenesCompra.AnyAsync(item => item.Id == id, cancellationToken))
        return ResultadoCompra<IReadOnlyList<SaldoLineaDto>>.NoEncontrado("La orden de compra no está disponible.");
    if (!await PuedeVerAsync(id, usuarioId, cancellationToken))
        return ResultadoCompra<IReadOnlyList<SaldoLineaDto>>.Prohibido("No tiene acceso a esta obra.");
    // … resto igual …
}

// RecepcionServicio
public async Task<ResultadoCompra<(byte[] Contenido, string Tipo, string Nombre)>> AdjuntoAsync(
    int id, int usuarioId, CancellationToken cancellationToken)
{
    var recepcion = await _context.Recepciones.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
    if (recepcion is null)
        return ResultadoCompra<(byte[], string, string)>.NoEncontrado("El soporte no está disponible.");

    var acceso = await PuedeAsync(recepcion.OrdenCompraId, usuarioId, cancellationToken);
    if (acceso is not null)
        return ResultadoCompra<(byte[], string, string)>.Prohibido(acceso);
    // … resto igual (ver D3) …
}
```

- Mover la regla a un solo lugar para no duplicarla: `ObrasPermitidas.PuedeVerOrdenAsync(context, usuarioId, ordenId)` en `Infrastructure/Compras/ObrasPermitidas.cs`, y que `OrdenCompraServicio` y `RecepcionServicio` la usen.
- Controladores: pasar `UsuarioId()` en `Pdf`, `Saldos` y `Adjunto`. `Prohibido` → 403 con el `Traducir` existente.

**Pruebas:** para cada uno de los tres endpoints, usuario Almacenista con otra obra → `Prohibido`; con su obra → `Ok`; administrador → `Ok`.

---

## F4 – Obras para Arquitecto y Revisor

**Hoy:** `ObrasPermitidas.IdsAsync` filtra a Almacenista, Arquitecto y Revisor por `UsuarioConstruccion`, pero `UsuarioServicio.AsignarObrasAsync` (~línea 271) solo guarda obras si el perfil es Almacenista. Resultado: Arquitecto y Revisor ven listas vacías.

**Debe ser:**

1. `UsuarioServicio.AsignarObrasAsync` acepta Almacenista, Arquitecto y Revisor:

```csharp
private static readonly int[] PerfilesConObras =
    [PerfilesUsuario.Almacenista, PerfilesUsuario.Arquitecto, PerfilesUsuario.Revisor];

private async Task AsignarObrasAsync(int usuarioId, int tipoUsuarioId, List<int> construccionIds, CancellationToken cancellationToken)
{
    var actuales = await _context.UsuarioConstrucciones.Where(item => item.UsuarioId == usuarioId).ToListAsync(cancellationToken);
    _context.UsuarioConstrucciones.RemoveRange(actuales);
    if (!PerfilesConObras.Contains(tipoUsuarioId))
    {
        return;                       // cambiar a otro perfil limpia sus obras
    }
    // … alta de construccionIds como hoy …
}
```

2. Validación: Almacenista **debe** tener al menos una obra (sin obras no puede recibir). Arquitecto y Revisor pueden quedar sin obras.
3. `Usuarios.tsx`: mostrar el selector de obras para Almacenista, Arquitecto y Revisor (hoy solo Almacenista). Texto de ayuda para Arquitecto/Revisor: *"Obras cuyas órdenes de compra puede consultar."*
4. El DTO de usuario (`ContratosUsuario.cs`) devuelve `ConstruccionIds` para esos tres perfiles, para que la edición cargue lo guardado.
5. Script de carga inicial para usuarios existentes, `backend/scripts/obras_por_usuario_inicial.sql`. Asigna a cada Arquitecto y Revisor las obras donde aparecen en actas. Idempotente:

```sql
INSERT INTO UsuarioConstrucciones (UsuarioId, ConstruccionId)
SELECT DISTINCT u.Id, d.ConstruccionId
FROM Usuarios u
JOIN Actas a ON (u.TipoUsuarioId = 2 AND a.ArquitectoId = u.ArquitectoId)
             OR (u.TipoUsuarioId = 4 AND a.RevisorId = u.RevisorId)
JOIN ActaDetalles d ON d.NumeroActa = a.NumeroActa
WHERE u.Activo = 1
  AND NOT EXISTS (SELECT 1 FROM UsuarioConstrucciones x
                  WHERE x.UsuarioId = u.Id AND x.ConstruccionId = d.ConstruccionId);
```

Verificar nombres reales de tablas y columnas contra `ArquitectosDbContextModelSnapshot.cs` antes de dejar el script. No se ejecuta en la migración: lo corre quien opera el servidor, después de revisarlo.

**Pruebas:**
- Crear Arquitecto con dos obras → `IdsAsync` devuelve esas dos; `ListarAsync` de OC solo trae las de esas obras.
- Cambiar un Almacenista a Contratista → sus `UsuarioConstruccion` se borran.
- Crear Almacenista sin obras → `Invalido`.

---

## D1 – Total del documento en la factura digitada

**Hoy:**
- `TomaFacturas.tsx` envía `subtotal = suma de líneas` y `total = suma + IVA`. Son valores calculados, no los del papel.
- `FacturaServicio` (~línea 720): `factura.Total = solicitud.Total == 0 ? factura.Subtotal + factura.Iva : solicitud.Total;`
- Con eso la regla "Total no cuadra" nunca se dispara en una factura digitada.

**Debe ser:**

1. `TomaFacturas.tsx` pide tres campos del documento, digitados tal como vienen impresos: **Subtotal**, **IVA** y **Total**. Debajo, en solo lectura, la suma de las líneas y la diferencia contra el subtotal digitado (resaltada si supera `ToleranciaRedondeo`).
2. El frontend envía esos tres valores sin recalcular.
3. Backend, para `Origen = Manual`:
   - `Subtotal > 0` y `Total > 0` obligatorios; `Iva >= 0`. Si no → `Invalido("Indique el subtotal, el IVA y el total de la factura.")`.
   - Quitar el respaldo `solicitud.Total == 0 ? … : …`. Se guarda lo que llega.
   - El cruce compara suma de líneas vs. `Subtotal` y `Subtotal + Iva` vs. `Total` con `ToleranciaRedondeo` (ya lo hace `CruceFactura`).
4. Para `Origen = Electronica` no cambia nada: los valores vienen de la vista.

**Pruebas:**
- Factura digitada con líneas que suman 1.000.000 y subtotal digitado 1.050.000 (tolerancia 100) → `ConDiferencias`, `TotalCuadra = false`.
- Mismo caso con subtotal 1.000.050 → cuadra.
- Total 0 → `Invalido`.

---

## D2 – Orden de validaciones en la recepción idempotente

**Hoy** (`RecepcionServicio.GuardarAsync`, ~línea 130): si llega un `IdCliente` ya registrado, devuelve la recepción previa **antes** de validar que el usuario tenga acceso a la obra.

**Debe ser:**

```csharp
var acceso = await PuedeAsync(ordenId, usuarioId, cancellationToken);
if (acceso is not null)
{
    return ResultadoCompra<RecepcionDto>.Prohibido(acceso);
}

if (solicitud.IdCliente is Guid idCliente)
{
    var previa = await _context.Recepciones.AsNoTracking()
        .Include(item => item.Detalles).ThenInclude(detalle => detalle.Insumo)
        .SingleOrDefaultAsync(item => item.IdCliente == idCliente, cancellationToken);
    if (previa is not null)
    {
        return previa.UsuarioId == usuarioId && previa.OrdenCompraId == ordenId
            ? ResultadoCompra<RecepcionDto>.Ok(Mapear(previa))
            : ResultadoCompra<RecepcionDto>.Conflicto("El identificador de la recepción ya fue usado.");
    }
}
```

- Si `ResultadoCompra` no tiene `Conflicto`, agregarlo y mapearlo a 409 en `Traducir`.

**Pruebas:** mismo `IdCliente` y mismo usuario → `Ok` sin duplicar; mismo `IdCliente` con otro usuario → `Conflicto`; usuario sin la obra → `Prohibido` aunque el `IdCliente` exista.

---

## D3 – Tipo de contenido del adjunto

**Hoy** (`AdjuntoAsync`): todo lo que no es `.pdf` se sirve como `image/jpeg`, aunque el archivo sea `.png` o `.webp`.

**Debe ser:**

```csharp
var tipo = Path.GetExtension(nombre).ToLowerInvariant() switch
{
    ".pdf" => "application/pdf",
    ".png" => "image/png",
    ".webp" => "image/webp",
    ".jpg" or ".jpeg" => "image/jpeg",
    _ => "application/octet-stream"
};
```

- Al guardar, rechazar extensiones fuera de `.pdf .jpg .jpeg .png .webp` con `Invalido("El soporte debe ser PDF o imagen.")` en lugar de guardarlas como `.bin`.

**Prueba:** subir `.png` → al descargar, `Content-Type: image/png`; subir `.exe` → `Invalido`.

---

## Criterios de aceptación

- [ ] Ninguna factura nueva queda `Aprobada` sin pasar por el cruce o por una aprobación con justificación.
- [ ] El Almacenista no ve precios en ninguna respuesta del API ni en el PDF.
- [ ] Ningún perfil distinto de Administrador accede a OC, saldos, PDF o soportes de obras que no tiene asignadas.
- [ ] Arquitecto y Revisor ven las OC de sus obras asignadas.
- [ ] Una factura digitada cuyo subtotal impreso no coincide con sus líneas queda `ConDiferencias`.
- [ ] Todas las pruebas nuevas y existentes pasan.
