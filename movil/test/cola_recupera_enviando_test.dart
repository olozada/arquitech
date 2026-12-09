import 'dart:io';

import 'package:arquitectos_movil/app/controlador.dart';
import 'package:arquitectos_movil/core/seguridad/claves.dart';
import 'package:arquitectos_movil/sincronizacion/modelos.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:sqflite_common_ffi/sqflite_ffi.dart';

import 'soporte.dart';

void main() {
  setUpAll(() {
    sqfliteFfiInit();
    databaseFactory = databaseFactoryFfi;
  });

  test(
    'al iniciar, enviando vuelve a pendiente y la edición se compacta',
    () async {
      final carpeta = await carpetaPrueba('cola-iniciar');
      addTearDown(() => borrarCarpeta(carpeta));
      final origen = await Directory(
        '${carpeta.path}${Platform.pathSeparator}origen',
      ).create();
      final paquete = await paqueteDePrueba(origen);
      final dependencias = dependenciasPrueba(
        carpeta: carpeta,
        cliente: ClienteFalso(paquete),
      );
      final primero = ControladorAplicacion(dependencias);
      addTearDown(primero.dispose);

      await primero.iniciar();
      await primero.entrar('ana', 'Clave12345');
      await primero.agregarLinea(
        120,
        const LineaSincronizacion(
          construccionId: 7,
          conceptoId: 1,
          cantidad: '1.0000',
          precio: '100.00',
          descripcion: 'Inicial',
        ),
      );
      final base = await dependencias.repositorio.obtener(
        await dependencias.almacen.leer(Claves.sql),
      );
      await base.ejecutar("UPDATE outbox SET estado = 'enviando'");

      final segundo = ControladorAplicacion(dependencias);
      addTearDown(segundo.dispose);
      await segundo.iniciar();

      final recuperada = await base.consultar('SELECT estado FROM outbox');
      expect(recuperada.single['estado'], 'pendiente');

      final localId = (await base.consultar(
        "SELECT local_id FROM acta_detalles WHERE descripcion = 'Inicial'",
      )).first['local_id']!.toString();
      await segundo.editarLinea(
        120,
        localId,
        const LineaSincronizacion(
          construccionId: 7,
          conceptoId: 1,
          cantidad: '2.0000',
          precio: '150.00',
          descripcion: 'Fusionada tras envío',
        ),
      );

      final cola = await base.consultar(
        'SELECT tipo, payload_json FROM outbox',
      );
      expect(cola, hasLength(1));
      expect(cola.single['tipo'], 'AgregarLinea');
      expect(cola.single['payload_json'], contains('Fusionada tras envío'));
      expect(cola.single['payload_json'], isNot(contains('EditarLinea')));
    },
  );
}
