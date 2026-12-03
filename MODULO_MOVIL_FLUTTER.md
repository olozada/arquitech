# MODULO_MOVIL_FLUTTER — App móvil offline para Arquitecto, Contratista y Revisor

> Para Cursor. Implementar por fases (sección 10), un commit por fase, con pruebas en verde al cierre de cada una.
> Reglas vigentes del repo: migraciones solo con `dotnet-ef migrations add`; no secretos en git; nada se escribe en la raíz; `dotnet test`, `has-pending-model-changes`, `npm test/build/lint` en verde.
> **Prerequisito:** cerrar el Bloque 0 y el Bloque 1 (C1/C2) de `AUDITORIA_MEJORAS_2.md` antes de empezar.

---

## 1. Objetivo y decisiones

App Flutter (Android e iOS) para los perfiles **Arquitecto (2), Contratista (3) y Revisor (4)** que funciona **sin conexión**:

1. Al iniciar sesión, el backend **genera una base SQLite en el servidor** con los datos que el usuario puede ver, la **comprime (gzip)** y la envía al móvil.
2. El usuario trabaja contra esa base local (offline).
3. Las operaciones quedan en una **cola local (outbox)** y se **sincronizan** con SQL Server cuando hay conexión. El servidor aplica **las mismas reglas que la web**.
4. Tras sincronizar, el móvil descarga un paquete nuevo (estado autoritativo del servidor).

Decisiones tomadas (cambiar aquí si el usuario lo pide):

| Tema | Decisión |
|---|---|
| Qué se sincroniza hacia el servidor | **Comandos de negocio** (agregar/editar/eliminar línea, revisar línea), no diferencias de filas. Así el servidor reaplica permisos y validaciones. |
| Qué baja del servidor | **Paquete SQLite completo** del usuario (no deltas) tras cada sincronización. El volumen por usuario es pequeño. Deltas quedan fuera de alcance (fase futura). |
| Concurrencia | Optimista **por línea** (`ActaDetalle.RowVersion`). Conflicto → la operación se rechaza y se muestra al usuario. Nunca "gana el último" en silencio. |
| Idempotencia | Cada operación lleva `IdOperacion` (UUID). El servidor guarda el resultado y lo devuelve si se reenvía. |
| Ids de líneas nuevas | El móvil genera `IdCliente` (UUID) y el servidor lo persiste en `ActaDetalle.IdCliente` (único). |
| Base local | SQLite cifrada con **SQLCipher** en el dispositivo (el servidor envía SQLite plano por TLS; el móvil lo convierte a cifrado con `sqlcipher_export` y borra el plano). |
| Autenticación móvil | Bearer JWT (20 min) + refresh token rotativo en el cuerpo (no cookies), ligado a un **dispositivo** registrado y revocable desde la web. |
| Lo que solo funciona en línea | Login inicial, cambio de contraseña, PDF del acta, PDF/Excel del presupuesto. |
| Administrador | **No** usa la app (la web sigue siendo su herramienta). Login móvil de un administrador → 403. |

---

## 2. Funcionalidad por perfil (paridad con la web actual)

Fuente: `ActasController`, `ActaServicio` (`EditarActa.cs`, `RevisarActa.cs`, `CerrarActa.cs`, `CrearActa.cs`), `PermisosActa`, `PresupuestosController`, `SemillaInicial` (menú: perfiles operativos ven *Actas* (11) y *Cambiar contraseña* (16); el arquitecto además *Presupuestos de obra* (18/19)).

| Funcionalidad | Arquitecto | Contratista | Revisor | Offline |
|---|---|---|---|---|
| Ver listado de **sus** actas (`PermisosActa.PuedeVer`: acta donde es su arquitecto/contratista/revisor) con filtros (número, fechas, abierta/cerrada, obra, nombres) y total aprobado | ✅ | ✅ | ✅ | ✅ |
| Ver detalle del acta (encabezado, líneas, total = suma de líneas **aprobadas**) | ✅ | ✅ | ✅ | ✅ |
| Crear acta / editar encabezado / observación / cerrar o abrir acta | ❌ (solo admin en web) | ❌ | ❌ | — |
| **Agregar** línea propia (`TipoUsuarioId` = su perfil) en acta **abierta** | ✅ | ✅ | ❌ (`MensajeRevisorAgrega`) | ✅ |
| **Editar / eliminar** solo líneas de su perfil, acta abierta | ✅ | ✅ | ❌ | ✅ |
| Ver líneas de otros perfiles (solo lectura) | ✅ | ✅ | ✅ | ✅ |
| **Aprobar / rechazar** cada línea (acta abierta) | ❌ | ❌ | ✅ | ✅ |
| Ligar la línea a un **ítem de presupuesto aprobado** de la misma construcción (rellena concepto, unidad, precio, descripción) | ✅ | ✅ | — | ✅ |
| PDF del acta | ✅ | ✅ | ✅ | ❌ (en línea) |
| Presupuestos de obra: listado, detalle de solo lectura, validación y seguimiento vs actas | ✅ | ❌ | ❌ | ✅ (snapshot) |
| PDF / Excel del presupuesto | ✅ | ❌ | ❌ | ❌ (en línea) |
| Cambiar contraseña (y cambio obligatorio si `DebeCambiarContrasena`) | ✅ | ✅ | ✅ | ❌ (en línea) |

