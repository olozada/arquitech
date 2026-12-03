# Módulo de Compras – App móvil (Almacenista)

> Documento para **Cursor**. Extiende la app Flutter `C:\Arquitectos\movil` y su backend (`Arquitectos.Api/Controllers/Movil`, `Arquitectos.Infrastructure/Movil`).
> Antes de empezar, lee `docs/MOVIL.md` (arquitectura offline, paquete, outbox, seguridad), `docs/MODULO_COMPRAS.md` §6 y §11 y `docs/CORRECCIONES_COMPRAS.md` (aplicarlas primero: esta fase usa `ObrasPermitidas.PuedeVerOrdenAsync` y la validación corregida de `RecepcionServicio`).
> **Objetivo:** el **Almacenista** registra recepciones de órdenes de compra desde el celular, **sin conexión**, con foto del soporte, **sin ver precios**. Es parte de la primera fase.

---

## 0. Qué existe hoy

| Pieza | Estado |
| --- | --- |
| `RecepcionServicio` (web) | Hecho: valida obra, cantidades, motivo de rechazo, adjunto ≤ 10 MB, idempotencia por `Recepcion.IdCliente`, recalcula estado de la OC |
| `PerfilesUsuario.EsOperativo` | Solo Arquitecto, Contratista, Revisor. El Almacenista **no** entra al móvil |
| Política `PerfilOperativo` | Igual: sin Almacenista |
| `GeneradorPaqueteMovil` | Solo actas y presupuestos; rechaza perfiles no operativos (~línea 123) |
| `SincronizacionMovilValidador` | `Tipos = [AgregarLinea, EditarLinea, EliminarLinea, RevisarLinea]`; `NumeroActa` obligatorio |
| Esquema del paquete | `esquema_movil_v1.sql` (embebido en Infrastructure y copia en `movil/assets/`); `outbox.numero_acta NOT NULL` |
| Flutter | `lib/funciones/{actas,presupuestos,pendientes,cuenta,inicio,autenticacion}`; sin compras. No hay paquete para cámara |

**No romper:** Arquitecto, Contratista y Revisor siguen igual. Ninguno recibe compras en el móvil en esta fase.

---

## 1. Reglas

1. Solo el Almacenista usa compras en el móvil. El Administrador no usa la app (como hoy).
2. El Almacenista **no ve actas ni presupuestos** en el móvil, solo **Recepciones**, **Pendientes** y **Cuenta**.
3. **Ningún precio** viaja al dispositivo del Almacenista: ni en el paquete, ni en respuestas de sincronización, ni en logs.
4. Una recepción registrada sin conexión queda en la cola y se envía al volver la señal. Una vez aceptada por el servidor **no se edita** en el dispositivo (las correcciones las hace el administrador en la web con un ajuste).
5. La foto del soporte es opcional. Se sube después de que la recepción quedó aplicada; si falla, se reintenta en la siguiente sincronización.
6. El servidor es autoritativo: después de sincronizar sin cola pendiente, el dispositivo reemplaza su base con un paquete nuevo (misma política que hoy).

---

## 2. Backend

### 2.1 Perfil móvil

```csharp
// Application/Usuarios/PerfilesUsuario.cs
public static bool EsOperativo(int tipoUsuarioId) =>
    tipoUsuarioId is Arquitecto or Contratista or Revisor;          // sin cambio: lo usan actas

public static bool UsaMovil(int tipoUsuarioId) =>
    EsOperativo(tipoUsuarioId) || tipoUsuarioId == Almacenista;
```

- **No** agregar Almacenista a `EsOperativo`: actas y la liga a persona del catálogo dependen de esa función.
- `AutenticacionServicio.Movil.cs` (~línea 97): usar `UsaMovil` en lugar de `EsOperativo`.
- Nueva política en `Politicas.cs`:

```csharp
public const string UsuarioMovil = "UsuarioMovil";
opciones.AddPolicy(UsuarioMovil, p => p.RequireRole(
    Perfiles.Arquitecto, Perfiles.Contratista, Perfiles.Revisor, Perfiles.Almacenista));
```

