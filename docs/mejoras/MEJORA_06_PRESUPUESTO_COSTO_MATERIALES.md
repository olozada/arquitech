# Mejora 06 – Costo de obra por actas, con compras informativas

> Documento para **Cursor**. Requiere MEJORA_01 (solo líneas aprobadas cuentan) y MEJORA_08 (seguimiento con cadena de versiones y retirados).
> Leer `Infrastructure/Presupuestos/SeguimientoPresupuesto.cs`, `Infrastructure/Dashboard/AlertasDashboard.cs`, `Application/Dashboard/ReglasAlertas.cs`, `docs/MODULO_COMPRAS.md §8`.
> Objetivo: dejar escrita y aplicada una sola regla de costo de obra, y mostrar al lado lo que se recibió por compras para detectar material cobrado dos veces.

## Decisiones (resueltas el 2026-12-04 por Oscar Lozada)

1. **Regla de costo: opción B con compras informativas.** El **ejecutado** de la obra sale **solo de las actas** (líneas con `Aprobado == true`), como hoy. Las compras **no suman** al ejecutado ni a la proyección.
2. **El contratista a veces suministra el material** y lo cobra en el acta. Por eso una línea de acta con `InsumoId` de tipo Material es válida y no es error por sí sola.
3. **Las compras se muestran valorizadas a la recepción:** `RecepcionDetalle.CantidadConforme × OrdenCompraDetalle.PrecioPactado` (incluye las recepciones de ajuste, que pueden ser negativas). No se usa la factura.

## Hoy

| Fuente | Dónde | ¿Entra al seguimiento? |
| --- | --- | --- |
| Líneas de acta aprobadas | `ActaDetalles` | Sí: ejecutado, avance, proyección |
| Recepciones de OC | `Recepciones` / `RecepcionDetalles` → `OrdenCompraDetalles` (`PresupuestoItemId` opcional, `InsumoId`, `ConstruccionId`) | No |

Con esta mejora el ejecutado **no cambia**; se agrega información al lado.

## Debe ser

### 1. Seguimiento del presupuesto

`SeguimientoFilaDto` agrega `MaterialRecibido` (decimal, default 0), y `SeguimientoDto` agrega:

```csharp
decimal MaterialRecibido,                              // total informativo de la obra
IReadOnlyList<SeguimientoFilaDto> RecibidoSinItem      // recepciones de OC de la obra sin PresupuestoItemId (o con ítem fuera de la versión y sin destino en la cadena)
```

- `MaterialRecibido` por ítem = Σ `CantidadConforme × PrecioPactado` de las recepciones cuyo `OrdenCompraDetalle.PresupuestoItemId` sea el ítem, **siguiendo la cadena de versiones** con `ReasignacionLineasPresupuesto.MapaHaciaAsync` (igual que las líneas de acta en MEJORA_08).
- Solo recepciones de OC no anuladas (`EstadoOrdenCompra` distinto de `Anulada`) de la obra del presupuesto.
- **No** se suma a `ValorEjecutado`, `AvanceFinanciero`, `Saldo`, `ProyeccionCierre`, `Ejecutado` ni `Proyeccion`. Por capítulo se suma igual que las demás columnas.
- Sin N+1: una consulta para las recepciones de la obra.

### 2. Alerta A10 – posible doble cobro de material

Nueva regla en `ReglasAlertas` (pura, en memoria), consultas en `AlertasDashboard`:

- Se dispara por **obra + insumo** cuando, dentro del rango del tablero, hay:
  - líneas de acta **aprobadas** con ese `InsumoId` (insumo de tipo `Material`), **y**
  - recepciones conformes de OC de la misma obra con ese `InsumoId`.
- Severidad Media. Impacto = el menor de: Σ subtotal de las líneas de acta y Σ recibido valorizado.
- Mensaje: "El material {insumo} en {obra} se cobró en actas (${acta}) y también se recibió por compras (${compras}). Revise si se pagó dos veces."
- Es un **aviso**, no un error: el contratista a veces suministra material (decisión 2). El revisor o el administrador decide.
- Comparte `MaxAlertas` y el orden por severidad e impacto con las demás.
- Las alertas de compras llevan precios: solo para el administrador (el tablero ya es `SoloAdministrador`; dejar prueba).

Numeración: A9 queda libre (no se usa en esta opción). A11–A15 son de MEJORA_11.

### 3. Paquete móvil

El arquitecto recibe el seguimiento en `seguimiento_json`. Agregar `materialRecibido` por ítem y el total como campos **opcionales** del JSON; no cambia el esquema SQLite ni `VersionMinimaApp`. Actualizar `docs/CONTRATOS.md` y los fixtures de `contratos/movil/v4` con `/cambio-contrato-movil`.

