import 'dart:io';

import 'package:arquitectos_movil/app/configuracion.dart';
import 'package:arquitectos_movil/core/db/base_local.dart';
import 'package:arquitectos_movil/core/db/pendientes_db.dart';
import 'package:arquitectos_movil/funciones/recepciones/detalle_orden_movil.dart';
import 'package:arquitectos_movil/funciones/recepciones/guardado_recepcion.dart';
import 'package:arquitectos_movil/funciones/recepciones/recepciones_modelos.dart';
import 'package:arquitectos_movil/funciones/recepciones/tomar_recepcion.dart';
import 'package:arquitectos_movil/sincronizacion/cola_movil.dart';
import 'package:arquitectos_movil/sincronizacion/modelos.dart';
import 'package:arquitectos_movil/sincronizacion/sincronizador_movil.dart';
import 'package:decimal/decimal.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sqflite_common_ffi/sqflite_ffi.dart';

import 'soporte.dart';

void main() {
  setUpAll(() {
    sqfliteFfiInit();
    databaseFactory = databaseFactoryFfi;
  });

  test('validar recepción repite las reglas del servidor', () {
    final hoy = DateTime(2026, 11, 26);
    final linea = LineaRecepcion(
      ordenCompraDetalleId: 1,
      insumoId: 2,
      descripcion: 'Varilla',
      cantidadConforme: Decimal.one,
      cantidadRechazada: Decimal.zero,
      motivoRechazo: 0,
    );
    expect(
      validarRecepcion(
        numeroSoporte: '',
        fechaSoporte: hoy,
        hoy: hoy,
        lineas: [linea],
      ),
      isNotNull,
    );
    expect(
      validarRecepcion(
        numeroSoporte: 'REM-1',
        fechaSoporte: hoy.add(const Duration(days: 1)),
        hoy: hoy,
        lineas: [linea],
      ),
      isNotNull,
    );
    expect(
      validarRecepcion(
        numeroSoporte: 'REM-1',
        fechaSoporte: hoy,
        hoy: hoy,
        lineas: [
          LineaRecepcion(
            insumoId: 2,
            descripcion: 'Varilla',
            cantidadConforme: Decimal.zero,
            cantidadRechazada: Decimal.one,
            motivoRechazo: 0,
          ),
        ],
      ),
      isNotNull,
    );
    expect(
      validarRecepcion(
        numeroSoporte: 'REM-1',
        fechaSoporte: hoy,
        hoy: hoy,
        lineas: [linea],
      ),
      isNull,
    );
  });

  test(
    'guardar suma recibido local, descartar lo resta y el rechazo también',
    () async {
      final carpeta = await carpetaPrueba('recepciones');
      addTearDown(() => borrarCarpeta(carpeta));
      final base = await baseConEsquema(
        '${carpeta.path}${Platform.pathSeparator}base.sqlite',
      );
      await _sembrarOrden(base);
      final pendientes = PendientesDb(
        abrir: AbrirFfi(),
        ruta: () async =>
            '${carpeta.path}${Platform.pathSeparator}pendientes.sqlite',
      );
      await pendientes.abrirDb(null);
      final cola = ColaMovil();
      final foto = File('${carpeta.path}${Platform.pathSeparator}foto.jpg');
      await foto.writeAsString('jpeg');
      final guardado = GuardadoRecepcion();
      final id = await guardado.guardar(
        base: base,
        cola: cola,
        pendientes: pendientes,
        ordenId: 8,
        tipoSoporte: 1,
        numeroSoporte: 'REM-9',
        fechaSoporte: '2026-11-26',
        lineas: [
          LineaRecepcion(
            ordenCompraDetalleId: 3,
            insumoId: 4,
            descripcion: 'Varilla',
            cantidadConforme: Decimal.parse('2.5'),
            cantidadRechazada: Decimal.zero,
            motivoRechazo: 0,
          ),
        ],
        rutaFoto: foto.path,
        ahora: DateTime.utc(2026, 11, 26),
        carpetaAdjuntos: Directory(
          '${carpeta.path}${Platform.pathSeparator}adjuntos',
        ),
      );
      expect(
        await _texto(
          base,
          'SELECT recibido_local FROM orden_compra_detalles WHERE id = 3',
        ),
        '2.5',
      );
      expect(await _texto(base, 'SELECT COUNT(*) FROM outbox'), '1');
      final fotos = await pendientes.listarAdjuntos();
      expect(fotos, hasLength(1));

      await guardado.guardar(
        base: base,
        cola: cola,
        pendientes: pendientes,
        ordenId: 8,
        tipoSoporte: 1,
        numeroSoporte: 'REM-10',
        fechaSoporte: '2026-11-26',
        lineas: [
          LineaRecepcion(
            ordenCompraDetalleId: 3,
            insumoId: 4,
            descripcion: 'Varilla',
            cantidadConforme: Decimal.one,
            cantidadRechazada: Decimal.zero,
            motivoRechazo: 0,
          ),
        ],
        ahora: DateTime.utc(2026, 11, 26, 1),
      );
      expect(await _texto(base, 'SELECT COUNT(*) FROM outbox'), '2');

      await guardado.descartar(base: base, pendientes: pendientes, localId: id);
      expect(
        await _texto(
          base,
          'SELECT recibido_local FROM orden_compra_detalles WHERE id = 3',
        ),
        '1',
      );
      expect(
        await _texto(
          base,
          "SELECT COUNT(*) FROM outbox WHERE local_id = '$id'",
        ),
        '0',
      );

      final cliente = _ClienteEstado(estado: 'Rechazada');
      final sincronizador = SincronizadorMovil(
        cliente: cliente,
        cola: cola,
        pendientes: pendientes,
        configuracion: const ConfiguracionApp(
          urlApi: 'http://localhost',
          versionApp: '1.1.0',
        ),
      );
      await sincronizador.subirLote(base: base, token: 't', dispositivoId: 'd');
      expect(
        await _texto(
          base,
          'SELECT recibido_local FROM orden_compra_detalles WHERE id = 3',
        ),
        '0',
      );
      expect(
        await _texto(base, 'SELECT estado_local FROM recepciones'),
        'rechazado',
      );
      await base.cerrar();
      await pendientes.cerrar();
    },
  );

  testWidgets(
    'las pantallas de recepción no muestran precios y el motivo solo aparece con rechazo',
    (tester) async {
      final linea = LineaOrden(
        id: 7,
        ordenCompraId: 8,
        insumoId: 4,
        descripcion: 'Varilla corrugada',
        unidad: 'KG',
        cantidad: Decimal.fromInt(10),
        recibidoConforme: Decimal.fromInt(4),
        recibidoLocal: Decimal.zero,
      );
      final orden = OrdenPendiente(
        id: 8,
        numeroTexto: 'OC-000008',
        proveedor: 'Aceros',
        construccionId: 1,
        construccion: 'Obra norte',
        fecha: '2026-11-01',
        estado: 2,
        porcentaje: 40,
        pendienteEnvio: false,
        saldo: Decimal.fromInt(6),
      );
      await tester.pumpWidget(
        ProviderScope(
          child: MaterialApp(
            home: DetalleOrdenMovil(
              ordenId: 8,
              vista: VistaOrdenMovil(
                orden: orden,
                lineas: [linea],
                recepciones: const [],
              ),
            ),
          ),
        ),
      );
      expect(find.textContaining('Varilla corrugada'), findsOneWidget);
      expect(find.textContaining('\$'), findsNothing);
      expect(find.textContaining('Precio'), findsNothing);

      await tester.pumpWidget(
        ProviderScope(
          child: MaterialApp(
            home: TomarRecepcion(ordenId: 8, lineasIniciales: [linea]),
          ),
        ),
      );
      await tester.pump();
      expect(find.textContaining('\$'), findsNothing);
      expect(find.textContaining('Precio'), findsNothing);
      expect(find.byKey(const Key('motivo-rechazo-7')), findsNothing);
      await tester.ensureVisible(find.byKey(const Key('rechazado-7')));
      await tester.enterText(find.byKey(const Key('rechazado-7')), '1');
      await tester.pump();
      expect(find.byKey(const Key('motivo-rechazo-7')), findsOneWidget);
    },
  );
}

