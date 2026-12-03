# MPSI — Informe de Fase 0 (inspección)

| Campo | Valor |
| --- | --- |
| Especificación | `MODULO_MPSI.md` piloto 1.4.2 (congelada). Se leyeron §1, §2, §4, §5 y §16; §6.6, §10 y §12 solo para encajar jobs, rutas, roles y la evaluación. |
| Fecha | 2026-12-03 |
| Código | No se modificó. |
| Base consultada | Servidor MCP `arquitectos`, base `ARQUITECTOS`. El cliente SQL llega como `<local machine>`. No se consultó `INTEGRACION_VENTAS`. |
| Decisiones | Aprobadas el 2026-12-03. Ver el recuadro siguiente. La Fase 1 ya está aplicada en esta base. |

La cabeza que había al inspeccionar era `20261202193000_CotizacionPricing` (`ProductVersion` 10.0.15). La Fase 1 agregó `20261203161901_MpsiPersistencia`.

## Decisiones aprobadas

1. Políticas separadas `MPSI.Viewer`, `MPSI.Importer`, `MPSI.Approver` y `MPSI.CatalogAdmin`. En el piloto las cuatro exigen solo el rol Administrador.
2. Tablas, clases y columnas en inglés, esquema `mpsi`, como en la especificación.
3. Enums de dominio como `int` con `CHECK`. En JSON salen como texto con `JsonStringEnumConverter<T>` por cada enum de MPSI. No hay un convertidor global: el resto de la API sigue en número.
4. Auditoría en `dbo.Auditoria`, sin columna nueva. `CambiosJson` siempre incluye `operacion` y `correlationId`. La columna `Accion` sigue siendo el enum existente (`nvarchar(20)`). Operaciones mínimas de §5.19 y la acción que les corresponde:

   | `operacion` | `Accion` |
   | --- | --- |
   | `AprobarMapping` | `Aprobar` |
   | `RechazarMapping` | `Rechazar` |
   | `CrearProducto` | `Crear` |
   | `ActivarProducto` | `Modificar` |
   | `DeprecarProducto` | `Modificar` |
   | `CambioIdentidad` | `Modificar` |
   | `ImportacionForzada` | `Importar` |
   | `CambioConfigMatching` | `Modificar` |
   | `ReintentoManual` | `Modificar` |

   Hay una prueba por operación. La de SQL Server lee `JSON_VALUE(CambiosJson, '$.operacion')`, `JSON_VALUE(CambiosJson, '$.correlationId')` y `UsuarioId`, y revierte la fila.
5. La migración de la Fase 1 se aplicó a `ARQUITECTOS` en este servidor, después de confirmar que la conexión es local. Respaldo `COPY_ONLY`: `D:\MSSQL\BACKUP\ARQUITECTOS_pre_mpsi_20261203.bak` (6.410.240 bytes). Script idempotente: `backend/publish/20261203_MpsiPersistencia.sql`. La secuencia `mpsi.ProductCodeSeq` se prueba contra SQL Server porque SQLite no la ejecuta. La prueba pide dos valores y comprueba que son distintos y crecientes; no fija el número. El `RESTART` solo vive en esa prueba, y solo si todavía no hay productos. `NEXT VALUE FOR` no entra en el rollback: si la transacción que iba a crear el producto se revierte, el número ya consumido no se reutiliza y quedan huecos en los códigos oficiales. Esa prueba no corre en GitHub Actions: el agente no tiene SQL Server. En local sí corre.

## Ajustes posteriores a la Fase 0

1. Auditoría: ver el punto 4.
2. `mpsi.CatalogState` es una sola fila (`CHECK ([Id] = 1)`) y tiene `RowVersion`. `MatchRun` guarda `ConfigVersion` y `NormalizationVersion`.
3. Un producto solo puede quedar en una categoría hoja. Un candidato entre hojas distintas (`CATEGORY_MISMATCH`) es regla dura y no se trata como equivalente.
4. Conversiones: el paquete `data/mpsi/import/` no está en el repositorio, así que no hay unidades observadas por categoría. No se agregó ninguna conversión. La única fila sembrada sigue siendo el ejemplo normativo TON→KG (factor 1000); la inversa se calcula y no se guarda. Pares de la semilla, dentro de cada dimensión:

   | Dimensión | Unidades | Par | Estado |
   | --- | --- | --- | --- |
   | Mass | KG, TON | TON ↔ KG | conversión (la inversa no se persiste) |
   | Length | M | — | no hay par |
   | Volume | GL | — | no hay par |
   | Count | UND, BARRA, TUBO | cualquiera | no comparable |
   | Package | BULTO, BOLSA, ROLLO, CAJA | cualquiera | no comparable |

   Tampoco hay conversión de empaque a otra dimensión (por ejemplo BULTO→KG). Esa exige `ProductId` o el atributo de peso y no se infiere.
5. Secuencia: ver el punto 5. Un rollback deja huecos.

---

## 1. Estructura de la solución

Monolito modular. Una sola solución `backend/Arquitectos.sln`. No hay un proyecto por módulo.

