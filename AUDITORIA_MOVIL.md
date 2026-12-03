# AUDITORIA_MOVIL — Correcciones a la app Flutter y al backend móvil

> Para Cursor. Implementar **en el orden indicado**, un bloque por commit.
> Reglas vigentes: migraciones solo con `dotnet-ef migrations add`; no secretos en git; nada en la raíz.
> Al cerrar cada bloque deben pasar: `dotnet test backend -c Release`, `flutter analyze`, `dart format --set-exit-if-changed .`, `flutter test` (en `movil/`).
> Referencia funcional: `MODULO_MOVIL_FLUTTER.md`.

---

## Bloque 1 — 🔴 Críticos (antes de cualquier prueba en campo)

### C1. Descargar siempre el paquete al terminar de sincronizar

**Hoy:** `lib/app/controlador.dart` → `sincronizar()` solo llama `_traerPaquete()` si `requierePaquete && pendientes == 0`. El servidor (`SincronizadorMovil.cs`) pone `requiereNuevoPaquete = true` solo si hubo alguna operación `Aplicada` o `Conflicto`.
Consecuencias: un usuario sin cambios propios nunca recibe datos nuevos (líneas de otros perfiles, actas nuevas, actas cerradas por el admin); si todas sus operaciones salen `Rechazada`, la base local queda desactualizada (por ejemplo, el acta sigue abierta).

**Hacer (cliente):**
```dart
// al final del try de sincronizar()
pendientes = await dependencias.cola.pendientes(base);
fallidas = await dependencias.pendientes.contar();
if (pendientes == 0) {
  await _traerPaquete();           // siempre, haya o no operaciones
}
```
- `requiereNuevoPaquete` queda solo informativo (no condiciona la descarga).
- Si `pendientes > 0` al terminar (ver C2), no descargar y mostrar `Mensajes.reemplazoBloqueado`.

**Hacer (servidor):** sin cambios obligatorios; documentar en `docs/MOVIL.md` que el cliente descarga siempre.

**Aceptación:**
- Test `sincronizador/controlador`: con outbox vacía y conexión, `sincronizar()` llama `descargarPaquete` una vez.
- Test: un lote con todas las operaciones `Rechazada` termina descargando paquete.
- Integración: el revisor sin pendientes sincroniza y ve una línea agregada por el contratista en el servidor.

### C2. Evitar el bucle infinito de sincronización

**Hoy:** `while (await cola.pendientes(base) > 0) { subirLote(...) }`. Si el servidor omite un resultado o devuelve un estado desconocido, `_procesarResultados` devuelve la operación a `pendiente` y el bucle reenvía sin fin.

**Hacer:**
```dart
const maxVueltas = 10;
var vueltas = 0;
var antes = await dependencias.cola.pendientes(base);
while (antes > 0 && vueltas < maxVueltas) {
  vueltas++;
  requierePaquete = await dependencias.sincronizador.subirLote(...) || requierePaquete;
  final despues = await dependencias.cola.pendientes(base);
  if (despues >= antes) {
    _registro.w('La sincronización no avanzó: $despues pendientes');
    aviso = Mensajes.sincronizacionIncompleta; // nuevo: "Quedaron cambios sin enviar. Intente de nuevo más tarde."
    break;
  }
  antes = despues;
}
```

**Aceptación:** test con un `ClienteMovil` simulado que nunca devuelve resultado para una operación: `sincronizar()` termina, hace como máximo 2 llamadas (sin avance → corta), deja la operación `pendiente` y muestra el aviso.

---

## Bloque 2 — 🟠 Altos (consistencia de la cola)

### A1. Recuperar operaciones `enviando` al iniciar

**Hoy:** si la app muere durante un envío, las filas quedan `enviando`. `_compactarAgregar/_compactarEditar/_compactarRevisar` filtran `estado = 'pendiente'`: editar una línea `nuevo` cuyo `AgregarLinea` está `enviando` actualiza la fila local pero **no** la operación → el cambio se pierde.

**Hacer:**
- `ColaMovil.recuperarEnviando(base)`: `UPDATE outbox SET estado = 'pendiente' WHERE estado = 'enviando'`.
- Llamarlo en `ControladorApp.iniciar()` (si hay base) y al comienzo de `sincronizar()`.
- Es seguro: el servidor es idempotente por `IdOperacion`.

**Aceptación:** test: outbox con `AgregarLinea` en `enviando` → `iniciar()` → `editarLinea` sobre esa línea → el `payload_json` del `AgregarLinea` tiene los datos nuevos y no hay `EditarLinea`.

### A2. Procesar resultados sin perder rechazos

**Hoy:** en `_procesarResultados` se hace `quitarOperacion` y luego `pendientes.insertar(...)`. Si la app muere entre ambos, el rechazo desaparece sin rastro. Tampoco hay transacción sobre la base principal.

**Hacer:**
- Orden por operación: (1) `pendientes.insertar` (usar `INSERT OR REPLACE` por `id_operacion` para que sea idempotente), (2) dentro de `transaccion(base, ...)`: `quitarOperacion` + `_aplicarEnLocal`/`_reemplazarConServidor`.
- Para `Aplicada`: `quitarOperacion` + `_aplicarEnLocal` en la misma transacción.

