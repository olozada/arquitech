---
name: actualizar-paquetes
description: Corrige vulnerabilidades y actualiza paquetes NuGet, npm y pub sin cruzar las versiones fijadas del proyecto. Usar cuando la CI reporta paquetes vulnerables, o piden actualizar dependencias.
paths: backend/Directory.Packages.props, frontend/package.json, frontend/package-lock.json, movil/pubspec.yaml, movil/pubspec.lock
---

# Actualizar paquetes

## Límites (de `docs/ARQUITECTURA.md`, "Versiones que se dejan quietas")
No subas de generación, aunque el MCP o `npm outdated` lo propongan:
- ASP.NET, EF Core y `Microsoft.Extensions.*`: línea **10.x** (la 11 exige `net11.0`).
- `Swashbuckle.AspNetCore`: línea **10**. `Microsoft.OpenApi`: **2.x**.
- `System.IdentityModel.Tokens.Jwt`: **7.x**.
- `Microsoft.NET.Test.Sdk` 17.x, `coverlet.collector` 6.x, `xunit.runner.visualstudio` 2.x.
- `@types/node`: línea **24**.
Si una vulnerabilidad solo se corrige cruzando uno de estos límites, detente y repórtala con la alternativa (fijar la transitiva, suprimir con justificación y fecha de revisión).

## 1. Diagnóstico
```bash
dotnet list backend package --vulnerable --include-transitive
cd frontend && npm audit --audit-level=high && npm outdated
cd movil && flutter pub outdated
```
Con el MCP de NuGet: pide la corrección de vulnerabilidades del proyecto; revisa su propuesta contra los límites antes de aplicarla.

## 2. Aplicar
- **NuGet**: versiones centralizadas en `backend/Directory.Packages.props`. No pongas `Version=` en los `.csproj`. Para una transitiva vulnerable, agrégala como `PackageVersion` (pinning transitivo de CPM).
- **npm**: `npm install <paquete>@<versión>`; nunca `npm audit fix --force`. Commit de `package-lock.json`.
- **pub**: edita `pubspec.yaml` y `flutter pub get`. Commit de `pubspec.lock`.
- Un ecosistema por commit. Parches y menores juntos; cada mayor dentro de los límites, en su propio commit.

## 3. Verificar
Skill `verificar` con el área tocada. Revisa además:
- `dotnet list backend package --vulnerable --include-transitive` limpio.
- Cambios de comportamiento en notas de versión de los paquetes con mayor nueva (búscalas con Context7 o Microsoft Learn).

## 4. Reportar
Tabla: paquete, versión anterior → nueva, motivo (vulnerabilidad con su id / actualización), riesgo. Lista aparte de lo que no se actualizó por los límites.
