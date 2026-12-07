# Arquitectura

Aplicación de actas de obra, presupuestos y tablero. El estado de los documentos anteriores está en `docs/historico/`.

## Capas

| Proyecto | Responsabilidad |
| --- | --- |
| `Arquitectos.Domain` | Entidades y enumeraciones. No referencia a EF ni a ASP.NET. |
| `Arquitectos.Application` | Contratos, filtros y perfiles. |
| `Arquitectos.Infrastructure` | EF Core, SQL Server, servicios, semilla y reglas del tablero. |
| `Arquitectos.Api` | Controladores, autenticación, cabeceras y salud. |
| `frontend` | React, Vite y React Query. En desarrollo llama a `http://localhost:5190` por el proxy. En el sitio publicado la base es `/Web/` y la API es `/api`. |
| `movil` | Flutter offline-first para arquitecto, contratista y revisor. Ver `docs/MOVIL.md`. |

## Módulos

- **Catálogos.** Arquitectos, revisores, contratistas, proveedores, construcciones, conceptos, unidades e insumos.
- **Actas.** Cabecera, líneas, etapas, revisión, cierre y PDF. Cada línea puede ligar un insumo. La cabecera lleva `RowVersion` para rechazar un guardado con una versión vieja.
- **Presupuesto.** Capítulos, ítems, APU, plantilla, importación de Excel, aprobación y seguimiento contra las actas.
- **Tablero.** KPIs (incluido `K12`, actas revisadas sin cerrar), rankings y alertas A1–A8, A10 y A11–A15 (compras) sobre las actas del rango pedido y el estado operativo de OC y facturas. A8 lista las líneas aprobadas sin ítem de una obra con presupuesto aprobado: si `NoPresupuestado` es true muestra el motivo; si no, dice «sin ítem (anterior a la regla)». Las alertas de compras llevan montos: solo se calculan para el administrador (`Politicas.Tablero`).
- **Usuarios.** Login, sesión en cookie, cambio obligatorio de contraseña y auditoría de cambios.

## Modelo vigente

El insumo reemplaza al material. `TipoInsumo.Material` es 1. El precio de lista vive en `ProveedorMaterial` con clave `(ProveedorId, InsumoId)`. La ruta `/api/proveedores/{id}/materiales` sigue existiendo; `/api/materiales` no.

Un concepto describe la actividad (excavación, pañete, suministro). No se mezcla con el insumo.

`ActaDetalle.InsumoId` puede ser nulo: es una línea de mano de obra u otra actividad sin material. `Subtotal` es `Cantidad * Precio`. `Aprobado` nace en null (pendiente de revisión); `true` es aprobada y `false` es rechazada. Solo `Aprobado == true` suma en tablero, seguimiento e informes. `ActaDto.Total` es esa suma; `ActaDto.TotalPendiente` suma los subtotales con `Aprobado` null. El revisor deja `RevisadaPorId` y `RevisadaEn`. Si después se cambia obra, concepto, unidad, insumo, ítem de presupuesto, cantidad o precio, `EditarAsync` la devuelve a pendiente y borra revisor y fecha. Cambiar solo la descripción, solo `JustificacionPrecio` o solo `NoPresupuestado` y su motivo no reabre la revisión. Si la obra tiene un presupuesto `Aprobado` que no es plantilla y la línea no trae ítem, `ValidadorLineaActa` exige `NoPresupuestado` y un `MotivoNoPresupuestado` de al menos 10 caracteres (`nvarchar(300)`). Con ítem, la marca queda en false y el motivo en null. La misma regla corre al emitir la orden de compra, no al guardar el borrador. Las líneas ya guardadas no se reescriben. `JustificacionPrecio` es `nvarchar(300)` y es obligatoria (al menos 10 caracteres) cuando el precio supera la referencia. `GET /api/actas/referencia-precio` (`TomaActas`) devuelve `ReferenciaPrecioDto`. El contratista recibe `Referencia` y `UmbralPct`; `PrecioPresupuesto`, `PrecioMinimoLista` y `PrecioPromedioReciente` van en null. Arquitecto, revisor y administrador reciben el desglose. `LineaActaDto` expone `JustificacionPrecio` y `SuperaReferencia`. Al digitar la línea, el formulario muestra «Ref. $X» y, si el precio supera el umbral, pide la justificación antes de guardar. Crear el acta, agregar una línea y editarla devuelven `Advertencias` con código `A3` cuando otra acta del mismo contratista, obra y concepto se cruza en fechas (`ReglasAlertas.Traslapa`). La advertencia no impide guardar. Una línea con `Aprobado == false` no cuenta. `ActaDto.Advertencias` trae esos avisos al abrir el acta, cada uno con el `LineaId` de la línea propia. Una línea rechazada conserva la fila y su subtotal de tablero queda en cero. El tablero expone el KPI `K11` «Por revisar».

