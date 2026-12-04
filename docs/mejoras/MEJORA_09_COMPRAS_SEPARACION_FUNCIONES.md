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
2. **Umbral de diferencia:** se calcula `Diferencia` de las líneas: `|DiferenciaPrecio × Cantidad|` más `|DiferenciaCantidad × PrecioPactado|`. Una línea `NoPedido` suma su valor completo (cantidad × precio facturado, o el subtotal). `FacturadoSinRecibir` multiplica la cantidad no recibida por el mayor entre el precio pactado y el facturado. Si el subtotal no cuadra con la suma de líneas, o el total no cuadra con subtotal más IVA, fuera de la tolerancia de redondeo, se suma el descuadre. Si la diferencia alcanza `UmbralAprobacionDiferencia` (en pesos), solo aprueba un usuario con el permiso nuevo **Aprobador de compras**. Mensaje: `"La diferencia de ${dif:N0} supera ${umbral:N0}. Debe aprobarla un aprobador de compras."`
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

## Decisiones (resueltas el 2026-12-04 por Oscar Lozada)

1. `UmbralAprobacionDiferencia` inicial: **$500.000**. Desde ese monto de diferencia aprueba solo un usuario con el permiso Aprobador de compras (y que no haya registrado la factura ni emitido sus OC).
2. Si hay **un solo administrador activo**, puede aprobar lo que registró: se permite y la factura queda con `AprobacionSinSegregacion = true`, visible en el detalle y en un informe. La regla del umbral también se omite en ese caso, con la misma marca.

## Criterios de aceptación

- [x] Nadie aprueba diferencias de una factura que registró o de una OC que emitió (salvo la excepción trazada). `Aprobar_MismoUsuarioQueRegistro_Rechaza`, `Aprobar_QuienEmitioLaOC_Rechaza`, `Aprobar_UnSoloAdministrador_MarcaSinSegregacion`.
- [x] Diferencias sobre el umbral exigen el permiso de aprobador. `Aprobar_SobreUmbral_SinPermiso_Rechaza`, `Aprobar_SobreUmbral_ConPermiso_Ok`, `Aprobar_BajoUmbral_OtroAdmin_Ok`, `Aprobar_FacturaConLineaNoPedidaSobreUmbral_SinPermiso_Rechaza`. La diferencia incluye el valor de las líneas no pedidas, lo facturado sin recibir y el descuadre de subtotal o total. `La_diferencia_suma_precio_cantidad_y_mixta`, `La_linea_no_pedida_suma_su_valor_completo`, `Facturado_sin_recibir_suma_lo_no_recibido`, `Descuadre_de_totales_suma`.
- [x] Aprobación y rechazo quedan en auditoría. `Aprobar_y_Rechazar_RegistranAuditoriaConDiferencia`.
- [x] `verificar -Backend` en verde (build, pruebas, migraciones).
- [x] La web muestra la diferencia y quién registró, deshabilita Aprobar con el motivo, la etiqueta «Aprobada sin segregación», el filtro del listado, el interruptor de usuarios y el umbral en parámetros. Si el servidor rechaza, muestra su mensaje. `aprobacionFactura.test.ts`.
