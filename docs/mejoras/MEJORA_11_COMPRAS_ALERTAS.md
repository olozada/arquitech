# Mejora 11 – Alertas de compras en el tablero

> Documento para **Cursor**. Extiende el tablero (`Application/Dashboard/ReglasAlertas.cs`, `Infrastructure/Dashboard/AlertasDashboard.cs`, `OpcionesDashboard.cs`) con el mismo patrón de A1–A8.
> Objetivo: que lo que se atasca en compras aparezca solo, sin revisar OC por OC.

## Alertas nuevas

Se numeran a continuación de A9 y A10 (Mejora 06) para no chocar con los contratos C1–C8 de `docs/CONTRATOS.md`.

| Código | Regla | Severidad | Impacto ($) |
| --- | --- | --- | --- |
| A11 | OC `Emitida` sin ninguna recepción y `FechaEntrega` (o `EmitidaEn` + `DiasEntregaSinFecha`) vencida hace más de `DiasOcSinRecepcion` | Media; Alta si > 2× | Subtotal de la OC |
| A12 | Recibido conforme sin facturar con más de `DiasRecibidoSinFacturar` desde la recepción | Media | Cantidad × precio pactado |
| A13 | Factura `ConDiferencias` sin decidir hace más de `DiasFacturaSinDecidir`, o `Rechazada` con `SoporteRechazo = Pendiente` (Mejora 10) | Alta | Diferencia de la factura |
| A14 | OC `RecibidaParcial` sin recepción nueva hace más de `DiasParcialDetenida` | Media | Saldo por recibir × precio pactado |
| A15 | Línea de recepción con `CantidadRechazada > 0` sin recepción de reposición ni ajuste en `DiasReposicion` | Baja | Cantidad rechazada × precio pactado |

A13 depende de la Mejora 10 solo para la parte de rechazadas; si no está implementada, A13 cubre solo `ConDiferencias`.

## Configuración

```csharp
// OpcionesDashboard (sección "Dashboard")
[Range(1, 365)] public int DiasOcSinRecepcion { get; set; } = 7;
[Range(1, 365)] public int DiasEntregaSinFecha { get; set; } = 15;
[Range(1, 365)] public int DiasRecibidoSinFacturar { get; set; } = 30;
[Range(1, 365)] public int DiasFacturaSinDecidir { get; set; } = 5;
[Range(1, 365)] public int DiasParcialDetenida { get; set; } = 15;
[Range(1, 365)] public int DiasReposicion { get; set; } = 10;
```

Si el proyecto prefiere que el administrador cambie estos días desde la pantalla de parámetros de compras (`ParametroComprasServicio`), moverlos allí y documentarlo; no tenerlos en los dos lugares.

## Implementación

- Reglas puras en `ReglasAlertas` (o `ReglasAlertasCompras.cs` si el archivo pasa de 15 KB), con entradas en memoria, igual que A1–A8, para probarlas sin base.
- Consultas en `AlertasDashboard` filtradas por las obras del filtro y por `ObrasPermitidas`. "Hoy" en `OpcionesDashboard.ZonaHoraria`.
- Comparten `MaxAlertas` con las de actas; orden por severidad y luego por impacto.
- **Permisos:** las alertas de compras llevan precios: solo se calculan para el administrador (el tablero ya es `SoloAdministrador`; dejar prueba que lo asegure).
- Frontend `src/dashboard`: grupo "Compras" en el panel de alertas, con enlace a la OC o factura.

## Pruebas

`ReglasAlertasTests`: un caso que dispara y uno que no por cada código, y el borde exacto de días. `DashboardServicioTests`: las alertas de compras respetan el filtro de obra y fechas. `VolumenAlertasTests`: el corte en `MaxAlertas` sigue funcionando con las nuevas.

## Criterios de aceptación

- [ ] A11–A15 aparecen en el tablero con su impacto y enlace.
- [ ] Los días son configurables y validados.
- [ ] `verificar` en verde.
