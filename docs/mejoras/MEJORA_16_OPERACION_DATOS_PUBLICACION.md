# Mejora 16 – Excluir `datos/` de la publicación

> Documento para **Cursor**. Alcance: proyecto de la API, skill `publicar-iis` y `docs/OPERACION.md`. Riesgo 9 de `docs/MPSI_FASE0.md`.
> Objetivo: que publicar no borre ni pise los archivos que la aplicación guarda (originales de importación MPSI y adjuntos de recepciones).

| Severidad | Falla | Archivos |
| --- | --- | --- |
| Media | `datos/mpsi/import` y `datos/recepciones` vivían junto al contenido de la API; un copiado que limpie la carpeta los pierde, y un `dotnet publish` podría incluir los de desarrollo | `backend/src/Arquitectos.Api/Arquitectos.Api.csproj`, `appsettings.json`, servicios que escriben archivos, `.cursor/skills/publicar-iis/SKILL.md`, `docs/OPERACION.md` |

## Debe ser

1. **Ruta configurable fuera del sitio.** `OpcionesAlmacenamiento` (`Almacenamiento:RutaBase`, default `datos` relativo al ContentRoot en Development). En Production, ruta relativa o dentro de `ContentRootPath` → la API **no arranca** (`Almacenamiento__RutaBase`, p. ej. `D:\ArquitectosDatos`).
2. **`IRutasAlmacenamiento`** centraliza subcarpetas (`recepciones`, `mpsi/import`, `paquetes-movil`), con `Relativa` / `Absoluta` / `TryResolverLectura` (compatible con rutas absolutas legadas). **`Recepciones.Adjunto`** guarda rutas **relativas** a `RutaBase` (p. ej. `recepciones\x.jpg`). MPSI no persiste ruta en BD (`ImportBatch` solo hash y nombre original); paquetes móviles solo bandera `TieneAdjunto`.
3. **Publish** excluye `datos\**` del proyecto API.
4. **`/api/health/ready`** comprueba almacenamiento escribible.
5. **`mover_datos_publicacion.ps1`** en la raíz y orden de publicación en `docs/OPERACION.md` / skill `publicar-iis`.
6. Migración **`AdjuntosRutaRelativa`**: SQL que acorta `Recepciones.Adjunto` desde `\datos\` o `/datos/`.

## Diferencias (inventario `datos` en `backend/src` antes del cambio)

| Ubicación | Uso |
| --- | --- |
| `Arquitectos.Api/appsettings.json` | `Mpsi:CarpetaImportaciones` → `datos/mpsi/import` (reemplazado por `Almacenamiento:RutaBase` + `IRutasAlmacenamiento.MpsiImportaciones()`) |
| `ComprasControllers.cs` | `ContentRootPath/datos/recepciones` → `RecepcionServicio` vía `IRutasAlmacenamiento` |
| `RecepcionesMovilController.cs` | Igual recepciones adjunto móvil |
| `DependencyInjection.cs` | MPSI resolvía carpeta relativa con `ContentRootPath/../..` |
| `ImportacionMpsiServicio.cs` | `.xlsx` bajo carpeta de importación |
| `RecepcionServicio.cs` | Adjuntos de recepción → `Recepciones.Adjunto` relativo a `RutaBase` |
| `SincronizadorMovil.cs` | Registra recepciones (sin adjunto en línea; adjunto aparte) |
| `ArchivosPaqueteMovil.cs` / `GeneradorPaqueteMovil.cs` | Antes `%TEMP%/arquitectos-movil` → ahora `{RutaBase}/paquetes-movil` |
| Excel presupuesto / listas proveedor / Pricing | Streams en memoria; **no** persistían bajo `datos/` |
| `AlertasComprasDashboard`, `GeneradorPaqueteMovil` (variables `datos`) | Solo nombres de variable C#; no rutas de disco |

## Pruebas

| Prueba | Qué cubre |
| --- | --- |
| `ConfiguracionAlmacenamientoTests` | Production: relativa / dentro del ContentRoot → no arranca; absoluta fuera → arranca |
| `RutasAlmacenamientoTests` | `..` o ruta fuera de base → rechazada |
| `RecepcionesMovilTests.El_adjunto_solo_lo_guarda_el_dueno_y_la_segunda_vez_no_cambia` | Adjunto bajo `RutaBase` |
| `ImportacionMpsiServicioTests.El_archivo_original_queda_bajo_RutaBase` | MPSI escribe bajo `RutaBase` |
| `AlmacenamientoHealthCheckTests` | Ready falla si la base no es escribible |
| `PublicacionApiNoIncluyeDatosTests` | `dotnet publish` sin carpeta `datos/` |
| `RecepcionAdjuntoAlmacenamientoTests` | Rutas viejas/absolutas, relativas, rechazo fuera de base, guardado relativo |
| `RutasAlmacenamientoTests.ResolverLectura_RutaAbsolutaLegada_con_mpsi_import` | Patrón legado MPSI en disco |

## Criterios de aceptación

- [x] El paquete publicado no trae `datos/`. — `PublicacionApiNoIncluyeDatosTests`
- [x] En producción los archivos viven fuera del sitio y están en el respaldo (documentado en `OPERACION.md` y `publicar-iis`). — `ConfiguracionAlmacenamientoTests` + docs
- [x] Tras mover datos y publicar, recepciones antiguas siguen mostrando fotos. — `RecepcionAdjuntoAlmacenamientoTests.AdjuntoAsync_RutaAbsolutaVieja_SeResuelveBajoRutaBase` + migración `AdjuntosRutaRelativa`
- [x] Nuevos adjuntos se guardan relativos. — `RecepcionAdjuntoAlmacenamientoTests.Nuevo_adjunto_se_guarda_relativo`
- [x] `verificar -Backend` en verde.