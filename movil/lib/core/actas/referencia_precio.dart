import 'package:decimal/decimal.dart';

import '../decimal/dinero.dart';
import '../errores/mensajes.dart';

/// Referencia y umbral que viajan en `referencias_precio`. Sin desglose.
class ReferenciaLocal {
  const ReferenciaLocal({required this.referencia, required this.umbralPct});

  final Decimal referencia;
  final Decimal umbralPct;
}

class EvaluacionReferencia {
  const EvaluacionReferencia({
    required this.referencia,
    required this.umbralPct,
    required this.supera,
    this.porcentaje,
  });

  final Decimal referencia;
  final Decimal umbralPct;
  final bool supera;
  final Decimal? porcentaje;

  String get textoReferencia => 'Ref. ${textoMoneda(referencia)}';

  String? get textoSupera =>
      porcentaje == null ? null : avisoSuperaReferencia(porcentaje!);
}

const minimoJustificacionPrecio = 10;
const maximoJustificacionPrecio = 300;

/// Igual que `CalculoReferenciaPrecio`: precio a 2 decimales y el porcentaje
/// a 1, ambos con redondeo lejos de cero. Sin referencia, o si no es positiva,
/// no hay aviso.
EvaluacionReferencia? evaluarReferencia({
  required String precioTexto,
  required ReferenciaLocal? referencia,
}) {
  if (referencia == null || referencia.referencia <= Decimal.zero) {
    return null;
  }
  final crudo = Decimal.tryParse(precioTexto.trim().replaceAll(',', '.'));
  final precio = crudo == null ? null : redondearLejosDeCero(crudo, 2);
  final supera =
      precio != null &&
      precioSuperaReferencia(
        precio,
        referencia.referencia,
        referencia.umbralPct,
      );
  return EvaluacionReferencia(
    referencia: referencia.referencia,
    umbralPct: referencia.umbralPct,
    supera: supera,
    porcentaje: supera
        ? porcentajeSobreReferencia(precio, referencia.referencia)
        : null,
  );
}

/// `precio > referencia × (1 + umbralPct/100)`, con el precio ya a 2 decimales.
bool precioSuperaReferencia(
  Decimal precio,
  Decimal referencia,
  Decimal umbralPct,
) {
  if (referencia <= Decimal.zero) {
    return false;
  }
  final redondeado = redondearLejosDeCero(precio, 2);
  return redondeado * Decimal.fromInt(100) >
      referencia * (Decimal.fromInt(100) + umbralPct);
}

/// `(precio - referencia) / referencia × 100`, a 1 decimal, lejos de cero.
Decimal porcentajeSobreReferencia(Decimal precio, Decimal referencia) {
  final racional = ((precio - referencia) * Decimal.fromInt(100)) / referencia;
  final amplio = racional.hasFinitePrecision
      ? racional.toDecimal()
      : racional.toDecimal(scaleOnInfinitePrecision: 20);
  return redondearLejosDeCero(amplio, 1);
}

String? errorJustificacionPrecio(
  EvaluacionReferencia? evaluacion,
  String texto,
) {
  final limpio = texto.trim();
  if (limpio.length > maximoJustificacionPrecio) {
    return Mensajes.justificacionLarga;
  }
  if (evaluacion == null || !evaluacion.supera) {
    return null;
  }
  if (limpio.length < minimoJustificacionPrecio) {
    return mensajeJustificacionPrecio(evaluacion.porcentaje!);
  }
  return null;
}

String mensajeJustificacionPrecio(Decimal porcentaje) =>
    'El precio supera la referencia en ${textoPorcentaje(porcentaje)} %. Indique la justificación.';

String avisoSuperaReferencia(Decimal porcentaje) =>
    'Supera la referencia en ${textoPorcentaje(porcentaje)} %';

String textoMoneda(Decimal valor) {
  final redondeado = redondearLejosDeCero(valor, 2);
  final negativo = redondeado < Decimal.zero;
  final partes = redondeado.abs().toString().split('.');
  final entera = partes[0];
  final fraccion = (partes.length > 1 ? partes[1] : '').padRight(2, '0');
  final buffer = StringBuffer();
  for (var i = 0; i < entera.length; i++) {
    if (i > 0 && (entera.length - i) % 3 == 0) {
      buffer.write('.');
    }
    buffer.write(entera[i]);
  }
  return '${negativo ? '-' : ''}\$$buffer,${fraccion.substring(0, 2)}';
}

String textoPorcentaje(Decimal valor) {
  final redondeado = redondearLejosDeCero(valor, 1);
  final partes = redondeado.toString().split('.');
  final fraccion = (partes.length > 1 ? partes[1] : '').padRight(1, '0');
  return '${partes[0]},${fraccion.substring(0, 1)}';
}