`EtapaActa`: Borrador 1, EnRevision 2, Revisada 3, Cerrada 4. `Acta.Cerrada` ya no es columna: es `Etapa == Cerrada`, y las consultas de informes, tablero, alertas A4/A5 y el paquete filtran por `Etapa`. La migración `ActaEtapas` copia las actas cerradas a la etapa 4 y deja las abiertas en Borrador. Solo en Borrador se agregan, editan o eliminan líneas (web y sincronización). El revisor solo revisa con el acta en EnRevision. `POST /api/actas/{numero}/enviar-revision` (`TomaActas`), `/devolver` y `/terminar-revision` (`RevisionActas`) cambian la etapa con `RowVersion` y una auditoría `CambiarEtapa`. `PUT /api/actas/{numero}/cierre` sigue siendo del administrador: cierra solo desde Revisada y al reabrir vuelve a Revisada. Devolver exige un comentario de al menos 10 caracteres. El listado expone `Etapa` y `ComentarioDevolucion` y acepta el filtro `etapa`. El KPI `K12` «Actas revisadas sin cerrar» cuenta las actas en Revisada, sin recortarlas al rango de fechas del tablero.

`EstadoPresupuesto`: Borrador 1, Aprobado 2, Cerrado 3. `PresupuestoItem.ItemOrigenId` apunta al ítem de la versión anterior del que se copió. Al aprobar, `AprobarAsync` recorre esa cadena y reasigna en la misma transacción las líneas de acta y de orden de compra que siguen en una versión cerrada, también las que quedaron en una versión anterior a la inmediata; no cambia `Aprobado`, `RevisadaPorId` ni `RevisadaEn`. La migración `ReasignarLineasVersionesCerradas` hace lo mismo con los datos ya aprobados y se puede volver a correr. Esa escritura cambia el `RowVersion` de la línea y no el de la cabecera del acta; una edición móvil con el token anterior responde conflicto. Si una línea aprobada sigue en un ítem que no es de la versión consultada, el seguimiento la suma en el ítem vigente cuando ese ítem es su origen en la cadena, y si no tiene destino la deja en `retirados`. `GET /api/presupuestos/{id}/lineas-sin-reasignar` (solo administrador) lista las de acta y de OC que siguen en una versión cerrada. La auditoría de esa aprobación incluye «Reasignadas N líneas de acta y M de OC de la v{x} a la v{y}». Un ítem que no pasó a la versión nueva sigue con sus líneas y el seguimiento las muestra en `retirados` («Ejecutado de ítems retirados»); su valor entra en `Ejecutado`. Una línea ya ligada a un ítem de presupuesto `Cerrado` se puede editar si no cambia de ítem. El paquete del arquitecto guarda ese seguimiento en `seguimiento_json`; el esquema móvil no cambia.

Las migraciones siguen siendo incrementales. La base del sitio ya tiene datos, así que no se aplasta el historial en una sola migración inicial.

## Perfiles

| Id | Perfil |
| --- | --- |
| 1 | Administrador |
| 2 | Arquitecto |
| 3 | Contratista |
| 4 | Revisor |

El administrador administra usuarios y catálogos. Arquitecto, contratista y revisor son perfiles operativos y cada usuario de ese tipo queda ligado a una persona del catálogo. Los permisos de menú salen de `MenuOpcionTipoUsuario`. `Usuario.PuedeAprobarCompras` lo cambia solo un administrador. El login y la validación de sesión emiten el claim `AprobadorCompras` cuando está en true. La política `AprobacionCompras` exige administrador y ese claim. Aprobar o rechazar una factura con diferencias sigue en `SoloAdministrador`; el servicio aplica la segregación.

## Cálculo del APU

Cada línea usa un modo:

- **Desperdicio:** cantidad × precio × (1 + factor).
- **Rendimiento:** cantidad × precio × factor.
- **Divisor:** (cantidad × precio) / factor. Si el factor es 0, la línea vale 0.
- **Herramienta menor:** factor × la mano de obra ya sumada en el grupo.

Un divisor de grupo o un divisor general en 0 se toma como 1. El precio unitario de un insumo es `precioBase × (1 + iva) / cantidadPorUnidad`. Un sub-APU se calcula recursivo; si hay un ciclo, el cálculo se rechaza.

