# App móvil (`movil/`)

Flutter (Android e iOS) para perfiles **Arquitecto, Contratista, Revisor y Almacenista**. La app trabaja **offline** contra una base SQLite cifrada; el servidor es autoritativo tras cada sincronización. El administrador no entra. El Almacenista solo ve **Recepciones**, **Pendientes** y **Cuenta**: no recibe actas ni presupuestos, y en su paquete no viaja ningún precio.

## Arquitectura

```
movil/lib/
  app/              Configuración, router, controlador de sesión
  core/             API (Dio), DB (SQLCipher), errores, dinero
  sincronizacion/   Cola (outbox), sincronizador, workmanager (Android)
  funciones/        Pantallas: auth, actas, presupuestos, pendientes, cuenta, recepciones
assets/
  esquema_movil_v4.sql       Copia del generador de paquete en el backend
  esquema_pendientes_v2.sql  Operaciones fallidas y fotos de soporte pendientes
```

- **Paquete:** `GET /api/movil/v1/paquete` → gzip + SHA-256 → SQLite cifrado en el dispositivo.
- **Cola:** comandos de negocio (`AgregarLinea`, `EditarLinea`, …, `RegistrarRecepcion`) en `outbox`, con compactación local. `RegistrarRecepcion` no se fusiona: cada recepción es un hecho.
- **Sync:** `POST /api/movil/v1/sincronizar` por lotes. El campo `requiereNuevoPaquete` es informativo; el cliente **siempre** descarga un paquete nuevo al terminar si la outbox y los envíos quedaron en cero (aunque el servidor no haya aplicado cambios locales o todas las operaciones salgan rechazadas). Si aún hay operaciones en cola, no reemplaza la base y muestra el aviso correspondiente. `sincronizar()` ignora llamadas concurrentes (`sincronizando`/`ocupado`) y marca `sincronizando` antes del primer `await`.
- **Rechazos en la web (admin):** cada operación guardada en `OperacionesMovil` incluye `Estado`, `Mensaje`, `SolicitudJson` y campos de atención. Solo **Rechazada** y **Conflicto** aparecen en `GET /api/movil/operaciones-rechazadas` (política `SoloAdministrador`). Marcar atendida (`POST …/atender`) solo registra nota y no reaplica la operación. El tablero expone el KPI **K13** (conteo sin atender). No es parte del contrato C2 del cliente móvil.
- **Conflicto por reasignación de presupuesto:** al aprobar una versión nueva, el servidor puede cambiar `presupuesto_item_id` y `row_version` de líneas ya existentes. Una `EditarLinea` o `EliminarLinea` encolada con el token anterior responde `Conflicto` y trae `lineaServidor`. El sincronizador actualiza la fila local con el servidor, saca la operación de la outbox y la registra en Pendientes. Si el ítem cambió, el mensaje es `Mensajes.conflictoReasignacionPresupuesto` («El presupuesto de la obra cambió de versión; revise la línea y vuelva a guardarla»); en otro conflicto de línea se usa `conflictoLinea`. Tras descargar paquete, `items_presupuesto_acta` y `seguimiento_json.retirados` reflejan la versión vigente.

## Garantías de la cola

1. Si un envío no baja el número de operaciones pendientes, la app deja de insistir. Como máximo hace dos llamadas seguidas sin avance y muestra «Quedaron cambios sin enviar. Intente de nuevo más tarde.» La operación sigue en la cola.
2. Si la app se cerró a mitad de un envío, al abrirla esas operaciones vuelven a «pendiente». Una edición de una línea que todavía no existe en el servidor se funde en el alta original.
3. Cuando el servidor rechaza o reporta conflicto, primero se anota el fallo en Pendientes (si ya estaba, se reemplaza el mismo registro) y después, en un solo paso, se quita de la cola y se actualiza lo local. Si ese paso se corta, al reintentar queda un solo aviso y la operación no se duplica.
4. Cada recepción es un hecho aparte. Nunca se junta con otra ni se pisa al guardar una segunda.
5. La foto del soporte vive fuera del paquete. Sigue ahí cuando llega un paquete nuevo. Si falla cinco veces, aparece en Pendientes para reintentarla o descartarla.
6. Si el servidor rechaza un cambio porque el acta ya no está en borrador, porque la línea cambió de presupuesto o porque falta la justificación del precio, el cambio sale de la cola y queda en Pendientes con el mensaje del servidor. No se pierde.

