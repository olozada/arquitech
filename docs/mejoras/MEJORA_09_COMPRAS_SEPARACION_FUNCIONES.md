# Mejora 09 – Separación de funciones al aprobar facturas con diferencias

> Documento para **Cursor**. Alcance: aprobación y rechazo de facturas `ConDiferencias`. Leer `docs/MODULO_COMPRAS.md §8` y `docs/CORRECCIONES_COMPRAS.md`.
> Objetivo: que quien crea la OC o digita la factura no sea quien aprueba sus diferencias, y que las diferencias grandes pasen por un segundo nivel.

| Severidad | Falla | Archivos |
| --- | --- | --- |
| Alta | `FacturaServicio.AprobarAsync` (~660) solo exige justificación ≥ 10 caracteres; cualquier administrador aprueba lo que él mismo digitó | `Infrastructure/Facturas/FacturaServicio.cs`, `Api/Controllers/FacturasController.cs`, `Application/Auth/Politicas.cs`, `Perfiles.cs`, `ParametroComprasServicio.cs` |

## Hoy

```csharp
// FacturasController
[Authorize(Policy = Politicas.SoloAdministrador)]
[HttpPost("{id:int}/aprobar")]

// FacturaServicio.AprobarAsync
factura.Estado = EstadoConciliacionFactura.Aprobada;
factura.AprobadaPorId = usuarioId;
```

## Debe ser

### Reglas

1. **No aprueba quien registró:** `usuarioId != factura.UsuarioRegistroId` y `usuarioId` no es `EmitidaPorId` de ninguna OC ligada. Mensaje: `"No puede aprobar una factura que usted registró o cuya orden de compra emitió."`
2. **Umbral de diferencia:** se calcula `Diferencia = Σ |DiferenciaPrecio × Cantidad| + Σ |DiferenciaCantidad × PrecioPactado|` de las líneas. Si supera el parámetro de compras `UmbralAprobacionDiferencia` (en pesos), solo aprueba un usuario con el permiso nuevo **Aprobador de compras**. Mensaje: `"La diferencia de ${dif:N0} supera ${umbral:N0}. Debe aprobarla un aprobador de compras."`
3. **Rechazar** sigue igual (cualquier administrador), pero también registra auditoría.
4. Si en la instalación hay **un solo** administrador activo, la regla 1 se omite y la aprobación queda marcada `AprobacionSinSegregacion = true` (visible en el detalle y en un informe). Así no se bloquea una empresa pequeña, pero queda trazado.

### Permiso

No crear perfil nuevo (los usuarios tienen un solo `TipoUsuarioId`). Agregar a `Usuario` un indicador `PuedeAprobarCompras` (bool), editable en Usuarios solo para administradores, y la política:

```csharp
public const string AprobacionCompras = "AprobacionCompras";
opciones.AddPolicy(AprobacionCompras, p => p.RequireRole(Perfiles.Administrador).RequireClaim(ClaimsArquitectos.AprobadorCompras, "true"));
```

El claim se emite en el login (`AutenticacionServicio`) y en la validación de sesión.

### Auditoría

`AprobarAsync` y `RechazarAsync` registran `AccionAuditoria.Aprobar` / `Rechazar` sobre `"Factura"` con la diferencia calculada, la justificación y si fue sin segregación.

### Frontend

En el detalle de la factura: la diferencia total, quién la registró y, si el usuario no puede aprobar, el botón deshabilitado con el motivo.

## Migración

`AprobacionFacturas`: `Usuarios.PuedeAprobarCompras bit NOT NULL DEFAULT 0`, `Facturas.AprobacionSinSegregacion bit NOT NULL DEFAULT 0`, parámetro de compras `UmbralAprobacionDiferencia` con valor inicial en la semilla (ver decisiones).

## Pruebas (`FacturaServicioTests`, `PoliticasAutorizacionTests`)

- `Aprobar_MismoUsuarioQueRegistro_Rechaza`.
- `Aprobar_QuienEmitioLaOC_Rechaza`.
- `Aprobar_SobreUmbral_SinPermiso_Rechaza` y `..._ConPermiso_Ok`.
- `Aprobar_UnSoloAdministrador_MarcaSinSegregacion`.
- `Aprobar_RegistraAuditoriaConDiferencia`.

## Decisiones abiertas

1. Valor inicial de `UmbralAprobacionDiferencia` (sugerido: $500.000).
2. ¿Se acepta la excepción de "un solo administrador" (regla 4) o se bloquea siempre?

## Criterios de aceptación

- [ ] Nadie aprueba diferencias de una factura que registró o de una OC que emitió (salvo la excepción trazada).
- [ ] Diferencias sobre el umbral exigen el permiso de aprobador.
- [ ] Aprobación y rechazo quedan en auditoría.
- [ ] `verificar` en verde.