- `PaqueteMovilController` y `SincronizacionMovilController`: cambiar `PerfilOperativo` → `UsuarioMovil`. Revisar cualquier otro uso de `PerfilOperativo` en `Controllers/Movil`.
- Login móvil del Almacenista sin obras asignadas → rechazar con mensaje *"No tiene obras asignadas. Pida al administrador que se las asigne."*

### 2.2 Esquema del paquete v2

Crear `Infrastructure/Movil/esquema_movil_v2.sql` (recurso embebido) y su copia exacta `movil/assets/esquema_movil_v2.sql`. Borrar las v1 y actualizar `EsquemaPaqueteMovil.Recurso`, `pubspec.yaml` (assets) y la constante de versión del esquema (`meta.version_esquema = 2`, `user_version = 2`). El test que compara el recurso embebido con el asset debe apuntar a v2.

Cambios respecto a v1:

```sql
-- outbox: numero_acta deja de ser obligatorio y se agrega la entidad
CREATE TABLE outbox (id_operacion TEXT PRIMARY KEY, secuencia INTEGER NOT NULL UNIQUE, tipo TEXT NOT NULL,
  entidad TEXT NOT NULL DEFAULT 'acta',            -- acta | recepcion
  numero_acta INTEGER, local_id TEXT, payload_json TEXT NOT NULL, creada_en TEXT NOT NULL,
  estado TEXT NOT NULL DEFAULT 'pendiente', intentos INTEGER NOT NULL DEFAULT 0, resultado_json TEXT);

-- Compras (solo con filas para Almacenista; vacías para los demás perfiles)
CREATE TABLE ordenes_compra (id INTEGER PRIMARY KEY, numero INTEGER NOT NULL, numero_texto TEXT NOT NULL,
  proveedor TEXT NOT NULL, construccion_id INTEGER NOT NULL, fecha TEXT NOT NULL, fecha_entrega TEXT,
  lugar_entrega TEXT, observacion TEXT, estado INTEGER NOT NULL);
CREATE INDEX ix_oc_construccion ON ordenes_compra(construccion_id);

CREATE TABLE orden_compra_detalles (id INTEGER PRIMARY KEY, orden_compra_id INTEGER NOT NULL REFERENCES ordenes_compra(id),
  insumo_id INTEGER NOT NULL, descripcion TEXT NOT NULL, unidad TEXT,
  cantidad TEXT NOT NULL,                          -- pedida
  recibido_conforme TEXT NOT NULL,                 -- acumulado en servidor al generar el paquete
  recibido_local TEXT NOT NULL DEFAULT '0');       -- sumado por recepciones offline aún no aplicadas
CREATE INDEX ix_ocd_orden ON orden_compra_detalles(orden_compra_id);

CREATE TABLE recepciones (local_id TEXT PRIMARY KEY,   -- id_cliente
  id INTEGER UNIQUE,                                  -- id del servidor (NULL si aún no se aplica)
  orden_compra_id INTEGER NOT NULL, tipo_soporte INTEGER NOT NULL, numero_soporte TEXT NOT NULL,
  fecha_soporte TEXT NOT NULL, observacion TEXT, fecha_registro TEXT NOT NULL,
  tiene_adjunto INTEGER NOT NULL DEFAULT 0,
  estado_local TEXT NOT NULL DEFAULT 'sincronizado');  -- sincronizado | nuevo | rechazado
CREATE INDEX ix_rec_orden ON recepciones(orden_compra_id);

CREATE TABLE recepcion_detalles (recepcion_local_id TEXT NOT NULL REFERENCES recepciones(local_id),
  orden_compra_detalle_id INTEGER, insumo_id INTEGER NOT NULL, descripcion TEXT NOT NULL,
  cantidad_conforme TEXT NOT NULL, cantidad_rechazada TEXT NOT NULL, motivo_rechazo INTEGER NOT NULL,
  observacion TEXT);
```

`esquema_pendientes_v1.sql` → `esquema_pendientes_v2.sql`, agregar (sobrevive al reemplazo del paquete):

