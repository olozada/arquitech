# CORRECCIONES_MOVIL_2 — Cierre antes de pruebas en campo

> Para Cursor. Un commit por bloque.
> Al cerrar: `dotnet test backend -c Release`; en `movil/`: `dart format --set-exit-if-changed .`, `flutter analyze`, `flutter test`.
> Contexto: los bloques 1, 2 y 5 de `CORRECCIONES_MOVIL.md` quedaron bien. Quedan el CI, la verificación de `MainActivity.kt`, las pruebas en teléfono y dos limpiezas.

---

## Bloque 1 — 🟠 CI móvil: versión de Flutter

**Causa:** `.github/workflows/movil.yml` usa `flutter-version-file: movil/.flutter-version`. Ese archivo es texto plano (`3.50.0`) con fin de línea CRLF. `subosito/flutter-action` espera en `flutter-version-file` un `pubspec.yaml` con `environment.flutter`; con texto plano la instalación puede fallar.

**Hacer (en los jobs `movil` e `ios`):**
```yaml
      - uses: actions/checkout@v4
      - name: Leer versión de Flutter
        shell: bash
        run: echo "FLUTTER_VERSION=$(tr -d '\r\n' < movil/.flutter-version)" >> "$GITHUB_ENV"
      - uses: subosito/flutter-action@v2
        with:
          flutter-version: ${{ env.FLUTTER_VERSION }}
          channel: stable
          cache: true
```
- Guardar `movil/.flutter-version` con fin de línea LF.
- Agregar en la raíz `.gitattributes`:
  ```
  movil/.flutter-version text eol=lf
  *.sh text eol=lf
  ```
- Paso adicional antes de `flutter pub get`: `flutter --version` (deja en el log la versión real usada).

**Aceptación:** workflow `movil` verde en ambos jobs; el log muestra `Flutter 3.50.0`.

---

## Bloque 2 — 🔴 Verificar `MainActivity.kt` (canal de seguridad y FLAG_SECURE)

Archivo: `movil/android/app/src/main/kotlin/com/celuweb/arquitectos_movil/MainActivity.kt`.
Si el canal no está registrado, `DesbloqueadorLocal.dispositivoSoportaBloqueo()` recibe `MissingPluginException`, devuelve `false` y **nadie puede iniciar sesión en Android**.

**Debe quedar así (ajustar si ya existe):**
```kotlin
package com.celuweb.arquitectos_movil

import android.app.KeyguardManager
import android.content.Context
import android.os.Bundle
import android.view.WindowManager
import io.flutter.embedding.android.FlutterFragmentActivity
import io.flutter.embedding.engine.FlutterEngine
import io.flutter.plugin.common.MethodChannel

class MainActivity : FlutterFragmentActivity() {   // local_auth exige FragmentActivity
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        if (!BuildConfig.DEBUG) {
            window.setFlags(
                WindowManager.LayoutParams.FLAG_SECURE,
                WindowManager.LayoutParams.FLAG_SECURE,
            )
        }
    }

    override fun configureFlutterEngine(flutterEngine: FlutterEngine) {
        super.configureFlutterEngine(flutterEngine)
        MethodChannel(flutterEngine.dartExecutor.binaryMessenger, "arquitectos/seguridad")
            .setMethodCallHandler { llamada, resultado ->
                when (llamada.method) {
                    "dispositivoSeguro" -> {
                        val keyguard = getSystemService(Context.KEYGUARD_SERVICE) as KeyguardManager
                        resultado.success(keyguard.isDeviceSecure)
                    }
                    else -> resultado.notImplemented()
                }
            }
    }
}
```
- `BuildConfig.DEBUG` requiere `buildFeatures { buildConfig = true }` en `android/app/build.gradle.kts`.
- Mover también el canal `com.celuweb.arquitectos/respaldo` si Android lo usa (iOS ya lo tiene en `AppDelegate.swift`); si no aplica en Android, que Dart no lo invoque en Android.

**Aceptación:**
- Test Flutter con `TestDefaultBinaryMessengerBinding` que simula el canal: respuesta `true` → login permitido; `MissingPluginException` → `Mensajes.requiereBloqueo` (ya cubierto en `desbloqueador_dispositivo_seguro_test.dart`; verificar).
- `flutter build apk --debug` y `--release` compilan.
- Prueba manual (Bloque 3).

---

## Bloque 3 — ⏳ Pruebas en teléfono físico (equipo humano + registro en docs)

Registrar fecha, modelo, versión de Android/iOS y resultado en `docs/MOVIL.md` → sección "Pruebas en dispositivo".

| # | Escenario | Esperado |
|---|---|---|
| 1 | Android, AAB **release firmado** (`bundletool install-apks`), con PIN | Login → descarga paquete → abrir acta → agregar línea → sincronizar → cerrar y reabrir → desbloquear. Sin cierres. |
| 2 | Android **sin PIN/patrón/huella** (con lector de huella) | Login muestra "Configure un PIN, patrón o huella…" |
| 3 | Mismo equipo del #2 tras configurar PIN | Login funciona. |
| 4 | Android release | Vista de recientes sin contenido; captura de pantalla bloqueada. |
| 5 | iOS (TestFlight o build de desarrollo) | Flujo #1 completo; velo al pasar a segundo plano. |
| 6 | Modo avión → 3 líneas → activar red → Sincronizar | Las 3 líneas aparecen en la web; el paquete se renueva. |
| 7 | Admin cierra el acta en la web mientras el móvil está offline con cambios | Al sincronizar: operaciones en *Pendientes* como rechazadas; el acta aparece cerrada en el móvil. |
| 8 | Revisor sin cambios pulsa Sincronizar | Ve las líneas nuevas del contratista. |

---

## Bloque 4 — 🟢 Limpiezas

| Id | Tarea | Aceptación |
|---|---|---|
| L1 | `lib/app/controlador_sincronizacion.dart`: quitar el `try { ... } finally { }` vacío interno de `sincronizar()`. | `flutter analyze` verde; tests de sincronización verdes. |
| L2 | Quitar la variable global `simularReleaseEnPruebas` de `configuracion.dart`. Añadir `final bool esRelease` a `ConfiguracionApp` (por defecto `kReleaseMode` en `desdeEntorno`) y usarla en `urlApiPermitidaEnRelease`. Las pruebas construyen `ConfiguracionApp(esRelease: true, ...)`. | `configuracion_release_test.dart` y `controlador_entrada_release_test.dart` verdes sin la variable global. |
| L3 | La regla de versión existe en C# (`VersionApp`) y en Dart (`version_app_movil.dart`, usada por el servidor de prueba). Agregar en ambos lados los mismos casos de prueba (los 5 de `VersionAppTests`) con un comentario que referencie al otro archivo. | Tests idénticos en C# y Dart. |

---

## Orden

1. Bloque 2 (bloquea el login en Android si falta)
2. Bloque 1
3. Bloque 4
4. Bloque 3 (con la app ya compilando en CI)
