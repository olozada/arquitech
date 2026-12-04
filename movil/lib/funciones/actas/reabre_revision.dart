import 'package:decimal/decimal.dart';

import '../../core/decimal/dinero.dart';
import '../../sincronizacion/modelos.dart';

int? _idNullable(int? id) => id != null && id > 0 ? id : null;

bool cambiaValorLineaActa({
  required int construccionId,
  required int conceptoId,
  required int? unidadMedidaId,
  required int? insumoId,
  required int? presupuestoItemId,
  required Decimal cantidad,
  required Decimal precio,
  required LineaSincronizacion siguiente,
}) {
  final cantidadNueva = redondearLejosDeCero(
    Decimal.parse(siguiente.cantidad),
    4,
  );
  final precioNuevo = redondearLejosDeCero(Decimal.parse(siguiente.precio), 2);
  return construccionId != siguiente.construccionId ||
      conceptoId != siguiente.conceptoId ||
      _idNullable(unidadMedidaId) != _idNullable(siguiente.unidadMedidaId) ||
      _idNullable(insumoId) != _idNullable(siguiente.insumoId) ||
      _idNullable(presupuestoItemId) !=
          _idNullable(siguiente.presupuestoItemId) ||
      cantidad != cantidadNueva ||
      precio != precioNuevo;
}

/// Igual que la web (`estadoRevision.reabreRevision`) y el servidor (`CambiaValor`).
bool reabreRevision({
  required bool? aprobado,
  required int construccionId,
  required int conceptoId,
  required int? unidadMedidaId,
  required int? insumoId,
  required int? presupuestoItemId,
  required Decimal cantidad,
  required Decimal precio,
  required LineaSincronizacion siguiente,
}) {
  if (aprobado == null) {
    return false;
  }
  return cambiaValorLineaActa(
    construccionId: construccionId,
    conceptoId: conceptoId,
    unidadMedidaId: unidadMedidaId,
    insumoId: insumoId,
    presupuestoItemId: presupuestoItemId,
    cantidad: cantidad,
    precio: precio,
    siguiente: siguiente,
  );
}

bool? aprobadoDesdeSql(Object? valor) {
  if (valor == null) {
    return null;
  }
  return (valor is int ? valor : int.parse(valor.toString())) == 1;
}