```sql
CREATE TABLE adjuntos_pendientes (id_cliente TEXT PRIMARY KEY, ruta_local TEXT NOT NULL,
  nombre TEXT NOT NULL, intentos INTEGER NOT NULL DEFAULT 0, ultimo_error TEXT, creado_en TEXT NOT NULL);
```

### 2.3 Paquete para el Almacenista (`GeneradorPaqueteMovil`)

En `CargarAsync`:

```csharp
if (!PerfilesUsuario.UsaMovil(usuario.TipoUsuarioId)) { /* rechazo actual */ }

if (usuario.TipoUsuarioId == PerfilesUsuario.Almacenista)
{
    await CargarComprasAsync(datos, usuarioId, cancellationToken);   // nuevo
    return datos;                                                    // sin actas ni presupuestos
}
// … flujo actual de actas/presupuestos para los demás perfiles …
```

`CargarComprasAsync`:
- Obras: `ObrasPermitidas.IdsAsync(usuarioId)`.
- `ordenes_compra`: estado `Emitida` o `RecibidaParcial`, de esas obras. `numero_texto` con el mismo formato de la web (`OC-000123`). `proveedor` = nombre del proveedor.
- `orden_compra_detalles`: de esas OC. `recibido_conforme` = suma de `RecepcionDetalle.CantidadConforme` por línea (incluye ajustes). **Sin** `PrecioPactado`, `PrecioLista`, `Subtotal`.
- `recepciones` + `recepcion_detalles`: de esas OC, de los últimos `OpcionesMovil.MesesHistorial` meses. `estado_local = 'sincronizado'`.
- `construcciones`: solo las obras del usuario. `insumos` y `unidades_medida`: solo los referenciados.
- Tablas de actas/presupuestos vacías.
- Para Arquitecto/Contratista/Revisor las tablas de compras van vacías.

### 2.4 Sincronización: `RegistrarRecepcion`

Contratos (`Application/Movil/SincronizacionMovil.cs`):

```csharp
public sealed class OperacionMovilSolicitud
{
    // … campos actuales …
    public int NumeroActa { get; set; }                 // se mantiene; 0 cuando Tipo no es de acta
    public RecepcionMovilSolicitud? Recepcion { get; set; }
}

public sealed class RecepcionMovilSolicitud
{
    public Guid IdCliente { get; set; }
    public int OrdenCompraId { get; set; }
    public TipoSoporteRecepcion TipoSoporte { get; set; }
    public string NumeroSoporte { get; set; } = "";
    public DateOnly FechaSoporte { get; set; }
    public string? Observacion { get; set; }
    public List<LineaRecepcionMovilSolicitud> Lineas { get; set; } = [];
}

public sealed class LineaRecepcionMovilSolicitud
{
    public int? OrdenCompraDetalleId { get; set; }
    public int InsumoId { get; set; }
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] public decimal CantidadConforme { get; set; }
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] public decimal CantidadRechazada { get; set; }
    public MotivoRechazoRecepcion MotivoRechazo { get; set; }
    public string? Observacion { get; set; }
}

// ResultadoLineaMovil: agregar al final (no rompe clientes v1)
public sealed record ResultadoLineaMovil(
    Guid IdOperacion, string Estado, int? LineaId, Guid? IdCliente, string? RowVersion,
    string? Mensaje, LineaServidorMovil? LineaServidor, int? RecepcionId = null);
```

Validador (`SincronizacionMovilValidador`):
- `Tipos = [AgregarLinea, EditarLinea, EliminarLinea, RevisarLinea, RegistrarRecepcion]`.
- `NumeroActa > 0` solo cuando `Tipo` es de acta.
- `RegistrarRecepcion`: `Recepcion` no nulo, `IdCliente` no vacío, `OrdenCompraId > 0`, `NumeroSoporte` no vacío (≤ 40), `FechaSoporte` no default ni futura, `Lineas.Count >= 1`, cantidades ≥ 0, suma > 0 por línea, rechazo > 0 ⇒ motivo ≠ `Ninguno`.
- `VersionEsquema` debe ser 2 (ver §2.6).

