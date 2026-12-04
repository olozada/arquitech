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
public sealed record AdvertenciaActaDto(string Codigo, string Mensaje, int NumeroActaRelacionada, int LineaRelacionadaId);
```

Mensaje: `"El contratista ya cobró {concepto} en {obra} en el acta {n} ({desde} a {hasta})."` con `Codigo = "A3"`.

4. Frontend: la advertencia se muestra como aviso amarillo bajo la línea, con enlace al acta relacionada. El revisor ve el mismo aviso en su vista.

5. Móvil: no aplica en esta entrega (el móvil no tiene actas de otros periodos del contratista). La advertencia aparece en la web del revisor.

## Pruebas

- `ReglasAlertasTests`: A3 sigue igual tras la extracción.
- `ActaServicioTests.AgregarLinea_Traslapada_DevuelveAdvertencia` y `..._LineaRechazadaNoCuenta`.
- Frontend: render del aviso.

## Criterios de aceptación

- [ ] Guardar una línea que traslapa devuelve la advertencia y se guarda igual.
- [ ] La regla es la misma de A3 (una sola implementación).
- [ ] `verificar` en verde.