```
Arquitectos.Domain            entidades y enums en Entidades/; sin EF ni ASP.NET
    ↑
Arquitectos.Application       contratos, validadores FluentValidation, políticas
    ↑
Arquitectos.Infrastructure    EF Core, servicios, semilla, PDF, Excel
    ↑
Arquitectos.Api               controladores, JWT, ProblemDetails, salud
Arquitectos.Tests             xUnit; referencia las cuatro capas

frontend/                     React 19 + Vite. Base publicada /Web/, API /api
movil/                        Flutter offline-first. Fuera de este piloto
backend/tools/                ImportarPresupuestos, AnalizarExcel, ActualizarClavesUsuarios
docs/                         especificaciones vigentes
Codigo_anterior/              solo lectura
```

Módulos ya vivos en el mismo `ArquitectosDbContext`: catálogos, actas, presupuesto/APU, compras (OC → recepción → factura), pricing, usuarios y sincronización móvil.

MPSI entra en esas cuatro capas, con carpetas `Mpsi`, el esquema SQL `mpsi` y el prefijo de ruta `/api/mpsi`. No se crea otra aplicación ni otro `DbContext`.

## 2. Proyectos, dependencias y versiones clave

SDK `backend/global.json`: .NET `10.0.404` (`rollForward: latestFeature`). Todos los proyectos son `net10.0`.

Versiones centrales en `backend/Directory.Packages.props`. Las que la arquitectura deja quietas:

| Paquete | Versión |
| --- | --- |
| ASP.NET, EF Core (`SqlServer`, `Sqlite`, `Design`), JwtBearer | 10.0.15 |
| Swashbuckle.AspNetCore | 10.3.1 |
| FluentValidation | 12.2.0 |
| Serilog.AspNetCore | 10.0.0 |
| ClosedXML | 0.105.1 |
| NPOI | 2.8.1 |
| QuestPDF | 2026.9.2 |
| xunit | 2.9.3 |

Frontend (`frontend/package.json`): React 19.3.1, Vite 8, TanStack Query 5, react-bootstrap 2 + Bootstrap 5.3, react-hook-form 7, zod 4. Node de CI: 22.

No se sube ninguna de esas versiones. ClosedXML ya está adoptada; no hace falta otro lector de `.xlsx`. NPOI solo convierte `.xls` → `.xlsx` del presupuesto. ExcelDataReader vive en `backend/tools/AnalizarExcel`, no en la API.

## 3. DbContext, migraciones y esquemas

Un solo contexto: `ArquitectosDbContext` en Infrastructure. `AddDbContext` usa `UseSqlServer` con la cadena `ConnectionStrings:Arquitectos`. Las configuraciones salen de `IEntityTypeConfiguration` en el mismo ensamblado (`ApplyConfigurationsFromAssembly`) y la semilla de `SemillaInicial.Aplicar`.

Migraciones incrementales en `Persistence/Migrations/`. En `dbo.__EFMigrationsHistory` hay **31** filas. La cabeza es `20261202193000_CotizacionPricing`. CI ejecuta `dotnet-ef migrations has-pending-model-changes`. No se edita una migración ya commiteada. El script idempotente de producción va a `backend/publish/` y no se ejecuta `database update` salvo contra `ARQUITECTOS` en `localhost` o una base cuyo nombre termine en `_DEV`, `_E2E`, `_TEST` o `_QA`.

### Lo que hay en `ARQUITECTOS`

Un solo esquema de usuario: `dbo`. **46** tablas (`45` de negocio + `__EFMigrationsHistory`). No hay procedimientos, funciones ni triggers.

| Objeto | Qué es |
| --- | --- |
| `dbo.OrdenCompraNumero` | `SEQUENCE` `int`, inicio 1, incremento 1, sin ciclo. La crea el SQL de `20261202151106_Compras`; no está en el modelo EF. `OrdenCompraServicio` la consume con `SELECT NEXT VALUE FOR dbo.OrdenCompraNumero`. |
| `dbo.vw_FacturasElectronicas` | Vista stub: columnas `CAST(NULL AS …) WHERE 1 = 0`. |
| `dbo.vw_FacturasElectronicasDetalle` | Igual. Cantidad y precio unitario declarados `decimal(18,4)`; totales `decimal(18,2)`. |

No existe el esquema `mpsi`. No hay tablas de catálogo maestro, clústeres, corridas de matching ni lotes de importación MPSI.

Tablas de negocio, todas `dbo`, coinciden con el snapshot:

| Grupo | Tablas |
| --- | --- |
| Identidad | `TiposUsuario`, `Usuarios`, `SesionesUsuario`, `UsuarioConstrucciones`, `MenuOpciones`, `MenuOpcionTipoUsuario`, `Auditoria` |
| Catálogos | `Arquitectos`, `Revisores`, `Contratistas`, `Proveedores`, `Construcciones`, `Conceptos`, `UnidadesMedida` |
| Presupuesto | `Insumos`, `InsumoPreciosHistorial`, `Cargos`, `Cuadrillas`, `CuadrillaCargos`, `PrestacionesSociales`, `ParametrosManoObra`, `Apus`, `ApuGrupos`, `ApuLineas`, `Presupuestos`, `PresupuestoCapitulos`, `PresupuestoItems`, `PresupuestoMediciones` |
| Compras y precios | `ProveedorMateriales`, `ProveedorMaterialHistorial`, `ListasPrecioProveedor`, `OrdenesCompra`, `OrdenCompraDetalles`, `Recepciones`, `RecepcionDetalles`, `Facturas`, `FacturaDetalles`, `FacturaOrdenesCompra`, `ParametroCompras`, `CotizacionesPricing`, `CotizacionPricingDetalles` |
| Actas | `Actas`, `ActaDetalles` |
| Móvil | `Dispositivos`, `OperacionesMovil` |

