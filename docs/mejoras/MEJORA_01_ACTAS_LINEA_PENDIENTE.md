# Mejora 01 – La línea de acta nace pendiente de revisión

> Documento para **Cursor**. Alcance: solo esta corrección. Leer antes `docs/ARQUITECTURA.md` (módulo Actas), `docs/CONTRATOS.md` (C1, C2, C3) y `docs/MOVIL.md`.
> Objetivo: que una línea que el revisor no ha visto **no** cuente en tablero, seguimiento ni informes como si estuviera aprobada.

| Severidad | Falla | Archivos |
| --- | --- | --- |
| Alta | `ActaDetalle.Aprobado` nace en `true`; todo lo que sube el contratista suma de inmediato | `Domain/Entidades/Actas.cs`, `Infrastructure/Actas/LineaActaMapeo.cs`, `OperacionesLineaActa.cs`, `Infrastructure/Dashboard/AlertasDashboard.cs`, `MetricasDashboard.cs`, `Infrastructure/Presupuestos/SeguimientoPresupuesto.cs`, `Application/Actas/ContratosActa.cs`, `Infrastructure/Movil/esquema_movil_v2.sql`, frontend y `movil/` |

## Hoy

```csharp
// Domain/Entidades/Actas.cs
public bool Aprobado { get; set; } = true;

// Infrastructure/Actas/LineaActaMapeo.cs – Crear
Aprobado = true,
```

Consultas que lo usan como "cuenta": `AlertasDashboard.cs` (~165, ~190, ~255), `SeguimientoPresupuesto.cs` (~35, ~82, ~158), `MetricasDashboard.cs` y los informes de `InformesActa.cs`. Buscar **todas** las referencias a `ActaDetalle.Aprobado` / `detalle.Aprobado` en backend, frontend (`src/actas`, `src/informes`) y `movil/lib`.

## Debe ser

### Dominio

```csharp
// Domain/Entidades/Actas.cs
/// null = pendiente de revisión; true = aprobada; false = rechazada.
public bool? Aprobado { get; set; }

public int? RevisadaPorId { get; set; }
public DateTime? RevisadaEn { get; set; }
```

```csharp
// LineaActaMapeo.Crear
Aprobado = null,
```

### Revisión

`OperacionesLineaActa.RevisarAsync`: además de `Aprobado`, fija `RevisadaPorId = actor.UsuarioId` y `RevisadaEn = DateTime.UtcNow`. La auditoría actual (`CambiosAuditoria.Json("Aprobado", …)`) se mantiene; `null` se escribe como `"Pendiente"`.

### Qué cuenta

Regla única en un solo lugar, para que no se repita la condición:

```csharp
// Application/Actas/EstadoRevisionLinea.cs (nuevo)
public static class EstadoRevisionLinea
{
    public static readonly Expression<Func<ActaDetalle, bool>> Cuenta = detalle => detalle.Aprobado == true;
    public static string Texto(bool? aprobado) => aprobado switch { true => "Aprobada", false => "Rechazada", _ => "Pendiente" };
}
```

- Tablero, alertas, seguimiento de presupuesto e informes: cambiar `detalle.Aprobado` por `detalle.Aprobado == true`.
- `TotalActa` en `RevisarActa.cs`: total aprobado. Agregar al `ActaDto` `TotalPendiente` (suma de subtotales con `Aprobado == null`) para que la pantalla lo muestre aparte.
- Tablero: nuevo KPI "Por revisar" = Σ subtotal pendiente del rango, con conteo de líneas.

### Contratos

- C1 (OpenAPI): `Aprobado` pasa a `bool?` en `LineaActaSolicitud`, DTO de línea y DTO móvil. Regenerar `frontend/src/api/esquema.ts` con `npm run api:tipos`. `LineaActaSolicitud.Aprobado` deja de tener valor por defecto `true`; el servidor **ignora** el valor que manden arquitecto y contratista al agregar o editar (solo el revisor lo cambia).
- C3 (paquete): `acta_detalles.aprobado INTEGER NULL`. Sube el esquema a **v3** siguiendo `docs/CONTRATOS.md` y la skill `cambio-contrato-movil` (copia en `movil/assets/esquema_movil_v3.sql`, fixtures, `VersionApp` mínima).
- C2 (sincronización): `RevisarLinea` no cambia. El resultado de `AgregarLinea` devuelve `aprobado: null`.

### Frontend

En `TomaActas` y la vista del revisor: badge por línea **Pendiente / Aprobada / Rechazada**; filtro "Solo pendientes" para el revisor; total del acta mostrado como "Aprobado $X · Pendiente $Y".

### Móvil

Mismo badge en el detalle del acta; el revisor ve primero las pendientes.

## Migración

`dotnet-ef migrations add ActaDetalleRevisionPendiente`: `Aprobado` a `bit NULL` sin valor por defecto, columnas `RevisadaPorId` (FK a `Usuarios`, `NoAction`) y `RevisadaEn`. Ver "Decisiones abiertas" para los datos existentes.

## Pruebas

- `ActaServicioTests.LineaNueva_QuedaPendiente`: crear acta con una línea → `Aprobado == null`.
- `OperacionesLineaActaTests.Contratista_NoPuedeAprobarAlAgregar`: manda `Aprobado = true` → queda `null`.
- `OperacionesLineaActaTests.Revisar_GuardaRevisorYFecha`.
- `DashboardServicioTests.LineaPendiente_NoSumaEnCosto` y `..._SumaEnPorRevisar`.
- `SeguimientoPresupuestoTests.LineaPendiente_NoCuentaComoEjecutado`.
- `PaqueteMovilTests` / `SincronizacionMovilTests`: esquema v3 con `aprobado` nulo; cliente v2 recibe pantalla de actualización.
- Frontend: prueba del badge y del total separado.

## Decisiones abiertas

1. **Líneas existentes.** Elegida: **Opción A**. Las de actas cerradas quedan como están (true/false). Las de actas abiertas con `Aprobado = 1` pasan a `NULL` para que el revisor las confirme. Las abiertas ya rechazadas (`Aprobado = 0`) no se tocan.

## Criterios de aceptación

- [x] Una línea recién agregada por web o móvil queda pendiente y no suma en tablero ni seguimiento. Verificado en backend (`LineaNueva_QuedaPendiente`, `LineaPendiente_NoSumaEnCosto`, `LineaPendiente_NoCuentaComoEjecutado`) y en el frontend (`estadoRevision.test.ts`). El alta móvil escribe `aprobado` NULL; no se ejecutó `flutter test` en este equipo.
- [x] El revisor aprueba o rechaza; queda quién y cuándo. Verificado con `Revisar_GuardaRevisorYFecha`.
- [x] El tablero muestra el KPI "Por revisar". Verificado con `LineaPendiente_SumaEnPorRevisar` (K11).
- [x] Esquema móvil v3 con fixtures en `contratos/movil/v3/`, pruebas `ContratoMovilTests` (JSON con `aprobado` explícitamente null), `SincronizacionMovilTests.Agregar_linea_devuelve_aprobado_nulo`, `contrato_movil_test.dart`, widget de línea pendiente y `flutter test` local (129). El CI móvil exige `dart format --set-exit-if-changed` antes de `flutter test`. Falta publicar API, migración y app 1.2.0 en el sitio (`docs/mejoras/PUBLICACION_MEJORA_01.md`).
- [x] `verificar` en verde para backend y frontend. Móvil no se corrió en este equipo.