Reglas que el móvil valida localmente **y** el servidor revalida (copiadas de `ValidarSolicitud` / `CrearActaValidador`):

- Construcción, concepto obligatorios y **activos**; unidad e insumo opcionales y activos si vienen.
- `Cantidad` redondeada a 4 decimales (AwayFromZero) **> 0**; `Precio` a 2 decimales **≥ 0**; `Subtotal = Cantidad × Precio` (columna calculada en SQL Server; en el móvil solo para mostrar).
- `Descripcion` ≤ 500, recortada.
- `PresupuestoItemId`, si viene, pertenece a un presupuesto **Aprobado** de la **misma construcción**.
- Acta **cerrada** → no se agrega, edita, elimina ni revisa nada.
- Editar una línea **no** cambia `Aprobado` (igual que la web). Línea nueva nace `Aprobado = true`.

---

## 3. Cambios en el modelo (backend)

Una sola migración `MovilSincronizacion`:

| Cambio | Detalle |
|---|---|
| `ActaDetalle.IdCliente` | `uniqueidentifier NULL`, índice único filtrado (`IdCliente IS NOT NULL`). |
| `ActaDetalle.RowVersion` | `rowversion` (`IsRowVersion()`). |
| `Acta.ModificadaEn` | `datetime2 NULL`. **Toda** operación sobre líneas (web o móvil) la actualiza a `DateTime.UtcNow`, lo que cambia `Acta.RowVersion`. Motivo: si no, un guardado web con la página vieja (`ActualizarPerfilAsync` borra las líneas propias que no vienen en la solicitud) eliminaría en silencio una línea agregada desde el móvil. Con este cambio la web recibe 409. |
| Tabla `Dispositivos` | `Id uniqueidentifier PK` (generado en el móvil), `UsuarioId int FK`, `Nombre nvarchar(100)`, `Plataforma nvarchar(20)`, `VersionApp nvarchar(20)`, `RegistradoEn`, `UltimaSincronizacion datetime2 NULL`, `RevocadoEn datetime2 NULL`. Índice por `UsuarioId`. |
| `SesionesUsuario.DispositivoId` | `uniqueidentifier NULL` FK a `Dispositivos`. Revocar un dispositivo revoca sus sesiones. |
| Tabla `OperacionesMovil` | `IdOperacion uniqueidentifier PK`, `DispositivoId`, `UsuarioId`, `Tipo nvarchar(30)`, `NumeroActa int`, `Estado nvarchar(20)` (`Aplicada`, `Rechazada`, `Conflicto`), `ResultadoJson nvarchar(max)`, `RecibidaEn datetime2`, `CreadaEnDispositivo datetime2`. Índice `(UsuarioId, RecibidaEn)`. Purga > 90 días (tarea al arrancar o job). |
| `Auditoria.Origen` | `nvarchar(20) NOT NULL DEFAULT 'web'`; el interceptor/servicio escribe `movil` cuando la petición llega por `/api/movil`. |

Regenerar `backend/scripts/actualizar_local.sql` (idempotente) incluyendo esta migración.

---

## 4. Refactor previo: operaciones de línea granulares (misma regla para web y móvil)

Hoy la web guarda el acta completa (`PUT /api/actas/{n}` con reemplazo de líneas). El móvil necesita operaciones por línea. Crear en `Application/Actas`:

