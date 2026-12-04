import 'package:arquitectos_movil/core/actas/referencia_precio.dart';
import 'package:decimal/decimal.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  final referencia = ReferenciaLocal(
    referencia: Decimal.parse('80'),
    umbralPct: Decimal.parse('10'),
  );

  test('el porcentaje se redondea a un decimal lejos de cero', () {
    expect(
      porcentajeSobreReferencia(Decimal.parse('100'), Decimal.parse('80')),
      Decimal.parse('25.0'),
    );
    expect(
      porcentajeSobreReferencia(Decimal.parse('101.25'), Decimal.parse('100')),
      Decimal.parse('1.3'),
    );
    expect(
      porcentajeSobreReferencia(Decimal.parse('110.05'), Decimal.parse('100')),
      Decimal.parse('10.1'),
    );
    expect(textoPorcentaje(Decimal.parse('25')), '25,0');
    expect(textoPorcentaje(Decimal.parse('1.3')), '1,3');
  });

  test('supera el umbral solo si el precio queda por encima', () {
    final sobre = evaluarReferencia(precioTexto: '100', referencia: referencia);
    final enLimite = evaluarReferencia(
      precioTexto: '88',
      referencia: referencia,
    );
    final justo = evaluarReferencia(
      precioTexto: '88.01',
      referencia: referencia,
    );

    expect(sobre!.supera, isTrue);
    expect(sobre.textoReferencia, r'Ref. $80,00');
    expect(sobre.textoSupera, 'Supera la referencia en 25,0 %');
    expect(enLimite!.supera, isFalse);
    expect(enLimite.textoSupera, isNull);
    expect(justo!.supera, isTrue);
    expect(
      precioSuperaReferencia(
        Decimal.parse('88.00'),
        Decimal.parse('80'),
        Decimal.parse('10'),
      ),
      isFalse,
    );
  });

  test('sin referencia no exige justificación', () {
    expect(evaluarReferencia(precioTexto: '100', referencia: null), isNull);
    expect(
      evaluarReferencia(
        precioTexto: '100',
        referencia: ReferenciaLocal(
          referencia: Decimal.zero,
          umbralPct: Decimal.parse('10'),
        ),
      ),
      isNull,
    );
    expect(
      evaluarReferencia(precioTexto: '', referencia: referencia)!.supera,
      isFalse,
    );
    expect(errorJustificacionPrecio(null, ''), isNull);
    expect(
      errorJustificacionPrecio(
        evaluarReferencia(precioTexto: '88', referencia: referencia),
        '',
      ),
      isNull,
    );

    final sobre = evaluarReferencia(precioTexto: '100', referencia: referencia);
    expect(errorJustificacionPrecio(sobre, 'corta'), isNotNull);
    expect(
      errorJustificacionPrecio(sobre, 'El proveedor subió el precio'),
      isNull,
    );
    expect(
      errorJustificacionPrecio(sobre, 'x' * 301),
      'La justificación no puede superar 300 caracteres.',
    );
  });
}
