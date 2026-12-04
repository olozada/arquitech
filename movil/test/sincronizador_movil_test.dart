import 'dart:io';

import 'package:arquitectos_movil/app/configuracion.dart';
import 'package:arquitectos_movil/core/api/cliente_movil.dart';
import 'package:arquitectos_movil/core/errores/mensajes.dart';
import 'package:arquitectos_movil/core/db/pendientes_db.dart';
import 'package:arquitectos_movil/sincronizacion/cola_movil.dart';
import 'package:arquitectos_movil/sincronizacion/modelos.dart';
import 'package:arquitectos_movil/sincronizacion/sincronizador_movil.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:sqflite_common_ffi/sqflite_ffi.dart';
import 'package:uuid/uuid.dart';

import 'soporte.dart';

class _ClienteSincronizar implements ClienteMovil {
  _ClienteSincronizar(this.respuesta);

  final RespuestaSincronizacion respuesta;

  @override
  Future<Credenciales> iniciar({
    required String usuario,
    required String contrasena,
    required DispositivoEnvio dispositivo,
  }) async => throw UnimplementedError();

  @override
  Future<ParTokens> renovar({
    required String refreshToken,
    required String dispositivoId,
  }) async => throw UnimplementedError();

  @override
  Future<void> cambiarContrasena({
    required String token,
    required String actual,
    required String nueva,
  }) async {}

  @override
  Future<void> salir({
    required String token,
    required String dispositivoId,
  }) async {}

  @override
  Future<PaqueteDescargado> descargarPaquete({
    required String token,
    required String dispositivoId,
    required String rutaArchivoGz,
    void Function(int recibidos, int? total)? onProgreso,
  }) async => throw UnimplementedError();

  @override
  Future<int> subirAdjuntoRecepcion({
    required String token,
    required String idCliente,
    required String rutaArchivo,
    required String nombre,
  }) async => 200;

  @override
  Future<RespuestaSincronizacion> sincronizar({
    required String token,
    required String dispositivoId,
    required String dispositivoUuid,
    required int versionEsquema,
    required List<OperacionSalida> operaciones,
  }) async {
    return respuesta;
  }

  @override
  Future<List<int>> descargarPdfActa({
    required String token,
    required int numeroActa,
  }) async => const [];

  @override
  Future<List<int>> descargarPdfPresupuesto({
    required String token,
    required int presupuestoId,
  }) async => const [];

  @override
  Future<List<int>> descargarExcelPresupuesto({
    required String token,
    required int presupuestoId,
  }) async => const [];
}