**Aceptación:** test que simula una excepción después de `pendientes.insertar` y antes de borrar de la outbox: al reintentar, la operación se reenvía, el servidor devuelve el mismo resultado y en `pendientes` queda **un** registro.

### A3. Equipos sin bloqueo de pantalla

**Hoy:** `DesbloqueadorLocal` usa `local_auth` con `biometricOnly: false`. En un teléfono sin PIN/patrón la autenticación falla y el usuario queda bloqueado tras 5 min en segundo plano.

**Hacer:**
- En el login (antes de guardar credenciales) consultar `LocalAuthentication().isDeviceSupported()`.
- Si es `false`: no permitir el ingreso y mostrar `Mensajes.requiereBloqueo` = "Configure un PIN, patrón o huella en el teléfono para usar Arquitectos." (decisión: exigir bloqueo del sistema; no se implementa PIN propio).
- En `desbloquear()`, si `isDeviceSupported()` pasa a `false` (el usuario quitó el bloqueo), mostrar el mismo mensaje y ofrecer **Cerrar sesión**.

**Aceptación:** tests de controlador con un `Desbloqueador` simulado: sin soporte → login rechazado con el mensaje; con soporte → flujo normal.

### A4. Descarga e importación del paquete fuera de memoria y del hilo de UI

**Hoy:** `ClienteDio.descargarPaquete` usa `ResponseType.bytes`; `ImportadorPaquete` hace `gzip.decode` y `sha256.convert` en el isolate principal.

**Hacer:**
- `descargarPaquete` con `_dio.download(ruta, archivoGz)` a `${directorio}/paquete.sqlite.gz` (leer cabeceras de la respuesta). `PaqueteDescargado` pasa a tener `File archivoGz` en lugar de `List<int> gzip`.
- `ImportadorPaquete.importar(archivoGz: ...)`: en `Isolate.run`, descomprimir por streaming (`archivoGz.openRead().transform(gzip.decoder).pipe(plano.openWrite())`) y calcular el SHA-256 del plano por streaming (`sha256.bind(plano.openRead()).first`).
- Borrar `paquete.sqlite.gz` siempre al terminar (éxito o error).
- Mostrar progreso de descarga (`onReceiveProgress`) en Inicio.

**Aceptación:** test del importador con un paquete de 20 MB generado en el test: importa bien; el `.gz` y el `.plano` no quedan en disco; un SHA incorrecto lanza `PaqueteInvalido`.

### A5. Generador del paquete: filtrar en SQL

**Hoy:** `GeneradorPaqueteMovil.cs:129-143` trae todas las actas abiertas + cerradas recientes **de todos los usuarios** con sus líneas y filtra `PermisosActa.PuedeVer` en memoria.

**Hacer:**
```csharp
var consulta = _context.Actas.AsNoTracking()
    .Where(acta => !acta.Cerrada || acta.FechaFinal >= desde);
consulta = usuario.TipoUsuarioId switch
{
    PerfilesUsuario.Arquitecto  => consulta.Where(a => a.ArquitectoId  == usuario.ArquitectoId),
    PerfilesUsuario.Contratista => consulta.Where(a => a.ContratistaId == usuario.ContratistaId),
    PerfilesUsuario.Revisor     => consulta.Where(a => a.RevisorId     == usuario.RevisorId),
    _ => consulta.Where(_ => false)
};
var actas = await consulta.Include(a => a.Detalles).OrderBy(a => a.NumeroActa).ToListAsync(ct);
```
- Mantener `PermisosActa.PuedeVer` como verificación adicional (`Debug.Assert` o filtro final).
- Índices: verificar que existan índices en `Actas(ArquitectoId)`, `Actas(ContratistaId)`, `Actas(RevisorId)` (EF los crea por FK; confirmar en el snapshot).

**Aceptación:** `PaqueteMovilTests` sigue verde; nuevo test que verifica con `ToQueryString()` (o logging de EF) que la consulta incluye el filtro por perfil.

### A6. Firma de release

**Hoy:** `android/app/build.gradle.kts` firma `release` con la llave de debug.

**Hacer:**
- Leer `android/key.properties` (en `.gitignore`) con `storeFile`, `storePassword`, `keyAlias`, `keyPassword`; `signingConfigs.create("release")`; si el archivo no existe, fallar el build de release con mensaje claro (no caer a debug).
- Habilitar `isMinifyEnabled = true` y `isShrinkResources = true` en release, con `proguard-rules.pro` que conserve las clases de SQLCipher y `flutter_secure_storage`.
- Documentar en `docs/MOVIL.md` cómo generar el keystore y los secretos de GitHub (`ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASSWORD`, `ANDROID_KEY_ALIAS`, `ANDROID_KEY_PASSWORD`).

**Aceptación:** `flutter build appbundle --release` sin `key.properties` falla con el mensaje; con él, genera el AAB firmado y la app abre la base cifrada (prueba manual en QA).

---

## Bloque 3 — 🟡 Medios

