# Mejora 16 – Excluir `datos/` de la publicación

> Documento para **Cursor**. Alcance: proyecto de la API, skill `publicar-iis` y `docs/OPERACION.md`. Riesgo 9 de `docs/MPSI_FASE0.md`.
> Objetivo: que publicar no borre ni pise los archivos que la aplicación guarda (originales de importación MPSI y adjuntos de recepciones).

| Severidad | Falla | Archivos |
| --- | --- | --- |
| Media | `datos/mpsi/import` y `datos/recepciones` viven junto al contenido de la API; un copiado que limpie la carpeta los pierde, y un `dotnet publish` podría incluir los de desarrollo | `backend/src/Arquitectos.Api/Arquitectos.Api.csproj`, `appsettings*.json`, servicios que escriben archivos, `.cursor/skills/publicar-iis/SKILL.md`, `docs/OPERACION.md` |

## Debe ser

1. **Ruta configurable fuera del sitio.** Una sola opción:

```csharp
public sealed class OpcionesAlmacenamiento
{
    public const string Seccion = "Almacenamiento";
    [Required] public string RutaBase { get; set; } = "datos";   // relativa al ContentRoot solo en Development
}
```

En Production, si `RutaBase` es relativa o está dentro de `ContentRootPath`, la API **no arranca** (validación al inicio, mensaje claro), igual que hoy con la cadena de conexión. Valor sugerido en el servidor: `D:\ArquitectosDatos` vía variable de entorno `Almacenamiento__RutaBase` en el grupo de aplicaciones de IIS.

2. Todos los servicios que hoy arman rutas bajo `datos/` (buscar `"datos"` en `Infrastructure`: `RecepcionServicio`, `ImportacionMpsiServicio`, `LectorImportacionMpsi`, otros) usan `RutaBase`. Nunca concatenar rutas que vengan del usuario: `Path.GetFullPath` y comprobar que el resultado empieza por `RutaBase`.

3. **Excluir del publish:**

```xml
<ItemGroup>
  <Content Remove="datos\**" />
  <None Remove="datos\**" />
</ItemGroup>
```

4. `publicar-iis` y `docs/OPERACION.md`: paso de verificación "la carpeta de datos existe, el usuario del grupo de aplicaciones tiene escritura y está en el respaldo de archivos". Migrar los archivos existentes del sitio a la ruta nueva **antes** de publicar la versión que la usa.

5. `/api/health/ready` comprueba que `RutaBase` existe y es escribible.

## Pruebas

- `ConfiguracionTests`: Production con ruta relativa → falla el arranque; absoluta fuera del ContentRoot → ok.
- `RecepcionesMovilTests` / `MpsiFase2Tests`: los archivos se escriben bajo `RutaBase` (carpeta temporal en la prueba).
- Prueba de ruta con `..` → rechazada.
- `dotnet publish` en CI: el artefacto no contiene `datos/`.

## Criterios de aceptación

- [ ] El paquete publicado no trae `datos/`.
- [ ] En producción los archivos viven fuera del sitio y están en el respaldo.
- [ ] `verificar` en verde.
