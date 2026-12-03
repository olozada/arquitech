---
name: probar-en-navegador
description: Prueba un flujo real de la app web en el navegador con el MCP de Playwright, contra una base de desarrollo, y reporta lo que funciona y lo que falla con capturas. Usar después de cambiar una pantalla o cuando piden probar un flujo como lo haría un usuario.
---

# Probar en el navegador

## 1. Ambiente (solo local)
- La base debe ser la de desarrollo (`ARQUITECTOS` en `localhost`). Confírmalo leyendo el nombre que imprime la API al arrancar; si no lo puedes confirmar, pregunta. **Nunca** contra la base del sitio ni contra la URL publicada.
- Si la base está vacía o no tiene datos del módulo, siembra (pide confirmación; el hook también la pide):
  ```bash
  dotnet run --project backend/src/Arquitectos.Api --launch-profile http -- --seed-demo
  ```
- Levanta la API (`dotnet run --project backend/src/Arquitectos.Api --launch-profile http`) y el frontend (`cd frontend && npm run dev`, queda en `http://localhost:5173`). Déjalos corriendo en segundo plano.
- Usuarios de prueba: los que crea `--seed-demo`. No uses credenciales reales.

## 2. Guion
Antes de abrir el navegador, escribe el guion: perfil con el que entras, pasos y resultado esperado en cada paso. Para un módulo con especificación, toma el flujo de su §0 y sus criterios de aceptación. Incluye al menos:
- el camino feliz completo;
- una validación (dato inválido → mensaje esperado);
- un perfil sin permiso (la opción no aparece o recibe el mensaje de acceso);
- si aplica, que el Almacenista no vea precios.

## 3. Ejecutar con Playwright MCP
- Navega a `http://localhost:5173/`, entra con el perfil del guion y sigue cada paso.
- Usa la instantánea de accesibilidad para encontrar elementos por rol y texto visible; no por posición.
- En cada paso: captura de pantalla y mensajes de consola con error.
- Si un paso falla, registra el resultado real y sigue con el siguiente si es independiente.

## 4. Reportar
| Paso | Esperado | Real | Resultado | Captura |
|---|---|---|---|---|

Después, por cada falla: causa probable en el código (archivo y componente) y si conviene cubrirla con una prueba de Playwright en `frontend/e2e/`. No cambies código en esta skill salvo que lo pidan; el reporte es el entregable.
