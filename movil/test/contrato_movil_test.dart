import 'dart:convert';
import 'dart:io';

import 'package:arquitectos_movil/funciones/presupuestos/presupuesto_modelos.dart';
import 'package:arquitectos_movil/sincronizacion/modelos.dart';
import 'package:flutter_test/flutter_test.dart';

File _contrato(String nombre) {
  final raiz = Directory.current.parent;
  return File(
    '${raiz.path}${Platform.pathSeparator}contratos${Platform.pathSeparator}movil${Platform.pathSeparator}v4${Platform.pathSeparator}$nombre',
  );
}

void main() {
  test('respuesta agregar línea v4 declara aprobado nulo', () {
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

  test('solicitud agregar línea v4 se interpreta sin aprobado', () {
    final mapa = jsonDecode(
      _contrato('sincronizar-solicitud-agregar-linea.json').readAsStringSync(),
    ) as Map<String, Object?>;
    expect(mapa['versionEsquema'], 4);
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

  test('respuesta editar línea v4 declara aprobado nulo', () {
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

  test('solicitud editar línea v4 se interpreta con lineaId', () {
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
    expect(linea.justificacionPrecio, 'El proveedor subió el precio');
    expect(
      linea.aJson()['justificacionPrecio'],
      'El proveedor subió el precio',
    );
  });

  test('el esquema v4 del móvil coincide con el del backend', () {
    String normalizar(String texto) => texto.replaceAll('\r\n', '\n');
    final movil = normalizar(
      File('assets/esquema_movil_v4.sql').readAsStringSync(),
    );
    final backend = normalizar(
      File(
        '..${Platform.pathSeparator}backend${Platform.pathSeparator}src${Platform.pathSeparator}Arquitectos.Infrastructure${Platform.pathSeparator}Movil${Platform.pathSeparator}esquema_movil_v4.sql',
      ).readAsStringSync(),
    );
    expect(movil, backend);
    expect(movil, contains('CREATE TABLE referencias_precio'));
    expect(movil, contains('justificacion_precio TEXT'));
    expect(movil, contains('no_presupuestado INTEGER NOT NULL DEFAULT 0'));
    expect(movil, contains('motivo_no_presupuestado TEXT'));
    expect(
      movil,
      contains(
        'CREATE TABLE obras_con_presupuesto (construccion_id INTEGER PRIMARY KEY)',
      ),
    );
  });

  test('la solicitud agregar línea v4 lleva la justificación', () {
    final mapa = jsonDecode(
      _contrato('sincronizar-solicitud-agregar-linea.json').readAsStringSync(),
    ) as Map<String, Object?>;
    final operacion = Map<String, Object?>.from(
      (mapa['operaciones'] as List).single as Map,
    );
    final linea = LineaSincronizacion.desdeJson(
      Map<String, Object?>.from(operacion['linea']! as Map),
    );
    expect(linea.justificacionPrecio, 'El proveedor subió el precio');
    final salida = OperacionSalida(
      idOperacion: operacion['idOperacion'] as String,
      secuencia: operacion['secuencia'] as int,
      tipo: operacion['tipo'] as String,
      numeroActa: operacion['numeroActa'] as int,
      creadaEn: operacion['creadaEn'] as String,
      idCliente: operacion['idCliente'] as String?,
      linea: linea,
    );
    final enviada = Map<String, Object?>.from(
      salida.aSolicitud()['linea']! as Map,
    );
    expect(enviada['justificacionPrecio'], 'El proveedor subió el precio');
  });

  test('las líneas v4 llevan noPresupuestado y el motivo', () {
    void comprobar(String nombre) {
      final mapa = jsonDecode(
        _contrato(nombre).readAsStringSync(),
      ) as Map<String, Object?>;
      final operacion = Map<String, Object?>.from(
        (mapa['operaciones'] as List).single as Map,
      );
      final linea = LineaSincronizacion.desdeJson(
        Map<String, Object?>.from(operacion['linea']! as Map),
      );
      expect(linea.noPresupuestado, isTrue);
      expect(linea.motivoNoPresupuestado, 'No estaba en el presupuesto');
      final enviada = linea.aJson();
      expect(enviada['noPresupuestado'], isTrue);
      expect(enviada['motivoNoPresupuestado'], 'No estaba en el presupuesto');
    }

    comprobar('sincronizar-solicitud-agregar-linea.json');
    comprobar('sincronizar-solicitud-editar-linea.json');

    final sinMarca = LineaSincronizacion.desdeJson(const {
      'construccionId': 1,
      'conceptoId': 2,
      'cantidad': '1',
      'precio': '10',
      'descripcion': 'Vieja',
    });
    expect(sinMarca.noPresupuestado, isFalse);
    expect(sinMarca.motivoNoPresupuestado, isNull);
    expect(sinMarca.aJson()['noPresupuestado'], isFalse);
    expect(sinMarca.aJson().containsKey('motivoNoPresupuestado'), isFalse);
  });

  test('seguimiento v4 lee materialRecibido sin sumarlo al ejecutado', () {
    final seguimiento = SeguimientoPresupuestoVista.desdeJson(
      _contrato('seguimiento-presupuesto.json').readAsStringSync(),
    );
    expect(seguimiento.ejecutado, 0);
    expect(seguimiento.totalEjecutadoVisible, 0);
    expect(seguimiento.materialRecibido, 70);
    expect(seguimiento.items.single.materialRecibido, 40);
    expect(seguimiento.acumuladoMensual, isEmpty);
  });
}
