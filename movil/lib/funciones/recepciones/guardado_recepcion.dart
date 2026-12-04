import 'dart:io';

import 'package:decimal/decimal.dart';
import 'package:uuid/uuid.dart';

import '../../core/db/base_local.dart';
import '../../core/db/pendientes_db.dart';
import '../../core/db/transaccion.dart';
import '../../sincronizacion/cola_movil.dart';
import 'recepciones_modelos.dart';

class GuardadoRecepcion {
  GuardadoRecepcion({Uuid? uuid}) : _uuid = uuid ?? const Uuid();

  final Uuid _uuid;

  Future<String> guardar({
    required BaseLocal base,
    required ColaMovil cola,
    required PendientesDb pendientes,
    required int ordenId,
    required int tipoSoporte,
    required String numeroSoporte,
    required String fechaSoporte,
    String? observacion,
    required List<LineaRecepcion> lineas,
    String? rutaFoto,
    required DateTime ahora,
    Directory? carpetaAdjuntos,
  }) async {
    final idCliente = _uuid.v4();
    String? destino;
    if (rutaFoto != null && carpetaAdjuntos != null) {
      final origen = File(rutaFoto);
      final extension = _extension(origen.path);
      await carpetaAdjuntos.create(recursive: true);
      destino =
          '${carpetaAdjuntos.path}${Platform.pathSeparator}$idCliente.$extension';
      await origen.copy(destino);
    }
    final instante = ahora.toUtc().toIso8601String();
    await transaccion(base, () async {
      await base.ejecutar(
        '''
INSERT INTO recepciones (
  local_id, id, orden_compra_id, tipo_soporte, numero_soporte, fecha_soporte, observacion,
  fecha_registro, tiene_adjunto, estado_local
) VALUES (?, NULL, ?, ?, ?, ?, ?, ?, ?, 'nuevo')
''',
        [
          idCliente,
          ordenId,
          tipoSoporte,
          numeroSoporte.trim(),
          fechaSoporte,
          observacion?.trim().isEmpty ?? true ? null : observacion!.trim(),
          instante,
          destino == null ? 0 : 1,
        ],
      );
      for (final linea in lineas) {
        await base.ejecutar(
          '''
INSERT INTO recepcion_detalles (
  recepcion_local_id, orden_compra_detalle_id, insumo_id, descripcion,
  cantidad_conforme, cantidad_rechazada, motivo_rechazo, observacion
) VALUES (?, ?, ?, ?, ?, ?, ?, ?)
''',
          [
            idCliente,
            linea.ordenCompraDetalleId,
            linea.insumoId,
            linea.descripcion,
            linea.cantidadConforme.toString(),
            linea.cantidadRechazada.toString(),
            linea.motivoRechazo,
            linea.observacion,
          ],
        );
        if (linea.ordenCompraDetalleId != null) {
          await _sumar(
            base,
            linea.ordenCompraDetalleId!,
            linea.cantidadConforme,
          );
        }
      }
      await cola.encolarRecepcion(
        base: base,
        idCliente: idCliente,
        recepcion: {
          'idCliente': idCliente,
          'ordenCompraId': ordenId,
          'tipoSoporte': tipoSoporte,
          'numeroSoporte': numeroSoporte.trim(),
          'fechaSoporte': fechaSoporte,
          if (observacion != null && observacion.trim().isNotEmpty)
            'observacion': observacion.trim(),
          'lineas': lineas.map((linea) => linea.aJson()).toList(),
        },
        creadaEn: ahora,
      );
    });
    if (destino != null) {
      await pendientes.guardarAdjunto(
        idCliente: idCliente,
        rutaLocal: destino,
        nombre: destino.split(Platform.pathSeparator).last,
        creadoEn: instante,
      );
    }
    return idCliente;
  }

  Future<void> descartar({
    required BaseLocal base,
    required PendientesDb? pendientes,
    required String localId,
  }) async {
    final estado = await base.consultar(
      'SELECT estado_local FROM recepciones WHERE local_id = ?',
      [localId],
    );
    if (estado.isEmpty) {
      return;
    }
    final local = estado.first['estado_local']?.toString();
    if (local != 'nuevo' && local != 'rechazado') {
      return;
    }
    await transaccion(base, () async {
      if (local == 'nuevo') {
        final lineas = await base.consultar(
          'SELECT orden_compra_detalle_id, cantidad_conforme FROM recepcion_detalles WHERE recepcion_local_id = ?',
          [localId],
        );
        for (final linea in lineas) {
          final detalle = linea['orden_compra_detalle_id'];
          if (detalle == null) {
            continue;
          }
          await _sumar(
            base,
            detalle is int ? detalle : int.parse(detalle.toString()),
            -Decimal.parse(linea['cantidad_conforme'].toString()),
          );
        }
        await base.ejecutar(
          "DELETE FROM outbox WHERE local_id = ? AND tipo = 'RegistrarRecepcion' AND estado = 'pendiente'",
          [localId],
        );
      }
      await base.ejecutar(
        'DELETE FROM recepcion_detalles WHERE recepcion_local_id = ?',
        [localId],
      );
      await base.ejecutar('DELETE FROM recepciones WHERE local_id = ?', [
        localId,
      ]);
    });
    if (pendientes != null) {
      final fotos = await pendientes.listarAdjuntos();
      for (final foto in fotos.where((item) => item.idCliente == localId)) {
        final archivo = File(foto.rutaLocal);
        if (await archivo.exists()) {
          await archivo.delete();
        }
        await pendientes.borrarAdjunto(localId);
      }
    }
  }

  Future<void> _sumar(BaseLocal base, int detalleId, Decimal delta) async {
    final filas = await base.consultar(
      'SELECT recibido_local FROM orden_compra_detalles WHERE id = ?',
      [detalleId],
    );
    if (filas.isEmpty) {
      return;
    }
    final actual =
        Decimal.parse(filas.first['recibido_local'].toString()) + delta;
    final texto = actual < Decimal.zero ? '0' : actual.toString();
    await base.ejecutar(
      'UPDATE orden_compra_detalles SET recibido_local = ? WHERE id = ?',
      [texto, detalleId],
    );
  }

  String _extension(String ruta) {
    final punto = ruta.lastIndexOf('.');
    if (punto < 0) {
      return 'jpg';
    }
    final ext = ruta.substring(punto + 1).toLowerCase();
    return ext.isEmpty ? 'jpg' : ext;
  }
}
