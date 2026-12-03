---
name: actualizar-documentacion
description: Mantiene docs/ alineado con el código después de un cambio (perfiles, flujos, endpoints, versiones, operación) y archiva documentos vencidos. Usar al cerrar un módulo o corrección, o cuando un documento contradice el código.
paths: docs/**, README.md, AGENTS.md
---

# Actualizar documentación

La documentación vieja confunde a los agentes más que la falta de documentación. Al terminar un cambio:

## 1. Qué revisar
| Si cambió… | Actualiza |
|---|---|
| Perfiles, políticas o permisos | `docs/ARQUITECTURA.md` (perfiles y seguridad), `contratos/permisos.json` |
| Capas, servicios transversales, versiones fijadas | `docs/ARQUITECTURA.md` |
| Móvil: perfiles, esquema, versión mínima, flujo offline | `docs/MOVIL.md` |
| Contratos (API, sincronización, vistas, Excel) | `docs/CONTRATOS.md` y `contratos/README.md` |
| Comandos, variables de entorno, semilla, publicación | `README.md`, `docs/OPERACION.md`, `.env.example` |
| Reglas para agentes, skills nuevas | `AGENTS.md` (tabla de skills) |
| Un módulo quedó completo | marca sus criterios de aceptación en `docs/MODULO_*.md` |

## 2. Cómo
- Cambia solo lo que el código cambió; cita nombres reales (clases, rutas, claves de configuración).
- Busca afirmaciones que el cambio volvió falsas: `rg -n "<término>" docs README.md AGENTS.md` (ej. "cuatro perfiles", "solo operativos", una ruta vieja).
- Nunca pongas secretos, cadenas de conexión ni datos de clientes en `docs/`.

## 3. Archivar
Un documento de trabajo ya ejecutado (auditorías, correcciones aplicadas, especificaciones reemplazadas) se mueve a `docs/historico/` con `git mv`, y se agrega una línea al inicio:
`> Histórico (aaaa-mm-dd): ejecutado / reemplazado por <documento>.`
Archivos de trabajo sueltos en la raíz del repositorio (`AUDITORIA_*.md`, `CORRECCIONES_*.md`, `MODULO_*.md` viejos) también van a `docs/historico/`. Excel, imágenes y datos de clientes en la raíz: no los muevas ni borres; repórtalos para que el usuario decida.

## 4. Reportar
Lista de documentos actualizados (qué afirmación cambió) y de archivados.
