# Correcciones de recepciones en la app móvil (Flutter)

> Documento para **Cursor**. Corrige tres fallas de la implementación de `docs/MODULO_COMPRAS_MOVIL.md` en `C:\Arquitectos\movil`.
> **Alcance:** solo Flutter. No tocar el backend ni el esquema del paquete.
> Al terminar: `flutter analyze` y `flutter test` en verde.

| # | Severidad | Falla | Archivos |
| --- | --- | --- | --- |
| M1 | Alta | Una foto que falla al primer intento no se vuelve a subir | `lib/sincronizacion/sincronizador_movil.dart`, `lib/app/controlador_sincronizacion.dart` |
| M2 | Media | La foto se guarda a resolución completa y puede superar los 10 MB del servidor | `lib/funciones/recepciones/tomar_recepcion.dart`, `lib/funciones/recepciones/guardado_recepcion.dart` |
| M3 | Media | Se puede descartar una recepción que ya se está enviando | `lib/funciones/recepciones/guardado_recepcion.dart`, `lib/app/controlador_recepciones.dart`, pantallas |

---

## M1 – Reintento de fotos en cada sincronización

**Hoy:**

1. `SincronizadorMovil.subirLote` termina en `return false` si la outbox está vacía, y `_subirAdjuntos` solo se llama dentro de `subirLote` después de un envío. Si la primera subida falla (sin señal, 5xx, timeout), la foto no se reintenta hasta que el usuario registre otra recepción.
2. `_subirAdjuntos` exige que la recepción exista en la base local con `id` y `estado_local = 'sincronizado'`. Si esa recepción completó la OC, la OC pasa a `Recibida`, el paquete nuevo ya no la trae y la recepción desaparece de la base local. La foto queda en `adjuntos_pendientes` para siempre, sin intentos ni error.

**Debe ser:**

### 1. Método público e independiente de la cola

En `SincronizadorMovil`, reemplazar `_subirAdjuntos` por un método público que no dependa de que la recepción esté en el paquete:

```dart
/// Sube las fotos pendientes. Se llama en cada sincronización, haya o no operaciones en la outbox.
Future<void> subirAdjuntosPendientes({
  required BaseLocal? base,
  required String token,
}) async {
  final fotos = await pendientes.listarAdjuntos();
  for (final foto in fotos) {
    if (foto.intentos >= maxIntentosAdjunto) {
      continue;                                   // agotada: se gestiona desde Pendientes
    }

    // Solo se omite si la recepción sigue en el dispositivo y aún no se aplica o fue rechazada.
    if (base != null) {
      final filas = await base.consultar(
        'SELECT estado_local FROM recepciones WHERE local_id = ?',
        [foto.idCliente],
      );
      final estado = filas.isEmpty ? null : filas.first['estado_local']?.toString();
      if (estado == 'nuevo' || estado == 'rechazado') {
        continue;
      }
    }

    try {
      final codigo = await cliente.subirAdjuntoRecepcion(
        token: token,
        idCliente: foto.idCliente,
        rutaArchivo: foto.rutaLocal,
        nombre: foto.nombre,
      );
      if (codigo == 200) {
        await _borrarFoto(foto);
        continue;
      }
      // 404: la recepción aún no existe en el servidor. Cuenta como intento
      // para que no quede en un ciclo infinito si nunca llega a existir.
      await pendientes.registrarFalloAdjunto(
        foto.idCliente,
        codigo == 404
            ? 'La recepción todavía no está registrada en el servidor.'
            : 'No se pudo subir el soporte ($codigo).',
      );
    } on DispositivoRevocado {
      rethrow;
    } on ActualizacionRequerida {
      rethrow;
    } on ErrorServidor catch (error) {
      await pendientes.registrarFalloAdjunto(foto.idCliente, error.mensaje);
    } catch (error) {
      await pendientes.registrarFalloAdjunto(foto.idCliente, error.toString());
    }
  }
}

static const maxIntentosAdjunto = 5;
```

- `_borrarFoto(foto)`: borra el archivo si existe y llama `pendientes.borrarAdjunto(foto.idCliente)` (lo que hoy está en línea dentro de `_subirAdjuntos`).
- Usar la misma constante `maxIntentosAdjunto` en `ControladorRecepciones.adjuntosAgotados()` y en la pantalla de Pendientes, en lugar de un `5` repetido.
- Sin conexión (`DioException` de red) también cuenta como intento. Se acepta: con 5 intentos y sincronizaciones automáticas, se agotan en minutos sin señal. Para evitarlo, **no** registrar fallo cuando el error es de conectividad (usar la misma clasificación que ya usa `cliente_dio.dart` para "sin conexión") y simplemente salir del ciclo:

```dart
} on SinConexion {
  return;                                         // se reintenta en la próxima sincronización
}
```

  Si no existe una excepción `SinConexion`, usar la que `cliente_dio.dart` lanza hoy para errores de red.

### 2. Quitar la llamada de `subirLote`

En `subirLote`, borrar `await _subirAdjuntos(base, token);`. `subirLote` solo envía operaciones.

### 3. Llamarlo en cada sincronización

En `ControladorSincronizacion.sincronizar()`, dentro de `_ocupar`, **después** del ciclo de `subirLote` y **antes** de `_traerPaquete()`:

```dart
await dependencias.sincronizador.subirAdjuntosPendientes(
  base: base,
  token: await _tokenVigente(),
);
pendientes = await dependencias.cola.pendientes(base);
fallidas = await dependencias.pendientes.contar();
if (pendientes == 0) {
  await _traerPaquete();
  // …
}
```

Y en la rama sin base (`if (base == null)`), después de `_traerPaquete()`:

