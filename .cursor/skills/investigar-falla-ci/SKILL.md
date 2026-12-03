---
name: investigar-falla-ci
description: Diagnostica y corrige una falla de GitHub Actions (ci, movil, e2e, e2e-humo) leyendo los logs, reproduciéndola localmente y arreglando la causa. Usar cuando un workflow o un PR quedó en rojo.
---

# Investigar una falla de CI

## 1. Leer la falla
Con el MCP de GitHub, o con `gh`:
```bash
gh run list --limit 10
gh run view <id> --log-failed
```
Identifica workflow, job, paso y primera línea de error real (no la última: suele ser el resumen).

## 2. Clasificar
| Paso que falla | Causa típica | Reproducir |
|---|---|---|
| `dotnet test` / cobertura | prueba rota o cobertura bajo umbral | skill `verificar -Backend` |
| `has-pending-model-changes` | modelo cambiado sin migración | skill `nueva-migracion` |
| `dotnet list package --vulnerable` / `npm audit` | vulnerabilidad nueva publicada | skill `actualizar-paquetes` |
| `git diff --exit-code -- src/api/esquema.ts` | cambió la API y no se regeneraron tipos | `npm run api:tipos` y commit |
| `npm run lint` / `build` / `test` | error de frontend | `verificar -Frontend` |
| `flutter analyze` / `test` / formato | error de móvil | `verificar -Movil` |
| e2e / e2e-humo | datos de semilla, tiempos, selector | skill `probar-en-navegador` con el mismo flujo |

Si la falla no se reproduce localmente, compara versiones de SDK (`backend/global.json`, Node y Flutter del workflow) y variables de entorno del workflow.

## 3. Corregir
- Corrige la causa. No relajes el workflow (umbrales, `continue-on-error`, quitar pasos) para que pase.
- Una prueba inestable (pasa y falla sin cambios): no la saltes. Encuentra la dependencia de tiempo, orden o datos compartidos y elimínala.
- Si la causa es externa (vulnerabilidad recién publicada sin parche, servicio caído), repórtala con la opción de mitigación y no cambies código.

## 4. Confirmar
Corre localmente el mismo comando del paso fallido. Reporta: causa, archivo corregido, comando que ahora pasa. Si hiciste push, verifica el nuevo run con `gh run watch` o el MCP.
