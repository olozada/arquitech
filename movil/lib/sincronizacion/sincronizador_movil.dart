import 'dart:convert';
import 'dart:io';
import 'dart:math';

import 'package:decimal/decimal.dart';

import '../app/configuracion.dart';
import '../core/api/cliente_movil.dart';
import '../core/api/errores.dart';
import '../core/db/base_local.dart';
import '../core/db/pendientes_db.dart';
import '../core/db/transaccion.dart';
import 'cola_movil.dart';
import 'mensaje_conflicto.dart';
import 'modelos.dart';

class SincronizadorMovil {
  SincronizadorMovil({
    required this.cliente,
    required this.cola,
    required this.pendientes,
    required this.configuracion,
    DateTime Function()? ahora,
  }) : _ahora = ahora ?? DateTime.now;

  final ClienteMovil cliente;
  final ColaMovil cola;
  final PendientesDb pendientes;
  final ConfiguracionApp configuracion;
  final DateTime Function() _ahora;

  Future<bool> subirLote({
    required BaseLocal base,
    required String token,
    required String dispositivoId,
  }) async {
    final pendientesCola = await cola.listarPendientes(base);
    if (pendientesCola.isEmpty) {
      return false;
    }

    final tamano = min(pendientesCola.length, configuracion.maxOperacionesLote);
    final lote = pendientesCola.take(tamano).toList();
    await cola.marcarEnviando(base, lote.map((fila) => fila.idOperacion));

    var reintentos = 0;
    while (true) {
      try {
        final respuesta = await cliente.sincronizar(
          token: token,
          dispositivoId: dispositivoId,
          dispositivoUuid: dispositivoId,
          versionEsquema: configuracion.versionEsquema,
          operaciones: lote.map((fila) => fila.aOperacion()).toList(),
        );
        await _procesarResultados(base, lote, respuesta);
        await _subirAdjuntos(base, token);
        return respuesta.requiereNuevoPaquete;
      } on DispositivoRevocado {
        rethrow;
      } on ActualizacionRequerida {
        rethrow;
      } on ErrorServidor catch (error) {
        if (error.estado != null && error.estado! >= 500 && reintentos < 5) {
          reintentos += 1;
          final espera = min(300000, 1000 * (1 << reintentos));
          await Future<void>.delayed(Duration(milliseconds: espera));
          continue;
        }
        await cola.devolverAPendiente(
          base,
          lote.map((fila) => fila.idOperacion),
        );
        rethrow;
      } catch (error) {
        if (reintentos < 5) {
          reintentos += 1;
          final espera = min(300000, 1000 * (1 << reintentos));
          await Future<void>.delayed(Duration(milliseconds: espera));
          continue;
        }
        await cola.devolverAPendiente(
          base,
          lote.map((fila) => fila.idOperacion),
        );
        rethrow;
      }
    }
  }

  Future<void> _procesarResultados(
    BaseLocal base,
    List<FilaCola> lote,
    RespuestaSincronizacion respuesta,
  ) async {
    final porId = {
      for (final item in respuesta.resultados) item.idOperacion: item,
    };
    final instante = _ahora().toUtc().toIso8601String();
    for (final fila in lote) {
      final resultado = porId[fila.idOperacion];
      if (resultado == null) {
        await cola.devolverAPendiente(base, [fila.idOperacion]);
        continue;
      }
      switch (resultado.estado) {
        case 'Aplicada':
          await transaccion(base, () async {
            await cola.quitarOperacion(base, fila.idOperacion);
            await _aplicarEnLocal(base, fila, resultado);
          });
        case 'Rechazada':
        case 'Conflicto':
          final itemLocal = resultado.estado == 'Conflicto'
              ? await presupuestoItemIdLocal(base, fila.localId)
              : null;
          final mensaje = resultado.estado == 'Conflicto'
              ? mensajeConflictoLinea(
                  fila: FilaColaMensaje(
                    tipo: fila.tipo,
                    payloadJson: fila.payloadJson,
                    localId: fila.localId,
                  ),
                  resultado: resultado,
                  presupuestoItemIdLocal: itemLocal,
                )
              : (resultado.mensaje ?? '');
          await pendientes.insertar(
            OperacionFallidaRegistro(
              idOperacion: fila.idOperacion,
              secuencia: fila.secuencia,
              tipo: fila.tipo,
              numeroActa: fila.numeroActa,
              localId: fila.localId,
              estado: resultado.estado,
              mensaje: mensaje,
              payloadJson: fila.payloadJson,
              resultadoJson: jsonEncode({
                'idOperacion': resultado.idOperacion,
                'estado': resultado.estado,
                'mensaje': resultado.mensaje,
                'lineaServidor': resultado.lineaServidor,
              }),
              registradaEn: instante,
            ),
          );
          await transaccion(base, () async {
            await cola.quitarOperacion(base, fila.idOperacion);
            if (fila.tipo == 'RegistrarRecepcion') {
              await _rechazarRecepcion(base, fila.localId);
            } else if (resultado.estado == 'Conflicto' &&
                resultado.lineaServidor != null) {
              await _reemplazarConServidor(base, fila.localId, resultado);
            }
          });
        default:
          await cola.devolverAPendiente(base, [fila.idOperacion]);
      }
    }
  }