`SincronizadorMovil`:
- Si el usuario es Almacenista y llega una operación de acta → resultado `rechazada` con mensaje *"Operación no permitida para su perfil."*
- Si no es Almacenista y llega `RegistrarRecepcion` → igual, `rechazada`.
- `RegistrarRecepcion` → mapear a `RecepcionSolicitud` y llamar a **`RecepcionServicio.RegistrarAsync`** (misma lógica que la web; sin adjunto). No duplicar validaciones.
- Mapeo de resultado: `Ok` → `aplicada` + `RecepcionId`; `Invalido`/`Prohibido`/`Conflicto` → `rechazada` + mensaje; `NoEncontrado` (OC anulada/cerrada) → `rechazada`.
- Idempotencia doble: por `IdOperacion` (como hoy, `OperacionMovil`) y por `Recepcion.IdCliente` (en `RecepcionServicio`).
- Tras aplicar recepciones: `RequiereNuevoPaquete = true`.
- Registrar en log solo ids y cantidades, nunca precios.

### 2.5 Adjunto desde el móvil

```
POST /api/movil/v1/recepciones/{idCliente:guid}/adjunto     (UsuarioMovil + ExigirVersionApp)
multipart: archivo
```

- Busca la recepción por `IdCliente`; si no existe → 404 (el cliente reintenta luego).
- Valida que `recepcion.UsuarioId == usuarioId`; si no → 403.
- Si ya tiene adjunto → 200 sin cambiar nada (idempotente).
- Reutiliza el guardado de adjuntos de `RecepcionServicio` (extraer a un método `GuardarAdjuntoAsync(recepcionId, stream, nombre)`): mismas extensiones y límite de 10 MB.

### 2.6 Versión mínima de la app

El esquema v2 no es compatible con clientes v1. Subir la versión mínima de app (la que usa `ExigirVersionAppAttribute` / `VersionApp`) a la versión de esta entrega. Un cliente viejo recibe la respuesta actual de "actualice la app" y la pantalla `/actualice` existente.

---

## 3. Flutter

### 3.1 Dependencias

`pubspec.yaml`: agregar `image_picker` (cámara y galería). Android: permiso de cámara en el manifest solo si `image_picker` lo exige en la versión usada; iOS: `NSCameraUsageDescription` y `NSPhotoLibraryUsageDescription` en `Info.plist` ("Para adjuntar la remisión o factura recibida").

### 3.2 Estructura

```
lib/funciones/recepciones/
  recepciones_modelos.dart        OrdenPendiente, LineaOrden, RecepcionLocal, LineaRecepcion (sin precios)
  lista_recepciones.dart          Pantalla de OC pendientes
  tomar_recepcion.dart            Formulario de recepción
  detalle_orden_movil.dart        Saldos por línea + recepciones hechas
lib/core/db/consultas_compras.dart
lib/app/controlador_recepciones.dart
lib/sincronizacion/
  modelos.dart                    + RecepcionSincronizacion, LineaRecepcionSincronizacion
  cola_movil.dart                 + encolarRecepcion(...)
  sincronizador_movil.dart        + manejo de RegistrarRecepcion y subida de adjuntos
```

### 3.3 Navegación por perfil

`enrutador.dart` / `inicio_pantalla.dart`:
- `tipo_usuario_id == 5` (Almacenista): inicio con tarjetas **Recepciones**, **Pendientes** y **Cuenta**. Rutas `/actas*` y `/presupuestos*` redirigen a `/recepciones`.
- Demás perfiles: sin cambios; `/recepciones*` redirige a `/inicio`.

Rutas nuevas:

```dart
GoRoute(path: '/recepciones', builder: (c, s) => const ListaRecepciones()),
GoRoute(path: '/recepciones/:ordenId', builder: (c, s) => DetalleOrdenMovil(ordenId: int.parse(s.pathParameters['ordenId']!)),
  routes: [ GoRoute(path: 'nueva', builder: (c, s) => TomarRecepcion(ordenId: int.parse(s.pathParameters['ordenId']!))) ]),
```