### Convenciones medidas en la base

| Tema | Lo que hay |
| --- | --- |
| Esquema | Solo `dbo`. En EF, `ToTable` no fija esquema. |
| Claves | `int` identity. `Auditoria.Id` es `bigint` identity. |
| Secuencias | Una, fuera del modelo EF, creada con SQL de la migración y leída con `NEXT VALUE FOR`. Es el patrón a copiar para `mpsi.ProductCodeSeq`. |
| Enums de dominio | `int`. El filtro `IX_Presupuestos_Aprobado` compara `Estado = 2`. |
| `Auditoria.Accion` | `nvarchar(20)`. `ConfiguracionAuditoria` usa `HasConversion<string>()`. No es `int`. |
| Dinero y cantidad | Compras, actas y facturas: precio `decimal(18,2)`, cantidad `decimal(18,4)`. Insumos y APU: `decimal(19,6)`. Presupuesto: medidas `decimal(19,4)`. |
| Fechas | `date` (9 columnas) para fechas de negocio; `datetime2` (27) para marcas de tiempo. |
| Concurrencia | `rowversion` en `Actas`, `ActaDetalles`, `Facturas`, `OrdenesCompra`, `Presupuestos` y `ParametroCompras`. `Recepciones` no lo tiene. |
| Integridad | `CHECK` de precio, cantidad y fechas. Índices únicos filtrados: cédulas, NIT, CUFE, código de insumo, código de material por proveedor, un presupuesto aprobado por obra, `IdCliente`. |
| Borrado | FK de `ProveedorMateriales` con `NO ACTION`. |
| SQLite de pruebas | Si el proveedor es SQLite, el contexto quita los tipos `date`, `datetime2` y `rowversion`, y deja `RowVersion` como `BLOB`. No ejecuta `NEXT VALUE FOR` ni `READPAST`. |

### Catálogos que MPSI no reutiliza

`dbo.UnidadesMedida`: `Id`, `Nombre nvarchar(20)` único, `Descripcion`, `Activo`. No tiene dimensión ni código estable. Los nombres ya cargados mezclan `und`, `kg`, `ml`, `BULTO`, `UND.`. No sirven como `UnitOfMeasure` de §5.3.

`dbo.Proveedores`: `Id`, `Nombre`, `Activo`, `Nit` (único si no es nulo), `MapeoProductos nvarchar(2000)`. Hay proveedores de obra. Ninguno es AND, NOR ni OBR.

`dbo.ProveedorMateriales`: PK `(ProveedorId, InsumoId)`, `Precio decimal(18,2)` con `CHECK (Precio > 0)`, `CodigoProveedor` único por proveedor cuando no es nulo. Apunta a `Insumos`. Es el catálogo de compras, no el catálogo maestro del piloto.

`dbo.Insumos`: `Codigo` único si no es nulo, precios `decimal(19,6)`, `UnidadCompra` y `UnidadUso` como texto.

`dbo.MenuOpciones`: ids 1 a 34, con el 12 libre. El 34 es «Pricing» (`/compras/pricing`), igual que el `HasData` de `SemillaInicial`. El siguiente id de semilla es **35**. No se rellena el hueco 12.

`dbo.TiposUsuario`: 1 Administrador, 2 Arquitecto, 3 Contratista, 4 Revisor, 5 Almacenista.

## 4. Autenticación y autorización

JWT Bearer. El token de acceso viaja en cookie httpOnly (`CookiesSesion`); el evento `OnMessageReceived` lo copia al esquema Bearer. Claims: `sub`, `sid`, `nombre`, `tipoUsuario` como rol. Cada request comprueba que la sesión siga vigente. Hay cookie de renovación en `POST /api/auth/renovar`.

`FallbackPolicy` exige usuario autenticado. Anónimo solo en login, salud y versión. Toda acción nueva lleva `[Authorize(Policy = Politicas.X)]`. Las políticas viven en `Arquitectos.Application/Auth/Politicas.cs` y se registran en `Program.cs`. No se usan `[Authorize(Roles = "...")]` sueltos.

Políticas actuales: `SoloAdministrador`, `GestionPresupuesto`, `TomaActas`, `RevisionActas`, `Tablero`, `PerfilOperativo`, `UsuarioMovil`, `RecepcionCompras`, `ConsultaCompras`. El menú visible sale de `MenuOpcionTipoUsuario`, no de la política.

Los cuatro roles lógicos de §10.1 (`MPSI.Viewer`, `Importer`, `Approver`, `CatalogAdmin`) no existen como perfiles. Quedó aprobado: cuatro políticas nuevas en `Politicas.cs` (`MPSI.Viewer`, `MPSI.Importer`, `MPSI.Approver`, `MPSI.CatalogAdmin`), todas solo para el Administrador, más el menú desde el id 35 solo para ese perfil. El Almacenista no entra en ninguna: el comparador devuelve precios.

Escrituras no-GET exigen el encabezado `X-Requested-With: arquitectos`. El cliente axios ya lo envía.

## 5. Errores y formato de respuesta

`AddProblemDetails` + `GlobalExceptionHandler` (`IExceptionHandler`). Una excepción no controlada responde 500 con `title`/`detail` genéricos y `correlationId`. No se devuelve la traza.

