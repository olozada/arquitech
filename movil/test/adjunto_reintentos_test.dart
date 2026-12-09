import 'dart:io';

import 'package:arquitectos_movil/app/controlador.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:sqflite_common_ffi/sqflite_ffi.dart';

import 'soporte.dart';

void main() {
  setUpAll(() {
    TestWidgetsFlutterBinding.ensureInitialized();
    sqfliteFfiInit();
    databaseFactory = databaseFactoryFfi;
  });

  test('la foto pendiente sobrevive al paquete y a los 5 intentos queda en Pendientes', () async {
    final carpeta = await carpetaPrueba('adjunto-reintentos');
    addTearDown(() => borrarCarpeta(carpeta));
    final origen = await Directory(
      '${carpeta.path}${Platform.pathSeparator}origen',
    ).create();
    final paquete = await paqueteDePrueba(origen);
    final dependencias = dependenciasPrueba(
      carpeta: carpeta,
      cliente: ClienteFalso(paquete),
    );
    final foto = File('${carpeta.path}${Platform.pathSeparator}soporte.jpg');
    await foto.writeAsString('jpeg');
    await dependencias.pendientes.abrirDb(null);
    await dependencias.pendientes.guardarAdjunto(
      idCliente: 'rec-foto',
      rutaLocal: foto.path,
      nombre: 'soporte.jpg',
      creadoEn: '2026-12-07T16:00:00Z',
    );
    await dependencias.pendientes.cerrar();

    final gz = File(
      '${carpeta.path}${Platform.pathSeparator}paquete.sqlite.gz',
    );
    await gz.writeAsBytes(paquete.gzip);
    await dependencias.importador.importar(
      archivoGz: gz,
      sha256Esperado: paquete.sha256,
      clave: 'd' * 64,
      rutaActiva: await dependencias.repositorio.rutaActiva(),
      operacionesPendientes: 0,
      versionEsquema: 4,
    );

    final controlador = ControladorAplicacion(dependencias);
    addTearDown(controlador.dispose);
    expect(await controlador.adjuntosAgotados(), isEmpty);

    await dependencias.pendientes.abrirDb(null);
    for (var intento = 0; intento < 5; intento++) {
      await dependencias.pendientes.registrarFalloAdjunto(
        'rec-foto',
        'No se pudo subir el soporte.',
      );
    }
    final agotadas = await controlador.adjuntosAgotados();
    expect(agotadas, hasLength(1));
    expect(agotadas.single.idCliente, 'rec-foto');
    expect(agotadas.single.rutaLocal, foto.path);
    expect(agotadas.single.intentos, 5);
    expect(await foto.exists(), isTrue);
  });
}