void main() {
  setUpAll(() {
    TestWidgetsFlutterBinding.ensureInitialized();
    sqfliteFfiInit();
    databaseFactory = databaseFactoryFfi;
  });

  test('Aplicada vacía la outbox y marca la línea sincronizada', () async {
    final carpeta = await carpetaPrueba('sync-ok');
    addTearDown(() => borrarCarpeta(carpeta));
    final ruta = '${carpeta.path}${Platform.pathSeparator}local.sqlite';
    final base = await baseConEsquema(ruta);
    await sembrar(base);
    final cola = ColaMovil(uuid: const Uuid());
    final creada = DateTime.utc(2026, 11, 13, 12);
    await cola.agregarLinea(
      base: base,
      numeroActa: 120,
      tipoUsuarioId: 3,
      linea: const LineaSincronizacion(
        construccionId: 7,
        conceptoId: 1,
        cantidad: '1.0000',
        precio: '100.00',
        descripcion: 'Nueva línea',
      ),
      creadaEn: creada,
    );
    final pendientes = await cola.listarPendientes(base);
    expect(pendientes, hasLength(1));
    final idOp = pendientes.first.idOperacion;
    final pendientesDb = PendientesDb(
      abrir: AbrirFfi(),
      ruta: () async =>
          '${carpeta.path}${Platform.pathSeparator}pendientes.sqlite',
    );
    await pendientesDb.abrirDb(null);
    final sincronizador = SincronizadorMovil(
      cliente: _ClienteSincronizar(
        RespuestaSincronizacion(
          requiereNuevoPaquete: false,
          resultados: [
            ResultadoOperacion(
              idOperacion: idOp,
              estado: 'Aplicada',
              lineaId: 500,
              idCliente: 'cli-1',
              rowVersion: 'CCCC',
            ),
          ],
        ),
      ),
      cola: cola,
      pendientes: pendientesDb,
      configuracion: const ConfiguracionApp(
        urlApi: 'http://localhost',
        versionApp: '1.0.0',
        buildApp: '1',
      ),
    );
    await sincronizador.subirLote(
      base: base,
      token: 'token',
      dispositivoId: 'd1',
    );
    expect(await cola.pendientes(base), 0);
    final linea = await base.consultar(
      "SELECT estado_local FROM acta_detalles WHERE descripcion = 'Nueva línea'",
    );
    expect(linea.first['estado_local'], 'sincronizado');
    await base.cerrar();
    await pendientesDb.cerrar();
  });

  test('EditarLinea aplicada deja el badge pendiente', () async {
    final carpeta = await carpetaPrueba('sync-reabre');
    addTearDown(() => borrarCarpeta(carpeta));
    final ruta = '${carpeta.path}${Platform.pathSeparator}local.sqlite';
    final base = await baseConEsquema(ruta);
    await sembrar(base);
    final cola = ColaMovil(uuid: const Uuid());
    await cola.editarLinea(
      base: base,
      numeroActa: 120,
      localId: 's1',
      linea: const LineaSincronizacion(
        construccionId: 7,
        conceptoId: 1,
        cantidad: '2.0000',
        precio: '800.00',
        descripcion: 'Excavación manual',
      ),
      creadaEn: DateTime.utc(2026, 11, 13, 13),
    );
    final idOp = (await cola.listarPendientes(base)).first.idOperacion;
    final pendientesDb = PendientesDb(
      abrir: AbrirFfi(),
      ruta: () async => '${carpeta.path}${Platform.pathSeparator}p.sqlite',
    );
    await pendientesDb.abrirDb(null);
    final sincronizador = SincronizadorMovil(
      cliente: _ClienteSincronizar(
        RespuestaSincronizacion(
          requiereNuevoPaquete: false,
          resultados: [
            ResultadoOperacion(
              idOperacion: idOp,
              estado: 'Aplicada',
              lineaId: 1,
              rowVersion: 'DDDD',
            ),
          ],
        ),
      ),
      cola: cola,
      pendientes: pendientesDb,
      configuracion: const ConfiguracionApp(
        urlApi: 'http://localhost',
        versionApp: '1.2.0',
        buildApp: '3',
      ),
    );
    await sincronizador.subirLote(base: base, token: 't', dispositivoId: 'd');
    final linea = await base.consultar(
      "SELECT aprobado, estado_local FROM acta_detalles WHERE local_id = 's1'",
    );
    expect(linea.first['aprobado'], isNull);
    expect(linea.first['estado_local'], 'sincronizado');
    await base.cerrar();
    await pendientesDb.cerrar();
  });

  test('EditarLinea en conflicto por reasignación queda en Pendientes', () async {
    final carpeta = await carpetaPrueba('sync-reasigna');
    addTearDown(() => borrarCarpeta(carpeta));
    final ruta = '${carpeta.path}${Platform.pathSeparator}local.sqlite';
    final base = await baseConEsquema(ruta);
    await sembrar(base);
    await base.ejecutar(
      "UPDATE acta_detalles SET presupuesto_item_id = 10 WHERE local_id = 's1'",
    );
    final cola = ColaMovil(uuid: const Uuid());
    await cola.editarLinea(
      base: base,
      numeroActa: 120,
      localId: 's1',
      linea: const LineaSincronizacion(
        construccionId: 7,
        conceptoId: 1,
        presupuestoItemId: 10,
        cantidad: '2.0000',
        precio: '800.00',
        descripcion: 'Excavación manual',
      ),
      creadaEn: DateTime.utc(2026, 11, 13, 13),
    );
    final idOp = (await cola.listarPendientes(base)).first.idOperacion;
    final pendientesDb = PendientesDb(
      abrir: AbrirFfi(),
      ruta: () async => '${carpeta.path}${Platform.pathSeparator}p.sqlite',
    );
    await pendientesDb.abrirDb(null);
    final sincronizador = SincronizadorMovil(
      cliente: _ClienteSincronizar(
        RespuestaSincronizacion(
          requiereNuevoPaquete: true,
          resultados: [
            ResultadoOperacion(
              idOperacion: idOp,
              estado: 'Conflicto',
              mensaje: Mensajes.conflictoLinea,
              lineaServidor: {
                'id': 1,
                'construccionId': 7,
                'conceptoId': 1,
                'presupuestoItemId': 55,
                'cantidad': '2.0000',
                'precio': '750.00',
                'subtotal': '1500.00',
                'descripcion': 'Excavación manual',
                'tipoUsuarioId': 3,
                'aprobado': true,
                'rowVersion': 'NEWW',
              },
            ),
          ],
        ),
      ),
      cola: cola,
      pendientes: pendientesDb,
      configuracion: const ConfiguracionApp(
        urlApi: 'http://localhost',
        versionApp: '1.2.0',
        buildApp: '3',
      ),
    );
    await sincronizador.subirLote(base: base, token: 't', dispositivoId: 'd');
    expect(await cola.pendientes(base), 0);
    expect(await pendientesDb.contar(), 1);
    final fallida = (await pendientesDb.listar()).single;
    expect(fallida.mensaje, Mensajes.conflictoReasignacionPresupuesto);
    final linea = await base.consultar(
      "SELECT presupuesto_item_id FROM acta_detalles WHERE local_id = 's1'",
    );
    expect(linea.first['presupuesto_item_id'], 55);
    await base.cerrar();
    await pendientesDb.cerrar();
  });

  test('rechazo por etapa fuera de Borrador queda en Pendientes', () async {
    final carpeta = await carpetaPrueba('sync-etapa');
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
        precio: '50.00',
        descripcion: 'Fuera de borrador',
      ),
      creadaEn: DateTime.utc(2026, 11, 13, 12),
    );
    final idOp = (await cola.listarPendientes(base)).first.idOperacion;
    final pendientesDb = PendientesDb(
      abrir: AbrirFfi(),
      ruta: () async => '${carpeta.path}${Platform.pathSeparator}p.sqlite',
    );
    await pendientesDb.abrirDb(null);
    final sincronizador = SincronizadorMovil(
      cliente: _ClienteSincronizar(
        RespuestaSincronizacion(
          requiereNuevoPaquete: true,
          resultados: [
            ResultadoOperacion(
              idOperacion: idOp,
              estado: 'Rechazada',
              mensaje:
                  'El acta está en revisión. No se pueden modificar ítems.',
            ),
          ],
        ),
      ),
      cola: cola,
      pendientes: pendientesDb,
      configuracion: const ConfiguracionApp(
        urlApi: 'http://localhost',
        versionApp: '1.3.0',
        buildApp: '4',
      ),
    );
    await sincronizador.subirLote(base: base, token: 't', dispositivoId: 'd');
    expect(await cola.pendientes(base), 0);
    expect(await pendientesDb.contar(), 1);
    expect(
      (await pendientesDb.listar()).single.mensaje,
      'El acta está en revisión. No se pueden modificar ítems.',
    );
    await base.cerrar();
    await pendientesDb.cerrar();
  });

  test('Rechazada mueve a operaciones_fallidas', () async {
    final carpeta = await carpetaPrueba('sync-rech');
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
        precio: '50.00',
        descripcion: 'Rechazable',
      ),
      creadaEn: DateTime.utc(2026, 11, 13, 12),
    );
    final idOp = (await cola.listarPendientes(base)).first.idOperacion;
    final pendientesDb = PendientesDb(
      abrir: AbrirFfi(),
      ruta: () async => '${carpeta.path}${Platform.pathSeparator}p.sqlite',
    );
    await pendientesDb.abrirDb(null);
    final sincronizador = SincronizadorMovil(
      cliente: _ClienteSincronizar(
        RespuestaSincronizacion(
          requiereNuevoPaquete: false,
          resultados: [
            ResultadoOperacion(
              idOperacion: idOp,
              estado: 'Rechazada',
              mensaje: 'El acta ya está cerrada.',
            ),
          ],
        ),
      ),
      cola: cola,
      pendientes: pendientesDb,
      configuracion: const ConfiguracionApp(
        urlApi: 'http://localhost',
        versionApp: '1.0.0',
        buildApp: '1',
      ),
    );
    await sincronizador.subirLote(base: base, token: 't', dispositivoId: 'd');
    expect(await cola.pendientes(base), 0);
    expect(await pendientesDb.contar(), 1);
    final lista = await pendientesDb.listar();
    expect(lista.first.mensaje, contains('cerrada'));
    await base.cerrar();
    await pendientesDb.cerrar();
  });

  test(
    'rechazo por justificación queda en Pendientes con el mensaje del servidor',
    () async {
      final carpeta = await carpetaPrueba('sync-justificacion');
      addTearDown(() => borrarCarpeta(carpeta));
      final ruta = '${carpeta.path}${Platform.pathSeparator}local.sqlite';
      final base = await baseConEsquema(ruta);
      await sembrar(base);
      final cola = ColaMovil(uuid: const Uuid());
      const mensaje =
          'El precio supera la referencia en 25,0 %. Indique la justificación.';
      await cola.agregarLinea(
        base: base,
        numeroActa: 120,
        tipoUsuarioId: 3,
        linea: const LineaSincronizacion(
          construccionId: 7,
          conceptoId: 1,
          cantidad: '1.0000',
          precio: '100.00',
          descripcion: 'Sobre la referencia',
          justificacionPrecio: 'Corta',
        ),
        creadaEn: DateTime.utc(2026, 12, 4, 15),
      );
      final payload = await base.consultar(
        "SELECT payload_json FROM outbox WHERE tipo = 'AgregarLinea'",
      );
      expect(
        payload.single['payload_json'],
        contains('"justificacionPrecio":"Corta"'),
      );
      final idOp = (await cola.listarPendientes(base)).first.idOperacion;
      final pendientesDb = PendientesDb(
        abrir: AbrirFfi(),
        ruta: () async => '${carpeta.path}${Platform.pathSeparator}p.sqlite',
      );
      await pendientesDb.abrirDb(null);
      final sincronizador = SincronizadorMovil(
        cliente: _ClienteSincronizar(
          RespuestaSincronizacion(
            requiereNuevoPaquete: false,
            resultados: [
              ResultadoOperacion(
                idOperacion: idOp,
                estado: 'Rechazada',
                mensaje: mensaje,
              ),
            ],
          ),
        ),
        cola: cola,
        pendientes: pendientesDb,
        configuracion: const ConfiguracionApp(
          urlApi: 'http://localhost',
          versionApp: '1.3.0',
          buildApp: '4',
        ),
      );
      await sincronizador.subirLote(base: base, token: 't', dispositivoId: 'd');
      expect(await cola.pendientes(base), 0);
      expect((await pendientesDb.listar()).single.mensaje, mensaje);
      final linea = await base.consultar(
        "SELECT justificacion_precio FROM acta_detalles WHERE descripcion = 'Sobre la referencia'",
      );
      expect(linea.single['justificacion_precio'], 'Corta');
      await base.cerrar();
      await pendientesDb.cerrar();
    },
  );

  test('rechazo por ítem de presupuesto queda en Pendientes con el mensaje del servidor', () async {
    final carpeta = await carpetaPrueba('sync-item');
    addTearDown(() => borrarCarpeta(carpeta));
    final ruta = '${carpeta.path}${Platform.pathSeparator}local.sqlite';
    final base = await baseConEsquema(ruta);
    await sembrar(base);
    final cola = ColaMovil(uuid: const Uuid());
    const mensaje = Mensajes.itemPresupuestoRequerido;
    await cola.agregarLinea(
      base: base,
      numeroActa: 120,
      tipoUsuarioId: 3,
      linea: const LineaSincronizacion(
        construccionId: 7,
        conceptoId: 1,
        cantidad: '1.0000',
        precio: '10.00',
        descripcion: 'Sin ítem',
      ),
      creadaEn: DateTime.utc(2026, 12, 4, 15),
    );
    final payload = await base.consultar(
      "SELECT payload_json FROM outbox WHERE tipo = 'AgregarLinea'",
    );
    expect(payload.single['payload_json'], contains('"noPresupuestado":false'));
    final idOp = (await cola.listarPendientes(base)).first.idOperacion;
    final pendientesDb = PendientesDb(
      abrir: AbrirFfi(),
      ruta: () async => '${carpeta.path}${Platform.pathSeparator}p.sqlite',
    );
    await pendientesDb.abrirDb(null);
    final sincronizador = SincronizadorMovil(
      cliente: _ClienteSincronizar(
        RespuestaSincronizacion(
          requiereNuevoPaquete: false,
          resultados: [
            ResultadoOperacion(
              idOperacion: idOp,
              estado: 'Rechazada',
              mensaje: mensaje,
            ),
          ],
        ),
      ),
      cola: cola,
      pendientes: pendientesDb,
      configuracion: const ConfiguracionApp(
        urlApi: 'http://localhost',
        versionApp: '1.3.0',
        buildApp: '4',
      ),
    );
    await sincronizador.subirLote(base: base, token: 't', dispositivoId: 'd');
    expect(await cola.pendientes(base), 0);
    expect((await pendientesDb.listar()).single.mensaje, mensaje);
    final linea = await base.consultar(
      "SELECT no_presupuestado, motivo_no_presupuestado FROM acta_detalles WHERE descripcion = 'Sin ítem'",
    );
    expect(linea.single['no_presupuestado'], 0);
    expect(linea.single['motivo_no_presupuestado'], isNull);
    await base.cerrar();
    await pendientesDb.cerrar();
  });
}