```csharp
public interface IOperacionesLineaActa
{
    Task<ResultadoActa<LineaAplicadaDto>> AgregarAsync(int numeroActa, Guid idCliente, LineaActaSolicitud linea, ActorActa actor, CancellationToken ct);
    Task<ResultadoActa<LineaAplicadaDto>> EditarAsync(int numeroActa, int lineaId, string rowVersionLinea, LineaActaSolicitud linea, ActorActa actor, CancellationToken ct);
    Task<ResultadoActa<LineaAplicadaDto>> EliminarAsync(int numeroActa, int lineaId, string rowVersionLinea, ActorActa actor, CancellationToken ct);
    Task<ResultadoActa<LineaAplicadaDto>> RevisarAsync(int numeroActa, int lineaId, string rowVersionLinea, bool aprobado, ActorActa actor, CancellationToken ct);
}
public sealed record LineaAplicadaDto(int Id, Guid? IdCliente, string RowVersion, decimal Subtotal, bool Aprobado);
```

- Extraer de `ValidarSolicitud` un `ValidarLineaAsync(LineaActaSolicitud)` reutilizable y usarlo en la web y en estas operaciones.
- Permisos: `PermisosActa.PuedeVer` + acta abierta + (`Agregar/Editar/Eliminar`: perfil Arquitecto o Contratista y `detalle.TipoUsuarioId == actor.TipoUsuarioId`) + (`Revisar`: perfil Revisor).
- Auditoría igual que hoy (`Aprobar/Rechazar` por línea, `Crear/Modificar/Eliminar` por el interceptor).
- Toda operación actualiza `Acta.ModificadaEn`.
- **Pruebas de paridad**: para cada perfil, el mismo caso por la ruta web (`ActualizarAsync`) y por `IOperacionesLineaActa` deja la base igual y devuelve el mismo mensaje de error (cerrada, línea ajena, revisor agrega, cantidad 0, precio negativo, ítem de presupuesto de otra obra o no aprobado).

---

## 5. API móvil (`/api/movil/v1`)

Controladores en `Arquitectos.Api/Controllers/Movil/`, servicios en `Arquitectos.Infrastructure/Movil/`. Todos los endpoints (salvo login) exigen Bearer + política `PerfilOperativo` (tipos 2, 3, 4). El cliente móvil envía siempre `X-Requested-With: arquitectos` (cumple el middleware anti-CSRF actual), `X-Dispositivo-Id`, `X-Version-App` y `X-Version-Esquema`.

### 5.1 Autenticación y dispositivos

| Método | Ruta | Cuerpo / respuesta |
|---|---|---|
| POST | `/auth/login` | `{ usuario, contrasena, dispositivo: { id, nombre, plataforma, versionApp } }` → `{ accessToken, expiraEn, refreshToken, usuario: { id, nombre, tipoUsuarioId, arquitectoId, contratistaId, revisorId }, debeCambiarContrasena }`. Mismo bloqueo por intentos, rate limit y política de contraseñas que la web (`AutenticacionServicio`). Admin o usuario inactivo → 403/401. Registra/actualiza el dispositivo. |
| POST | `/auth/renovar` | `{ refreshToken, dispositivoId }` → nuevo par (rotación y revocación como `SesionesUsuario`). Dispositivo revocado → 401 con `codigo: "dispositivo_revocado"`. |
| POST | `/auth/salir` | Revoca la sesión del dispositivo. |
| POST | `/api/auth/cambiar-contrasena` | Se reutiliza el endpoint existente con Bearer. |

`App mínima`: si `X-Version-App` < `Movil:VersionMinimaApp` → **426** con mensaje de actualización.

Web (admin): en **Usuarios**, pestaña *Dispositivos* por usuario (nombre, plataforma, versión, última sincronización) con botón **Revocar** (`POST /api/usuarios/{id}/dispositivos/{dispositivoId}/revocar`, solo admin, auditado). `ValidadorSesion` invalida sesiones de dispositivos revocados.

### 5.2 Paquete SQLite

`GET /api/movil/v1/paquete` → `200 application/gzip` (archivo `arquitectos.sqlite.gz`), con cabeceras `X-Paquete-Esquema`, `X-Paquete-Generado` (UTC ISO), `X-Paquete-Sha256` (del `.sqlite` sin comprimir), `Content-Length`.

Generación (`GeneradorPaqueteMovil`):

