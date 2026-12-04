import 'package:decimal/decimal.dart';

import '../../funciones/recepciones/recepciones_modelos.dart';
import 'base_local.dart';

class ConsultasCompras {
  ConsultasCompras(this.base);

  final BaseLocal base;

  Future<List<OrdenPendiente>> listarOrdenes({String texto = ''}) async {
    final filas = await base.consultar('''
SELECT o.id, o.numero_texto, o.proveedor, o.construccion_id, c.descripcion AS obra,
       o.fecha, o.fecha_entrega, o.estado
FROM ordenes_compra o
JOIN construcciones c ON c.id = o.construccion_id
ORDER BY c.descripcion, o.numero
''');
    final consulta = texto.trim().toLowerCase();
    final ordenes = <OrdenPendiente>[];
    for (final fila in filas) {
      final numero = fila['numero_texto']?.toString() ?? '';
      final proveedor = fila['proveedor']?.toString() ?? '';
      if (consulta.isNotEmpty &&
          !numero.toLowerCase().contains(consulta) &&
          !proveedor.toLowerCase().contains(consulta)) {
        continue;
      }
      final id = _entero(fila['id']);
      final lineas = await lineasDe(id);
      final pendientes = await base.consultar(
        "SELECT COUNT(*) AS total FROM recepciones WHERE orden_compra_id = ? AND estado_local = 'nuevo'",
        [id],
      );
      final saldo = lineas.fold(
        Decimal.zero,
        (suma, linea) => suma + linea.saldo,
      );
      ordenes.add(
        OrdenPendiente(
          id: id,
          numeroTexto: numero,
          proveedor: proveedor,
          construccionId: _entero(fila['construccion_id']),
          construccion: fila['obra']?.toString() ?? '',
          fecha: fila['fecha']?.toString() ?? '',
          fechaEntrega: fila['fecha_entrega']?.toString(),
          estado: _entero(fila['estado']),
          porcentaje: porcentajeRecibido(lineas),
          pendienteEnvio: _entero(pendientes.first['total']) > 0,
          saldo: saldo,
        ),
      );
    }
    return ordenes;
  }

  Future<OrdenPendiente?> orden(int id) async {
    final todas = await listarOrdenes();
    for (final item in todas) {
      if (item.id == id) {
        return item;
      }
    }
    return null;
  }

  Future<List<LineaOrden>> lineasDe(int ordenId) async {
    final filas = await base.consultar(
      '''
SELECT id, orden_compra_id, insumo_id, descripcion, unidad, cantidad, recibido_conforme, recibido_local
FROM orden_compra_detalles WHERE orden_compra_id = ? ORDER BY id
''',
      [ordenId],
    );
    return filas
        .map(
          (fila) => LineaOrden(
            id: _entero(fila['id']),
            ordenCompraId: _entero(fila['orden_compra_id']),
            insumoId: _entero(fila['insumo_id']),
            descripcion: fila['descripcion']?.toString() ?? '',
            unidad: fila['unidad']?.toString(),
            cantidad: Decimal.parse(fila['cantidad'].toString()),
            recibidoConforme: Decimal.parse(
              fila['recibido_conforme'].toString(),
            ),
            recibidoLocal: Decimal.parse(fila['recibido_local'].toString()),
          ),
        )
        .toList();
  }

  Future<List<RecepcionLocal>> recepcionesDe(int ordenId) async {
    final filas = await base.consultar(
      '''
SELECT local_id, id, orden_compra_id, tipo_soporte, numero_soporte, fecha_soporte,
       observacion, fecha_registro, estado_local
FROM recepciones WHERE orden_compra_id = ? ORDER BY fecha_registro
''',
      [ordenId],
    );
    final lista = <RecepcionLocal>[];
    for (final fila in filas) {
      final localId = fila['local_id']?.toString() ?? '';
      final detalles = await base.consultar(
        '''
SELECT orden_compra_detalle_id, insumo_id, descripcion, cantidad_conforme, cantidad_rechazada, motivo_rechazo, observacion
FROM recepcion_detalles WHERE recepcion_local_id = ?
''',
        [localId],
      );
      lista.add(
        RecepcionLocal(
          localId: localId,
          id: fila['id'] == null ? null : _entero(fila['id']),
          ordenCompraId: _entero(fila['orden_compra_id']),
          tipoSoporte: _entero(fila['tipo_soporte']),
          numeroSoporte: fila['numero_soporte']?.toString() ?? '',
          fechaSoporte: fila['fecha_soporte']?.toString() ?? '',
          observacion: fila['observacion']?.toString(),
          fechaRegistro: fila['fecha_registro']?.toString() ?? '',
          estadoLocal: fila['estado_local']?.toString() ?? 'sincronizado',
          lineas: detalles
              .map(
                (detalle) => LineaRecepcion(
                  ordenCompraDetalleId:
                      detalle['orden_compra_detalle_id'] == null
                      ? null
                      : _entero(detalle['orden_compra_detalle_id']),
                  insumoId: _entero(detalle['insumo_id']),
                  descripcion: detalle['descripcion']?.toString() ?? '',
                  cantidadConforme: Decimal.parse(
                    detalle['cantidad_conforme'].toString(),
                  ),
                  cantidadRechazada: Decimal.parse(
                    detalle['cantidad_rechazada'].toString(),
                  ),
                  motivoRechazo: _entero(detalle['motivo_rechazo']),
                  observacion: detalle['observacion']?.toString(),
                ),
              )
              .toList(),
        ),
      );
    }
    return lista;
  }

  Future<List<InsumoRecepcion>> insumos() async {
    final filas = await base.consultar(
      'SELECT id, descripcion, unidad FROM insumos ORDER BY descripcion',
    );
    return filas
        .map(
          (fila) => InsumoRecepcion(
            id: _entero(fila['id']),
            descripcion: fila['descripcion']?.toString() ?? '',
            unidad: fila['unidad']?.toString(),
          ),
        )
        .toList();
  }

  int _entero(Object? valor) =>
      valor is int ? valor : int.parse(valor.toString());
}
