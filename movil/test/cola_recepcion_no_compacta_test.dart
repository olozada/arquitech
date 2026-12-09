import 'dart:io';

import 'package:arquitectos_movil/sincronizacion/cola_movil.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:sqflite_common_ffi/sqflite_ffi.dart';
import 'package:uuid/uuid.dart';

import 'soporte.dart';

void main() {
  setUpAll(() {
    sqfliteFfiInit();
    databaseFactory = databaseFactoryFfi;
  });

  test('dos recepciones quedan como dos operaciones', () async {
    final carpeta = await carpetaPrueba('cola-recepcion');
    addTearDown(() => borrarCarpeta(carpeta));
    final ruta = '${carpeta.path}${Platform.pathSeparator}local.sqlite';
    final base = await baseConEsquema(ruta);
    final cola = ColaMovil(uuid: const Uuid());
    final creada = DateTime.utc(2026, 12, 7, 16);

    await cola.encolarRecepcion(
      base: base,
      idCliente: 'rec-1',
      recepcion: {'idCliente': 'rec-1', 'numeroSoporte': 'REM-1'},
      creadaEn: creada,
    );
    await cola.encolarRecepcion(
      base: base,
      idCliente: 'rec-2',
      recepcion: {'idCliente': 'rec-2', 'numeroSoporte': 'REM-2'},
      creadaEn: creada.add(const Duration(minutes: 1)),
    );

    final filas = await base.consultar(
      'SELECT tipo, local_id, payload_json FROM outbox ORDER BY secuencia',
    );
    expect(filas, hasLength(2));
    expect(filas.every((fila) => fila['tipo'] == 'RegistrarRecepcion'), isTrue);
    expect(filas[0]['local_id'], 'rec-1');
    expect(filas[1]['local_id'], 'rec-2');
    expect(filas[0]['payload_json'], contains('REM-1'));
    expect(filas[0]['payload_json'], isNot(contains('REM-2')));
    expect(filas[1]['payload_json'], contains('REM-2'));
    await base.cerrar();
  });
}
