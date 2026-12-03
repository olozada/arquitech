---
name: revisar-cambios
description: Revisa lo que se desarrolló (cambios en git o archivos recientes) contra la especificación de docs/, busca fallas reales y genera un CORRECCIONES_*.md para corregirlas. Usar cuando piden revisar, auditar o verificar si los cambios quedaron bien.
---

# Revisar cambios contra la especificación

## 1. Delimitar qué cambió
```bash
git status --short
git diff --stat <rama-base>...HEAD        # o: git diff --stat HEAD~N
git log --oneline -15
```
Si no hay commits, usa `git diff --stat` y archivos sin versionar. Agrupa por área: backend, frontend, móvil, scripts, pruebas, docs.

## 2. Identificar la especificación
Busca en `docs/` el documento que corresponde a esos cambios (por nombres de clases, rutas o mensajes). Si no hay, revisa contra `AGENTS.md`, las reglas de `.cursor/rules/` y `docs/CONTRATOS.md`.

## 3. Revisar punto por punto
Para cada ítem de la especificación (sección, corrección o criterio de aceptación):
- **Hecho / Parcial / Falta**, con archivo y método donde está.
- ¿Tiene la prueba que pide? Nómbrala.

Luego busca fallas que la especificación no previó. Revisa siempre:
- **Permisos:** endpoint sin política; acceso a otra obra (`ObrasPermitidas`); id tomado de la URL sin validar dueño.
- **Precios al Almacenista:** DTO, PDF, paquete móvil, logs.
- **Datos del cliente que no deberían serlo:** campos de la solicitud que permiten saltar validaciones (por ejemplo `Origen`, `Estado`, totales calculados).
- **Valores mal mapeados:** DTO que reutiliza un campo con otro significado (suma de líneas vs total del documento).
- **Offline:** reintentos que dependen de datos que el reemplazo del paquete borra; operaciones en vuelo que se pueden descartar; límites de tamaño del servidor no respetados en el cliente.
- **Idempotencia y concurrencia:** reenvíos, `RowVersion`, orden de validaciones.
- **Migraciones:** editadas en vez de nuevas; `NOT NULL` sin default; datos existentes.
- **Contratos:** cambios de DTO, esquema o vista sin actualizar el otro lado (`docs/CONTRATOS.md`).

Cada falla debe ser concreta: escenario → resultado incorrecto. Si no puedes construir el escenario, no la reportes como falla.

## 4. Verificar
Corre las pruebas del área. Si no puedes, dilo; el resto de la revisión sigue siendo lectura de código.

## 5. Entregar
Respuesta corta:
```
## Hecho
| Ítem | Estado | Prueba |
## Fallas encontradas
1. **Título.** Escenario → resultado. Archivo:línea aprox. Corrección propuesta en una línea.
## Falta
| Parte | Qué falta |
```
Si hay fallas y el usuario lo pide, escribe `docs/CORRECCIONES_<MODULO>[_N].md` con: tabla resumen (#, severidad, falla, archivos), por cada falla "Hoy" / "Debe ser" con código, y "Pruebas"; al final "Criterios de aceptación". Alcance: solo las fallas, sin funcionalidad nueva.
