---
name: escribir-especificacion
description: Escribe una especificación para implementar (docs/MODULO_*.md o docs/CORRECCIONES_*.md) en el formato del proyecto, partiendo del código actual. Usar cuando piden definir, especificar o documentar un módulo, flujo o corrección antes de programarlo.
---

# Escribir una especificación

Una especificación es para que otro agente la implemente sin preguntar. Debe partir del código **real**, no de suposiciones.

## 1. Investigar antes de escribir
- Ubica las entidades, servicios, controladores, pantallas y pruebas relacionadas. Anota nombres exactos de clases, métodos, rutas, tablas y archivos.
- Identifica qué ya existe y qué falta. Lo que existe no se vuelve a especificar: se referencia.
- Lee `AGENTS.md`, `docs/ARQUITECTURA.md`, `docs/CONTRATOS.md` y las especificaciones relacionadas.
- Si una decisión de negocio no está clara (quién aprueba, tolerancias, alcance), pregúntala antes de escribir. No la inventes.

## 2. Estructura

**Módulo nuevo** — `docs/MODULO_<NOMBRE>.md`:
1. Encabezado `>` para Cursor: qué extiende, qué leer antes, objetivo en una línea.
2. §0 Resumen funcional (pasos numerados + diagrama ASCII del flujo).
3. §1 Qué existe hoy (tabla pieza / dónde / estado) y reglas de compatibilidad.
4. Dominio (C# de entidades y enums nuevos; cambios a existentes).
5. Una sección por paso del flujo: reglas, endpoints, validaciones.
6. Permisos (tabla acción × perfil).
7. Frontend (rutas, páginas, menú con ids que continúan la numeración).
8. Móvil, si aplica.
9. Migraciones (cuántas, nombres, migración de datos).
10. Pruebas (backend, frontend, móvil, E2E) con nombres de prueba propuestos.
11. Orden de entrega (tabla fase / entrega / depende de).
12. Criterios de aceptación (`- [ ]`, verificables).

**Correcciones** — `docs/CORRECCIONES_<MODULO>[_N].md`:
1. Encabezado con alcance ("solo estas N correcciones").
2. Tabla resumen: #, severidad, falla, archivos.
3. Por cada una: **Hoy** (archivo, método, línea aproximada, código actual), **Debe ser** (código), **Pruebas**.
4. Criterios de aceptación.

## 3. Reglas de redacción
- Español, frases cortas, código ejecutable en vez de descripciones largas.
- Cada regla de negocio con su validación y su mensaje de error exacto.
- Cada endpoint con método, ruta y política.
- Nombres coherentes con el código (`Resultado*`, `ObrasPermitidas`, `Politicas.X`).
- Valores supuestos o decisiones pendientes: márcalos en una sección "Decisiones abiertas"; no los mezcles con lo decidido.

## 4. Revisar antes de entregar
- ¿Cada archivo y método citado existe con ese nombre?
- ¿Algún paso exige algo que contradice `AGENTS.md` (migraciones, permisos, precios)?
- ¿Los criterios de aceptación se pueden verificar con una prueba o una acción concreta?
