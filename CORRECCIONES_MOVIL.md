# CORRECCIONES_MOVIL — Ajustes tras revisar AUDITORIA_MOVIL

> Para Cursor. Un commit por bloque, en este orden.
> Al cerrar cada bloque deben pasar: `dotnet test backend -c Release`, y en `movil/`: `dart format --set-exit-if-changed .`, `flutter analyze`, `flutter test`.
> Contexto: C1, C2, A1, A2, A4, A5, M2, M3, M6, M7, M8 y M10 de `AUDITORIA_MOVIL.md` quedaron bien. Este documento corrige lo que faltó o quedó con errores.

---

## Bloque 1 — 🔴 La app recibe 426 en todas las llamadas (regresión de M5)

**Causa:** `lib/app/dependencias.dart` arma `versionApp = '${version}+${buildNumber}'` (ej. `1.0.0+1`) y se envía en `X-Version-App`. En el backend, `Arquitectos.Application/Movil/VersionApp.EsMenor` hace `Version.TryParse("1.0.0+1")` → falla → devuelve `true` → `ExigirVersionAppAttribute` responde **426** en paquete y sincronización.

**Hacer (backend):** `VersionApp.Normalizar` debe aceptar SemVer con metadatos:
```csharp
private static string Normalizar(string? valor)
{
    var texto = (valor ?? "").Trim();
    var corte = texto.IndexOfAny(['+', '-']);
    if (corte >= 0)
    {
        texto = texto[..corte];
    }

    var partes = texto.Split('.', StringSplitOptions.RemoveEmptyEntries);
    return partes.Length is >= 2 and <= 4 ? texto : "";
}
```

**Hacer (móvil):**
- `X-Version-App` = `paquete.version` (sin build). Nuevo header `X-Build-App` = `paquete.buildNumber`.
- `ConfiguracionApp` guarda `versionApp` y `buildApp` por separado; `DispositivoEnvio.versionApp` envía `'$versionApp+$buildApp'` (solo informativo, se guarda en `Dispositivos.VersionApp`).

**Aceptación:**
- `VersionAppTests` (xUnit): `EsMenor("1.0.0+1","1.0.0") == false`; `EsMenor("1.2.0-beta","1.1.0") == false`; `EsMenor("0.9.0","1.0.0") == true`; `EsMenor("","1.0.0") == true`; `EsMenor("abc","1.0.0") == true`.
- Test de integración API: `GET /api/movil/v1/paquete` con `X-Version-App: 1.0.0+1` y mínima `1.0.0` → 200 (no 426).
- Test Flutter: el `ClienteDio` envía `X-Version-App` sin `+` y `X-Build-App` con el build.
- El simulador de servidor de `integration_test/` valida `X-Version-App` con la misma regla, para que este error se detecte en las pruebas del cliente.

---

## Bloque 2 — 🔴 Usuario sin base local queda bloqueado

**Causa 1:** `controlador_sincronizacion.dart` → `sincronizar()` lanza `PaqueteInvalido('No hay base local.')` cuando `_base()` es `null`; nunca intenta descargar. Pasa si el login fue bien pero la descarga del paquete falló, o si se perdió la base.

**Causa 2:** `limpieza_local.dart` → `alIniciar` no restaura `arquitectos.sqlite.anterior` cuando falta `arquitectos.sqlite` (la app murió entre los dos `rename` del importador).

**Hacer:**
```dart
// sincronizar()
final base = await _base();
if (base == null) {
  await _traerPaquete();
  aviso = Mensajes.datosActualizados;
  return;
}
```
```dart
// LimpiezaLocal.alIniciar, antes de borrar restos
final activa = File(p.join(raiz.path, 'arquitectos.sqlite'));
final anterior = File(p.join(raiz.path, 'arquitectos.sqlite.anterior'));
if (!await activa.exists() && await anterior.exists()) {
  await anterior.rename(activa.path);
}
// luego borrar .plano, .nueva, paquete.sqlite.gz; y .anterior solo si ya existe activa
```
- Después de `alIniciar`, recalcular `tieneBase`.

**Aceptación:**
- Test controlador: sin base, con red y refresh válido, `desbloquear()` → `descargarPaquete` llamado una vez y `tieneBase == true`.
- Test `LimpiezaLocal`: solo existe `.anterior` → queda `arquitectos.sqlite` con el mismo contenido; existen ambos → `.anterior` se borra y `arquitectos.sqlite` no cambia.

---

## Bloque 3 — 🟠 Release de Android con minificación