Las reglas de negocio no lanzan: los servicios devuelven `Resultado*<T>` y el controlador traduce. El mapa vigente, `docs/CONTRATOS.md` §C6, es:

| Estado | HTTP |
| --- | --- |
| Ok | 200, o 201 si el recurso se crea |
| NoEncontrado | 404 ProblemDetails |
| Prohibido | 403 |
| Conflicto | 409 |
| Validacion / Invalido | 400 |
| No autenticado | 401 |
| Excepción | 500 |

No hay 422. El piloto lo necesita (`CRITICAL_UNKNOWN`, `MODE_A_REQUIRES_CLUSTER`, unidad base inválida). Se agrega un `ResultadoMpsi` propio, con `NoProcesable` → 422, y en el mismo cambio se actualiza §C6 y `ContratoErroresTests`. No se toca `ResultadoOperacion` ni `ResultadoCompra`. El móvil no recibe estas rutas.

JSON de la API: camelCase. Los enums no tienen `JsonStringEnumConverter`: salen como número, igual que el resto de la API. En SQL los enums de dominio se guardan como `int` con `CHECK`. `Auditoria.Accion` es la excepción y sigue como nombre del enum en `nvarchar(20)`.

Cultura de la petición: `es-CO` (`UseRequestLocalization`). Sirve al parseo de precios del importador.

## 6. Logging y correlación

Serilog al arrancar. Enriquecido con `FromLogContext`, `WithCorrelationId` y `UsuarioIdEnricher`. Salidas: consola, archivo compacto rodante `logs/arquitectos-.log` (30 días) y, si hay configuración, Seq y Application Insights.

`Correlacion.Asegurar` corre antes del exception handler: lee o genera `X-Correlation-Id` (máximo 64 caracteres), lo copia a `TraceIdentifier` y a la respuesta. `UseSerilogRequestLogging` registra método, ruta, status y duración.

Plantillas de mensaje, sin interpolar. No se registran precios, archivos completos, payloads, claves ni datos personales. `ImportBatch.CorrelationId` guarda el id de esa petición.

## 7. Auditoría existente

`dbo.Auditoria`, confirmada en vivo:

| Columna | Tipo |
| --- | --- |
| Id | `bigint` identity |
| Fecha | `datetime2` |
| UsuarioId | `int` null |
| Entidad, EntidadId | `nvarchar(64)` |
| Accion | `nvarchar(20)` — nombres de `AccionAuditoria`: Crear, Modificar, Eliminar, Aprobar, Rechazar, Cerrar, Reabrir, Importar |
| CambiosJson | `nvarchar(max)` null |
| Ip | `nvarchar(64)` null |
| Origen | `nvarchar(20)`, default `web` |

No tiene columna de correlación ni `CHECK` sobre `Accion`. Índices: `(Entidad, EntidadId)` y `Fecha`.

`AuditoriaInterceptor` audita solo un conjunto fijo: acta y detalle, presupuesto e ítem, insumo, usuario, material de proveedor, cuadrilla, cargo, parámetro de compras, orden y recepción. `AuditoriaServicio` implementa `IAuditoria`. La pantalla es `frontend/src/paginas/Auditoria.tsx`.

Decisión de Fase 0: reutilizar `dbo.Auditoria` para las acciones mínimas de §5.19 (aprobación y rechazo, alta y cambio de estado de producto, cambio de identidad, importación forzada, cambio de reglas). La llamada es explícita, con un `Accion` que ya cabe en `nvarchar(20)`. `CorrelationId` viaja dentro de `CambiosJson`. Las entidades MPSI no se agregan al interceptor: un lote de 756 filas y sus candidatos no deben escribir una fila por cada `ImportRow` o `MatchCandidate`. No se altera el esquema de `dbo.Auditoria`.

## 8. Trabajos en segundo plano

No hay cola, Hangfire, Quartz ni `BackgroundService` de procesamiento. El único `IHostedService` es `LimpiezaPaquetesMovil`: al arrancar borra archivos temporales de paquetes con más de una hora.

§6.6 pide reutilizar el mecanismo de jobs si existe. No existe. El piloto crea el suyo dentro del módulo:

- Tabla `mpsi.ProcessingJob` con los campos de §6.6, incluido `NextAttemptAt`.
- `IHostedService` nuevo en Infrastructure, registrado junto a `LimpiezaPaquetesMovil`. Al arrancar recupera leases vencidos y luego toma un job elegible con `UPDATE TOP (1) … WITH (UPDLOCK, READPAST, ROWLOCK)`.
- Tipos del piloto: `ImportBatch`, `MatchRun`, `UnitReprocess`, `RulesRecompute`.

Ese `UPDATE` con hints es específico de SQL Server. La máquina de estados se prueba en xUnit. El claim atómico se revisa en el SQL de la migración.

## 9. Librería Excel

Cerrada: **ClosedXML 0.105.1**.

