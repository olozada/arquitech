# Mejora 11 – Alertas de compras en el tablero

> Documento para **Cursor**. Extiende el tablero (`ReglasAlertasCompras.cs`, `Infrastructure/Dashboard/AlertasComprasDashboard.cs`, `OpcionesDashboard.cs`) con el mismo patrón de A1–A8 y A10.
> Objetivo: que lo que se atasca en compras aparezca solo, sin revisar OC por OC.

## Decisiones de implementación

1. **Códigos A11–A15** (no C1–C5) para no chocar con los contratos C1–C8 de `docs/CONTRATOS.md`.
2. **Plazos en `OpcionesDashboard`** (sección `Dashboard` de `appsettings`), con `[Range(1,365)]` y `ValidateOnStart`; no en `ParametroCompras`.
3. **«Hoy»** se calcula en `OpcionesDashboard.ZonaHoraria`, igual que las demás alertas.
4. **Montos en mensajes** con formato `N0` y cultura `es-CO`, como A10.
5. **A13 – fecha de rechazo:** no hay columna propia; el rechazo persiste `Factura.AprobadaEn` como instante del rechazo (mismo criterio que la decisión de compras).

## Alertas nuevas

| Código | Regla | Severidad | Impacto ($) |
| --- | --- | --- | --- |
| A11 | OC `Emitida` sin ninguna recepción y `FechaEntrega` (o `EmitidaEn` + `DiasEntregaSinFecha`) vencida hace más de `DiasOcSinRecepcion` | Media; Alta si > 2× | Subtotal de la OC |
| A12 | Recibido conforme sin facturar con más de `DiasRecibidoSinFacturar` desde `Recepcion.FechaSoporte` | Media | Cantidad pendiente × precio pactado |
| A13 | Factura `ConDiferencias` sin decidir hace más de `DiasFacturaSinDecidir` desde `FechaRegistro`, o `Rechazada` con `SoporteRechazo = Pendiente` desde `AprobadaEn` | Alta | Diferencia (`DiferenciaAprobacionFactura`) o total si está rechazada |
| A14 | OC `RecibidaParcial` sin recepción nueva hace más de `DiasParcialDetenida` (última `FechaSoporte`) | Media | Saldo por recibir × precio pactado |
| A15 | Línea de recepción con `CantidadRechazada > 0` sin recepción posterior (incluida de ajuste) en la misma línea de OC, tras más de `DiasReposicion` días | Baja | Cantidad rechazada × precio pactado |

A13 sobre rechazadas excluye `SoporteRechazo` distinto de `Pendiente` (p. ej. `NotaCreditoTotal`, `Reemplazada`).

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

## Implementación

- Reglas puras en `ReglasAlertasCompras.cs`, con entradas en memoria, para probar sin base.
- Consultas en `AlertasComprasDashboard.cs` filtradas por obra del filtro y por `ObrasPermitidas` (en producción el tablero es solo administrador y ve todas las obras; `ObrasPermitidasPrueba` en pruebas).
- Comparten `MaxAlertas`; orden por severidad y luego por impacto (`ReglasAlertas.Ordenar`).
- `AlertaDto` incluye `OrdenCompraId` y/o `FacturaId` opcionales para enlaces.
- Una consulta principal por tipo de alerta (sin N+1 por entidad).
- **Permisos:** solo administrador (`Politicas.Tablero`); prueba en `PoliticasAutorizacionTests`.
- Frontend `src/dashboard`: grupo «Compras» (A11–A15), con conteo en el encabezado y enlace a la OC o a la factura (`#soporte-rechazo` si A13 es un rechazo sin soporte).

## Diferencias

- **A12:** una alerta por OC; el impacto es la suma de las líneas pendientes y el detalle indica cuántas líneas van sin facturar. La fecha del mensaje es la más antigua entre esas líneas, en `dd/MM/yyyy`.
- **A14:** la fecha de la última recepción en el mensaje usa `dd/MM/yyyy`.
- **A15:** solo cuenta como reposición una recepción posterior en la **misma** línea de OC; modificar la OC sin nueva recepción en esa línea no cierra la alerta.

## Pruebas

| Área | Prueba |
| --- | --- |
| Reglas A11–A15 | `ReglasAlertasComprasTests` (dispara, no dispara, borde de días, A11 con/sin `FechaEntrega`, A13 ConDiferencias y Rechazada-Pendiente) |
| Integración tablero | `DashboardServicioTests.Compras_*`, `MaxAlertas_incluye_compras_y_ordena_por_severidad` |
| Opciones | `ReglasAlertasComprasTests.OpcionesDashboard_rechaza_dias_compras_fuera_de_rango` |
| Volumen | `VolumenAlertasTests` (sin regresión) |
| Solo administrador | `PoliticasAutorizacionTests` (`Politicas.Tablero`) |

## Criterios de aceptación

- [x] A11–A15 aparecen en el tablero con impacto y referencia (`OrdenCompraId` / `FacturaId`) — `DashboardServicioTests.Compras_*`.
- [x] Los días son configurables y validados — `OpcionesDashboard` + prueba de validación.
- [x] `verificar` en verde (backend).
- [x] A11–A15 visibles en el panel web con enlace (grupo Compras, etiquetas y enlace a la OC o a la factura; A13 rechazada abre `#soporte-rechazo`). `alertasCompras.test.ts`.