### 4. Documentación

`docs/ARQUITECTURA.md`, sección nueva **"Costo de obra"**: el ejecutado sale solo de actas aprobadas; las compras se muestran a la recepción, valorizadas al precio pactado, como dato informativo; A10 avisa posible doble cobro.

## Archivos

| Archivo | Cambio |
| --- | --- |
| `Application/Presupuestos/ContratosPresupuesto.cs` | `MaterialRecibido` en fila y total; `RecibidoSinItem` |
| `Infrastructure/Presupuestos/SeguimientoPresupuesto.cs` | Consulta de recepciones y reparto por ítem con la cadena de versiones |
| `Application/Dashboard/ReglasAlertas.cs`, `Infrastructure/Dashboard/AlertasDashboard.cs` | A10 |
| `Infrastructure/Movil/GeneradorPaqueteMovil.cs` | Campos opcionales en `seguimiento_json` |
| `frontend/src/paginas/SeguimientoPresupuesto.tsx`, `src/presupuesto`, `src/dashboard` | Columna, bloque y alerta |
| `movil/lib/funciones/presupuestos` | Columna informativa en el seguimiento del arquitecto |

Sin migración.

## Pruebas

- `SeguimientoPresupuestoTests.MaterialRecibido_NoSumaAlEjecutado` (el ejecutado y la proyección quedan iguales con y sin recepciones).
- `SeguimientoPresupuestoTests.MaterialRecibido_PorItem_SigueLaCadenaDeVersiones`.
- `SeguimientoPresupuestoTests.RecepcionDeAjusteNegativa_Resta` y `..._OcAnulada_NoCuenta`.
- `SeguimientoPresupuestoTests.RecibidoSinItem_SeListaAparte`.
- `ReglasAlertasTests.A10_ActaYCompraDelMismoInsumoYObra_Alerta`, `A10_SoloActa_NoAlerta`, `A10_SoloCompra_NoAlerta`, `A10_LineaRechazada_NoCuenta`.
- `DashboardServicioTests.A10_RespetaFiltroDeObraYFechas`.
- `PaqueteMovilTests`: `seguimiento_json` trae `materialRecibido`.
- Web (vitest) y móvil (flutter test): la columna se muestra y no cambia el total ejecutado.

## Criterios de aceptación

- [x] La regla "costo de obra = actas aprobadas; compras informativas a la recepción" está escrita en `docs/ARQUITECTURA.md`.
- [x] El ejecutado, el avance y la proyección no cambian por las compras. `SeguimientoPresupuestoTests.MaterialRecibido_NoSumaAlEjecutado`.
- [x] El seguimiento muestra el material recibido por ítem y lo recibido sin ítem. `MaterialRecibido_PorItem_SigueLaCadenaDeVersiones`, `RecepcionDeAjusteNegativa_Resta`, `RecepcionDeAjusteNegativa_OcAnulada_NoCuenta`, `RecibidoSinItem_SeListaAparte`.
- [x] A10 avisa el posible doble cobro sin bloquear nada. `ReglasAlertasTests` (`A10_ActaYCompraDelMismoInsumoYObra_Alerta`, `A10_SoloActa_NoAlerta`, `A10_SoloCompra_NoAlerta`, `A10_LineaRechazada_NoCuenta`) y `DashboardServicioTests.A10_RespetaFiltroDeObraYFechas`. El tablero sigue siendo solo del administrador (`PoliticasAutorizacionTests`).
- [x] La web muestra la columna «Material recibido (informativo)», el total aparte del ejecutado y el bloque de lo recibido sin ítem. A10 sale en el panel del tablero con impacto y enlace a la obra. `materialRecibido.test.ts`.
- [x] El móvil muestra «Material recibido (informativo)» por ítem y el total, sin cambiar el ejecutado ni el gráfico. `presupuesto_modelos_test`, `detalle_presupuesto_seguimiento_test` y `contrato_movil_test.seguimiento_v4_lee_materialRecibido_sin_sumarlo_al_ejecutado`. El paquete ya trae el campo (`PaqueteMovilTests`, fixture `contratos/movil/v4/seguimiento-presupuesto.json`).
- [x] `verificar` en verde (backend y web, 2026-12-14). Comando: `powershell -ExecutionPolicy Bypass -File .cursor/skills/verificar/scripts/verificar.ps1 -Backend -Frontend`. Backend: 518 pruebas pasadas (0 fallidas). Vitest: 94 pruebas en 18 archivos. Móvil no se corrió: Dart/Flutter no está instalado en este equipo.
