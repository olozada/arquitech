---
name: diagnosticar-sincronizacion-movil
description: Diagnostica problemas de la app móvil en campo (no sincroniza, operación rechazada, foto que no sube, datos que no aparecen, pide actualizar) siguiendo el camino outbox → API → paquete. Usar cuando reportan que algo del celular no llegó o no se ve.
paths: movil/lib/sincronizacion/**, backend/src/Arquitectos.Infrastructure/Movil/**
---

# Diagnosticar sincronización móvil

Lee `docs/MOVIL.md`. El servidor es autoritativo; el dispositivo envía operaciones (outbox) y luego reemplaza su base con un paquete nuevo.

## 1. Datos del caso
Pide (o busca en el reporte): usuario y perfil, versión de la app, fecha y hora aproximada, qué hizo y qué esperaba ver. Si es una recepción o una línea de acta: número de OC o acta.

## 2. Árbol de diagnóstico
| Síntoma | Revisar | Dónde |
|---|---|---|
| "Actualice la app" | Versión de app < `Movil:VersionMinimaApp`, o esquema distinto | `appsettings.json` sección `Movil`, `pubspec.yaml` |
| No entra | Perfil sin `UsaMovil`; Almacenista sin obras; dispositivo revocado | `AutenticacionServicio.Movil.cs`, `UsuarioConstruccion` |
| La operación nunca llega | Outbox en `pendiente`/`enviando`; sin conexión; error 401/426 | Pantalla Pendientes; `SincronizadorMovil.subirLote` |
| Operación rechazada | Mensaje del servidor en Pendientes; validación de `RecepcionServicio` o actas | Log del servidor por `IdOperacion` |
| Se aplicó pero no se ve | Paquete no reemplazado (cola no quedó en cero); filtro del paquete (estado de OC, obras, meses de historial) | `GeneradorPaqueteMovil` |
| Foto no subió | `adjuntos_pendientes`: intentos, último error; recepción en `nuevo`/`rechazado`; tamaño > 10 MB | `PendientesDb`, `subirAdjuntosPendientes` |
| Duplicado | `IdOperacion` o `IdCliente` distintos para la misma acción | Log del servidor; `Recepcion.IdCliente` |

## 3. Evidencia en el servidor
- Logs (Serilog): busca por `IdOperacion`, `IdCliente`, `RecepcionId` o usuario, en la ventana de tiempo. Si hay MCP de logs (Application Insights / Seq), úsalo; si no, pide el extracto.
- Base (solo lectura, la de desarrollo `ARQUITECTOS`; usa el MCP `sqlserver`): tablas `OperacionesMovil`, `Recepciones`, `UsuarioConstrucciones`, dispositivo del usuario. No ejecutes escrituras.

## 4. Reproducir
Con `movil/integration_test/` y el simulador de API, reproduce el escenario (sin conexión, reintento, rechazo, reemplazo de paquete). Si reproduce, escribe la prueba que falla antes de corregir.

## 5. Reportar
Causa raíz (o hipótesis con la evidencia que falta), si afecta a otros usuarios, solución para el usuario hoy (reintentar, descartar, actualizar) y corrección de código propuesta con su prueba. No pidas al usuario borrar datos de la app sin confirmar que su outbox y pendientes están vacíos.
