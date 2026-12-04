# Mejoras por flujo – App "Arquitectos"

> Índice para **Cursor**. Cada archivo es una especificación independiente en el formato de `docs/CORRECCIONES_*.md`.
> Se implementa con la skill `implementar-especificacion`, **un archivo por tarea**, en el orden de la tabla.
> Antes de empezar cualquiera: leer `AGENTS.md`, `docs/ARQUITECTURA.md`, `docs/CONTRATOS.md`.
> Si un archivo tiene "Decisiones abiertas", **no se implementa** hasta que el responsable las responda en el mismo archivo.

| # | Flujo | Mejora | Severidad | Depende de | Decisiones abiertas |
| --- | --- | --- | --- | --- | --- |
| 01 | Actas | [La línea nace pendiente de revisión](MEJORA_01_ACTAS_LINEA_PENDIENTE.md) | Alta | — | No (opción A) |
| 02 | Actas | [Editar una línea revisada la devuelve a pendiente](MEJORA_02_ACTAS_EDICION_REABRE_REVISION.md) | Alta | 01 | No |
| 03 | Actas | [Etapas del acta](MEJORA_03_ACTAS_ETAPAS.md) | Media | 01 | No |
| 04 | Actas | [Referencia de precio al digitar la línea](MEJORA_04_ACTAS_REFERENCIA_PRECIO.md) | Media | — | No |
| 05 | Actas | [Advertencia de periodos traslapados](MEJORA_05_ACTAS_TRASLAPE.md) | Baja | — | No |
| 06 | Presupuesto | [Regla única de costo de materiales](MEJORA_06_PRESUPUESTO_COSTO_MATERIALES.md) | Alta | 01 | No (opción B) |
| 07 | Presupuesto | [Ítem de presupuesto obligatorio en obras con presupuesto](MEJORA_07_PRESUPUESTO_ITEM_OBLIGATORIO.md) | Media | — | No (v4, presupuesto aprobado) |
| 08 | Presupuesto | [Nueva versión: reasignar líneas de acta y de OC](MEJORA_08_PRESUPUESTO_VERSION_REASIGNA.md) | Alta | — | No |
| 09 | Compras | [Separación de funciones al aprobar facturas](MEJORA_09_COMPRAS_SEPARACION_FUNCIONES.md) | Alta | — | No ($500.000; un solo admin omite la regla) |
| 10 | Compras | [Nota crédito para facturas rechazadas](MEJORA_10_COMPRAS_NOTA_CREDITO.md) | Media | — | No |
| 11 | Compras | [Alertas de compras en el tablero](MEJORA_11_COMPRAS_ALERTAS.md) | Media | — | No |
| 12 | Compras | [Tolerancia absoluta por línea en el cruce](MEJORA_12_COMPRAS_TOLERANCIA_ABSOLUTA.md) | Baja | — | No |
| 13 | Móvil | [Verificar la cola tras AUDITORIA_MOVIL A1–A2](MEJORA_13_MOVIL_VERIFICAR_COLA.md) | Alta | — | No |
| 14 | Móvil | [Operaciones móviles rechazadas visibles en la web](MEJORA_14_MOVIL_RECHAZOS_EN_WEB.md) | Media | — | No |
| 15 | MPSI | [Puente del catálogo homologado hacia compras](MEJORA_15_MPSI_PUENTE_COMPRAS.md) | Media | MPSI fase 4 | Sí |
| 16 | Operación | [Excluir `datos/` de la publicación](MEJORA_16_OPERACION_DATOS_PUBLICACION.md) | Media | — | No |
| 17 | Operación | [Secretos, credenciales y respaldos](MEJORA_17_OPERACION_SECRETOS_RESPALDOS.md) | Alta | — | No (tarea humana) |

Nota: el filtro del paquete móvil por fecha ya existe (`GeneradorPaqueteMovil` baja actas abiertas o con `FechaFinal >= desde`), así que no tiene archivo.

## Reglas comunes

- Migraciones solo incrementales (`.cursor/rules/migraciones.mdc`), con `dotnet-ef migrations add`.
- Cambio de API, paquete móvil o sincronización → `docs/CONTRATOS.md` y skill `cambio-contrato-movil` en el mismo cambio.
- El Almacenista nunca recibe precios.
- Terminado = skill `verificar` en verde y una prueba por cada cambio de comportamiento.
- Al cerrar cada mejora: skill `actualizar-documentacion` (ARQUITECTURA, MOVIL, manuales si cambia una pantalla).