Detalle de reglas y API: `MODULO_MOVIL_FLUTTER.md` en la raíz del repo (no versionado si así lo indica el equipo).

## Esquema local

Versión `user_version = 4` (`meta.version_esquema = 4`). La app anuncia `versionEsquema` 4 (`ConfiguracionApp` y `VERSION_ESQUEMA`). `actas.etapa` es `INTEGER NOT NULL` (1 Borrador, 2 En revisión, 3 Revisada, 4 Cerrada). `actas.cerrada` se conserva y vale 1 solo cuando `etapa` es 4. `acta_detalles.aprobado` es `INTEGER NULL`: null es pendiente, 1 aprobada y 0 rechazada. `acta_detalles.no_presupuestado` y `motivo_no_presupuestado` están en el esquema v4 y `VersionMinimaApp` sigue en 1.3.0. Si la obra está en `obras_con_presupuesto`, el formulario exige el ítem (los del concepto elegido primero) o la marca «No presupuestado» con un motivo de 10 a 300 caracteres, aunque no haya ítems para elegir. Un ítem de versión anterior sigue siendo válido. `AgregarLinea` y `EditarLinea` envían `noPresupuestado` y `motivoNoPresupuestado`. Si el servidor los rechaza, la operación queda en Pendientes con su mensaje. El detalle muestra la etiqueta «No presupuestado» y el motivo. `items_presupuesto_acta` trae código, descripción y unidad de las obras de `construcciones`, con `precio` nulo. `obras_con_presupuesto` lista las que tienen presupuesto aprobado y no plantilla, aunque no tengan ítems. El formulario la consulta para exigir el ítem o la marca. `acta_detalles.justificacion_precio` es TEXT opcional: si el precio supera la referencia, el formulario exige de 10 a 300 caracteres antes de guardar. `referencias_precio` trae `referencia` y `umbral_pct` por construcción, concepto, insumo e ítem de presupuesto. El formulario busca primero por `presupuesto_item_id` y, si no hay fila, por `construccion_id`, `concepto_id` e `insumo_id` (el insumo nulo también es clave). Junto al precio muestra «Ref. $X»; si el precio supera `referencia × (1 + umbral_pct/100)` muestra «Supera la referencia en N %» y el campo Justificación. Sin referencia no muestra nada. `AgregarLinea` y `EditarLinea` envían `justificacionPrecio` y lo guardan en la columna. Sin conexión el móvil valida con el paquete; el servidor vuelve a validar al sincronizar. En el detalle, las líneas que superan la referencia local muestran un ícono; el revisor ve la justificación. Al aplicar `EditarLinea` o `RevisarLinea`, el cliente escribe el `aprobado` de la respuesta; si la edición reabre la revisión, el badge pasa a pendiente sin esperar otro paquete. La respuesta de `AgregarLinea` y `EditarLinea` puede traer `advertencias` (código A3, con `lineaId`, `construccionId` y `conceptoId` opcionales, sin bloquear el guardado). La app no las muestra: el revisor las ve en la web. El esquema y la versión mínima de app no cambian por ese campo. La versión mínima de app es `1.3.0` (`Movil:VersionMinimaApp`). Tablas principales: `actas`, `acta_detalles`, `outbox` (`entidad` `acta` o `recepcion`; `numero_acta` opcional), `presupuestos` (solo arquitecto; `seguimiento_json` incluye `retirados` y el `ejecutado` ya suma esos ítems; puede traer `materialRecibido` por ítem y en el total, que el seguimiento muestra como «Material recibido (informativo)» y no suma al ejecutado ni al gráfico), `ordenes_compra`, `orden_compra_detalles` (`recibido_conforme` del servidor y `recibido_local` de lo aún no enviado), `recepciones`, `recepcion_detalles` y catálogos de apoyo. Para el Almacenista las tablas de actas y presupuestos van vacías; para los demás perfiles, las de compras. El backend valida que `movil/assets/esquema_movil_v4.sql` coincida con su recurso embebido. Un cliente anterior a `1.3.0` recibe la pantalla de actualización.

