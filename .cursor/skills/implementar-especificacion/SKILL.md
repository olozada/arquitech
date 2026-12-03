---
name: implementar-especificacion
description: Implementa una especificación de docs/ (MODULO_*.md, CORRECCIONES_*.md) fase por fase, con pruebas y reporte de criterios de aceptación. Usar cuando el usuario pide implementar, aplicar o desarrollar un documento de docs/.
---

# Implementar una especificación de `docs/`

## 1. Preparar
1. Lee completo el documento indicado. Si referencia otros (`MODULO_COMPRAS.md`, `CORRECCIONES_*.md`, `CONTRATOS.md`), léelos también.
2. Verifica el punto de partida: para cada archivo o método que el documento cita, confirma que existe y que el código actual coincide con lo que el documento dice que hay "hoy". Las líneas citadas son aproximadas; busca por nombre de método.
3. Si el documento contradice el código (método inexistente, regla distinta, archivo movido), **detente** y reporta la diferencia con una propuesta. No inventes.
4. Arma un plan con las fases del documento (sección "Orden de trabajo" / "Orden de implementación"; si no tiene, una fase por sección numerada).

## 2. Por cada fase
1. Implementa solo lo de esa fase.
2. Escribe las pruebas que pide el documento para esa fase, con los nombres que propone si los da.
3. Corre las verificaciones del área tocada:
   - Backend: `dotnet build backend --configuration Release` y `dotnet test backend --configuration Release`.
   - Si cambió un DTO o controlador: `npm run api:tipos` en `frontend/` y revisa el diff de `esquema.ts`.
   - Frontend: `npm run lint && npm run build && npm test`.
   - Móvil: `dart format . && flutter analyze && flutter test`.
   - Si cambió el modelo EF: skill `nueva-migracion`.
4. No pases a la siguiente fase con pruebas en rojo.

## 3. Cerrar
Responde con este formato:

```
## Resultado
| Fase | Estado | Archivos | Pruebas nuevas |
## Criterios de aceptación
- [x] … (cómo se verificó)
- [ ] … (por qué no)
## Comandos ejecutados
<comando> → <n pasaron / n fallaron>
## Diferencias con la especificación
- … (decisiones tomadas y por qué)
```

Si no pudiste ejecutar algún comando, dilo en "Comandos ejecutados". Nunca afirmes que algo pasa sin haberlo corrido.
