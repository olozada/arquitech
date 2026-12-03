---
name: nuevo-endpoint
description: Agrega o cambia un endpoint de la API de punta a punta (contrato, validador, servicio, controlador con política, permisos, pruebas, tipos del frontend). Usar cuando se crea o modifica una ruta /api/*.
paths: backend/src/Arquitectos.Api/Controllers/**, backend/src/Arquitectos.Application/**, frontend/src/api/**
---

# Endpoint de punta a punta

Sigue el patrón del módulo más parecido (por ejemplo `ComprasControllers.cs` + `OrdenCompraServicio.cs`). Orden:

1. **Contrato** (`Application/<Modulo>/Contratos<Modulo>.cs`): solicitud y respuesta como `sealed record`. Si el Almacenista puede llamarlo, la respuesta no tiene precios o se construye con `verPrecios`.
2. **Validador** FluentValidation en `Application/<Modulo>/`. Mensajes en español, para el usuario final.
3. **Servicio** en `Infrastructure/<Modulo>/`: devuelve `Resultado*<T>`. Recibe `usuarioId` si lee datos de una obra y valida con `ObrasPermitidas`. Valida acceso **antes** de devolver cualquier dato existente.
4. **Controlador**: `[Authorize(Policy = Politicas.X)]`, delgado, `Traducir(resultado)`. Usa `UsuarioId()` y `VerPrecios()` existentes.
5. **Permisos**: entrada en `contratos/permisos.json` (método, ruta, política, obra, precios).
6. **Pruebas**:
   - caso feliz;
   - validación (400);
   - perfil no autorizado (403);
   - otra obra (403), si aplica;
   - Almacenista sin precios, si aplica;
   - inexistente (404).
7. **Tipos del frontend**: `npm run api:tipos` en `frontend/`; revisa que el diff de `esquema.ts` y `contratos/api/openapi.json` sea solo lo esperado. Si quitaste o renombraste algo, es cambio incompatible: detente y pide aprobación.
8. **Frontend** (si aplica): función en `src/api/<modulo>.ts` con los tipos generados y hook de React Query; invalidar claves tras mutar.

Verifica con `dotnet test backend --configuration Release` y `npm run lint && npm run build && npm test`.