| Uso actual | Dónde | Qué hace |
| --- | --- | --- |
| Importar presupuesto | `Presupuestos/LectorExcel.cs` | Hojas con nombre fijo. Tope 20.000 filas. |
| Validar el ZIP | `Presupuestos/ValidadorLibroExcel.cs` | Firma PK, solo `.xlsx`, 50 hojas, 2.000 entradas, 100 MB descomprimidos, 60 s. |
| Cargue de precios de proveedor | `ProveedorMateriales/CargueProductosProveedor.cs` | Preview, detección de encabezado, mapeo guardado en `Proveedor.MapeoProductos`. Tope 5.000 filas. Alimenta `Insumo` / `ProveedorMaterial`. |
| Pricing | `Pricing/CarguePricingServicio.cs` | Otro cargue ClosedXML hacia cotizaciones. |
| `.xls` viejo | `ConvertidorXlsAXlsx` (NPOI) | Solo presupuesto. MPSI rechaza lo que no sea `.xlsx`. |

El cargue de productos ya resuelve preview y encabezado, pero persiste en el catálogo de obra y puede crear insumos. MPSI no lo extiende: un importador nuevo, en `Infrastructure/Mpsi`, reutiliza la idea de firma ZIP y de ClosedXML. Los topes de §6.1 quedan en un validador propio para no cambiar los del presupuesto.

Los archivos recibidos se guardan en disco, fuera de la base, con el mismo patrón que las recepciones (`ContentRootPath/datos/recepciones` en `ComprasControllers` y `RecepcionesMovilController`): carpeta `datos/mpsi/import/{lote}/`. El Excel de control de GroundTruth no entra a esa carpeta ni a ninguna ruta que lea el módulo.

## 10. Frontend

| Pieza | Convención |
| --- | --- |
| Arranque | `main.tsx`, `App.tsx`. Rutas con `react-router-dom` 7, páginas en `lazy()`. |
| Sesión | `auth/SesionProvider.tsx`, `RutaPrivada`. Cookie; el cliente renueva solo ante 401. |
| HTTP | Solo `src/api/cliente.ts` (axios, `withCredentials`, `X-Requested-With`). Tipos generados en `src/api/esquema.ts` (`npm run api:tipos`). No se edita a mano. |
| Datos | TanStack Query. Claves en arreglo. Tras mutar, se invalidan las claves afectadas. |
| Menú | Lo arma el API (`MenuOpciones`). `MenuLateral` + iconos de `iconosMenu.ts` (lucide). Un icono nuevo tiene que existir en la versión instalada. |
| Diseño | react-bootstrap, Bootstrap 5, textos en español. Confirmaciones con sweetalert2. |
| Tablas | `Table` de react-bootstrap y `componentes/Paginador.tsx`. |
| Formularios | react-hook-form + zod. Números en pantalla con coma decimal; al API salen como número. |
| Errores | El cliente lee `title`, `detail` y `errors` de ProblemDetails. |
| Base | Vite: `/` en desarrollo (proxy a `http://localhost:5190`) y `/Web/` en el build. |

Pantallas del piloto, rutas nuevas, sin reutilizar Cargue de productos ni Pricing:

| Ruta | Uso |
| --- | --- |
| `/mpsi` | Tablero del módulo |
| `/mpsi/importaciones` | Preview, cargue, confirmación de precio, reporte |
| `/mpsi/homologacion` | Bandeja de referencias, sin clasificar, clústeres |
| `/mpsi/catalogo` | Productos, categorías, unidades, conversiones, atributos |
| `/mpsi/precios` | Comparador e historial |

El menú padre «MPSI» y sus hijos se siembran desde el id 35, solo para Administrador. La lógica de score, comparabilidad y parseo es-CO que se duplique en el cliente va en `.ts` con prueba Vitest; el servidor sigue siendo la autoridad.

## 11. Convenciones de pruebas

Backend: xUnit 2.9.3, un proyecto `Arquitectos.Tests`. Base de prueba: **SQLite en memoria** (`UseSqlite`), con el mismo `ArquitectosDbContext`. No hay Testcontainers ni una suite contra SQL Server. Las pruebas de API usan `WebApplicationFactory<Program>`. Nombres en español, como oración. Cada regla nueva lleva caso feliz y caso de rechazo. Cada endpoint nuevo prueba 403 del perfil que no corresponde. No se salta ni se debilita una prueba existente.

SQLite no ejecuta `SEQUENCE`, índices filtrados de SQL Server ni `READPAST`. Esas tres piezas se revisan en el SQL generado. No se agrega Testcontainers: no está en el repositorio y sería un paquete nuevo.

Frontend: Vitest (`src/**/*.test.ts`), entorno node. Playwright solo en `e2e/`, contra una base `_E2E`, y no forma parte de las fases 1–4 salvo que se pida un recorrido.

CI (`.github/workflows/ci.yml`): `dotnet test` en Release con cobertura, `migrations has-pending-model-changes`, `dotnet list package --vulnerable`, y en frontend `npm ci`, lint, test y build.

Móvil: este piloto no lo toca. No corre `flutter test` por MPSI.

## 12. Despliegue

API publicada en IIS como aplicación en `/api`. `Program.cs` reescribe `PathBase` para que los controladores sigan en `/api/...`. El frontend estático va a `/Web/`. Salud anónima: `GET /api/health/ready` (consulta `SELECT 1` a SQL Server).

Secretos de producción por variable de entorno (`Jwt__Key`, `ConnectionStrings__Arquitectos`), nunca en el repositorio. En desarrollo, user-secrets. HSTS y cabeceras de seguridad fuera de Development.

La migración del piloto se aplica solo en la base de desarrollo ya inspeccionada (`ARQUITECTOS` en este servidor) o en una base `_DEV` / `_TEST` / `_QA` / `_E2E`. Hacia el sitio se entrega `dotnet ef migrations script --idempotent`. No se corre `database update` contra la base del sitio. Esta inspección no dice nada del esquema del sitio: el script se revisa antes de salir de desarrollo.

