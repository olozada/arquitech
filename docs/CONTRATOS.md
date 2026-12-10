# Contratos del sistema – App "Arquitectos"

> Documento para **Cursor** y referencia permanente. Define los contratos entre las piezas del sistema, dónde vive la fuente de verdad de cada uno y qué prueba lo protege.
> **Estado:** C1–C8 por implementar salvo lo marcado como "Ya existe".
> Al terminar cada contrato: `dotnet test`, `npm test`, `flutter test` y el workflow de CI en verde.

## Mapa

| # | Contrato | Productor → Consumidor | Fuente de verdad | Protección |
| --- | --- | --- | --- | --- |
| C1 | API web | Api → frontend | `contratos/api/openapi.json` | Snapshot + detección de cambios incompatibles |
| C2 | Sincronización móvil | Api ↔ Flutter | `contratos/movil/vN/*.json` (v4 es el esquema vigente; v3 queda de la línea pendiente) | Fixtures probados en C# y Dart |
| C3 | Paquete móvil | Api → Flutter | `esquema_movil_v4.sql` (dos copias) | Ya existe: prueba de igualdad. Se agrega prueba de columnas sin precio |
| C4 | Vista de facturas electrónicas | Otro componente → Api | `contratos/sql/vw_FacturasElectronicas.sql` | Prueba de columnas contra el mapeo EF |
| C5 | Excel de lista de precios | Proveedor → Api | `contratos/excel/` | Ejemplo + prueba de cargue |
| C6 | Errores HTTP | Api → frontend y móvil | ProblemDetails | Prueba por cada `Resultado*` |
| C7 | Permisos | Api | `contratos/permisos.json` | Prueba por reflexión de todos los endpoints |
| C8 | Migraciones | Infrastructure → base del sitio | Carpeta `Migrations/` | CI: migraciones existentes inmutables |

Estructura nueva en la raíz del repositorio:

```
contratos/
  README.md                         (este mapa resumido y cómo regenerar)
  api/openapi.json
  movil/v2/
    sincronizar-solicitud-acta.json
    sincronizar-solicitud-recepcion.json
    sincronizar-respuesta-aplicada.json
    sincronizar-respuesta-rechazada.json
    login-respuesta.json
    paquete-meta.json
  sql/vw_FacturasElectronicas.sql
  sql/vw_FacturasElectronicasDetalle.sql
  excel/lista_precios_ejemplo.xlsx
  excel/lista_precios_ejemplo.mapeo.json
  permisos.json
```

---

## C1 – API web (OpenAPI)

**Ya existe:** `npm run api:tipos` genera `frontend/src/api/esquema.ts` y CI falla si hay diferencia. Eso protege al frontend de la deriva, pero no detecta cambios **incompatibles** ni cubre a la app móvil, y el `swagger.json` no queda versionado (`frontend/swagger/` está en `.gitignore`).

**Implementar:**