El presupuesto parte del subtotal directo. Imprevistos, incremento, administración y utilidad son ese subtotal por su fracción (0,10 es 10 %). El IVA se aplica solo sobre la utilidad. El total suma esas partes. Si hay área, el valor por m² es el total dividido por el área.

## Costo de obra

El ejecutado de la obra sale solo de las líneas de acta con `Aprobado == true`. Las compras no suman a `ValorEjecutado`, `AvanceFinanciero`, `Saldo`, `ProyeccionCierre`, `Ejecutado` ni `Proyeccion`. El seguimiento muestra al lado `MaterialRecibido`: la suma de `RecepcionDetalle.CantidadConforme × OrdenCompraDetalle.PrecioPactado` de las órdenes no anuladas de la obra, siguiendo la cadena de versiones con `ReasignacionLineasPresupuesto.MapaHaciaAsync`. Un ajuste de recepción resta. Lo que no tiene ítem, o cuyo ítem no tiene destino en la versión, queda en `RecibidoSinItem`. El total `SeguimientoDto.MaterialRecibido` es informativo. El bloque de ejecutado no presupuestado incluye `MotivoNoPresupuestado`. La alerta A10 (severidad Media, solo administrador porque el tablero es `Politicas.Tablero`) avisa un posible doble cobro cuando, en el rango, hay líneas de acta aprobadas de un insumo `Material` y recepciones conformes del mismo insumo en la misma obra. El impacto es el menor de los dos valores. No bloquea el guardado: el contratista a veces suministra el material y lo cobra en el acta.

## Tablero

El rango por defecto de los últimos 12 meses empieza el día 1 del mismo mes del año anterior. Las alertas comparan el precio de la línea con el promedio de las líneas aprobadas de los 180 días previos (A1, al menos 3 observaciones), con el menor precio de lista del insumo (A2) y con el precio presupuestado del ítem (`ValorMaterialUnitario + ValorManoObraUnitario`, A6). También detectan dos cobros del mismo contratista, obra y concepto que se cruzan en fechas (A3, `ReglasAlertas.Traslapa`), obras activas sin acta en 30 días (A4) y actas registradas más de 15 días después del fin del periodo (A5). Esos números salen de `IReferenciaPrecioServicio`, el mismo que usa `GET /api/actas/referencia-precio`. La referencia elegida es el primer valor positivo de presupuesto, promedio reciente y mínimo de lista. Si la referencia es el presupuesto, el umbral es `UmbralDesvioPresupuestoPct`; si no, `UmbralDesvioPrecioPct`. Los umbrales están en la sección `Dashboard` de la configuración. La lista publicada se ordena por severidad y luego por impacto y se corta en `MaxAlertas` (100). A10 avisa material cobrado en actas y también recibido por compras en el rango. A11–A15 (reglas en `ReglasAlertasCompras`, consultas en `AlertasComprasDashboard`) alertan OC emitidas sin recepción, conforme sin facturar, facturas con diferencias o rechazadas sin soporte, parciales detenidas y rechazos en recepción sin reposición; los plazos `DiasOcSinRecepcion`, `DiasEntregaSinFecha`, `DiasRecibidoSinFacturar`, `DiasFacturaSinDecidir`, `DiasParcialDetenida` y `DiasReposicion` viven en esa misma sección `Dashboard`. `AlertaDto` puede traer `OrdenCompraId` o `FacturaId` para enlazar.

## Versiones que se dejan quietas

Se suben menores y parches. Estas se quedan porque la siguiente publicación cambia de generación:

- Paquetes de ASP.NET, EF Core y `Microsoft.Extensions.*` en 10.0.15. La 11.0.0 pide el marco de .NET 11 y la solución sigue en `net10.0`.
- `Swashbuckle.AspNetCore` queda en la línea 10 (ahora 10.3.1). La 11 acompaña a ASP.NET 11.
- `Microsoft.OpenApi` 2.13.0. La 3.x cambia el contrato y Swashbuckle 10 usa la 2.x.
- `System.IdentityModel.Tokens.Jwt` 7.7.3, la última de la 7. La 8 no coincide con el paquete de JWT de ASP.NET 10.
- `Microsoft.NET.Test.Sdk` 17.14.2, `coverlet.collector` 6.0.4 y `xunit.runner.visualstudio` 2.8.2. Las líneas 18, 8/10 y 3/4 son otra generación del ejecutor de pruebas.
- `@types/node` 24, la misma línea de Node que usa el proyecto. La 26 es otra generación.
