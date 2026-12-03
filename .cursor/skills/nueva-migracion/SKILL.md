---
name: nueva-migracion
description: Crea una migración EF Core segura para la base del sitio (incremental, con datos existentes, script idempotente). Usar al cambiar entidades, configuraciones EF, semilla HasData o índices.
paths: backend/src/Arquitectos.Domain/**, backend/src/Arquitectos.Infrastructure/Persistence/**
---

# Nueva migración EF Core

## 1. Antes de generar
- Revisa el cambio de modelo contra datos existentes:
  - Columna `NOT NULL` nueva en tabla con filas → `defaultValue` o dos pasos.
  - Índice único nuevo → script `backend/scripts/<tabla>_<columna>_duplicado.sql` que liste duplicados en la base del sitio.
  - `HasData` → ids que continúan la numeración existente (búscalos en `SemillaInicial.cs` y en el snapshot).
  - Datos derivados para filas existentes → `migrationBuilder.Sql(...)` idempotente dentro de la misma migración.

## 2. Generar
```bash
dotnet-ef migrations add <NombreEnPascalCase> --project backend/src/Arquitectos.Infrastructure --startup-project backend/src/Arquitectos.Api --configuration Release
```
- Nombre que describa el cambio (`ComprasFacturaOrigen`, no `Cambios2`).
- Revisa el `.cs` generado: que no haya `DropTable`/`DropColumn` inesperados ni renombres convertidos en drop + add (si EF lo hizo, reemplaza por `RenameColumn`).
- **No edites ninguna migración anterior.**

## 3. Verificar
```bash
dotnet-ef migrations has-pending-model-changes -p backend/src/Arquitectos.Infrastructure -s backend/src/Arquitectos.Api --configuration Release
dotnet test backend --configuration Release
```
Opcional, solo contra la base de desarrollo `ARQUITECTOS` en `localhost` (confírmalo en la cadena de conexión de desarrollo antes):
```bash
dotnet-ef database update --project backend/src/Arquitectos.Infrastructure --startup-project backend/src/Arquitectos.Api --configuration Release
```

## 4. Script para producción
```bash
dotnet-ef migrations script <MigracionAnterior> <NombreNuevo> --idempotent -o backend/publish/<yyyyMMdd>_<NombreNuevo>.sql --project backend/src/Arquitectos.Infrastructure --startup-project backend/src/Arquitectos.Api --configuration Release
```
Reporta: nombre de la migración, tablas y columnas afectadas, scripts previos que hay que correr en el servidor (duplicados, carga inicial) y el archivo idempotente generado. No ejecutes nada contra la base del sitio.