### 3.4 Pantallas

**Lista de recepciones** (`/recepciones`)
- OC del paquete agrupadas por obra. Cada tarjeta: `numero_texto`, proveedor, fecha de entrega, % recibido (`(recibido_conforme + recibido_local) / cantidad` sumado por líneas, tope 100 %).
- Indicador "pendiente de enviar" si la OC tiene recepciones `estado_local = 'nuevo'`.
- Buscar por número de OC o proveedor. Pull-to-refresh = sincronizar.

**Detalle de la OC** (`/recepciones/:ordenId`)
- Por línea: descripción, unidad, pedido, recibido, saldo. **Sin precios.**
- Lista de recepciones hechas (soporte, fecha, estado local).
- Botón **Registrar recepción** (deshabilitado si saldo total = 0 y la OC está `Recibida`).

**Tomar recepción** (`/recepciones/:ordenId/nueva`)
- Soporte: tipo (Remisión / Factura), número, fecha (por defecto hoy, no futura), observación.
- Foto: botones **Tomar foto** / **Elegir de galería**; vista previa; quitar.
- Grilla por línea: pedido, saldo, **conforme** (precargado con el saldo), **rechazado** (0), motivo (visible si rechazado > 0).
- **Agregar línea no pedida**: insumo de los del paquete, conforme, rechazado, motivo, observación (`orden_compra_detalle_id = null`).
- Validaciones locales iguales a las del servidor (§2.4). Mensajes con `core/errores/mensajes.dart`.
- Confirmar → diálogo resumen → guardar local y volver al detalle.

### 3.5 Guardado local y cola

En una transacción:
1. `id_cliente = Uuid().v4()`.
2. Insertar `recepciones` (`estado_local = 'nuevo'`) y `recepcion_detalles`.
3. Sumar `cantidad_conforme` a `orden_compra_detalles.recibido_local`.
4. Si hay foto: copiarla a `getApplicationSupportDirectory()/adjuntos/<id_cliente>.<ext>` (excluida de respaldo igual que la base) e insertar en `adjuntos_pendientes`.
5. Encolar en `outbox`: `tipo = 'RegistrarRecepcion'`, `entidad = 'recepcion'`, `numero_acta = NULL`, `local_id = id_cliente`, `payload_json` con la recepción.

- La compactación de la outbox **no** aplica a `RegistrarRecepcion` (cada recepción es un hecho, no se fusiona).
- Una recepción `nuevo` no se edita ni se borra desde la UI. Si el usuario se equivocó antes de sincronizar: botón **Descartar** (borra la fila local, resta `recibido_local`, quita de outbox y adjuntos pendientes), solo mientras siga `nuevo` y no se haya enviado.

### 3.6 Sincronizador

- Enviar operaciones en orden de `secuencia`, como hoy, con `versionEsquema = 2`.
- Resultado `aplicada` de `RegistrarRecepcion` → marcar outbox `aplicada`; la recepción local queda hasta el reemplazo del paquete.
- Resultado `rechazada` → outbox a `pendientes` (pantalla existente) con el mensaje del servidor; `recepciones.estado_local = 'rechazado'`; restar su `recibido_local`. El usuario puede **descartarla** desde Pendientes.
- Después de procesar la respuesta, subir `adjuntos_pendientes` cuya recepción ya fue aplicada: `POST /api/movil/v1/recepciones/{idCliente}/adjunto`. 200 → borrar archivo y fila; 404 → dejar para la próxima; otro error → `intentos++`, `ultimo_error`. Tras 5 intentos fallidos, mostrarlo en Pendientes con opción de reintentar o descartar la foto.
- Regla actual de reemplazo: si outbox y envíos quedaron en cero → descargar paquete nuevo. Los adjuntos pendientes **no** bloquean el reemplazo (viven en la base de pendientes).

### 3.7 Seguridad