1. Crear un archivo temporal `Path.Combine(Path.GetTempPath(), "arquitectos-movil", $"{Guid.NewGuid()}.sqlite")` con `Microsoft.Data.Sqlite` (`Pooling=False`). Agregar el paquete a `Directory.Packages.props`.
2. Ejecutar el esquema `Movil/esquema_movil_v1.sql` (recurso embebido; **el mismo archivo** se copia a `movil/assets/esquema_movil_v1.sql` para pruebas del cliente; un test verifica que sean idénticos).
3. Cargar datos en **una transacción** con inserciones preparadas, leyendo de SQL Server con `AsNoTracking` y **filtrando por el actor** (ver 5.3).
4. `PRAGMA user_version = 1; VACUUM;` cerrar, calcular SHA-256, comprimir con `GZipStream(CompressionLevel.SmallestSize)` y enviar con `FileStreamResult`; borrar ambos temporales en `finally` (y limpieza de huérfanos > 1 h al arrancar).
5. Límites: `SemaphoreSlim` global (`Movil:GeneracionesSimultaneas`, 4), rate limit por usuario (6/min), tamaño máximo sin comprimir `Movil:TamanoMaximoMb` (50) → 507 con mensaje. Registrar en Serilog usuario, filas por tabla, bytes y duración (sin datos sensibles).
6. Actualizar `Dispositivos.UltimaSincronizacion`.

### 5.3 Contenido y esquema del paquete (v1)

Fechas `TEXT` `yyyy-MM-dd`; instantes `TEXT` ISO UTC; decimales `TEXT` con cultura invariante (sin pérdida: el móvil usa el paquete `decimal`); booleanos `INTEGER 0/1`; `RowVersion` en base64.

```sql
CREATE TABLE meta (clave TEXT PRIMARY KEY, valor TEXT NOT NULL);
-- claves: version_esquema, generado_en, usuario_id, tipo_usuario_id, meses_historial, version_api

CREATE TABLE usuario (id INTEGER PRIMARY KEY, nombre TEXT NOT NULL, tipo_usuario_id INTEGER NOT NULL,
  arquitecto_id INTEGER, contratista_id INTEGER, revisor_id INTEGER);

CREATE TABLE tipos_usuario (id INTEGER PRIMARY KEY, nombre TEXT NOT NULL);
CREATE TABLE arquitectos  (id INTEGER PRIMARY KEY, nombre TEXT NOT NULL);
CREATE TABLE revisores    (id INTEGER PRIMARY KEY, nombre TEXT NOT NULL);
CREATE TABLE contratistas (id INTEGER PRIMARY KEY, nombre TEXT NOT NULL);
CREATE TABLE construcciones (id INTEGER PRIMARY KEY, descripcion TEXT NOT NULL);
CREATE TABLE conceptos (id INTEGER PRIMARY KEY, codigo TEXT, descripcion TEXT NOT NULL, unidad TEXT);
CREATE TABLE unidades_medida (id INTEGER PRIMARY KEY, descripcion TEXT NOT NULL);
CREATE TABLE insumos (id INTEGER PRIMARY KEY, codigo TEXT, descripcion TEXT NOT NULL, unidad TEXT);

-- Igual a GET /api/presupuestos/items-acta?construccionId= para las construcciones activas
CREATE TABLE items_presupuesto_acta (id INTEGER PRIMARY KEY, construccion_id INTEGER NOT NULL,
  codigo TEXT, descripcion TEXT NOT NULL, unidad TEXT, concepto_id INTEGER, unidad_medida_id INTEGER, precio TEXT);
CREATE INDEX ix_ipa_construccion ON items_presupuesto_acta(construccion_id);

CREATE TABLE actas (numero_acta INTEGER PRIMARY KEY, fecha_inicial TEXT NOT NULL, fecha_final TEXT NOT NULL,
  arquitecto_id INTEGER NOT NULL, revisor_id INTEGER NOT NULL, contratista_id INTEGER NOT NULL,
  observacion TEXT, cerrada INTEGER NOT NULL, fecha_registro TEXT NOT NULL, row_version TEXT NOT NULL);

CREATE TABLE acta_detalles (
  local_id TEXT PRIMARY KEY,            -- id_cliente si existe; si no, 's' || id
  id INTEGER UNIQUE,                    -- id del servidor (NULL en líneas creadas offline)
  id_cliente TEXT,
  numero_acta INTEGER NOT NULL REFERENCES actas(numero_acta),
  construccion_id INTEGER NOT NULL, concepto_id INTEGER NOT NULL,
  unidad_medida_id INTEGER, insumo_id INTEGER, presupuesto_item_id INTEGER,
  cantidad TEXT NOT NULL, precio TEXT NOT NULL, subtotal TEXT NOT NULL,
  descripcion TEXT NOT NULL, tipo_usuario_id INTEGER NOT NULL, aprobado INTEGER NOT NULL,
  row_version TEXT,
  estado_local TEXT NOT NULL DEFAULT 'sincronizado'  -- sincronizado | nuevo | modificado | eliminado
);
CREATE INDEX ix_detalles_acta ON acta_detalles(numero_acta);

-- Solo para Arquitecto: mismo resultado que la web (ListarAsync/ObtenerAsync/ValidacionAsync/SeguimientoAsync)
CREATE TABLE presupuestos (id INTEGER PRIMARY KEY, construccion_id INTEGER NOT NULL, construccion TEXT NOT NULL,
  nombre TEXT NOT NULL, version INTEGER, estado TEXT NOT NULL, total TEXT, actualizado_en TEXT,
  detalle_json TEXT NOT NULL, validacion_json TEXT, seguimiento_json TEXT);

-- Cola local (vacía al generar)
CREATE TABLE outbox (id_operacion TEXT PRIMARY KEY, secuencia INTEGER NOT NULL UNIQUE, tipo TEXT NOT NULL,
  numero_acta INTEGER NOT NULL, local_id TEXT, payload_json TEXT NOT NULL, creada_en TEXT NOT NULL,
  estado TEXT NOT NULL DEFAULT 'pendiente', intentos INTEGER NOT NULL DEFAULT 0, resultado_json TEXT);
```

