import 'dart:io';

import 'package:arquitectos_movil/core/api/errores.dart';
import 'package:arquitectos_movil/core/db/base_local.dart';
import 'package:arquitectos_movil/core/db/consultas.dart';
import 'package:arquitectos_movil/core/db/esquema.dart';
import 'package:arquitectos_movil/core/db/importador_paquete.dart';
import 'package:arquitectos_movil/core/errores/mensajes.dart';
import 'package:crypto/crypto.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:sqflite_common_ffi/sqflite_ffi.dart';

import 'soporte.dart';

void main() {
  setUpAll(() {
    sqfliteFfiInit();
    databaseFactory = databaseFactoryFfi;
  });

  late Directory carpeta;
  late ImportadorPaquete importador;

  setUp(() async {
    carpeta = await carpetaPrueba('importador');
    importador = ImportadorPaquete(
      cifrador: CifradorCopia(),
      abrir: AbrirFfi(),
    );
  });

  tearDown(() => borrarCarpeta(carpeta));

  Future<File> crearArchivoGz(PaqueteListo paquete) async {
    final gz = File(
      '${carpeta.path}${Platform.pathSeparator}paquete-test.sqlite.gz',
    );
    await gz.writeAsBytes(paquete.gzip);
    return gz;
  }

  test('importa el paquete y la app puede leer el acta', () async {
    final origen = await Directory(
      '${carpeta.path}${Platform.pathSeparator}origen',
    ).create();
    final paquete = await paqueteDePrueba(origen);
    final destino =
        '${carpeta.path}${Platform.pathSeparator}arquitectos.sqlite';
    final archivoGz = await crearArchivoGz(paquete);

    await importador.importar(
      archivoGz: archivoGz,
      sha256Esperado: paquete.sha256.toUpperCase(),
      clave: 'a' * 64,
      rutaActiva: destino,
      operacionesPendientes: 0,
      versionEsquema: 4,
    );

    expect(await archivoGz.exists(), isFalse);

    final base = await AbrirFfi().abrir(destino);
    final actas = await ConsultasLocales(base).listarActas(const FiltroActas());
    expect(actas.first.numero, 120);
    await base.cerrar();
    expect(File('$destino.plano').existsSync(), isFalse);
  });

  test('una huella distinta no reemplaza la base', () async {
    final origen = await Directory(
      '${carpeta.path}${Platform.pathSeparator}origen',
    ).create();
    final paquete = await paqueteDePrueba(origen);
    final destino =
        '${carpeta.path}${Platform.pathSeparator}arquitectos.sqlite';
    await File(destino).writeAsString('vieja');
    final archivoGz = await crearArchivoGz(paquete);

    await expectLater(
      importador.importar(
        archivoGz: archivoGz,
        sha256Esperado: '0' * 64,
        clave: 'a' * 64,
        rutaActiva: destino,
        operacionesPendientes: 0,
        versionEsquema: 4,
      ),
      throwsA(
        isA<PaqueteInvalido>().having(
          (error) => error.mensaje,
          'mensaje',
          Mensajes.paqueteCorrupto,
        ),
      ),
    );
    expect(await File(destino).readAsString(), 'vieja');
    expect(await archivoGz.exists(), isFalse);
  });

  test('no reemplaza la base si hay operaciones pendientes', () async {
    final origen = await Directory(
      '${carpeta.path}${Platform.pathSeparator}origen',
    ).create();
    final paquete = await paqueteDePrueba(origen);
    final archivoGz = await crearArchivoGz(paquete);

    expect(
      () => importador.importar(
        archivoGz: archivoGz,
        sha256Esperado: paquete.sha256,
        clave: 'b' * 64,
        rutaActiva:
            '${carpeta.path}${Platform.pathSeparator}arquitectos.sqlite',
        operacionesPendientes: 2,
        versionEsquema: 4,
      ),
      throwsA(isA<ReemplazoBloqueado>()),
    );
  });

  test('un esquema distinto se rechaza', () async {
    final plano = File('${carpeta.path}${Platform.pathSeparator}plano.sqlite');
    final db = await databaseFactoryFfiNoIsolate.openDatabase(plano.path);
    final base = BaseAdaptable(db);
    await aplicarEsquema(
      base,
      File('assets/esquema_movil_v4.sql').readAsStringSync(),
    );
    await base.ejecutar(
      "INSERT INTO meta (clave, valor) VALUES ('version_esquema', '9')",
    );
    await base.cerrar();
    final bytes = await plano.readAsBytes();
    final gzipFile = File('${carpeta.path}${Platform.pathSeparator}mal.gz');
    await gzipFile.writeAsBytes(gzip.encode(bytes));

    await expectLater(
      importador.importar(
        archivoGz: gzipFile,
        sha256Esperado: sha256.convert(bytes).toString(),
        clave: 'c' * 64,
        rutaActiva: '${carpeta.path}${Platform.pathSeparator}activa.sqlite',
        operacionesPendientes: 0,
        versionEsquema: 4,
      ),
      throwsA(
        isA<PaqueteInvalido>().having(
          (error) => error.mensaje,
          'mensaje',
          Mensajes.paqueteDistinto,
        ),
      ),
    );
    expect(await gzipFile.exists(), isFalse);
  });

  test('paquete grande (~20 MB) se importa sin dejar restos', () async {
    final plano = File('${carpeta.path}${Platform.pathSeparator}grande.sqlite');
    final db = await databaseFactoryFfiNoIsolate.openDatabase(plano.path);
    final base = BaseAdaptable(db);
    await aplicarEsquema(
      base,
      File('assets/esquema_movil_v4.sql').readAsStringSync(),
    );
    await base.ejecutar(
      "INSERT INTO meta (clave, valor) VALUES ('version_esquema', '4')",
    );
    final relleno = 'x' * 8000;
    for (var i = 0; i < 2600; i++) {
      await base.ejecutar(
        "INSERT INTO insumos (id, codigo, descripcion, unidad) VALUES (?, ?, ?, 'u')",
        [1000 + i, 'C$i', relleno],
      );
    }
    await base.cerrar();
    final bytes = await plano.readAsBytes();
    expect(bytes.length, greaterThan(18 * 1024 * 1024));
    final gzipFile = File('${carpeta.path}${Platform.pathSeparator}grande.gz');
    await gzipFile.writeAsBytes(gzip.encode(bytes));
    final destino =
        '${carpeta.path}${Platform.pathSeparator}arquitectos.sqlite';

    await importador.importar(
      archivoGz: gzipFile,
      sha256Esperado: sha256.convert(bytes).toString(),
      clave: 'd' * 64,
      rutaActiva: destino,
      operacionesPendientes: 0,
      versionEsquema: 4,
    );

    expect(await gzipFile.exists(), isFalse);
    expect(await File('$destino.plano').exists(), isFalse);
    final activa = await AbrirFfi().abrir(destino);
    await activa.cerrar();
  }, timeout: const Timeout(Duration(minutes: 2)));

  test('el paquete v4 conserva referencias_precio', () async {
    final origen = await Directory(
      '${carpeta.path}${Platform.pathSeparator}origen-ref',
    ).create();
    final paquete = await paqueteDePrueba(
      origen,
      preparar: (base) async {
        await base.ejecutar('''
INSERT INTO referencias_precio (
  construccion_id, concepto_id, insumo_id, presupuesto_item_id, referencia, umbral_pct
) VALUES (7, 1, NULL, 44, '140.00', '10')
''');
        await base.ejecutar(
          "UPDATE acta_detalles SET justificacion_precio = 'Motivo del precio', no_presupuestado = 1, motivo_no_presupuestado = 'No estaba en el presupuesto' WHERE local_id = 's1'",
        );
      },
    );
    final destino =
        '${carpeta.path}${Platform.pathSeparator}arquitectos-ref.sqlite';
    final archivoGz = await crearArchivoGz(paquete);

    await importador.importar(
      archivoGz: archivoGz,
      sha256Esperado: paquete.sha256,
      clave: 'b' * 64,
      rutaActiva: destino,
      operacionesPendientes: 0,
      versionEsquema: 4,
    );

    final base = await AbrirFfi().abrir(destino);
    final referencias = await base.consultar(
      'SELECT referencia, umbral_pct FROM referencias_precio WHERE presupuesto_item_id = 44',
    );
    final linea = await base.consultar(
      "SELECT justificacion_precio, no_presupuestado, motivo_no_presupuestado FROM acta_detalles WHERE local_id = 's1'",
    );
    expect(referencias.single['referencia'], '140.00');
    expect(referencias.single['umbral_pct'], '10');
    expect(linea.single['justificacion_precio'], 'Motivo del precio');
    expect(linea.single['no_presupuestado'], 1);
    expect(
      linea.single['motivo_no_presupuestado'],
      'No estaba en el presupuesto',
    );
    await base.cerrar();
  });

  test('el paquete v4 conserva obras_con_presupuesto', () async {
    final origen = await Directory(
      '${carpeta.path}${Platform.pathSeparator}origen-obras',
    ).create();
    final paquete = await paqueteDePrueba(
      origen,
      preparar: (base) async {
        await base.ejecutar(
          'INSERT INTO obras_con_presupuesto (construccion_id) VALUES (7)',
        );
      },
    );
    final destino =
        '${carpeta.path}${Platform.pathSeparator}arquitectos-obras.sqlite';
    final archivoGz = await crearArchivoGz(paquete);

    await importador.importar(
      archivoGz: archivoGz,
      sha256Esperado: paquete.sha256,
      clave: 'c' * 64,
      rutaActiva: destino,
      operacionesPendientes: 0,
      versionEsquema: 4,
    );

    final base = await AbrirFfi().abrir(destino);
    final consultas = ConsultasLocales(base);
    expect(await consultas.obraConPresupuesto(7), isTrue);
    expect(await consultas.obraConPresupuesto(8), isFalse);
    await base.cerrar();
  });
}