Future<void> _sembrarOrden(BaseLocal base) async {
  await base.ejecutar(
    "INSERT INTO construcciones (id, descripcion) VALUES (1, 'Obra norte')",
  );
  await base.ejecutar(
    "INSERT INTO insumos (id, descripcion, unidad) VALUES (4, 'Varilla', 'KG')",
  );
  await base.ejecutar('''
INSERT INTO ordenes_compra (id, numero, numero_texto, proveedor, construccion_id, fecha, estado)
VALUES (8, 8, 'OC-000008', 'Aceros', 1, '2026-11-01', 2)
''');
  await base.ejecutar('''
INSERT INTO orden_compra_detalles (id, orden_compra_id, insumo_id, descripcion, unidad, cantidad, recibido_conforme, recibido_local)
VALUES (3, 8, 4, 'Varilla', 'KG', '10', '0', '0')
''');
}

Future<String> _texto(BaseLocal base, String sql) async {
  final filas = await base.consultar(sql);
  return filas.first.values.first.toString();
}

class _ClienteEstado extends ClienteFalso {
  _ClienteEstado({required this.estado})
    : super(PaqueteListo(gzip: const [1], sha256: '0' * 64));

  final String estado;

  @override
  Future<RespuestaSincronizacion> sincronizar({
    required String token,
    required String dispositivoId,
    required String dispositivoUuid,
    required int versionEsquema,
    required List<OperacionSalida> operaciones,
  }) async {
    return RespuestaSincronizacion(
      requiereNuevoPaquete: true,
      resultados: [
        for (final op in operaciones)
          ResultadoOperacion(
            idOperacion: op.idOperacion,
            estado: estado,
            recepcionId: estado == 'Aplicada' ? 9 : null,
            mensaje: estado == 'Rechazada'
                ? 'La orden no está disponible.'
                : null,
          ),
      ],
    );
  }
}