Reglas de filtrado (**críticas: un test por perfil verifica que no se filtra nada ajeno**):

- `actas`/`acta_detalles`: solo actas donde `PermisosActa.PuedeVer` es verdadero para el usuario; todas las **abiertas** + cerradas con `FechaFinal` dentro de los últimos `Movil:MesesHistorial` (12).
- Catálogos: registros **activos** + los inactivos referenciados por las actas incluidas (para mostrar nombres).
- `presupuestos`: solo si el perfil es Arquitecto y con el mismo filtro que `PresupuestosController.Listar` para ese usuario. `detalle_json`, `validacion_json` y `seguimiento_json` se generan con los **mismos servicios y DTOs** que la web (serialización `System.Text.Json` camelCase), para que el móvil muestre exactamente lo mismo.
- Nunca incluir: usuarios, hashes, sesiones, auditoría, proveedores ni listas de precios de proveedor, parámetros de mano de obra, APU.

### 5.4 Sincronización (subida de operaciones)

`POST /api/movil/v1/sincronizar`

```json
{
  "dispositivoId": "uuid",
  "versionEsquema": 1,
  "operaciones": [
    { "idOperacion": "uuid", "secuencia": 1, "tipo": "AgregarLinea", "numeroActa": 120,
      "idCliente": "uuid", "linea": { "construccionId": 3, "conceptoId": 8, "unidadMedidaId": 2, "insumoId": null,
        "presupuestoItemId": 55, "cantidad": "12.5000", "precio": "48500.00", "descripcion": "..." },
      "creadaEn": "2026-11-20T14:03:00Z" },
    { "idOperacion": "uuid", "secuencia": 2, "tipo": "EditarLinea", "numeroActa": 120,
      "lineaId": 9812, "rowVersionLinea": "AAAAAAAB9fE=", "linea": { ... }, "creadaEn": "..." },
    { "idOperacion": "uuid", "secuencia": 3, "tipo": "EliminarLinea", "numeroActa": 120,
      "lineaId": 9813, "rowVersionLinea": "...", "creadaEn": "..." },
    { "idOperacion": "uuid", "secuencia": 4, "tipo": "RevisarLinea", "numeroActa": 98,
      "lineaId": 7001, "rowVersionLinea": "...", "aprobado": false, "creadaEn": "..." }
  ]
}
```

- Tipos: `AgregarLinea`, `EditarLinea`, `EliminarLinea`, `RevisarLinea`. `EditarLinea`/`EliminarLinea` pueden referenciar `idCliente` en lugar de `lineaId` (línea creada offline en un lote anterior ya aplicado).
- Máximo 500 operaciones por llamada (`Movil:MaxOperacionesLote`); el cliente parte en lotes.
- Proceso: ordenar por `secuencia`; para cada operación:
  1. Si `IdOperacion` existe en `OperacionesMovil` → devolver el resultado guardado (idempotencia).
  2. Si depende de una operación previa del mismo lote que no quedó `Aplicada` (mismo `idCliente`) → `Rechazada` con motivo `"Depende de una operación que no se aplicó."`.
  3. Ejecutar con `IOperacionesLineaActa` en **su propia transacción**; guardar fila en `OperacionesMovil` en la misma transacción.
  4. `DbUpdateConcurrencyException` o `rowVersionLinea` distinto → `Conflicto`, incluyendo la línea actual del servidor (o `null` si fue eliminada).
- Respuesta:

```json
{ "resultados": [
    { "idOperacion": "uuid", "estado": "Aplicada", "lineaId": 9901, "idCliente": "uuid", "rowVersion": "...", "mensaje": null },
    { "idOperacion": "uuid", "estado": "Conflicto", "mensaje": "Otra persona modificó esta línea.", "lineaServidor": { ... } },
    { "idOperacion": "uuid", "estado": "Rechazada", "mensaje": "El acta ya está cerrada..." } ],
  "requiereNuevoPaquete": true }
```

- Métricas en log por lote: usuario, dispositivo, aplicadas/rechazadas/conflictos, duración.

---

## 6. App Flutter (`movil/`)

### 6.1 Proyecto

- Carpeta `movil/` en la raíz del repo. Flutter estable vigente, Dart null-safety, `applicationId`/bundle `com.celuweb.arquitectos` (confirmar).
- Paquetes: `dio`, `flutter_riverpod`, `go_router`, `sqflite_sqlcipher`, `flutter_secure_storage`, `path_provider`, `connectivity_plus`, `uuid`, `decimal`, `intl`, `local_auth`, `workmanager` (Android), `open_filex` (PDF), `logger`. Pruebas: `flutter_test`, `mocktail`, `integration_test`, `sqflite_common_ffi` (pruebas de DAOs en escritorio).
- Estructura:
```
movil/lib/
  main.dart
  app/            router, tema, configuración (URL base por flavor: dev / qa / prod)
  core/           api (dio + interceptores), seguridad (almacén seguro, bloqueo), db (apertura, esquema, DAOs), decimal, errores
  sincronizacion/ servicio de paquete, outbox, sincronizador, estado
  funciones/
    autenticacion/  login, desbloqueo, cambio de contraseña
    actas/          listado, detalle, formulario de línea, revisión
    presupuestos/   listado, detalle, seguimiento (solo arquitecto)
    cuenta/         perfil, dispositivo, cerrar sesión
    pendientes/     operaciones pendientes, rechazadas y en conflicto
movil/assets/esquema_movil_v1.sql   (copia exacta del backend)
```
- Flavors con `--dart-define=API_URL=...`. Sin URLs ni claves en el código.

### 6.2 Seguridad en el dispositivo

- `refreshToken`, clave SQLCipher (32 bytes aleatorios, `Random.secure()`) e id de dispositivo en `flutter_secure_storage` (Keychain/Keystore). Access token solo en memoria.
- Base local en `getApplicationSupportDirectory()`. Android `android:allowBackup="false"`; iOS excluir del respaldo de iCloud (`NSURLIsExcludedFromBackupKey`).
- Desbloqueo local (biometría o PIN del sistema con `local_auth`) al abrir la app y tras 5 min en segundo plano.
- `401 dispositivo_revocado`, cierre de sesión o cambio de usuario → borrar base, outbox y claves. Si hay pendientes, advertir antes (en cierre voluntario).
- Certificado TLS válido obligatorio; no desactivar validación en ningún flavor.

### 6.3 Ciclo de datos

**Primer ingreso (en línea):** login → registrar dispositivo → si `debeCambiarContrasena`, pantalla de cambio → descargar paquete → verificar SHA-256 → descomprimir (`gzip.decode`) a archivo temporal → abrir el plano y `ATTACH` del cifrado con la clave → `SELECT sqlcipher_export('cifrada')` → validar `meta.version_esquema` y `PRAGMA integrity_check` → reemplazar la base activa de forma atómica (renombrar) → borrar el plano.

**Trabajo offline:** todas las pantallas leen la base local. Cada acción del usuario:
- Escribe el cambio en `acta_detalles` (`estado_local` = `nuevo` | `modificado` | `eliminado`) **y** agrega una fila en `outbox`, en **una transacción**.
- Compactación de la cola: editar una línea `nuevo` aún no enviada actualiza el `payload_json` de su `AgregarLinea` (no agrega `EditarLinea`); eliminarla borra su `AgregarLinea` y la fila local; varias ediciones de la misma línea sincronizada se funden en una `EditarLinea` con el `rowVersion` original; varias revisiones de la misma línea se funden en la última.
- Validaciones locales de la sección 2 antes de guardar; mensajes iguales a los del servidor (centralizar en `core/errores/mensajes.dart`).

