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
| Agregar/editar/eliminar línea | Borrador | — | Autor de la línea | En revisión, Revisada o Cerrada: el aviso de esa etapa más " No se pueden modificar ítems." |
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

## Decisiones

1. El contratista del acta, el arquitecto del acta y el administrador pueden enviar a revisión (tabla §3).
2. Esta entrega es backend y paquete: columna `etapa`, esquema v4 y rechazo de `AgregarLinea` si el acta no está en Borrador. Las operaciones de sincronización `EnviarRevision`, `DevolverActa` y `TerminarRevision` quedan para el equipo móvil.
3. Las actas abiertas existentes quedan en Borrador. Las cerradas pasan a Cerrada. `Acta.Cerrada` deja de ser columna y se calcula como `Etapa == Cerrada`.

## Criterios de aceptación

- [x] No se editan líneas fuera de Borrador (web y sincronización). Pruebas: `EditarLinea_FueraDeBorrador_Rechazada`, `SincronizacionMovilTests.AgregarLinea_ActaEnRevision_Rechazada`.
- [x] No se cierra un acta con líneas pendientes. Pruebas: `TerminarRevision_ConPendientes_Rechazada_Y_SinPendientes_PasaARevisada`, `Cerrar_SoloDesdeRevisada_Y_Reabrir_VuelveARevisada`.
- [x] Cada transición queda auditada. Pruebas: `EnviarRevision_SinLineas_Rechazada_Y_ConLineas_PasaAEnRevision`, `Devolver_ExigeComentario_Y_VuelveABorrador`, `Cerrar_SoloDesdeRevisada_Y_Reabrir_VuelveARevisada` (`AccionAuditoria.CambiarEtapa`).
- [x] El revisor solo revisa en EnRevision, devolver exige comentario y reabrir vuelve a Revisada. Pruebas: `RevisarLinea_FueraDeRevision_Rechazada`, `Devolver_ExigeComentario_Y_VuelveABorrador`, `Cerrar_SoloDesdeRevisada_Y_Reabrir_VuelveARevisada`.
- [x] El tablero cuenta actas Revisada sin cerrar. Prueba: `DashboardServicioTests.ActasRevisadasSinCerrar_AparecenEnElTablero`.
- [x] El paquete v4 trae `etapa`. Prueba: `PaqueteMovilTests.Cada_perfil_recibe_solo_sus_actas_y_el_arquitecto_sus_presupuestos` y `ContratoMovilTests.La_solicitud_agregar_linea_v4_declara_el_esquema_nuevo`.
- [x] Pantallas web: chip y filtro de etapa, botones por perfil, aviso de pendientes, banner de devolución y tarjeta del tablero. Prueba: `frontend/src/actas/etapaActa.test.ts`. Flujo e2e: `recorrido.spec.ts` («el contratista envía, el revisor termina y el administrador cierra»).
- [x] App móvil: esquema v4, insignia de etapa, sin editar fuera de Borrador, revisor solo en En revisión, rechazo de cola en Pendientes. Pruebas: `detalle_acta_test` (botones según etapa y perfil), `sincronizador_movil_test.rechazo por etapa fuera de Borrador queda en Pendientes`, `contrato_movil_test` (fixtures `contratos/movil/v4`), `importador_test`.
- [ ] Operaciones móviles de enviar, devolver y terminar. Fuera de esta entrega.
- [x] `verificar` en verde. Comando: `powershell -ExecutionPolicy Bypass -File .cursor/skills/verificar/scripts/verificar.ps1 -Backend` (384 pruebas).

## Diferencias

- El aviso de la web no es el mismo en todas las etapas. En revisión: «El acta está en revisión». Revisada: «El acta ya fue revisada; pídale al revisor o al administrador que la devuelva para editarla». Cerrada: «El acta está cerrada». En Borrador no hay aviso. El revisor, mientras el acta está en revisión, no lo ve porque ahí aprueba o rechaza. Prueba: `avisoEdicion` en `frontend/src/actas/etapaActa.test.ts`.
- El servidor, al rechazar agregar, editar o eliminar un ítem, usa el mismo aviso de la etapa y le agrega « No se pueden modificar ítems.» Constantes `MensajeEnRevision`, `MensajeRevisada` y `MensajeCerrada` en `CrearActaValidador`. Pruebas: `EditarLinea_FueraDeBorrador_Rechazada`, `EditarLinea_ActaRevisadaOCerrada_Rechazada`, `AgregarLinea_ActaEnRevision_Rechazada`, `AgregarLinea_ActaRevisadaOCerrada_Rechazada`.