- Sin precios en modelos, consultas, pantallas ni logs del Almacenista. Los modelos de `recepciones_modelos.dart` no tienen campos de precio.
- Revocación del dispositivo y cierre de sesión: además de lo que ya se borra, borrar `adjuntos/` y `adjuntos_pendientes`.
- `FLAG_SECURE` y velo de privacidad aplican también a estas pantallas (ya son globales; verificar).

---

## 4. Pruebas

Backend (`Arquitectos.Tests`):
- `PaqueteMovilTests`:
  - Almacenista con dos obras → paquete con sus OC `Emitida`/`RecibidaParcial`, sin actas ni presupuestos.
  - El SQL/JSON del paquete del Almacenista **no** contiene el valor de ningún `PrecioPactado` de las OC sembradas.
  - Arquitecto → tablas de compras vacías, actas como hoy.
  - El recurso embebido `esquema_movil_v2.sql` es igual a `movil/assets/esquema_movil_v2.sql`.
- `SincronizadorMovilTests`:
  - `RegistrarRecepcion` válida → `aplicada`, `RecepcionId`, OC pasa a `RecibidaParcial`.
  - Reenvío con el mismo `IdOperacion` y con otro `IdOperacion` pero mismo `IdCliente` → una sola recepción.
  - OC de otra obra → `rechazada`.
  - Almacenista envía `AgregarLinea` → `rechazada`; Arquitecto envía `RegistrarRecepcion` → `rechazada`.
  - Rechazo sin motivo → `rechazada` (validador).
- `AuthMovilTests`: Almacenista con obras entra; sin obras → rechazo con el mensaje de §2.1; Administrador sigue rechazado.
- Adjunto móvil: dueño → 200; otro usuario → 403; recepción inexistente → 404; segunda subida → 200 sin cambios.

Flutter:
- Unitarias: guardado local suma `recibido_local`; descartar lo resta; `rechazada` lo resta; compactación ignora `RegistrarRecepcion`; validaciones locales.
- Widget: `TomarRecepcion` y `DetalleOrdenMovil` no muestran ningún texto con formato de moneda; motivo aparece solo con rechazado > 0.
- Integración (`movil/integration_test/`, extender `simulador_api_movil.dart` y `servidor_movil_prueba.dart`): login Almacenista → paquete → recepción sin conexión con foto → reconectar → sincroniza, sube foto, descarga paquete nuevo con la OC en `RecibidaParcial` y `recibido_local = 0`.

`flutter test`, `flutter analyze` y `dotnet test` en verde; el workflow `.github/workflows/movil.yml` debe pasar.

---

## 5. Orden de trabajo

1. Backend: perfil móvil y política (§2.1).
2. Esquema v2 y paquete del Almacenista (§2.2, §2.3) + pruebas de paquete.
3. Sincronización `RegistrarRecepcion` (§2.4) + pruebas.
4. Adjunto móvil y versión mínima (§2.5, §2.6).
5. Flutter: esquema v2, consultas y navegación por perfil (§3.2, §3.3).
6. Pantallas y guardado local (§3.4, §3.5).
7. Sincronizador y adjuntos (§3.6).
8. Pruebas Flutter e integración; actualizar `docs/MOVIL.md` con el perfil Almacenista, el esquema v2 y el flujo de adjuntos.

---

## 6. Criterios de aceptación

- [ ] Un Almacenista con obras asignadas inicia sesión en el móvil y solo ve Recepciones, Pendientes y Cuenta.
- [ ] Sin conexión registra una recepción con foto; al reconectar se aplica una sola vez y la foto queda en el servidor.
- [ ] El saldo de la OC en el dispositivo refleja la recepción offline antes de sincronizar.
- [ ] Una recepción rechazada por el servidor aparece en Pendientes con el motivo y se puede descartar.
- [ ] En ninguna pantalla, tabla local, respuesta del API ni log del Almacenista aparece un precio.
- [ ] Arquitecto, Contratista y Revisor siguen funcionando igual que antes.
- [ ] Una app con esquema v1 recibe la pantalla de actualización.