```dart
await dependencias.pendientes.abrirDb(await _claveSql());
await dependencias.sincronizador.subirAdjuntosPendientes(base: null, token: await _tokenVigente());
```

### Pruebas (`test/sincronizador_movil_test.dart`)

- Outbox vacía y una foto pendiente de una recepción que ya no está en la base local → se llama `subirAdjuntoRecepcion`; con 200 se borran archivo y fila.
- Recepción local en `nuevo` → no se sube.
- Recepción local en `rechazado` → no se sube.
- Respuesta 404 → `intentos` sube en 1 y queda `ultimo_error`.
- Error de conectividad → `intentos` no cambia.
- Foto con `intentos = 5` → no se intenta.
- `subirLote` ya no llama `subirAdjuntoRecepcion` (verificar con `mocktail` `verifyNever`).

---

## M2 – Tamaño de la foto

**Hoy:** `ImagePicker().pickImage(source: origen)` sin límites. Una foto de 12–50 MP puede pesar más de 10 MB; el servidor la rechaza y se reintenta hasta agotarse.

**Debe ser:**

```dart
Future<String?> _picker(ImageSource origen) async {
  final archivo = await ImagePicker().pickImage(
    source: origen,
    maxWidth: 2000,
    maxHeight: 2000,
    imageQuality: 80,
  );
  return archivo?.path;
}
```

Y una validación antes de aceptar la foto, en `_elegirFoto`:

```dart
static const maxBytesSoporte = 10 * 1000 * 1000;   // mismo límite del servidor

Future<void> _elegirFoto(Future<String?> Function() elegir) async {
  final ruta = await elegir();
  if (!mounted || ruta == null) {
    return;
  }
  final tamano = await File(ruta).length();
  if (tamano > maxBytesSoporte) {
    setState(() => _error = 'La foto supera 10 MB. Tómela de nuevo con menos resolución.');
    return;
  }
  setState(() {
    _foto = ruta;
    _error = null;
  });
}
```

- En `GuardadoRecepcion`, al copiar la foto a `adjuntos/`, repetir la validación de tamaño (defensa por si la ruta llega por otro camino) y lanzar un error que la pantalla muestre.
- Extensión: conservar la del archivo de origen si es `.jpg`, `.jpeg`, `.png` o `.webp`; si no, guardar como `.jpg` (el picker con `imageQuality` entrega JPEG).

### Pruebas

- Widget (`tomar_recepcion`): inyectar `elegirFoto` que devuelve un archivo temporal de 11 MB → aparece el mensaje y `_foto` sigue vacío.
- Unitaria (`guardado_recepcion`): archivo de 11 MB → error; de 1 MB → se copia a `adjuntos/<idCliente>.jpg` y se inserta en `adjuntos_pendientes`.

---

## M3 – No descartar una recepción en envío

**Hoy:** `GuardadoRecepcion.descartar` con `estado_local = 'nuevo'` borra la recepción local, sus líneas y su foto, pero de la outbox solo borra si `estado = 'pendiente'`. Si la operación está `enviando`, el servidor la aplica igual: queda registrada sin foto y el Almacenista cree que la descartó.

**Debe ser:**

```dart
/// Devuelve null si se descartó, o el motivo por el que no se pudo.
Future<String?> descartar({
  required BaseLocal base,
  required PendientesDb? pendientes,
  required String localId,
}) async {
  final estado = await base.consultar(
    'SELECT estado_local FROM recepciones WHERE local_id = ?',
    [localId],
  );
  if (estado.isEmpty) {
    return null;
  }
  final local = estado.first['estado_local']?.toString();
  if (local != 'nuevo' && local != 'rechazado') {
    return 'Esta recepción ya está registrada en el servidor.';
  }

  if (local == 'nuevo') {
    final enCola = await base.consultar(
      "SELECT estado FROM outbox WHERE local_id = ? AND tipo = 'RegistrarRecepcion'",
      [localId],
    );
    if (enCola.any((fila) => fila['estado']?.toString() != 'pendiente')) {
      return 'Se está enviando. Espere a que termine la sincronización.';
    }
  }

  // … borrado actual (restar recibido_local, borrar outbox pendiente, líneas, recepción, foto) …
  return null;
}
```

- El borrado de la outbox, las líneas y la recepción sigue en una sola `transaccion`. La consulta de `enCola` va **dentro** de esa misma transacción para que no se cuele un `marcarEnviando` entre la consulta y el borrado.
- `ControladorRecepciones.descartarRecepcion` devuelve el `String?` y la pantalla (`detalle_orden_movil.dart` y `pendientes_pantalla.dart`) lo muestra en un `SnackBar` si no es null.
- Mientras `controlador.sincronizando` sea `true`, deshabilitar el botón **Descartar** en ambas pantallas.

### Pruebas (`test/recepciones_local_test.dart`)

- Recepción `nuevo` con outbox `pendiente` → se descarta, `recibido_local` vuelve al valor anterior, outbox y foto borradas.
- Recepción `nuevo` con outbox `enviando` → devuelve el mensaje, no borra nada (recepción, líneas, outbox, foto y `recibido_local` intactos).
- Recepción `rechazado` → se descarta sin tocar la outbox.
- Recepción `sincronizado` → devuelve el mensaje de "ya está registrada".

---

## Criterios de aceptación

- [ ] Una foto cuya primera subida falló se sube en la siguiente sincronización aunque no haya operaciones nuevas y aunque la OC ya no esté en el paquete.
- [ ] Sin señal, las fotos no gastan intentos.
- [ ] Ninguna foto guardada en el dispositivo supera 10 MB.
- [ ] No se puede descartar una recepción cuya operación está en envío; el usuario ve el motivo.
- [ ] `flutter analyze` sin advertencias nuevas y `flutter test` en verde.