Crear el esquema `mpsi` no reescribe tablas `dbo`. Sigue siendo un cambio de la misma base.

## 13. Riesgos y preguntas abiertas

### Riesgos

1. **Catálogo paralelo.** `Insumo`, `UnidadMedida`, `Proveedor`, `ProveedorMaterial` y el cargue que crea insumos ya existen, con datos de obra. Si MPSI escribiera ahí, el precio simulado podría entrar a compras y presupuestos. El piloto usa el esquema `mpsi` y proveedores AND/NOR/OBR propios, sin FK hacia `dbo`.
2. **Almacenista y precios.** Cualquier política o ítem de menú MPSI asignado al perfil 5 filtra precios a la web y, si alguien reutiliza un DTO, al celular. Las pruebas de 403 cubren ese perfil en cada endpoint del módulo. En `contratos/permisos.json` el módulo queda con `precios: "si"` y sin el perfil 5.
3. **SQLite vs SQL Server.** `SEQUENCE`, índices únicos filtrados y el claim del job no quedan demostrados por la suite actual. Un defecto ahí aparece al migrar, no en `dotnet test`. El patrón que sí existe (`dbo.OrdenCompraNumero`) tampoco lo cubre ninguna prueba.
4. **Volumen de candidatos.** El modo A puntúa el universo de la categoría (hasta 756) y además guarda pares `ClusterCheck`. Es aceptable para el piloto; el ranking se calcula sobre el universo completo antes de paginar o recortar (§5.16).
5. **Concurrencia.** Hace falta `rowversion` en producto, mapping y clúster, y los índices filtrados de §5. El 409 por `RowVersion` ya existe en órdenes y parámetros de compras.
6. **Semilla de menú.** Un id ≤ 34 choca con `HasData` y con las filas vivas. Se continúa en 35. El id 12 está libre en la base y no se usa.
7. **GroundTruth.** Sigue prohibido leer el Excel de control desde el módulo o desde las pruebas de importación. La Fase 5 espera el paquete 1.2 y el script `tools/mpsi-eval/validate_groundtruth`.
8. **Esta base no es el sitio.** El inventario es el de `ARQUITECTOS` en desarrollo. El sitio puede tener objetos fuera de las migraciones. El script idempotente es lo que viaja; no se ejecuta desde aquí.
9. **Archivos en disco.** `datos/mpsi/import` vive junto al contenido de la API, igual que `datos/recepciones`. Un redeploy que borre esa carpeta deja lotes sin archivo original; el hash y las filas siguen en SQL. Conviene excluir `datos/` del paquete de publicación, igual que los logs.
10. **422 y el contrato de errores.** §C6 no tiene ese status. Agregarlo sin actualizar el contrato y `ContratoErroresTests` deja la API fuera de lo que el frontend sabe leer.
11. **Precisión.** El piloto usa `decimal(18,4)` para montos (§5) y `decimal(18,6)` para el factor de conversión (§5.5). En esta base el dinero de compras es `decimal(18,2)` y el de insumos `decimal(19,6)`. No se unifica: son catálogos distintos. `decimal(18,4)` ya aparece en cantidades y en el precio unitario de la vista de detalle.

### Preguntas abiertas

Ninguna de la Fase 0. Las cinco quedaron respondidas en «Decisiones aprobadas». El JSON de MPSI es texto, no número: esa fue la respuesta al punto 3.

## 14. Lo que no se va a tocar

- `movil/`, el paquete SQLCipher, `esquema_movil_v2.sql`, la sincronización y `docs/MOVIL.md`.
- `Codigo_anterior/`.
- Tablas, la secuencia y las vistas `dbo` existentes. `Auditoria` solo recibe inserts. Las dos vistas de facturas electrónicas no se modifican.
- `Insumo`, `Proveedor`, `UnidadMedida`, `ProveedorMaterial`, listas de precio, órdenes, recepciones, facturas, actas, presupuestos y pricing: ni entidades, ni endpoints, ni pantallas.
- `CargueProductosProveedor`, `LectorExcel` y las constantes de `ValidadorLibroExcel`.
- `dbo.OrdenCompraNumero` y `OrdenCompraServicio`.
- Versiones fijadas en `docs/ARQUITECTURA.md` y en `Directory.Packages.props`.
- Contratos móviles y el contrato de las vistas SQL.
- GroundTruth: no se completa, no se infiere y no se lee desde el módulo.
- Producción: sin `database update`, sin `--reset`, sin semilla de demostración.
- Embeddings, LLM, multiempresa, ERP, Redis, RabbitMQ y aprobación automática por score.
- La base `INTEGRACION_VENTAS`.

El contrato que sí cambia es el de la API web: OpenAPI, `frontend/src/api/esquema.ts`, `contratos/permisos.json` y §C6 de `docs/CONTRATOS.md` cuando aparezca el 422. Cada endpoint nuevo lleva su entrada de permisos en el mismo cambio.

## 15. Plan por fases, adaptado

### Objetivo

Piloto MPSI de extremo a extremo dentro del monolito: importar Excel → normalizar → candidatos y clústeres → revisión humana → comparar precios. La sugerencia nunca aprueba una equivalencia.

### Fuera de alcance