1. `scripts/api-tipos.mjs` escribe además `contratos/api/openapi.json` (formateado, claves ordenadas) desde el mismo documento que usa para `esquema.ts`.
2. CI (`ci.yml`, job frontend): después de `api:tipos`, `git diff --exit-code -- src/api/esquema.ts ../contratos/api/openapi.json`.
3. CI, en pull requests: comparar `contratos/api/openapi.json` de la rama base contra el de la rama con [`oasdiff`](https://github.com/oasdiff/oasdiff) (acción `oasdiff/oasdiff-action/breaking`). Falla si hay cambios incompatibles. Se puede saltar solo con la etiqueta `cambio-incompatible` en el PR.
4. Reglas:
   - Agregar endpoint, campo de respuesta o campo **opcional** de solicitud: compatible.
   - Quitar o renombrar ruta, campo o valor de enum; volver obligatorio un campo; cambiar un tipo: incompatible.
   - Los endpoints `/api/movil/v1/*` no admiten cambios incompatibles: van a `/api/movil/v2/*` o se protegen con la versión mínima de app (C2).
   - Las rutas web de administración bajo `/api/movil/operaciones-rechazadas` (fuera de `v1`) no forman parte de C2: no cambian el paquete ni la sincronización del cliente Flutter.

---

## C2 – Sincronización móvil

**Hoy:** los modelos están escritos a mano dos veces: `Application/Movil/SincronizacionMovil.cs` y `movil/lib/sincronizacion/modelos.dart`. Nada verifica que coincidan.

**Implementar fixtures de oro** en `contratos/movil/v2/`. Cada archivo es un JSON real, con nombres de campo exactamente como viajan (camelCase), y cubre todos los campos opcionales con valor.

Pruebas en backend (`ContratoMovilTests`):

```csharp
[Theory]
[InlineData("sincronizar-solicitud-acta.json")]
[InlineData("sincronizar-solicitud-recepcion.json")]
public void La_solicitud_del_fixture_se_deserializa_sin_perder_campos(string archivo)
{
    var json = LeerContrato("movil/v2", archivo);
    var solicitud = JsonSerializer.Deserialize<SincronizacionMovilSolicitud>(json, OpcionesJsonApi.Movil)!;
    var ida = JsonNode.Parse(JsonSerializer.Serialize(solicitud, OpcionesJsonApi.Movil))!;
    Assert.True(JsonNode.DeepEquals(JsonNode.Parse(json), ida), "El DTO no conserva todos los campos del contrato.");
    Assert.True(new SincronizacionMovilValidador().Validate(solicitud).IsValid);
}

[Fact]
public void La_respuesta_aplicada_coincide_con_el_fixture() { /* construir el record y comparar con el JSON */ }
```

- `OpcionesJsonApi.Movil`: las mismas `JsonSerializerOptions` que usa la API (extraerlas a una clase compartida si hoy están en `Program.cs`).

Pruebas en Flutter (`test/contrato_movil_test.dart`):

```dart
test('respuesta aplicada del contrato se interpreta completa', () {
  final json = jsonDecode(File('../contratos/movil/v2/sincronizar-respuesta-aplicada.json').readAsStringSync());
  final respuesta = RespuestaSincronizacion.desdeJson(json as Map<String, dynamic>);
  expect(respuesta.resultados.single.recepcionId, isNotNull);
  // … cada campo del fixture
});

test('la operación de recepción se serializa igual que el contrato', () {
  final operacion = OperacionSalida(/* datos del fixture */);
  expect(operacion.aJson(), jsonDecode(File('../contratos/movil/v2/sincronizar-solicitud-recepcion.json').readAsStringSync())['operaciones'][0]);
});
```

- El workflow `movil.yml` debe tener acceso a `contratos/` (hoy hace checkout del repo completo; verificar `working-directory`).

**Reglas de versión:**

| Cambio | Qué hacer |
| --- | --- |
| Campo nuevo opcional en solicitud o respuesta | Agregar al fixture y a ambos modelos. Sin cambio de versión. La respuesta de `AgregarLinea` y `EditarLinea` puede traer `advertencias` (`codigo` `A3`, `mensaje`, `numeroActaRelacionada`, `lineaRelacionadaId`, y opcionales `lineaId`, `construccionId`, `conceptoId`). Los fixtures v4 lo incluyen. El esquema sigue en v4 y `VersionMinimaApp` en 1.3.0. `movil/lib` todavía no lee el campo: ignora propiedades desconocidas. |
| `EditarLinea` de una línea ya revisada | La respuesta trae `aprobado: null` (mismo esquema v3). El cliente actualiza el badge con ese valor. |
| Tipo de operación nuevo | Fixture nuevo. Servidor rechaza con mensaje claro si no lo conoce. |
| Campo obligatorio nuevo, renombre, cambio de tipo, cambio de esquema del paquete | `contratos/movil/vN+1/`, `VersionEsquema` + 1, versión mínima de app (`OpcionesMovil`) a la versión nueva, `pubspec.yaml` `version`. El esquema vigente sigue en v4 (`VersionEsquema` 4, `VersionMinimaApp` 1.3.0) porque v4 no se ha publicado: `actas.etapa` (1 Borrador, 2 EnRevision, 3 Revisada, 4 Cerrada), `cerrada` vale 1 solo cuando `etapa` es 4, `acta_detalles.justificacion_precio` (TEXT, opcional), `acta_detalles.no_presupuestado` (INTEGER NOT NULL, 0 por defecto) y `motivo_no_presupuestado` (TEXT, opcional) la tabla `obras_con_presupuesto` (`construccion_id`) y la tabla `referencias_precio` (`construccion_id`, `concepto_id`, `insumo_id`, `presupuesto_item_id`, `referencia`, `umbral_pct`). El contratista recibe la referencia y el umbral, sin el desglose. El Almacenista no recibe filas de esa tabla. |

---

## C3 – Paquete móvil

**Ya existe:** prueba de que `esquema_movil_v4.sql` embebido y el de `movil/assets/` son iguales; `user_version` y `meta.version_esquema` valen 4. `seguimiento_json` puede traer `materialRecibido` (por ítem y en el total) y `recibidoSinItem`. Son opcionales: un JSON viejo se lee con total 0 y lista vacía. El fixture es `contratos/movil/v4/seguimiento-presupuesto.json`. No cambia el esquema SQLite ni `VersionMinimaApp` (sigue 1.3.0). El seguimiento del arquitecto muestra `materialRecibido` como «Material recibido (informativo)» y no lo suma al ejecutado ni al gráfico. `recibidoSinItem` sigue sin pantalla en el móvil. `actas.etapa` es NOT NULL. `acta_detalles.aprobado` admite NULL. `acta_detalles.justificacion_precio` es opcional. `acta_detalles.no_presupuestado` y `motivo_no_presupuestado` viajan en el paquete; un JSON de sincronización viejo los deja en false y null. `items_presupuesto_acta` trae, en una sola consulta y sin precio, los ítems del presupuesto aprobado (no plantilla) de las obras de `construcciones`. `obras_con_presupuesto` lista esas mismas obras cuando tienen presupuesto aprobado y no plantilla, aunque no tengan ítems (fixture `contratos/movil/v4/obras-con-presupuesto.json`). El esquema sigue en v4 y `VersionMinimaApp` en 1.3.0; `movil/lib` todavía no lee la tabla. `AgregarLinea` puede traer `noPresupuestado` y `motivoNoPresupuestado` (fixture `contratos/movil/v4/sincronizar-solicitud-agregar-linea.json`). `referencias_precio` trae la referencia calculada por `IReferenciaPrecioServicio` para los perfiles operativos; el paquete del Almacenista deja la tabla vacía.

**Agregar** a `PaqueteMovilTests`:

```csharp
[Fact]
public void El_esquema_de_compras_del_paquete_no_tiene_columnas_de_precio()
{
    var sql = EsquemaPaqueteMovil.Leer();
    foreach (var tabla in new[] { "ordenes_compra", "orden_compra_detalles", "recepciones", "recepcion_detalles" })
    {
        var definicion = ExtraerCreateTable(sql, tabla);
        Assert.DoesNotMatch(@"(?i)\b(precio|subtotal|total|valor)\w*\b", definicion);
    }
}
```

---

## C4 – Vista de facturas electrónicas

La tabla la arma otro componente. Arquitectos solo depende de dos vistas.

1. Mover el contrato a `contratos/sql/vw_FacturasElectronicas.sql` y `..._Detalle.sql` con este encabezado:

```sql
-- CONTRATO: vista consumida por Arquitectos (FacturaElectronicaServicio).
-- Compatible: agregar columnas. Incompatible: quitar, renombrar o cambiar tipo.
-- Columnas obligatorias y tipos: ver tabla en docs/CONTRATOS.md §C4.
```

2. `backend/scripts/vistas_facturas_electronicas.sql` (vistas vacías de desarrollo) se genera o se copia desde ahí.
3. Tabla de columnas (la que debe cumplir el otro componente):

| Vista | Columna | Tipo | Nulo |
| --- | --- | --- | --- |
| `vw_FacturasElectronicas` | `Referencia` | `varchar(100)` | No |
| | `Cufe` | `varchar(96)` | No |
| | `NitEmisor` | `varchar(20)` | No |
| | `RazonSocialEmisor` | `varchar(200)` | Sí |
| | `Numero` | `varchar(40)` | No |
| | `Fecha` | `date` | No |
| | `Subtotal`, `Iva`, `Total` | `decimal(18,2)` | No |
| | `OrdenCompraReferida` | `varchar(40)` | Sí |
| `vw_FacturasElectronicasDetalle` | `Referencia` | `varchar(100)` | No |

**Notas crédito electrónicas (fuera de C4 hoy):** la vista no expone tipo de documento ni CUFE de factura referenciada. Arquitectos no propone notas crédito en `GET /api/facturas-electronicas/pendientes`; solo la captura manual vía `POST /api/facturas/{id}/notas-credito`. Cuando el otro componente publique columnas compatibles (tipo + referencia), se podrá extender C4 sin romper consumidores.
| | `Linea` | `int` | No |
| | `CodigoProducto` | `varchar(60)` | No |
| | `Descripcion` | `varchar(500)` | No |
| | `Cantidad`, `PrecioUnitario` | `decimal(18,4)` | No |
| | `Unidad` | `varchar(20)` | Sí |
| | `PorcentajeIva`, `Subtotal` | `decimal(18,2)` | No |

4. Prueba `ContratoVistaFacturasTests`: lee el script del contrato, extrae los alias de columna y compara con las propiedades mapeadas de `FacturaElectronicaVista` y `FacturaElectronicaDetalleVista` en el modelo EF (`context.Model.FindEntityType(...).GetProperties()`). Falla si falta o sobra una.
5. Script de verificación para el servidor, `backend/scripts/verificar_contrato_facturas.sql`: consulta `INFORMATION_SCHEMA.COLUMNS` de las dos vistas y lista diferencias contra la tabla anterior. Se corre después de que el otro componente publique.

---

## C5 – Excel de lista de precios

1. `contratos/excel/lista_precios_ejemplo.xlsx`: 10 filas reales anonimizadas (puede salir de `homecenter_50_productos_20261202.xlsx`), con código del proveedor, descripción, unidad y precio.
2. `lista_precios_ejemplo.mapeo.json`: el `MapeoProductosDto` que le corresponde.
3. Prueba `ContratoListaPreciosTests`: `PrevisualizarCargueAsync` con ese archivo y mapeo → 10 filas, 0 errores, acciones esperadas. Si alguien cambia el lector de Excel y rompe el formato, falla aquí.

---

## C6 – Errores HTTP (ProblemDetails)

Todo error de la API responde `application/problem+json`:

```json
{
  "type": "https://arquitectos/errores/invalido",
  "title": "Datos inválidos",
  "status": 400,
  "detail": "Indique el subtotal, el IVA y el total de la factura.",
  "errors": { "Subtotal": ["Debe ser mayor que cero."] },
  "correlationId": "c4bfe2c0-…"
}
```

| Resultado | Status | `type` |
| --- | --- | --- |
| `Invalido` | 400 | `…/invalido` (con `errors` si viene de FluentValidation) |
| `NoEncontrado` | 404 | `…/no-encontrado` |
| `Prohibido` | 403 | `…/prohibido` |
| `Conflicto` | 409 | `…/conflicto` |
| No autenticado | 401 | `…/no-autenticado` |
| Versión de app vieja (móvil) | 426 | `…/actualizar-app` |
| Excepción no controlada | 500 | `…/error-interno` (sin detalle técnico; `correlationId` sí) |

- Centralizar en un solo `Traducir` (o `IResultadoHttp`) usado por todos los controladores. Revisar los controladores que hoy devuelven `BadRequest("texto")`.
- Prueba `ContratoErroresTests`: por cada fila, un endpoint representativo devuelve ese `status`, `Content-Type: application/problem+json` y `type`.
- Frontend: `api/cliente.ts` lee `detail` y `errors` de ProblemDetails; móvil: `core/api/errores.dart` igual.

---

## C7 – Permisos

1. `contratos/permisos.json`: una entrada por endpoint.

```json
[
  { "metodo": "GET",  "ruta": "api/ordenes-compra/{id}/pdf", "politica": "ConsultaCompras", "obra": true,  "precios": "segunPerfil" },
  { "metodo": "POST", "ruta": "api/ordenes-compra/{id}/emitir", "politica": "SoloAdministrador", "obra": false, "precios": "si" },
  { "metodo": "POST", "ruta": "api/auth/login", "politica": "Anonimo", "obra": false, "precios": "no" }
]
```

2. Prueba `ContratoPermisosTests` (reflexión sobre `IActionDescriptorCollectionProvider` en `WebApplicationFactory`):
   - Todo endpoint real está en `permisos.json` y viceversa.
   - La política efectiva (atributo de acción o de controlador) coincide con la declarada.
   - Ningún endpoint queda sin política salvo los marcados `Anonimo`.
3. Prueba `PreciosOcultosTests`: para cada entrada con `precios: "segunPerfil"`, llamar como Almacenista con datos sembrados y verificar que el cuerpo no contiene el valor del precio sembrado.

---

## C8 – Migraciones inmutables

**Ya existe:** `has-pending-model-changes` en CI.

**Agregar** al job backend de `ci.yml`, solo en pull requests:

```bash
git fetch origin ${{ github.base_ref }} --depth=1
modificadas=$(git diff --name-only --diff-filter=MD origin/${{ github.base_ref }} -- 'backend/src/Arquitectos.Infrastructure/Persistence/Migrations/*.cs' \
  | grep -v 'ArquitectosDbContextModelSnapshot.cs' || true)
if [ -n "$modificadas" ]; then echo "Migraciones existentes modificadas o borradas:"; echo "$modificadas"; exit 1; fi
```

---

## API vigente – aprobación de facturas

`FacturaDto` agrega `diferencia`, `usuarioRegistro`, `aprobacionSinSegregacion`, `puedeAprobar` y `motivoNoPuedeAprobar`. `UsuarioDto` agrega `puedeAprobarCompras`. `GET /api/facturas?sinSegregacion=true` limita el listado a facturas con `AprobacionSinSegregacion`. `POST /api/facturas/{id}/aprobar` y `/rechazar` siguen en `SoloAdministrador`. El umbral es el parámetro `UmbralAprobacionDiferencia` (inicial 500000). No cambia el paquete móvil ni el esquema.

## Orden de implementación

1. C6 (errores) y C7 (permisos): protegen todo lo demás.
2. C2 y C3 (móvil): la duplicación C#/Dart es el riesgo más alto hoy.
3. C1 (OpenAPI + oasdiff) y C8 (migraciones) en CI.
4. C4 (vista) antes de que el otro componente publique sus tablas.
5. C5 (Excel).

## Criterios de aceptación

- [ ] Existe `contratos/` con todos los archivos del mapa y su `README.md`.
- [ ] Cambiar un nombre de campo en `SincronizacionMovil.cs` sin tocar Dart hace fallar `ContratoMovilTests` o `contrato_movil_test.dart`.
- [ ] Un endpoint nuevo sin entrada en `permisos.json` hace fallar `ContratoPermisosTests`.
- [ ] Quitar un campo de una respuesta en un PR hace fallar el paso de `oasdiff`.
- [ ] Editar una migración existente hace fallar CI.
- [ ] Todos los errores de la API son ProblemDetails.