Lista y detalle muestran la etapa (Borrador, En revisión, Revisada, Cerrada) en lugar de solo Abierta/Cerrada. Fuera de Borrador no se agregan, editan ni eliminan líneas. El detalle usa el aviso por etapa (`EtapaActa.avisoEdicion`, mismos textos que la web): En revisión «El acta está en revisión»; Revisada «El acta ya fue revisada; pídale al revisor o al administrador que la devuelva para editarla»; Cerrada «El acta está cerrada». En Borrador no hay aviso. El revisor no lo ve mientras el acta está En revisión, porque ahí aprueba o rechaza. El revisor solo ve el interruptor Aprobar/Rechazar (y «Aprobar todas») cuando la etapa es En revisión. Esta entrega no envía, devuelve ni termina revisión desde el móvil: eso queda en la web. Si el servidor rechaza una operación encolada porque el acta ya no está en Borrador, la saca de la outbox y la deja en Pendientes con el mensaje del servidor según la etapa (p. ej. «El acta está en revisión. No se pueden modificar ítems.» o el de acta cerrada). Lo mismo ocurre si la rechaza porque el precio supera su referencia sin justificación suficiente («El precio supera la referencia en N %. Indique la justificación.»): la referencia del servidor puede diferir de la del paquete. Desde Pendientes se abre la misma línea para completar la justificación.

La foto del soporte es opcional. Se copia a `adjuntos/<id_cliente>.<ext>` (misma carpeta excluida de respaldo que la base) y queda en `adjuntos_pendientes`, que sobrevive al reemplazo del paquete. Cuando la recepción ya fue aplicada, el sincronizador hace `POST /api/movil/v1/recepciones/{idCliente}/adjunto`. Un 200 borra el archivo; un 404 espera a la siguiente sincronización; otros errores suman intentos. A los 5 intentos la foto aparece en Pendientes para reintentar o descartarla. Los adjuntos pendientes no impiden descargar el paquete nuevo.

## Seguridad en el dispositivo

| Tema | Implementación |
| --- | --- |
| Secretos | Refresh token, clave SQLCipher e id de dispositivo en `flutter_secure_storage`. Access token solo en memoria. |
| Ubicación | `getApplicationSupportDirectory()`. |
| Android | `android:allowBackup="false"` y exclusiones en `res/xml/`. |
| iOS | `NSURLIsExcludedFromBackupKey` en Application Support al arranque y tras importar paquete (`MethodChannel` `com.celuweb.arquitectos/respaldo`). |
| Bloqueo | Login y reapertura exigen bloqueo real del SO: canal `arquitectos/seguridad` / `dispositivoSeguro` (`KeyguardManager.isDeviceSecure` en Android, `LAContext.deviceOwnerAuthentication` en iOS), no solo `local_auth.isDeviceSupported()`. Tras **5 minutos** en segundo plano vuelve la pantalla de desbloqueo (`local_auth`). |
| Privacidad visual | Android release: `FLAG_SECURE` en `MainActivity` (no capturas ni recientes). iOS/Android: velo `VeloPrivacidad` en `inactive`/`paused`. |
| API en release | Login rechaza `API_URL` sin `https://` (mismo aviso que URL vacía). |
| UI Material | Dependencia `material_ui` en pub.dev: paquete oficial del equipo Flutter (`flutter/packages`, descripción “official Flutter Material UI Library”); se mantiene en lugar de `package:flutter/material.dart`. |
| Revocación | Respuesta `dispositivo_revocado` → borrado de bases, outbox, pendientes, carpeta `adjuntos/` y claves; pantalla de login. |
| Cierre de sesión | Opcional en servidor; siempre borra datos locales (con aviso si hay cola pendiente). |

## Desarrollo y QA

Requisitos: Flutter estable, SDK Dart del `pubspec.yaml`.

```bash
cd movil
flutter pub get
flutter test --concurrency=1
```

Contra API local o QA (ajustar URL):

```bash
flutter run --dart-define=API_URL=http://10.0.2.2:5190   # emulador Android → localhost
```

Variables útiles:

