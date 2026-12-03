---
name: verificar
description: Compila y prueba lo que se cambió (backend, frontend, móvil) con un solo comando y corrige hasta dejarlo en verde. Usar antes de decir que una tarea está terminada, o cuando piden verificar, compilar o correr pruebas.
---

# Verificar

## 1. Elegir el alcance
Mira qué carpetas cambiaron (`git status --short`):

| Cambió | Alcance |
| --- | --- |
| `backend/` | `-Backend` |
| `frontend/` | `-Frontend` |
| `movil/` | `-Movil` |
| Controladores o DTO públicos | `-Backend -Frontend` (regenera tipos) |
| `backend/.../Movil/` o `contratos/movil/` | `-Backend -Movil` |

Si solo tocaste un módulo, agrega `-Filtro <Modulo>` para correr primero sus pruebas (ej. `-Filtro Compras`). Antes de terminar, corre el área completa sin filtro.

## 2. Ejecutar
```powershell
powershell -ExecutionPolicy Bypass -File .cursor/skills/verificar/scripts/verificar.ps1 -Backend -Frontend -Filtro Compras
```
El script corre en orden y se detiene en el primer paso que falla, mostrando solo las líneas de error. Al final imprime un resumen con cada paso, su resultado y su duración.

## 3. Si falla
1. Lee el error del resumen; si no alcanza, vuelve a correr ese paso solo (el resumen muestra el comando).
2. Corrige la causa. No:
   - saltes ni borres pruebas (`Skip`, `skip:`, `.only`);
   - bajes umbrales de cobertura;
   - silencies advertencias con `#pragma`, `// ignore` o `eslint-disable` sin justificarlo en el mismo cambio;
   - edites `esquema.ts` a mano.
3. Repite hasta verde. Si tras 3 intentos el mismo paso sigue fallando, detente y reporta: comando, error y qué intentaste.

## 4. Reportar
Pega el resumen final del script tal cual. Nunca digas "las pruebas pasan" sin ese resumen.
