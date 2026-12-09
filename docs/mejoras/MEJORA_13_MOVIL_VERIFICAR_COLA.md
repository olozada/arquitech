# Mejora 13 – Verificar la cola móvil tras AUDITORIA_MOVIL (A1–A2 y C2)

> Documento para **Cursor**. Tarea de **verificación**, no de diseño nuevo: confirmar con pruebas que lo pedido en `AUDITORIA_MOVIL.md` quedó implementado y cerrar lo que falte.
> Usar la skill `diagnosticar-sincronizacion-movil` si una prueba falla en dispositivo. Leer `docs/MOVIL.md` y `.cursor/rules/movil.mdc`.

## Por qué

`docs/MOVIL.md` documenta C1 (descargar siempre el paquete al terminar). No documenta el resultado de C2 (bucle sin avance), A1 (operaciones `enviando` al iniciar) ni A2 (orden de procesamiento de resultados). Son los puntos donde un cobro hecho en obra puede perderse sin aviso.

## Qué verificar

| # | Requisito (de `AUDITORIA_MOVIL.md`) | Dónde mirar | Prueba que debe existir (`movil/test`) |
| --- | --- | --- | --- |
| C2 | `sincronizar()` corta si un lote no reduce las pendientes; máximo 2 llamadas sin avance; muestra aviso | `lib/app/controlador.dart`, `lib/sincronizacion/` | `sincronizador_sin_avance_test.dart`: cliente simulado que nunca devuelve resultado |
| A1 | Al abrir la app, `outbox.estado = 'enviando'` → `'pendiente'` (`ColaMovil.recuperarEnviando`) | arranque de la app / controlador de sesión | `cola_recupera_enviando_test.dart` y una edición sobre un `AgregarLinea` recuperado que **sí** compacta |
| A2 | Por operación: (1) `pendientes.insertar` con `INSERT OR REPLACE` por `id_operacion`; (2) en transacción: quitar de outbox + aplicar local | `_procesarResultados` | `procesar_resultados_falla_intermedia_test.dart`: excepción entre (1) y (2); al reintentar queda **un** registro en pendientes |
| — | Una `RegistrarRecepcion` nunca se compacta ni se fusiona | cola | `cola_recepcion_no_compacta_test.dart` |
| — | La foto pendiente sobrevive al reemplazo del paquete y a 5 intentos aparece en Pendientes | `adjuntos_pendientes` | `adjunto_reintentos_test.dart` |

## Servidor (idempotencia bajo concurrencia)

| Requisito | Prueba (`Arquitectos.Tests`) |
| --- | --- |
| Dos lotes simultáneos del mismo dispositivo con la misma `IdOperacion`: la operación se aplica una sola vez y ambos lotes reciben el mismo resultado (`LineaId`, estado) | ✅ `SincronizadorMovilConcurrenciaTests.Dos_lotes_paralelos_misma_id_operacion_aplican_una_vez_y_devuelven_el_mismo_resultado` |

## Pasos

1. Buscar cada prueba. Si existe y pasa, marcar la fila con ✅ en este archivo.
2. Si no existe, escribirla. Si falla, corregir el código según `AUDITORIA_MOVIL.md` (sección indicada) **sin** cambiar el contrato del servidor.
3. Prueba de integración contra la API de desarrollo (`SincronizacionMovilTests` en backend ya cubre el lado servidor): revisar que exista `SincronizadorMovilConcurrenciaTests` para dos lotes simultáneos del mismo dispositivo — ✅ ver tabla **Servidor** arriba.
4. Actualizar `docs/MOVIL.md` con una sección "Garantías de la cola" que liste estas cinco reglas.

## Criterios de aceptación

- [ ] Las cinco pruebas existen y pasan (`dart format . && flutter analyze && flutter test`).
- [ ] `docs/MOVIL.md` documenta las garantías.
- [x] Concurrencia de sincronización en el servidor verificada — `SincronizadorMovilConcurrenciaTests.Dos_lotes_paralelos_misma_id_operacion_aplican_una_vez_y_devuelven_el_mismo_resultado`.
- [x] `verificar` backend en verde (parte servidor).