| Id | Tarea | Aceptación |
|---|---|---|
| M1 | Al iniciar la app, borrar restos de importaciones interrumpidas: `arquitectos.sqlite.plano`, `.nueva`, `paquete.sqlite.gz` (y `.anterior` solo si existe `arquitectos.sqlite`). | Test: con esos archivos presentes, `iniciar()` los elimina y la base activa sigue intacta. |
| M2 | PDF/Excel: guardarlos en `${directorio}/descargas/`; borrar esa carpeta en `_borrarDatos()` y, al iniciar, los archivos de más de 24 h. | Test de `_borrarDatos` que verifica que `descargas/` desaparece. |
| M3 | `ClienteDio._enviar`: distinguir `DioExceptionType.connectionTimeout/receiveTimeout` ("El servidor tardó demasiado"), `badCertificate` ("Conexión no segura con el servidor"), `connectionError` (sin conexión). Registrar el tipo con `logger`. | Tests por tipo de excepción → mensaje correcto. |
| M4 | `AlmacenFlutter`: `FlutterSecureStorage(iOptions: IOSOptions(accessibility: KeychainAccessibility.first_unlock_this_device), aOptions: AndroidOptions(encryptedSharedPreferences: true))`. | Revisión de código; la app sigue leyendo las claves tras reinicio (prueba manual). |
| M5 | Versión de la app desde `package_info_plus` (`version` + `buildNumber`), no desde `--dart-define`. Quitar `APP_VERSION` de `ConfiguracionApp`. | Test: la cabecera `X-Version-App` coincide con `pubspec.yaml`. |
| M6 | `ConsultasLocales.listarActas`: totales y conteos con SQL (`SUM(CASE WHEN aprobado = 1 AND estado_local != 'eliminado' THEN CAST(subtotal AS REAL) END)` solo para ordenar/filtrar; el total mostrado se calcula con `Decimal` sobre las filas de **la página**) y filtros en `WHERE`; no cargar todas las líneas. | Test con 2.000 actas × 20 líneas: el listado responde < 300 ms en `sqflite_common_ffi`; totales iguales a la versión anterior. |
| M7 | Partir `lib/app/controlador.dart` (966 líneas) en `ControladorSesion` (login, desbloqueo, contraseña, cierre), `ControladorSincronizacion` (sincronizar, paquete, conteos) y repositorios por función (`RepositorioActas`, `RepositorioPresupuestos`, `RepositorioArchivos`). Sin cambios de comportamiento. | Ningún archivo de `lib/` > 400 líneas; todos los tests verdes. |
| M8 | Servidor: idempotencia bajo concurrencia. En `SincronizadorMovil.UnaAsync`, capturar `DbUpdateException` por llave duplicada de `OperacionesMovil` (SQL 2627/2601) y devolver el resultado guardado. Además, serializar por dispositivo con `sp_getapplock` (`@Resource = 'movil-sync-' + dispositivoId`, `@LockOwner = 'Transaction'`) en SQL Server. | Test: dos llamadas simultáneas con el mismo lote → misma respuesta, una sola línea creada, ningún 500. |
| M9 | CI móvil (`.github/workflows/movil.yml`): fijar `flutter-version` (la usada en desarrollo); agregar job `ios` en `macos-latest` con `flutter build ios --no-codesign`; umbral de cobertura (`lcov` ≥ 60 % en `lib/sincronizacion` y `lib/core`). | Workflow verde con los 3 jobs. |
| M10 | Documentar en `docs/MOVIL.md` que la tarea de Android cada 30 min **solo marca** la sincronización y que esta ocurre al volver a primer plano (decisión para no abrir la base en paralelo). Actualizar `MODULO_MOVIL_FLUTTER.md` §6.3 en `docs/historico`. | Texto agregado. |

---

## Bloque 4 — 🟢 Menores

| Id | Tarea |
|---|---|
| N1 | Verificar que `material_ui` sea el paquete oficial publicado por `flutter.dev`. Si no lo es, reemplazar por `package:flutter/material.dart` y quitarlo de `pubspec.yaml`. |
| N2 | En release (`kReleaseMode`), si `API_URL` no empieza con `https://`, mostrar error de configuración y no permitir login. |
| N3 | Android: `FLAG_SECURE` en `MainActivity` (oculta el contenido en recientes y bloquea capturas). iOS: cubrir la vista con un velo al pasar a segundo plano (`AppLifecycleState.inactive`). |
| N4 | `sincronizar()`: ignorar llamadas si ya hay una en curso (`if (sincronizando) return;`) para evitar dobles envíos desde el botón y el listener de red. |

---

## Orden de ejecución

1. Bloque 1: C1 → C2 (commit "Móvil: descarga siempre y corte de bucle")
2. Bloque 2: A1 → A2 → A3 → A6 → A4 → A5
3. Bloque 3: M1 → M2 → M3 → M4 → M5 → M8 → M6 → M7 → M9 → M10
4. Bloque 4

## Fuera de alcance

- Sincronización por deltas.
- Sincronización real en segundo plano (abrir la base desde el isolate de `workmanager`).
- PIN propio de la app (se exige el bloqueo del sistema).
