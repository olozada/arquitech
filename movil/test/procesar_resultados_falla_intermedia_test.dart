import 'dart:io';

import 'package:arquitectos_movil/app/configuracion.dart';
import 'package:arquitectos_movil/core/db/pendientes_db.dart';
import 'package:arquitectos_movil/sincronizacion/cola_movil.dart';
import 'package:arquitectos_movil/sincronizacion/modelos.dart';
import 'package:arquitectos_movil/sincronizacion/sincronizador_movil.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:sqflite_common_ffi/sqflite_ffi.dart';
import 'package:uuid/uuid.dart';

import 'soporte.dart';

void main() {
  setUpAll(() {
    TestWidgetsFlutterBinding.ensureInitialized();
    sqfliteFfiInit();
    databaseFactory = databaseFactoryFfi;
  });

  test('un corte entre pendientes y la outbox no duplica el rechazo', () async {
    final carpeta = await carpetaPrueba('sync-corte');
    addTearDown(() => borrarCarpeta(carpeta));
    final ruta = '${carpeta.path}${Platform.pathSeparator}local.sqlite';
    final base = await baseConEsquema(ruta);
    await sembrar(base);
    final cola = ColaMovil(uuid: const Uuid());
    await cola.agregarLinea(
      base: base,
      numeroActa: 120,
      tipoUsuarioId: 3,
      linea: const LineaSincronizacion(
        construccionId: 7,
        conceptoId: 1,
        cantidad: '1.0000',
        precio: '10.00',
        descripcion: 'Rechazada a medias',
      ),
      creadaEn: DateTime.utc(2026, 12, 7, 15),
    );
    final idOp = (await cola.listarPendientes(base)).single.idOperacion;
    final pendientes = _PendientesFallaUnaVez(
      abrir: AbrirFfi(),
      ruta: () async => '${carpeta.path}${Platform.pathSeparator}p.sqlite',
    );
    await pendientes.abrirDb(null);
    addTearDown(pendientes.cerrar);
    final cliente = _ClienteRechaza(idOp);
    final sincronizador = SincronizadorMovil(
      cliente: cliente,
      cola: cola,
      pendientes: pendientes,
      configuracion: const ConfiguracionApp(
        urlApi: 'http://localhost',
        versionApp: '1.3.0',
        buildApp: '4',
      ),
    );

    await sincronizador.subirLote(base: base, token: 't', dispositivoId: 'd');

    expect(cliente.llamadas, 2);
    final fallidas = await pendientes.listar();
    expect(fallidas, hasLength(1));
    expect(fallidas.single.idOperacion, idOp);
    expect(fallidas.single.mensaje, 'No se puede guardar.');
    expect(await base.consultar('SELECT COUNT(*) AS n FROM outbox'), [
      {'n': 0},
    ]);

    await sincronizador.subirLote(base: base, token: 't', dispositivoId: 'd');
    expect(await pendientes.listar(), hasLength(1));
    expect(cliente.llamadas, 2);
    await base.cerrar();
  });
}

class _PendientesFallaUnaVez extends PendientesDb {
  _PendientesFallaUnaVez({required super.abrir, required super.ruta});

  var _fallar = true;

  @override
  Future<void> insertar(OperacionFallidaRegistro registro) async {
    await super.insertar(registro);
    if (_fallar) {
      _fallar = false;
      throw StateError('corte entre pendientes y outbox');
    }
  }
}

class _ClienteRechaza extends ClienteFalso {
  _ClienteRechaza(this.idOperacion)
    : super(PaqueteListo(gzip: const [], sha256: ''));

  final String idOperacion;
  var llamadas = 0;

  @override
  Future<RespuestaSincronizacion> sincronizar({
    required String token,
    required String dispositivoId,
    required String dispositivoUuid,
    required int versionEsquema,
    required List<OperacionSalida> operaciones,
  }) async {
    llamadas += 1;
    return RespuestaSincronizacion(
      requiereNuevoPaquete: false,
      resultados: [
        ResultadoOperacion(
          idOperacion: idOperacion,
          estado: 'Rechazada',
          mensaje: 'No se puede guardar.',
        ),
      ],
    );
  }
}
