---
name: planear-tarea
description: Produce un plan de implementación revisable, sin escribir código, para una tarea de más de un archivo. Usar cuando piden planear, analizar el impacto o "no escribas código todavía", o antes de una tarea que toca backend, frontend y móvil a la vez.
---

# Planear una tarea

No escribas ni modifiques código en esta skill. El entregable es el plan.

## 1. Entender
- Reformula la tarea en una línea y lista lo que **no** incluye.
- Ubica el código afectado: archivos, clases, métodos, endpoints, tablas, pantallas, pruebas existentes.
- Identifica qué skills aplican (`nueva-migracion`, `nuevo-endpoint`, `cambio-contrato-movil`…).

## 2. Riesgos a revisar siempre
- Datos existentes en la base del sitio (migraciones, valores por defecto, duplicados).
- Permisos y obras; precios para el Almacenista.
- Contratos: API, sincronización móvil, paquete, vistas (`docs/CONTRATOS.md`).
- Compatibilidad con apps móviles ya instaladas.
- Versiones fijadas de paquetes.

## 3. Plan
```
## Objetivo
## Fuera de alcance
## Archivos a cambiar
| Archivo | Cambio |
## Pasos (cada uno verificable)
1. … → se verifica con …
## Pruebas nuevas
## Riesgos y mitigación
## Preguntas abiertas
```
Pasos pequeños: cada uno deja el sistema compilando. Primero dominio y migración, luego servicios y API, luego frontend y móvil, al final documentación.

## 4. Esperar
Termina con las preguntas abiertas y espera aprobación. Si el usuario aprueba, implementa con la skill `implementar-especificacion` usando el plan como especificación.