**Sincronización** (botón *Sincronizar*, al recuperar conexión con la app abierta, al abrir la app y cada 30 min con `workmanager` en Android; en iOS solo en primer plano):
1. Bloquear edición mientras corre (indicador visible).
2. Enviar `outbox` en orden de `secuencia`, en lotes de 500. Marcar `enviando`.
3. Procesar resultados: `Aplicada` → borrar de la outbox. `Rechazada`/`Conflicto` → mover a la tabla local `operaciones_fallidas` (en un archivo SQLite cifrado **aparte**, `pendientes.db`, para que sobreviva al reemplazo del paquete) con el mensaje y la línea del servidor.
4. Si la outbox quedó vacía → descargar paquete nuevo y reemplazar la base. Si falla la red a mitad, reintentar más tarde: las operaciones ya aplicadas se devuelven por idempotencia.
5. Nunca reemplazar la base mientras haya operaciones `pendiente`/`enviando`.
6. Reintentos con backoff exponencial (máx. 5 min) para errores de red/5xx; 401 → renovar token una vez; 426 → pantalla "Actualice la app".

### 6.4 Pantallas

| Pantalla | Contenido |
|---|---|
| Login | Usuario, contraseña, mensajes del servidor (bloqueo, inactivo). Solo en línea. |
| Desbloqueo | Biometría/PIN; muestra usuario y última sincronización. |
| Cambiar contraseña | Igual a la web (política de contraseñas); obligatoria si `debeCambiarContrasena`. |
| Inicio | Estado de conexión, última sincronización, número de pendientes y fallidas, botón **Sincronizar**, accesos a Actas, Presupuestos (arquitecto) y Pendientes. |
| Actas | Lista local con búsqueda por número y nombres, filtros abierta/cerrada, rango de fechas y obra; orden por fecha inicial/final/número; total aprobado por acta; insignia "cambios sin sincronizar". |
| Detalle de acta | Encabezado de solo lectura (fechas, arquitecto, revisor, contratista, observación); aviso de acta cerrada; líneas agrupadas por construcción con perfil, aprobado/rechazado y estado local; total aprobado. Arquitecto/Contratista: botón **Agregar línea**, deslizar para editar/eliminar **solo** líneas de su perfil. Revisor: interruptor aprobar/rechazar por línea y "aprobar todas". Botón PDF (en línea). |
| Formulario de línea | Construcción → Ítem de presupuesto (opcional, filtrado por construcción; rellena concepto, unidad, precio y descripción) → Concepto → Unidad → Insumo (búsqueda) → Precio → Cantidad → Descripción. Subtotal en vivo. Teclado decimal; formato es-CO. |
| Presupuestos (arquitecto) | Lista; detalle de solo lectura con capítulos, ítems, AIU y totales desde `detalle_json`; pestaña Validación; pestaña Seguimiento (presupuestado vs ejecutado en actas) desde `seguimiento_json`; PDF/Excel en línea. |
| Pendientes | Operaciones pendientes; rechazadas y en conflicto con motivo y comparación local vs servidor; acciones **Descartar** o **Rehacer** (abre el formulario con los datos locales sobre la versión actual del servidor). |
| Cuenta | Nombre, perfil, dispositivo, versión de app/esquema, cerrar sesión. |

Accesibilidad: tamaños táctiles ≥ 48 dp, textos escalables, contraste AA. Uso con una mano en obra.

---

## 7. Configuración (backend `appsettings.json`)

```json
"Movil": {
  "VersionEsquema": 1,
  "VersionMinimaApp": "1.0.0",
  "MesesHistorial": 12,
  "MaxOperacionesLote": 500,
  "GeneracionesSimultaneas": 4,
  "TamanoMaximoMb": 50,
  "DiasRetencionOperaciones": 90
}
```

---

## 8. Pruebas y aceptación

**Backend (xUnit, SQLite en memoria salvo donde se indique):**

- `OperacionesLineaActaTests`: cada operación × cada perfil (permitido/prohibido), acta cerrada, línea ajena, revisor agrega, validaciones de cantidad/precio/descripcion/ítem de presupuesto; auditoría registrada con `Origen = movil`; `Acta.RowVersion` cambia tras cada operación.
- `ParidadWebMovilTests` (sección 4).
- `PaqueteMovilTests`: el `.sqlite` abre, `user_version = 1`, tablas del esquema; **para cada perfil, ninguna acta/línea/presupuesto fuera de `PuedeVer`**; el contratista y el revisor no reciben `presupuestos`; no hay columnas de usuarios/hashes; SHA-256 coincide; los temporales se borran.
- `SincronizacionMovilTests`: idempotencia (mismo lote dos veces → mismos resultados, sin duplicados); dependencias `idCliente`; conflicto por `rowVersionLinea`; editar/eliminar por `idCliente`; lote > 500 → 400.
- `WebDespuesDeMovilTests`: una línea agregada por el móvil y luego un `PUT /api/actas/{n}` web con `RowVersion` viejo → **409** (no borra la línea).
- `AuthMovilTests`: admin → 403; dispositivo revocado → 401 `dispositivo_revocado`; rotación de refresh; 426 con versión vieja; rate limit de login aplica.
- Prueba de que `movil/assets/esquema_movil_v1.sql` es idéntico al recurso del backend.