  Future<void> _aplicarEnLocal(
    BaseLocal base,
    FilaCola fila,
    ResultadoOperacion resultado,
  ) async {
    final localId = fila.localId;
    if (localId == null) {
      return;
    }
    if (fila.tipo == 'RegistrarRecepcion') {
      await base.ejecutar(
        '''
UPDATE recepciones SET id = ?, estado_local = 'sincronizado'
WHERE local_id = ?
''',
        [resultado.recepcionId, localId],
      );
      return;
    }
    if (fila.tipo == 'EliminarLinea') {
      await base.ejecutar('DELETE FROM acta_detalles WHERE local_id = ?', [
        localId,
      ]);
      return;
    }
    if (fila.tipo == 'AgregarLinea' && resultado.lineaId != null) {
      await base.ejecutar(
        '''
UPDATE acta_detalles SET id = ?, id_cliente = ?, row_version = ?, aprobado = ?, estado_local = 'sincronizado'
WHERE local_id = ?
''',
        [
          resultado.lineaId,
          resultado.idCliente,
          resultado.rowVersion,
          resultado.aprobado == null
              ? null
              : resultado.aprobado!
              ? 1
              : 0,
          localId,
        ],
      );
      return;
    }
    if (fila.tipo == 'EditarLinea' || fila.tipo == 'RevisarLinea') {
      await base.ejecutar(
        '''
UPDATE acta_detalles SET row_version = ?, aprobado = ?, estado_local = 'sincronizado'
WHERE local_id = ?
''',
        [
          resultado.rowVersion,
          resultado.aprobado == null
              ? null
              : resultado.aprobado!
              ? 1
              : 0,
          localId,
        ],
      );
    }
  }

  Future<void> _reemplazarConServidor(
    BaseLocal base,
    String? localId,
    ResultadoOperacion resultado,
  ) async {
    if (localId == null || resultado.lineaServidor == null) {
      return;
    }
    final linea = resultado.lineaServidor!;
    await base.ejecutar(
      '''
UPDATE acta_detalles SET id = ?, construccion_id = ?, concepto_id = ?, unidad_medida_id = ?, insumo_id = ?,
  presupuesto_item_id = ?, cantidad = ?, precio = ?, subtotal = ?, descripcion = ?, tipo_usuario_id = ?,
  aprobado = ?, justificacion_precio = ?, no_presupuestado = ?, motivo_no_presupuestado = ?,
  row_version = ?, estado_local = 'sincronizado'
WHERE local_id = ?
''',
      [
        linea['id'],
        linea['construccionId'],
        linea['conceptoId'],
        linea['unidadMedidaId'],
        linea['insumoId'],
        linea['presupuestoItemId'],
        linea['cantidad'],
        linea['precio'],
        linea['subtotal'],
        linea['descripcion'],
        linea['tipoUsuarioId'],
        linea['aprobado'] == null
            ? null
            : linea['aprobado'] == true
            ? 1
            : 0,
        linea['justificacionPrecio'],
        linea['noPresupuestado'] == true ? 1 : 0,
        linea['motivoNoPresupuestado'],
        linea['rowVersion'],
        localId,
      ],
    );
  }

  Future<void> _rechazarRecepcion(BaseLocal base, String? localId) async {
    if (localId == null) {
      return;
    }
    final lineas = await base.consultar(
      '''
SELECT orden_compra_detalle_id, cantidad_conforme
FROM recepcion_detalles WHERE recepcion_local_id = ?
''',
      [localId],
    );
    for (final linea in lineas) {
      final detalle = linea['orden_compra_detalle_id'];
      if (detalle == null) {
        continue;
      }
      final actual = await base.consultar(
        'SELECT recibido_local FROM orden_compra_detalles WHERE id = ?',
        [detalle],
      );
      if (actual.isEmpty) {
        continue;
      }
      final saldo =
          Decimal.parse(actual.first['recibido_local'].toString()) -
          Decimal.parse(linea['cantidad_conforme'].toString());
      final texto = saldo < Decimal.zero ? '0' : saldo.toString();
      await base.ejecutar(
        'UPDATE orden_compra_detalles SET recibido_local = ? WHERE id = ?',
        [texto, detalle],
      );
    }
    await base.ejecutar(
      "UPDATE recepciones SET estado_local = 'rechazado' WHERE local_id = ?",
      [localId],
    );
  }

  Future<void> _subirAdjuntos(BaseLocal base, String token) async {
    final fotos = await pendientes.listarAdjuntos();
    for (final foto in fotos) {
      final filas = await base.consultar(
        'SELECT id, estado_local FROM recepciones WHERE local_id = ?',
        [foto.idCliente],
      );
      if (filas.isEmpty ||
          filas.first['id'] == null ||
          filas.first['estado_local']?.toString() != 'sincronizado') {
        continue;
      }
      try {
        final codigo = await cliente.subirAdjuntoRecepcion(
          token: token,
          idCliente: foto.idCliente,
          rutaArchivo: foto.rutaLocal,
          nombre: foto.nombre,
        );
        if (codigo == 200) {
          final archivo = File(foto.rutaLocal);
          if (await archivo.exists()) {
            await archivo.delete();
          }
          await pendientes.borrarAdjunto(foto.idCliente);
          continue;
        }
        if (codigo == 404) {
          continue;
        }
        await pendientes.registrarFalloAdjunto(
          foto.idCliente,
          'No se pudo subir el soporte ($codigo).',
        );
      } on DispositivoRevocado {
        rethrow;
      } on ActualizacionRequerida {
        rethrow;
      } on ErrorServidor catch (error) {
        if (error.estado == 404) {
          continue;
        }
        await pendientes.registrarFalloAdjunto(foto.idCliente, error.mensaje);
      } catch (error) {
        await pendientes.registrarFalloAdjunto(
          foto.idCliente,
          error.toString(),
        );
      }
    }
  }
}
