import 'dart:convert';
import 'dart:io';

import 'package:arquitectos_movil/sincronizacion/modelos.dart';
import 'package:flutter_test/flutter_test.dart';

File _contrato(String nombre) {
  final raiz = Directory.current.parent;
  return File(
    '${raiz.path}${Platform.pathSeparator}contratos${Platform.pathSeparator}movil${Platform.pathSeparator}v3${Platform.pathSeparator}$nombre',
  );
}

void main() {
  test('respuesta agregar línea v3 declara aprobado nulo', () {
    final mapa = jsonDecode(
      _contrato('sincronizar-respuesta-agregar-linea-aplicada.json')
          .readAsStringSync(),
    ) as Map<String, Object?>;
    final resultados = mapa['resultados'] as List;
    final resultado = Map<String, Object?>.from(resultados.single as Map);
    expect(resultado.containsKey('aprobado'), isTrue);
    expect(resultado['aprobado'], isNull);

    final operacion = ResultadoOperacion.desdeJson(resultado);
    expect(operacion.estado, 'Aplicada');
    expect(operacion.aprobado, isNull);
  });

  test('solicitud agregar línea v3 se interpreta sin aprobado', () {
    final mapa = jsonDecode(
      _contrato('sincronizar-solicitud-agregar-linea.json').readAsStringSync(),
    ) as Map<String, Object?>;
    expect(mapa['versionEsquema'], 3);
    final operaciones = mapa['operaciones'] as List;
    final operacion = Map<String, Object?>.from(operaciones.single as Map);
    expect(operacion['tipo'], 'AgregarLinea');
    expect(operacion.containsKey('aprobado'), isFalse);
    final salida = OperacionSalida(
      idOperacion: operacion['idOperacion'] as String,
      secuencia: operacion['secuencia'] as int,
      tipo: operacion['tipo'] as String,
      numeroActa: operacion['numeroActa'] as int,
      creadaEn: operacion['creadaEn'] as String,
      idCliente: operacion['idCliente'] as String?,
      linea: LineaSincronizacion.desdeJson(
        Map<String, Object?>.from(operacion['linea']! as Map),
      ),
    );
    expect(salida.aSolicitud().containsKey('aprobado'), isFalse);
  });

  test('respuesta editar línea v3 declara aprobado nulo', () {
    final mapa = jsonDecode(
      _contrato('sincronizar-respuesta-editar-linea-aplicada.json')
          .readAsStringSync(),
    ) as Map<String, Object?>;
    final resultado = Map<String, Object?>.from(
      (mapa['resultados'] as List).single as Map,
    );
    expect(resultado['estado'], 'Aplicada');
    expect(resultado['aprobado'], isNull);
    expect(ResultadoOperacion.desdeJson(resultado).aprobado, isNull);
  });

  test('solicitud editar línea v3 se interpreta con lineaId', () {
    final mapa = jsonDecode(
      _contrato('sincronizar-solicitud-editar-linea.json').readAsStringSync(),
    ) as Map<String, Object?>;
    final operacion = Map<String, Object?>.from(
      (mapa['operaciones'] as List).single as Map,
    );
    expect(operacion['tipo'], 'EditarLinea');
    expect(operacion['lineaId'], 101);
    final linea = LineaSincronizacion.desdeJson(
      Map<String, Object?>.from(operacion['linea']! as Map),
    );
    expect(linea.precio, '25.00');
  });
}