Lo listado en §2 de la especificación y en el punto 14 de este informe. La Fase 5 no empieza hasta que el paquete de datos 1.2 pase §3.4.

### Nombres que se usarán si se aprueba este plan

La convención de `dbo` es español y plural (`Proveedores`, `UnidadesMedida`). Esos nombres ya designan otro catálogo. El esquema `mpsi` aísla el piloto. Dentro de él se conservan los nombres lógicos de la especificación, en PascalCase, para que el código se pueda seguir desde §5 sin una segunda traducción. Si la pregunta 2 se responde a favor del español, este cuadro se reescribe antes de la Fase 1; las reglas de dominio no cambian.

| Pieza | Nombre |
| --- | --- |
| Namespace | `Arquitectos.Domain.Mpsi`, `Arquitectos.Application.Mpsi`, `Arquitectos.Infrastructure.Mpsi`, controlador `MpsiController` |
| Carpeta de dominio | `Domain/Mpsi/`. El dominio hoy agrupa cada módulo en un archivo de `Entidades/`; este no cabe en uno. Infrastructure ya separa por carpeta (`Compras`, `Presupuestos`). |
| Esquema y tablas | `mpsi.*`, una tabla por entidad de §5, con el nombre lógico (`Product`, `SupplierProduct`, `MatchCluster`, `ProcessingJob`, …) |
| Claves | `int` identity, propiedad `Id`. Las FK se llaman `ProductId`, `SupplierId`, etc. |
| Código oficial | `SEQUENCE mpsi.ProductCodeSeq`, creada con SQL en la migración (como `dbo.OrdenCompraNumero`, fuera del modelo EF) y leída con `NEXT VALUE FOR`. Formato `MAT-000001`. |
| Montos | `decimal(18,4)`. Factor de conversión `decimal(18,6)`. |
| Enums | `int` + `CHECK`, salvo que se escriba en `Auditoria.Accion`, que sigue siendo el nombre del enum. |
| Rutas | Las de §10.2, bajo `/api/mpsi` |
| Políticas | `MPSI.Viewer`, `MPSI.Importer`, `MPSI.Approver`, `MPSI.CatalogAdmin`. Solo Administrador |
| Menú | Ids 35 en adelante, solo Administrador |
| Configuración | Sección `Mpsi` (tamaños, umbrales, versiones). Sin secretos |
| Diccionario | JSON versionado en el repositorio, embebido o copiado al output, no en la base |
| Versión de reglas | Fila única `mpsi.CatalogState` (`CHECK Id = 1`, `RowVersion`, `ConfigVersion`, `NormalizationVersion`). `MatchRun` copia las dos versiones |
| Archivos | `datos/mpsi/import` bajo el content root de la API |
| Evaluación | Proyecto o script aparte `tools/mpsi-eval`, en la Fase 5, sin referencia desde la API |

### Archivos que aparecerán (no se crean en esta fase)

| Zona | Cambio |
| --- | --- |
| `Domain/Mpsi/` | Entidades y enums |
| `Application/Mpsi/` | Contratos, validadores, `MappingRules`, interfaces |
| `Infrastructure/Mpsi/` + configuraciones EF | Importador, normalizador, motor, comparador, job |
| `Infrastructure/DependencyInjection.cs` | Registro de servicios y del hosted service |
| `Persistence/SemillaInicial.cs` | Menú 35+ y semillas del catálogo MPSI (categorías, unidades, alias, atributos, tres proveedores). Sin precios |
| `Migrations/` | Una migración nueva por fase que cambie el modelo. La `SEQUENCE` va en el `Up` como SQL idempotente. Nunca editar las existentes |
| `Api/Controllers/MpsiController.cs` | Rutas de §10 con política explícita |
| `Api/Program.cs` | Solo si hace falta exponer la sección de opciones. Sin tocar JWT |
| `frontend/src/paginas/mpsi/`, `frontend/src/api/mpsi.ts` | Pantallas y cliente |
| `frontend/src/api/esquema.ts` | Regenerado |
| `contratos/permisos.json`, snapshot OpenAPI, `docs/CONTRATOS.md` §C6 | Cada endpoint nuevo; el 422 cuando exista |
| `Arquitectos.Tests/Mpsi*` | Pruebas de reglas, importador, motor y 403 |
| `docs/ARQUITECTURA.md` | Al cerrar el módulo, una línea que lo nombre. No durante la Fase 0 |

### Fase 1 — Persistencia

Skills: `nueva-migracion`, `verificar`.

1. Entidades, enums `int`, configuraciones EF, `CHECK`, índices filtrados, `rowversion` y el SQL de `mpsi.ProductCodeSeq` → el modelo compila y `migrations has-pending-model-changes` queda limpio después de `migrations add`.
2. Semilla de categorías (Cemento, Acero, PVC, Ferretería y subcategorías de PVC), unidades, alias, dimensiones permitidas, atributos de §5.6 y proveedores AND/NOR/OBR → una prueba de semilla ve esos códigos y ningún precio.
3. Script idempotente con `dotnet ef migrations script` → revisión de que solo aparece `CREATE SCHEMA mpsi`, objetos `mpsi.*` y la secuencia. Ningún `ALTER` sobre `dbo`.
4. Hecho: la migración está aplicada en `ARQUITECTOS`. `mpsi` tiene 26 tablas, la secuencia empieza en 1 y `dbo` sigue con 46 tablas (45 de negocio más el historial de EF). No hay productos ni precios.