| Define | Uso |
| --- | --- |
| `API_URL` | Base del backend (obligatoria en builds reales). |
| _(automático)_ | `X-Version-App` = `package_info.version`; `X-Build-App` = `buildNumber`. El login guarda `version+build` solo en el registro del dispositivo. El servidor compara versiones sin metadatos (`+`/`-`). |
| `VERSION_ESQUEMA` | Debe coincidir con `Movil:VersionEsquema` del servidor. |

Prueba de integración en VM:

```bash
flutter test test/flujo_integracion_sync_test.dart
```

En dispositivo (carpeta `integration_test/`) hace falta plataforma desktop o symlinks en Windows.

## Pruebas en dispositivo

Completar en campo (fecha, modelo, SO, build). Marcar OK / fallo / N/A.

| # | Escenario | Esperado | Resultado | Notas |
| --- | --- | --- | --- | --- |
| 1 | Android, AAB **release** firmado (`bundletool install-apks`), con PIN | Login → paquete → acta → línea → sync → cerrar/reabrir → desbloquear. Sin cierres. | | |
| 2 | Android **sin** PIN/patrón/huella (con lector de huella) | Mensaje «Configure un PIN, patrón o huella…» | | |
| 3 | Mismo equipo del #2 tras configurar PIN | Login funciona | | |
| 4 | Android release | Recientes sin contenido; captura bloqueada | | |
| 5 | iOS (TestFlight o desarrollo) | Flujo #1; velo al pasar a segundo plano | | |
| 6 | Avión → 3 líneas → red → Sincronizar | 3 líneas en web; paquete renovado | | |
| 7 | Admin cierra acta en web; móvil offline con cambios | Sync: pendientes rechazados; acta cerrada en móvil | | |
| 8 | Revisor sin cambios pulsa Sincronizar | Ve líneas nuevas del contratista | | |

## Revocar un dispositivo

1. En la **web**, usuario administrador → **Usuarios** → pestaña dispositivos del usuario.
2. **Revocar** el dispositivo afectado.
3. En el móvil, el siguiente intento de sincronizar o renovar token recibe `dispositivo_revocado`, borra datos locales y muestra login.

Escenario de aceptación **6** del módulo móvil.

## Publicación (resumen)

- **CI:** workflow `.github/workflows/movil.yml` — lee `movil/.flutter-version` (LF) a `FLUTTER_VERSION`, `flutter --version` en log, luego `format`, `analyze`, `test --coverage`, `apk --debug`.
- **Android release:** crear `movil/android/key.properties` (no versionado) con:
  - `storeFile` — ruta al `.jks` o `.keystore`
  - `storePassword`, `keyAlias`, `keyPassword`
- Generar keystore: `keytool -genkey -v -keystore arquitectos-release.jks -keyalg RSA -keysize 2048 -validity 10000 -alias arquitectos`
- Sin `key.properties`, `flutter build appbundle --release` falla con mensaje explícito (no usa la firma debug).
- Secretos de GitHub para CI release: `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASSWORD`, `ANDROID_KEY_ALIAS`, `ANDROID_KEY_PASSWORD`.
- **Android:** AAB firmado con keystore en secretos de CI; `allowBackup` desactivado; release con `isMinifyEnabled` y reglas en `android/app/proguard-rules.pro` para `net.zetetic` (SQLCipher), `com.davidmartos96.sqflite_sqlcipher`, `com.tekartik.sqflite` y `flutter_secure_storage`.
- **Aceptación release en dispositivo:** tabla en [Pruebas en dispositivo](#pruebas-en-dispositivo). ProGuard: 2026-11-13 (`sqflite_sqlcipher` 3.4.x / `net.zetetic:sqlcipher-android`).
- **iOS:** certificados y provisioning en secretos; distribución TestFlight o interna.
- No commitear keystores, `.env` ni URLs de producción.

## Sincronización en segundo plano

- **Android:** la tarea de `workmanager` cada ~30 min **solo crea** `sync_pendiente.flag`; no abre la base ni sincroniza en el isolate de fondo (evita acceso concurrente a SQLCipher). La sincronización real ocurre al volver a **primer plano** en `ControladorAplicacion.alFrente()` si hay red y la marca o la cola lo exigen.
- **iOS:** solo en primer plano (limitación del sistema).

Detalle histórico del diseño: `docs/historico/MODULO_MOVIL_SEGUNDO_PLANO.md`.
