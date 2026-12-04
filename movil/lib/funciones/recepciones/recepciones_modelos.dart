import 'package:decimal/decimal.dart';

import '../../core/errores/mensajes.dart';

class OrdenPendiente {
  const OrdenPendiente({
    required this.id,
    required this.numeroTexto,
    required this.proveedor,
    required this.construccionId,
    required this.construccion,
    required this.fecha,
    this.fechaEntrega,
    required this.estado,
    required this.porcentaje,
    required this.pendienteEnvio,
    required this.saldo,
  });

  final int id;
  final String numeroTexto;
  final String proveedor;
  final int construccionId;
  final String construccion;
  final String fecha;
  final String? fechaEntrega;
  final int estado;
  final int porcentaje;
  final bool pendienteEnvio;
  final Decimal saldo;
}

class LineaOrden {
  const LineaOrden({
    required this.id,
    required this.ordenCompraId,
    required this.insumoId,
    required this.descripcion,
    this.unidad,
    required this.cantidad,
    required this.recibidoConforme,
    required this.recibidoLocal,
  });

  final int id;
  final int ordenCompraId;
  final int insumoId;
  final String descripcion;
  final String? unidad;
  final Decimal cantidad;
  final Decimal recibidoConforme;
  final Decimal recibidoLocal;

  Decimal get recibido => recibidoConforme + recibidoLocal;

  Decimal get saldo {
    final resta = cantidad - recibido;
    return resta < Decimal.zero ? Decimal.zero : resta;
  }
}

class RecepcionLocal {
  const RecepcionLocal({
    required this.localId,
    this.id,
    required this.ordenCompraId,
    required this.tipoSoporte,
    required this.numeroSoporte,
    required this.fechaSoporte,
    this.observacion,
    required this.fechaRegistro,
    required this.estadoLocal,
    required this.lineas,
  });

  final String localId;
  final int? id;
  final int ordenCompraId;
  final int tipoSoporte;
  final String numeroSoporte;
  final String fechaSoporte;
  final String? observacion;
  final String fechaRegistro;
  final String estadoLocal;
  final List<LineaRecepcion> lineas;

  bool get puedeDescartar =>
      estadoLocal == 'nuevo' || estadoLocal == 'rechazado';
}

class LineaRecepcion {
  const LineaRecepcion({
    this.ordenCompraDetalleId,
    required this.insumoId,
    required this.descripcion,
    required this.cantidadConforme,
    required this.cantidadRechazada,
    required this.motivoRechazo,
    this.observacion,
  });

  final int? ordenCompraDetalleId;
  final int insumoId;
  final String descripcion;
  final Decimal cantidadConforme;
  final Decimal cantidadRechazada;
  final int motivoRechazo;
  final String? observacion;

  Map<String, Object?> aJson() => {
    if (ordenCompraDetalleId != null)
      'ordenCompraDetalleId': ordenCompraDetalleId,
    'insumoId': insumoId,
    'cantidadConforme': cantidadConforme.toString(),
    'cantidadRechazada': cantidadRechazada.toString(),
    'motivoRechazo': motivoRechazo,
    if (observacion != null && observacion!.trim().isNotEmpty)
      'observacion': observacion!.trim(),
  };
}

class InsumoRecepcion {
  const InsumoRecepcion({
    required this.id,
    required this.descripcion,
    this.unidad,
  });

  final int id;
  final String descripcion;
  final String? unidad;
}

const motivosRechazo = <int, String>{
  1: 'Daño',
  2: 'Faltante',
  3: 'No corresponde',
  4: 'Otro',
};

String? validarRecepcion({
  required String numeroSoporte,
  required DateTime fechaSoporte,
  required DateTime hoy,
  required List<LineaRecepcion> lineas,
}) {
  final numero = numeroSoporte.trim();
  if (numero.isEmpty) {
    return Mensajes.soporteNumero;
  }
  if (numero.length > 40) {
    return Mensajes.soporteLargo;
  }
  final dia = DateTime(fechaSoporte.year, fechaSoporte.month, fechaSoporte.day);
  final limite = DateTime(hoy.year, hoy.month, hoy.day);
  if (dia.isAfter(limite)) {
    return Mensajes.soporteFecha;
  }
  if (lineas.isEmpty) {
    return Mensajes.recepcionVacia;
  }
  for (final linea in lineas) {
    if (linea.cantidadConforme < Decimal.zero ||
        linea.cantidadRechazada < Decimal.zero) {
      return Mensajes.cantidadesNegativas;
    }
    if (linea.cantidadConforme + linea.cantidadRechazada <= Decimal.zero) {
      return Mensajes.cantidadLinea;
    }
    if (linea.cantidadRechazada > Decimal.zero && linea.motivoRechazo == 0) {
      return Mensajes.motivoRechazo;
    }
  }
  return null;
}

int porcentajeRecibido(Iterable<LineaOrden> lineas) {
  var pedido = Decimal.zero;
  var recibido = Decimal.zero;
  for (final linea in lineas) {
    pedido += linea.cantidad;
    recibido += linea.recibido;
  }
  if (pedido <= Decimal.zero) {
    return 0;
  }
  final valor = ((recibido.toDouble() / pedido.toDouble()) * 100).round();
  if (valor < 0) {
    return 0;
  }
  return valor > 100 ? 100 : valor;
}
