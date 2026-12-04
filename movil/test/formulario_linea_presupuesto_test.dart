import 'package:arquitectos_movil/app/aplicacion.dart';
import 'package:arquitectos_movil/app/controlador.dart';
import 'package:arquitectos_movil/app/tema.dart';
import 'package:arquitectos_movil/core/actas/referencia_precio.dart';
import 'package:arquitectos_movil/core/db/consultas.dart';
import 'package:arquitectos_movil/core/errores/mensajes.dart';
import 'package:arquitectos_movil/funciones/actas/formulario_linea.dart';
import 'package:arquitectos_movil/sincronizacion/mensaje_conflicto.dart';
import 'package:arquitectos_movil/sincronizacion/modelos.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

import 'soporte.dart';

void main() {
  testWidgets(
    'el ítem es obligatorio solo si hay ítems y el motivo va con la marca',
    (tester) async {
      tester.view.physicalSize = const Size(800, 1600);
      tester.view.devicePixelRatio = 1;
      addTearDown(tester.view.reset);

      final carpeta = (await tester.runAsync(
        () => carpetaPrueba('form-item'),
      ))!;
      addTearDown(() => borrarCarpeta(carpeta));
      final dependencias = dependenciasPrueba(
        carpeta: carpeta,
        cliente: ClienteFalso(PaqueteListo(gzip: const [], sha256: '')),
      );
      addTearDown(dependencias.pendientes.cerrar);
      final controlador = _ControladorItem(dependencias);
      const sinItem = LineaSincronizacion(
        construccionId: 7,
        conceptoId: 1,
        cantidad: '1',
        precio: '10',
        descripcion: 'Sin ítem',
      );
      final inicial = ValueNotifier<LineaSincronizacion>(sinItem);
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

      Future<void> guardarSinExito() async {
        final antes = controlador.guardadas.length;
        await tester.ensureVisible(find.text('Guardar'));
        await tester.tap(find.text('Guardar'));
        await tester.pump();
        await tester.pump();
        expect(controlador.guardadas.length, antes);
      }

      await mostrar(sinItem);
      expect(find.byKey(const Key('linea-item')), findsNothing);
      expect(find.byKey(const Key('linea-no-presupuestado')), findsNothing);
      await tester.ensureVisible(find.text('Guardar'));
      await tester.tap(find.text('Guardar'));
      await tester.pump();
      expect(controlador.guardadas, hasLength(1));
      expect(controlador.guardadas.single.noPresupuestado, isFalse);
      expect(controlador.guardadas.single.presupuestoItemId, isNull);

      controlador.conPresupuesto = true;
      controlador.items = const [
        ItemPresupuestoOpcion(id: 10, descripcion: 'Zanja', conceptoId: 2),
        ItemPresupuestoOpcion(id: 20, descripcion: 'Muro', conceptoId: 1),
      ];
      await mostrar(
        const LineaSincronizacion(
          construccionId: 7,
          conceptoId: 1,
          cantidad: '1',
          precio: '10',
          descripcion: 'Con ítems',
        ),
      );
      expect(
        ordenarItemsPresupuesto(controlador.items, 1).map((item) => item.id),
        [20, 10],
      );
      await tester.tap(find.byKey(const Key('linea-item')));
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 400));
      expect(find.text('Muro'), findsOneWidget);
      expect(
        tester.getTopLeft(find.text('Muro')).dy,
        lessThan(tester.getTopLeft(find.text('Zanja')).dy),
      );
      await tester.tap(find.text('Sin ítem de presupuesto').last);
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 400));
      await guardarSinExito();
      expect(find.text(Mensajes.itemPresupuestoRequerido), findsWidgets);

      await tester.tap(find.byKey(const Key('linea-no-presupuestado')));
      await tester.pump();
      await tester.enterText(find.byKey(const Key('linea-motivo')), 'corta');
      await tester.pump();
      await guardarSinExito();
      expect(find.text(Mensajes.motivoNoPresupuestado), findsWidgets);

      await tester.enterText(
        find.byKey(const Key('linea-motivo')),
        'No estaba en el presupuesto',
      );
      await tester.pump();
      await tester.ensureVisible(find.text('Guardar'));
      await tester.tap(find.text('Guardar'));
      await tester.pump();
      expect(controlador.guardadas, hasLength(2));
      expect(controlador.guardadas.last.noPresupuestado, isTrue);
      expect(
        controlador.guardadas.last.motivoNoPresupuestado,
        'No estaba en el presupuesto',
      );
      expect(controlador.guardadas.last.presupuestoItemId, isNull);

      await mostrar(
        const LineaSincronizacion(
          construccionId: 7,
          conceptoId: 1,
          presupuestoItemId: 20,
          cantidad: '1',
          precio: '10',
          descripcion: 'Con ítem',
        ),
      );
      await tester.ensureVisible(find.text('Guardar'));
      await tester.tap(find.text('Guardar'));
      await tester.pump();
      expect(controlador.guardadas, hasLength(3));
      expect(controlador.guardadas.last.presupuestoItemId, 20);
      expect(controlador.guardadas.last.noPresupuestado, isFalse);
      expect(controlador.guardadas.last.motivoNoPresupuestado, isNull);
    },
  );

  testWidgets('un ítem de versión anterior sigue siendo válido', (
    tester,
  ) async {
    tester.view.physicalSize = const Size(800, 1600);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);

    final carpeta = (await tester.runAsync(
      () => carpetaPrueba('form-item-anterior'),
    ))!;
    addTearDown(() => borrarCarpeta(carpeta));
    final dependencias = dependenciasPrueba(
      carpeta: carpeta,
      cliente: ClienteFalso(PaqueteListo(gzip: const [], sha256: '')),
    );
    addTearDown(dependencias.pendientes.cerrar);
    final controlador = _ControladorItem(dependencias)
      ..conPresupuesto = true
      ..items = const [
        ItemPresupuestoOpcion(id: 20, descripcion: 'Muro', conceptoId: 1),
      ];

    await tester.pumpWidget(
      ProviderScope(
        overrides: [controladorProvider.overrideWith((ref) => controlador)],
        child: MaterialApp(
          theme: temaArquitectos(),
          home: const FormularioLineaPantalla(
            numeroActa: 120,
            inicial: LineaSincronizacion(
              construccionId: 7,
              conceptoId: 1,
              presupuestoItemId: 99,
              cantidad: '1',
              precio: '10',
              descripcion: 'Versión anterior',
            ),
          ),
        ),
      ),
    );
    await tester.pump();
    await tester.pump();

    expect(find.text(etiquetaItemVersionAnterior), findsOneWidget);
    expect(find.byKey(const Key('linea-item')), findsNothing);
    expect(find.byKey(const Key('linea-no-presupuestado')), findsNothing);
    await tester.ensureVisible(find.text('Guardar'));
    await tester.tap(find.text('Guardar'));
    await tester.pump();
    expect(controlador.guardadas, hasLength(1));
    expect(controlador.guardadas.single.presupuestoItemId, 99);
    expect(controlador.guardadas.single.noPresupuestado, isFalse);
  });

  testWidgets('obra en obras_con_presupuesto sin ítems exige la marca', (
    tester,
  ) async {
    tester.view.physicalSize = const Size(800, 1600);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);

    final carpeta = (await tester.runAsync(
      () => carpetaPrueba('form-obra-presupuesto'),
    ))!;
    addTearDown(() => borrarCarpeta(carpeta));
    final dependencias = dependenciasPrueba(
      carpeta: carpeta,
      cliente: ClienteFalso(PaqueteListo(gzip: const [], sha256: '')),
    );
    addTearDown(dependencias.pendientes.cerrar);
    final controlador = _ControladorItem(dependencias)..conPresupuesto = true;

    await tester.pumpWidget(
      ProviderScope(
        overrides: [controladorProvider.overrideWith((ref) => controlador)],
        child: MaterialApp(
          theme: temaArquitectos(),
          home: const FormularioLineaPantalla(
            numeroActa: 120,
            inicial: LineaSincronizacion(
              construccionId: 7,
              conceptoId: 1,
              cantidad: '1',
              precio: '10',
              descripcion: 'Sin ítems',
            ),
          ),
        ),
      ),
    );
    await tester.pump();
    await tester.pump();

    expect(find.byKey(const Key('linea-item')), findsNothing);
    expect(find.byKey(const Key('linea-no-presupuestado')), findsOneWidget);
    await tester.ensureVisible(find.text('Guardar'));
    await tester.tap(find.text('Guardar'));
    await tester.pump();
    expect(controlador.guardadas, isEmpty);
    expect(find.text(Mensajes.itemPresupuestoRequerido), findsWidgets);

    await tester.tap(find.byKey(const Key('linea-no-presupuestado')));
    await tester.pump();
    await tester.enterText(
      find.byKey(const Key('linea-motivo')),
      'No estaba en el presupuesto',
    );
    await tester.pump();
    await tester.ensureVisible(find.text('Guardar'));
    await tester.tap(find.text('Guardar'));
    await tester.pump();
    expect(controlador.guardadas, hasLength(1));
    expect(controlador.guardadas.single.noPresupuestado, isTrue);
    expect(controlador.guardadas.single.presupuestoItemId, isNull);
    expect(
      controlador.guardadas.single.motivoNoPresupuestado,
      'No estaba en el presupuesto',
    );
  });
}

class _ControladorItem extends ControladorAplicacion {
  _ControladorItem(super.dependencias);

  List<ItemPresupuestoOpcion> items = const [];
  var conPresupuesto = false;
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
  ) async => items;

  @override
  Future<bool> obraConPresupuesto(int construccionId) async => conPresupuesto;

  @override
  Future<List<InsumoOpcion>> buscarInsumos(String texto) async => const [];

  @override
  Future<ReferenciaLocal?> referenciaPrecio({
    required int construccionId,
    required int conceptoId,
    int? insumoId,
    int? presupuestoItemId,
  }) async => null;

  @override
  Future<void> agregarLinea(int numeroActa, LineaSincronizacion linea) async {
    guardadas.add(linea);
    aviso = null;
  }
}
