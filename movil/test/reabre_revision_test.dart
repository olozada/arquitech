import 'package:arquitectos_movil/funciones/actas/reabre_revision.dart';
import 'package:arquitectos_movil/sincronizacion/modelos.dart';
import 'package:decimal/decimal.dart';
import 'package:flutter_test/flutter_test.dart';

import 'package:arquitectos_movil/core/decimal/dinero.dart';

void main() {
  const aprobada = LineaSincronizacion(
    construccionId: 7,
    conceptoId: 1,
    unidadMedidaId: 1,
    cantidad: '2.0000',
    precio: '100.00',
    descripcion: 'Línea',
  );

  test('cambia el precio reabre; igual no', () {
    expect(
      reabreRevision(
        aprobado: true,
        construccionId: 7,
        conceptoId: 1,
        unidadMedidaId: 1,
        insumoId: null,
        presupuestoItemId: null,
        cantidad: redondearLejosDeCero(Decimal.parse('2.0000'), 4),
        precio: redondearLejosDeCero(Decimal.parse('100.00'), 2),
        siguiente: const LineaSincronizacion(
          construccionId: 7,
          conceptoId: 1,
          unidadMedidaId: 1,
          cantidad: '2.0000',
          precio: '150.00',
          descripcion: 'Línea',
        ),
      ),
      isTrue,
    );
    expect(
      reabreRevision(
        aprobado: true,
        construccionId: 7,
        conceptoId: 1,
        unidadMedidaId: 1,
        insumoId: null,
        presupuestoItemId: null,
        cantidad: redondearLejosDeCero(Decimal.parse('2.0000'), 4),
        precio: redondearLejosDeCero(Decimal.parse('100.00'), 2),
        siguiente: aprobada,
      ),
      isFalse,
    );
  });

  test('pendiente o rechazada con cambio de valor', () {
    expect(
      reabreRevision(
        aprobado: null,
        construccionId: 7,
        conceptoId: 1,
        unidadMedidaId: null,
        insumoId: null,
        presupuestoItemId: null,
        cantidad: redondearLejosDeCero(Decimal.parse('1.0000'), 4),
        precio: redondearLejosDeCero(Decimal.parse('10.00'), 2),
        siguiente: const LineaSincronizacion(
          construccionId: 7,
          conceptoId: 1,
          cantidad: '4.0000',
          precio: '10.00',
          descripcion: 'x',
        ),
      ),
      isFalse,
    );
    expect(
      reabreRevision(
        aprobado: false,
        construccionId: 7,
        conceptoId: 1,
        unidadMedidaId: null,
        insumoId: null,
        presupuestoItemId: null,
        cantidad: redondearLejosDeCero(Decimal.parse('1.0000'), 4),
        precio: redondearLejosDeCero(Decimal.parse('10.00'), 2),
        siguiente: const LineaSincronizacion(
          construccionId: 7,
          conceptoId: 1,
          cantidad: '4.0000',
          precio: '10.00',
          descripcion: 'x',
        ),
      ),
      isTrue,
    );
  });
}
