import 'package:arquitectos_movil/app/aplicacion.dart';
import 'package:arquitectos_movil/app/controlador.dart';
import 'package:arquitectos_movil/app/tema.dart';
import 'package:arquitectos_movil/core/actas/referencia_precio.dart';
import 'package:arquitectos_movil/core/db/consultas.dart';
import 'package:arquitectos_movil/funciones/actas/formulario_linea.dart';
import 'package:arquitectos_movil/sincronizacion/modelos.dart';
import 'package:decimal/decimal.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

import 'soporte.dart';

void main() {
  testWidgets('la justificación solo es obligatoria sobre el umbral', (
    tester,
  ) async {
    tester.view.physicalSize = const Size(800, 1400);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);

    final carpeta = (await tester.runAsync(
      () => carpetaPrueba('form-referencia'),
    ))!;
    addTearDown(() => borrarCarpeta(carpeta));
    final dependencias = dependenciasPrueba(
      carpeta: carpeta,
      cliente: ClienteFalso(PaqueteListo(gzip: const [], sha256: '')),
    );
    addTearDown(dependencias.pendientes.cerrar);
    final controlador = _ControladorLinea(dependencias);

    const base = LineaSincronizacion(
      construccionId: 7,
      conceptoId: 1,
      cantidad: '1',
      precio: '100',
      descripcion: 'Sobre la referencia',
    );
    final inicial = ValueNotifier<LineaSincronizacion>(base);
    addTearDown(inicial.dispose);
    await tester.pumpWidget(
      ProviderScope(
        overrides: [controladorProvider.overrideWith((ref) => controlador)],
        child: MaterialApp(
          theme: temaArquitectos(),
          home: ValueListenableBuilder<LineaSincronizacion>(
            valueListenable: inicial,
            builder: (context, valor, _) => FormularioLineaPantalla(
              key: ValueKey(valor.descripcion),
              numeroActa: 120,
              inicial: valor,
            ),
          ),
        ),
      ),
    );

    Future<void> mostrar(LineaSincronizacion linea) async {
      inicial.value = linea;
      await tester.pump();
      await tester.pump();
    }

    Future<void> guardar() async {
      final antes = controlador.guardadas.length;
      await tester.ensureVisible(find.text('Guardar'));
      await tester.tap(find.text('Guardar'));
      await tester.pump();
      await tester.pump();
      expect(controlador.guardadas.length, antes);
    }

    await mostrar(base);
    expect(find.text(r'Ref. $80,00'), findsOneWidget);
    expect(find.text('Supera la referencia en 25,0 %'), findsOneWidget);
    expect(find.byKey(const Key('linea-justificacion')), findsOneWidget);

    await guardar();
    expect(find.textContaining('Indique la justificación'), findsWidgets);

    await tester.enterText(
      find.byKey(const Key('linea-justificacion')),
      'corta',
    );
    await tester.pump();
    await guardar();

    await tester.enterText(
      find.byKey(const Key('linea-justificacion')),
      'El proveedor subió el precio',
    );
    await tester.pump();
    await tester.ensureVisible(find.text('Guardar'));
    await tester.tap(find.text('Guardar'));
    await tester.pump();
    expect(controlador.guardadas, hasLength(1));
    expect(
      controlador.guardadas.single.justificacionPrecio,
      'El proveedor subió el precio',
    );

    controlador.referencia = ReferenciaLocal(
      referencia: Decimal.parse('80'),
      umbralPct: Decimal.parse('10'),
    );
    await mostrar(
      const LineaSincronizacion(
        construccionId: 7,
        conceptoId: 1,
        cantidad: '1',
        precio: '80',
        descripcion: 'Dentro del umbral',
      ),
    );
    expect(find.text(r'Ref. $80,00'), findsOneWidget);
    expect(find.byKey(const Key('linea-supera')), findsNothing);
    expect(find.byKey(const Key('linea-justificacion')), findsNothing);
    await tester.ensureVisible(find.text('Guardar'));
    await tester.tap(find.text('Guardar'));
    await tester.pump();
    expect(controlador.guardadas, hasLength(2));
    expect(controlador.guardadas.last.justificacionPrecio, isNull);

    controlador.referencia = null;
    await mostrar(
      const LineaSincronizacion(
        construccionId: 7,
        conceptoId: 2,
        cantidad: '1',
        precio: '500',
        descripcion: 'Sin referencia',
      ),
    );
    expect(find.byKey(const Key('linea-referencia')), findsNothing);
    expect(find.byKey(const Key('linea-justificacion')), findsNothing);
    await tester.ensureVisible(find.text('Guardar'));
    await tester.tap(find.text('Guardar'));
    await tester.pump();
    expect(controlador.guardadas, hasLength(3));
  });
}

class _ControladorLinea extends ControladorAplicacion {
  _ControladorLinea(super.dependencias);

  ReferenciaLocal? referencia = ReferenciaLocal(
    referencia: Decimal.parse('80'),
    umbralPct: Decimal.parse('10'),
  );
  final guardadas = <LineaSincronizacion>[];

  @override
  Future<List<OpcionCatalogo>> construcciones() async => const [
    OpcionCatalogo(id: 7, descripcion: 'Cimentación'),
  ];

  @override
  Future<List<OpcionCatalogo>> conceptos() async => const [
    OpcionCatalogo(id: 1, descripcion: 'Excavación'),
    OpcionCatalogo(id: 2, descripcion: 'Otro'),
  ];

  @override
  Future<List<OpcionCatalogo>> unidadesMedida() async => const [];

  @override
  Future<List<ItemPresupuestoOpcion>> itemsPresupuesto(
    int construccionId,
  ) async => const [];

  @override
  Future<bool> obraConPresupuesto(int construccionId) async => false;

  @override
  Future<List<InsumoOpcion>> buscarInsumos(String texto) async => const [];

  @override
  Future<ReferenciaLocal?> referenciaPrecio({
    required int construccionId,
    required int conceptoId,
    int? insumoId,
    int? presupuestoItemId,
  }) async => conceptoId == 1 ? referencia : null;

  @override
  Future<void> agregarLinea(int numeroActa, LineaSincronizacion linea) async {
    guardadas.add(linea);
    aviso = null;
  }
}
