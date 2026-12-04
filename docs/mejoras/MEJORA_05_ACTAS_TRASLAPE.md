# Mejora 05 – Advertencia de periodos traslapados

> Documento para **Cursor**. Alcance: advertencia al guardar líneas; no bloquea. Regla igual a la alerta A3 de `ReglasAlertas.cs`.
> Objetivo: evitar cobros duplicados antes de que lleguen al tablero.

| Severidad | Falla | Archivos |
| --- | --- | --- |
| Baja | El cobro del mismo contratista, obra y concepto en periodos que se cruzan solo se detecta después (A3) | `OperacionesLineaActa.cs`, `CrearActa.cs`, `EditarActa.cs`, `Application/Actas/ContratosActa.cs`, `TomaActas` |

## Hoy

No hay ninguna validación de traslape al crear o editar. `ReglasAlertas` calcula A3 sobre las actas del rango.

## Debe ser

1. Extraer de `ReglasAlertas` la condición de A3 a un método reutilizable:

```csharp
public static bool Traslapa(DateOnly inicioA, DateOnly finA, DateOnly inicioB, DateOnly finB) =>
    inicioA <= finB && inicioB <= finA;
```

2. Servicio `IDetectorTraslape.BuscarAsync(numeroActa, contratistaId, fechaInicial, fechaFinal, IEnumerable<(construccionId, conceptoId)>)` que devuelve las líneas de **otras** actas del mismo contratista, misma obra y mismo concepto, con fechas que se cruzan, **sin contar las rechazadas** (`Aprobado == false`).

3. Las respuestas de crear acta, agregar línea y editar línea agregan:

```csharp
public IReadOnlyList<AdvertenciaActaDto> Advertencias { get; init; } = [];
public sealed record AdvertenciaActaDto(
    string Codigo, string Mensaje, int NumeroActaRelacionada, int LineaRelacionadaId,
    int? LineaId = null, int ConstruccionId = 0, int ConceptoId = 0);
```

Mensaje: `"El contratista ya cobró {concepto} en {obra} en el acta {n} ({desde} a {hasta})."` con `Codigo = "A3"`.

4. Frontend: la advertencia se muestra como aviso amarillo bajo la línea, con enlace al acta relacionada. El revisor ve el mismo aviso en su vista.

5. Móvil: no aplica en esta entrega (el móvil no tiene actas de otros periodos del contratista). La advertencia aparece en la web del revisor.

## Pruebas

- `ReglasAlertasTests`: A3 sigue igual tras la extracción.
- `ActaServicioTests.AgregarLinea_Traslapada_DevuelveAdvertencia` y `..._LineaRechazadaNoCuenta`.
- Frontend: render del aviso.

## Diferencias

- `IDetectorTraslape` no cuenta líneas con `Aprobado == false`. A3 del tablero sigue viendo esas líneas y les deja el subtotal en cero, para no cambiar el resultado de la alerta. La condición de fechas es una sola: `ReglasAlertas.Traslapa`.
- La respuesta de `AgregarLinea` y `EditarLinea` trae `advertencias` opcional. No cambia el esquema SQLite ni `VersionMinimaApp`. `movil/lib` no lee el campo; un cliente actual ignora la propiedad.
- Cada advertencia identifica la línea del acta actual con `LineaId`, `ConstruccionId` y `ConceptoId`. `BuscarAsync` recibe esas líneas y devuelve un aviso por cada par con la línea traslapada. Sigue siendo una consulta. `lineaId` es opcional en la sincronización.
- La pantalla muestra el aviso amarillo bajo la línea (`lineaId`) y, si el aviso no trae línea, arriba de la tabla. El enlace abre el acta relacionada en otra pestaña. Guardar no se bloquea.

## Criterios de aceptación

- [x] Guardar una línea que traslapa devuelve la advertencia y la línea se guarda igual. `ActaServicioTests.AgregarLinea_Traslapada_DevuelveAdvertencia`. Crear el acta también devuelve `Advertencias` (`ObtenerActa_IncluyeAdvertencias`).
- [x] Una línea rechazada no cuenta. `ActaServicioTests.AgregarLinea_Traslapada_LineaRechazadaNoCuenta`.
- [x] Otro concepto no advierte. `ActaServicioTests.AgregarLinea_OtroConcepto_NoAdvierte`.
- [x] La misma acta no advierte. `ActaServicioTests.AgregarLinea_MismaActa_NoAdvierte`.
- [x] `GET` del acta incluye las advertencias con el `LineaId` de cada línea propia. `ActaServicioTests.ObtenerActa_IncluyeAdvertencias`. Dos líneas del mismo concepto en obras distintas solo avisan la que traslapa: `ObtenerActa_SoloAdvierteLaLineaDeLaObraTraslapada`.
- [x] Varias combinaciones salen de una sola consulta. `ActaServicioTests.Buscar_ConVariasCombinaciones_HaceUnaSolaConsulta`.
- [x] La regla de fechas es `ReglasAlertas.Traslapa`, la misma que usa A3. `ReglasAlertasTests.A3_alerta_cuando_los_periodos_se_tocan_un_dia` y `A3_no_alerta_si_los_periodos_no_se_cruzan`.
- [x] El aviso amarillo en la pantalla, con el enlace «Ver acta N». `advertenciasActa.test.ts`. Al abrir el acta, el revisor lo ve antes de aprobar.
- [x] `verificar -Backend` en verde.