### Fase 2 — Importador

Skills: `nuevo-endpoint`, `verificar`.

1. Validador de archivo (firma, ZIP, topes, sin DTD) y parser es-CO con los casos de §6.4 → pruebas unitarias, incluida la ambigüedad `1.234` que deja `ConfirmationStatus = Pending` y no crea precio.
2. Preview de hojas visibles, encabezado y mapeo → prueba con un `.xlsx` de fixture en `Arquitectos.Tests`, nunca el archivo de control.
3. Alta de lote, filas inmutables, `ImportRowResult`, `SupplierProduct` con la regla de fingerprints de §5.9 y snapshot único por `ImportRowId` → pruebas de reimportación.
4. `ProcessingJob` para el lote, recuperación de lease al arrancar e idempotencia por bloque → prueba de la máquina de estados. El `UPDATE` con hints se revisa en el SQL, no en SQLite.
5. Endpoints de §10.2 del importador, políticas `MPSI.Importer` y `MPSI.Viewer`, 403 del Almacenista → prueba de API. Entrada en `permisos.json` y tipos regenerados en el mismo cambio. El 409 por hash es solo el mismo archivo del mismo proveedor. Otro proveedor queda permitido con advertencia `SAME_FILE_OTHER_SUPPLIER`: §14 lo pide así y no es una diferencia con la especificación.

#### Pendientes heredados

Los cinco ya fallaban en `d0b709a`, antes de cualquier commit de MPSI. No son regresiones de las Fases 0–2.

| Prueba | Error en `d0b709a` | Cierre |
| --- | --- | --- |
| `EvaluadorFormulaCantidadTests.Referencia_inexistente` | `System.FormatException : One of the identified items was in an invalid format.` | Corregida: una referencia ausente ya deja el aviso `FormulaReferenciaInvalida` y no se vuelve a evaluar. |
| `EvaluadorFormulaCantidadTests.Referencia_simple` | `Assert.Equal() Failure: Values differ. Expected: 135. Actual: 0` | Corregida: una fórmula que apunta a una cantidad manual ya no se trata como ciclo. |
| `EvaluadorFormulaCantidadTests.Cadena_de_tres_niveles` | `Assert.Equal() Failure: Values differ. Expected: 7. Actual: 0` | Corregida por la misma causa. |
| `ActaServicioTests.El_informe_por_materiales_suma_cantidades_y_promedia_el_precio` | `Assert.Equal() Failure: Values differ. Expected: 2. Actual: 1` | Corregida en el informe. La línea rechazada se ve y no suma: su subtotal queda en 0 y el total sigue siendo el de las aprobadas. |
| `SesionSeguraTests.Renovar_rota_el_token_y_reutilizarlo_revoca_todas_las_sesiones` | `Assert.Equal() Failure: Values differ. Expected: Unauthorized. Actual: NoContent` | Corregida en la prueba: el cliente guardaba la cookie nueva y el reenvío del token viejo no era el que llegaba al servidor. La regla de rotación no cambió. |

### Fase 3 — Homologación

1. Diccionario v1 y normalizador: texto, unidades, atributos, `NON_LATIN_CHAR`, calibre no interpretable → `Unknown`. El carácter `桶` no tumba el proceso.
2. `MappingRules.ValidatePairCompatibility` y `ValidateMappingApproval` con el algoritmo de §5.14 → pruebas de los códigos de rechazo, antes de cualquier pantalla.
3. `MatchRun` determinista: ranking completo, pares canónicos, `ClusterCheck`, clústeres en clique, `Single`, consenso sin inferir → la misma entrada produce el mismo orden. Prueba de que A≈B y B≈C no une a A y C si A y C son `Conflict`.
4. Bandejas, aprobación transaccional de clúster, `create-product` de una sola referencia, rechazos que suprimen y se reconsideran si cambia `ApprovalIdentityFingerprint`, `ProductRelationship` aparte del mapping → pruebas de 422, 409 por `rowversion` y de que un modo A no entra por `approve` individual.
5. Endpoints y pantallas de homologación y catálogo. El producto nacido de un clúster o de `create-product` queda `Active`; el alta manual queda `Draft`. Aquí entra el 422 en §C6.

### Fase 4 — Comparador

1. Conversión explícita (precedencia producto > categoría > global, inversa calculada y no guardada) y estados de §9 → pruebas de las fórmulas de §9.4 con los redondeos del documento.
2. `GET /api/mpsi/prices/compare` y `history`, filtros por fecha, `PRESENTATION_CHANGED` y `MAPPING_UNDER_REVIEW` → el comparador no usa `ProductRelationship` para el mínimo.
3. Pantalla `/mpsi/precios`.

### Fase 5 — Evaluación (bloqueada por el paquete 1.2)

Script separado. No referencia el ensamblado de importación hacia la carpeta de evaluación. Métricas de §12. Primero la línea base del motor determinista.

### Cierre de cada fase

Entregar archivos tocados, SQL de la migración, comandos, resultado real de las pruebas y riesgos que sigan abiertos. Una fase sin pruebas ejecutadas no se declara terminada.

---

Este plan queda a la espera de aprobación. Con el sí, la implementación sigue `implementar-especificacion` fase por fase, empezando por la Fase 1. Las cinco preguntas del punto 13 se responden antes de crear la migración.
