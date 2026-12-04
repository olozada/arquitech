# Mejora 03 – Etapas del acta

> Documento para **Cursor**. Extiende el módulo Actas. **Requiere la Mejora 01.** Leer `docs/CONTRATOS.md` antes de tocar el móvil.
> Objetivo: que el revisor sepa cuándo le toca, que nadie edite mientras se revisa y que no se cierre un acta con líneas sin revisar.

## 0. Resumen funcional

```
Borrador ──enviar──► En revisión ──revisor termina──► Revisada ──admin cierra──► Cerrada
   ▲                     │                                │                         │
   └──── devolver ───────┘◄──────── devolver ─────────────┘◄──── admin reabre ──────┘
```

1. **Borrador:** arquitecto y contratista agregan y editan sus líneas (reglas actuales).
2. **Enviar a revisión:** el arquitecto o el contratista la envía. Nadie edita líneas.
3. **Revisión:** el revisor aprueba o rechaza cada línea. Puede **devolver** el acta a Borrador con un comentario.
4. **Revisada:** se llega automáticamente cuando no queda ninguna línea pendiente y el revisor pulsa "Terminar revisión".
5. **Cerrada:** solo el administrador, solo desde Revisada. Reabrir vuelve a Revisada (auditado, como hoy).

## 1. Qué existe hoy

| Pieza | Dónde | Estado |
| --- | --- | --- |
| `Acta.Cerrada` (bool) | `Domain/Entidades/Actas.cs` | Se reemplaza por `Etapa`; se mantiene como columna calculada para compatibilidad de consultas e informes |
| `CambiarCierreAsync` | `Infrastructure/Actas/CerrarActa.cs` | Se adapta: solo desde `Revisada` |
| `PUT /api/actas/{numero}/cierre` | `ActasController` (`SoloAdministrador`) | Se mantiene |
| `MensajeCerrada` | `CrearActaValidador` | Se generaliza |

**Nombre:** `EstadoActa` ya existe como resultado de operación (`EstadoActa.Ok`, `Conflicto`). La enumeración nueva se llama `EtapaActa`.

## 2. Dominio

```csharp
public enum EtapaActa : byte { Borrador = 1, EnRevision = 2, Revisada = 3, Cerrada = 4 }

// Acta
public EtapaActa Etapa { get; set; } = EtapaActa.Borrador;
public bool Cerrada => Etapa == EtapaActa.Cerrada;   // configurada como columna calculada persistida o ignorada, ver §5
public string? ComentarioDevolucion { get; set; }
```

## 3. Reglas

| Acción | Desde | Hacia | Quién | Validación / mensaje |
| --- | --- | --- | --- | --- |
| Agregar/editar/eliminar línea | Borrador | — | Autor de la línea | Otra etapa → "El acta está en revisión. No se pueden modificar ítems." |
| Enviar a revisión | Borrador | EnRevision | Arquitecto o contratista del acta, admin | Al menos una línea → "El acta no tiene ítems." |
| Revisar línea | EnRevision | — | Revisor del acta | Otra etapa → "El acta no está en revisión." |
| Devolver | EnRevision, Revisada | Borrador | Revisor, admin | Comentario ≥ 10 caracteres |
| Terminar revisión | EnRevision | Revisada | Revisor | Líneas pendientes → "Quedan N ítems sin revisar." |
| Cerrar | Revisada | Cerrada | Admin | Otra etapa → "Solo se cierra un acta revisada." |
| Reabrir | Cerrada | Revisada | Admin | Auditado |

Todas las transiciones registran auditoría (`AccionAuditoria` nuevo valor `CambiarEtapa`) y usan `RowVersion` del acta.

## 4. API

| Método | Ruta | Política |
| --- | --- | --- |
| POST | `/api/actas/{numero}/enviar-revision` | `TomaActas` + que sea parte del acta |
| POST | `/api/actas/{numero}/devolver` `{ comentario, rowVersion }` | `RevisionActas` |
| POST | `/api/actas/{numero}/terminar-revision` `{ rowVersion }` | `RevisionActas` |
| PUT | `/api/actas/{numero}/cierre` | `SoloAdministrador` (sin cambio de ruta) |

Seguir la skill `nuevo-endpoint`. `ActaDto` agrega `Etapa` y `ComentarioDevolucion`.

## 5. Migración

`ActaEtapas`: columna `Etapa tinyint NOT NULL DEFAULT 1`, `ComentarioDevolucion nvarchar(500) NULL`. Datos: `Cerrada = 1` → `Etapa = 4`; abiertas sin pendientes → `Etapa = 1` (Borrador). Luego `Cerrada` pasa a columna calculada `AS (CASE WHEN Etapa = 4 THEN 1 ELSE 0 END)` o se elimina tras actualizar todas las consultas; decidir según cuántas consultas usan `Cerrada` (buscarlas).

## 6. Frontend y móvil

- Web: chip de etapa en el listado y filtro por etapa; botones según perfil y etapa; banner con el comentario de devolución.
- Móvil: el revisor ve en Pendientes las actas `EnRevision` suyas. Operaciones nuevas en C2: `EnviarRevision`, `DevolverActa`, `TerminarRevision` (esquema y contrato según `cambio-contrato-movil`).
- Notificación: el tablero del admin cuenta actas `Revisada` sin cerrar.

## 7. Pruebas

`ActaServicioTests`: una prueba por fila de la tabla §3 (transición válida y rechazo). `SincronizacionMovilTests`: las tres operaciones nuevas y el rechazo de `AgregarLinea` en un acta `EnRevision`. E2E: contratista envía → revisor aprueba todo y termina → admin cierra.

## Decisiones abiertas

1. ¿El **contratista** puede enviar a revisión o solo el arquitecto?
2. ¿Envío y revisión desde el **móvil** en esta entrega o solo web?
3. Actas abiertas existentes: ¿quedan en Borrador (recomendado) o en EnRevision?

## Criterios de aceptación

- [ ] No se editan líneas fuera de Borrador (web y móvil).
- [ ] No se cierra un acta con líneas pendientes.
- [ ] Cada transición queda auditada.
- [ ] `verificar` en verde.