**Causa:** `android/app/proguard-rules.pro` conserva `net.sqlcipher.**` (librería antigua). `sqflite_sqlcipher` actual usa `net.zetetic:sqlcipher-android` (`net.zetetic.database.sqlcipher`); con `isMinifyEnabled = true` puede eliminar clases usadas por JNI.

**Hacer:** `proguard-rules.pro`:
```
-keep class net.zetetic.** { *; }
-keep class net.sqlcipher.** { *; }
-keep class com.it_nomads.fluttersecurestorage.** { *; }
-keep class com.tekartik.sqflite.** { *; }
-keep class davidmartos.sqflitesqlcipher.** { *; }
-dontwarn net.zetetic.**
```
(Confirmar los nombres de paquete de los plugins en `~/.pub-cache`/`build` y ajustar; no dejar reglas de paquetes inexistentes sin comentario.)

**Aceptación (manual, registrar resultado en `docs/MOVIL.md`):** `flutter build appbundle --release` firmado, instalado con `bundletool` en un teléfono físico: login → descarga de paquete → abrir acta → agregar línea → sincronizar → cerrar y abrir app → desbloquear. Sin cierres inesperados.

---

## Bloque 4 — 🟠 CI móvil

**Causa:** `.github/workflows/movil.yml` fija `flutter-version: '3.38.4'` y `pubspec.yaml` exige `sdk: ^3.14.0`. Si esa versión de Flutter trae un Dart menor, `flutter pub get` falla.

**Hacer:**
- Usar en ambos jobs la versión exacta que da `flutter --version` en el equipo de desarrollo.
- Agregar `movil/.flutter-version` (o `fvm`) con esa versión y leerla en el workflow (`flutter-version-file: movil/pubspec.yaml` o un paso que lea el archivo), para que no se desalineen.
- `environment.sdk` en `pubspec.yaml` debe ser compatible con el Dart de esa versión.

**Aceptación:** workflow `movil` verde en los jobs `movil` e `ios`.

---

## Bloque 5 — 🟡 Pendientes menores

| Id | Tarea | Aceptación |
|---|---|---|
| N4 | Al inicio de `sincronizar()`: `if (sincronizando \|\| ocupado) return;` (antes de `hayConexion`), y marcar `sincronizando = true` antes de cualquier `await`. | Test: dos llamadas simultáneas → `subirLote`/`descargarPaquete` se llaman una sola vez. |
| N1 | Verificar en pub.dev que `material_ui` es publicado por `flutter.dev`. Si no, quitarlo de `pubspec.yaml` y usar `package:flutter/material.dart`. Dejar la conclusión en `docs/MOVIL.md`. | `flutter analyze` verde; nota en docs. |
| N2 | En `ConfiguracionApp` o al crear `Dependencias`: si `kReleaseMode` y `urlApi` no empieza con `https://`, la app muestra `Mensajes.faltaServidor` y no permite login. | Test con `ConfiguracionApp(urlApi: 'http://x')` en modo release simulado → login rechazado. |
| N3 | Android: en `MainActivity.kt`, `window.setFlags(WindowManager.LayoutParams.FLAG_SECURE, WindowManager.LayoutParams.FLAG_SECURE)` en `onCreate` (solo si no es debug, vía `BuildConfig.DEBUG`). iOS/Flutter: al recibir `AppLifecycleState.inactive` o `paused`, cubrir la app con un velo (logo sobre fondo liso) y quitarlo en `resumed`. | Prueba manual: la vista de apps recientes no muestra datos; capturas bloqueadas en Android release. |

---

## Bloque 6 — Verificación en teléfono real (A3)

`local_auth.isDeviceSupported()` puede devolver `true` en Android si hay lector de huella aunque no haya huella ni PIN configurados.

**Hacer:**
1. Probar en un Android **sin bloqueo de pantalla** y con lector de huella.
2. Si el login pasa el filtro, cambiar `DesbloqueadorLocal.dispositivoSoportaBloqueo()` a:
   - Android: canal de plataforma (`MethodChannel('arquitectos/seguridad')`) que devuelva `KeyguardManager.isDeviceSecure()`.
   - iOS: `LAContext().canEvaluatePolicy(.deviceOwnerAuthentication)`.
3. Registrar el resultado de la prueba en `docs/MOVIL.md`.

**Aceptación:** en el teléfono sin bloqueo, el login muestra `Mensajes.requiereBloqueo`; con PIN configurado, funciona.

---

## Orden

1. Bloque 1 (crítico, bloquea todo el uso)
2. Bloque 2
3. Bloque 3 y Bloque 4
4. Bloque 5
5. Bloque 6 (requiere teléfono físico)
