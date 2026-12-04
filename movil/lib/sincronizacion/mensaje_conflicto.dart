import 'dart:convert';

import '../core/db/base_local.dart';
import '../core/errores/mensajes.dart';
import 'modelos.dart';

const etiquetaItemVersionAnterior = 'Ítem de versión anterior';

bool itemPresupuestoFueraDePaquete({
  required int? presupuestoItemId,
  required Iterable<int> idsEnPaquete,
}) =>
    presupuestoItemId != null &&
    idsEnPaquete.isNotEmpty &&
    !idsEnPaquete.contains(presupuestoItemId);

/// Mensaje en Pendientes cuando el servidor ya reasignó la línea al presupuesto vigente.
String mensajeConflictoLinea({
  required FilaColaMensaje fila,
  required ResultadoOperacion resultado,
  int? presupuestoItemIdLocal,
}) {
  if (resultado.estado != 'Conflicto') {
    return resultado.mensaje ?? '';
  }
  if (!_esEdicionOEliminacionLinea(fila.tipo)) {
    return resultado.mensaje ?? Mensajes.conflictoLinea;
  }
  if (conflictoPorReasignacionPresupuesto(
    tipo: fila.tipo,
    payloadJson: fila.payloadJson,
    lineaServidor: resultado.lineaServidor,
    presupuestoItemIdLocal: presupuestoItemIdLocal,
  )) {
    return Mensajes.conflictoReasignacionPresupuesto;
  }
  return resultado.mensaje ?? Mensajes.conflictoLinea;
}

Future<int?> presupuestoItemIdLocal(BaseLocal base, String? localId) async {
  if (localId == null) {
    return null;
  }
  final filas = await base.consultar(
    'SELECT presupuesto_item_id FROM acta_detalles WHERE local_id = ?',
    [localId],
  );
  if (filas.isEmpty) {
    return null;
  }
  return _enteroOpcional(filas.first['presupuesto_item_id']);
}

bool conflictoPorReasignacionPresupuesto({
  required String tipo,
  required String payloadJson,
  required Map<String, Object?>? lineaServidor,
  int? presupuestoItemIdLocal,
}) {
  if (!_esEdicionOEliminacionLinea(tipo) || lineaServidor == null) {
    return false;
  }
  final idServidor = _enteroOpcional(lineaServidor['presupuestoItemId']);
  if (idServidor == null) {
    return false;
  }
  final idEnviado =
      _presupuestoItemIdEnPayload(tipo, payloadJson) ?? presupuestoItemIdLocal;
  return idEnviado != null && idEnviado != idServidor;
}

bool _esEdicionOEliminacionLinea(String tipo) =>
    tipo == 'EditarLinea' || tipo == 'EliminarLinea';

int? _presupuestoItemIdEnPayload(String tipo, String payloadJson) {
  if (tipo != 'EditarLinea') {
    return null;
  }
  final mapa = jsonDecode(payloadJson) as Map<String, Object?>;
  final linea = mapa['linea'];
  if (linea is! Map) {
    return null;
  }
  return _enteroOpcional(linea['presupuestoItemId']);
}

int? _enteroOpcional(Object? valor) {
  if (valor == null) {
    return null;
  }
  if (valor is int) {
    return valor;
  }
  return int.tryParse(valor.toString());
}

/// Datos mínimos de una fila de cola para resolver el mensaje de conflicto.
class FilaColaMensaje {
  const FilaColaMensaje({
    required this.tipo,
    required this.payloadJson,
    this.localId,
  });

  final String tipo;
  final String payloadJson;
  final String? localId;
}