**Flutter:**

- Unitarias: redondeo `decimal` (4/2, AwayFromZero) igual al servidor; validaciones; compactación de la outbox (todas las combinaciones agregar/editar/eliminar/revisar); procesamiento de resultados; reemplazo de base bloqueado si hay pendientes.
- DAOs con `sqflite_common_ffi` contra el esquema real.
- Widgets: formulario de línea, detalle de acta por perfil (qué botones aparecen), pantalla de pendientes.
- `integration_test` con servidor simulado: login → paquete → agregar línea offline → sincronizar → paquete nuevo con la línea y su `id`.

**Aceptación funcional (manual, en QA con datos demo):**

1. Contratista sin conexión agrega 3 líneas, edita 1 y elimina 1 propia; al conectar sincroniza y la web muestra exactamente esas líneas.
2. Revisor sin conexión rechaza 2 líneas; tras sincronizar, el total del acta en la web y en el tablero excluye esas líneas.
3. Mientras el móvil está offline, el admin cierra el acta en la web: al sincronizar, las operaciones quedan **Rechazadas** con "El acta ya está cerrada…" y aparecen en *Pendientes*.
4. El mismo contratista edita una línea en la web y en el móvil: el móvil recibe **Conflicto** y puede *Rehacer*.
5. Arquitecto ve presupuestos y seguimiento sin conexión con los mismos valores que la web.
6. Revocar el dispositivo en la web borra los datos del móvil en el siguiente intento de sincronizar.

---

## 9. CI/CD

- `.github/workflows/movil.yml` (en PR que toquen `movil/**`): `flutter pub get`, `dart format --set-exit-if-changed`, `flutter analyze`, `flutter test --coverage`, build `apk --debug`.
- Release manual: AAB firmado y IPA con secretos de GitHub (`ANDROID_KEYSTORE_BASE64`, `ANDROID_KEY_PASSWORD`, certificados iOS); distribución interna por Firebase App Distribution / TestFlight. No commitear keystores ni `google-services.json` con claves (agregar a `.gitignore`).
- `docs/MOVIL.md`: arquitectura, esquema, flujo de sincronización, cómo correr contra QA, cómo publicar y cómo revocar un dispositivo.

---

## 10. Fases (un commit por fase)

| Fase | Alcance | Listo cuando |
|---|---|---|
| M1 | Migración `MovilSincronizacion` + `IOperacionesLineaActa` + refactor web para usarla + `Acta.ModificadaEn` | Tests de operaciones, paridad y `WebDespuesDeMovil` en verde; web sin cambios de comportamiento (e2e verde). |
| M2 | Auth móvil, dispositivos, revocación (API + pestaña en Usuarios web) | `AuthMovilTests` verde. |
| M3 | Generador de paquete + `GET /paquete` | `PaqueteMovilTests` verde (incluye filtrado por perfil). |
| M4 | `POST /sincronizar` | `SincronizacionMovilTests` verde. Regenerar `actualizar_local.sql`. |
| M5 | Flutter base: proyecto, flavors, login, desbloqueo, cambio de contraseña, descarga e importación del paquete con SQLCipher, listados y detalle de solo lectura | App abre offline con datos del paquete. |
| M6 | Edición offline (arquitecto/contratista), revisión (revisor), outbox, compactación, sincronizador, pantalla Pendientes | Escenarios 1–4 de aceptación. |
| M7 | Presupuestos del arquitecto, PDF en línea, sincronización en segundo plano, accesibilidad | Escenario 5. |
| M8 | Endurecimiento (revocación/borrado, backups excluidos, bloqueo por inactividad), CI móvil, `docs/MOVIL.md` | Escenario 6; workflow `movil.yml` verde. |

## 11. Fuera de alcance

- Funciones de administrador en el móvil (catálogos, usuarios, creación/cierre de actas, edición de presupuestos, tablero, informes).
- Sincronización por deltas y resolución automática de conflictos.
- Notificaciones push (posible fase futura: avisar al revisor cuando hay líneas nuevas).
- Fotos/adjuntos en líneas (posible fase futura; requiere almacenamiento de archivos).
