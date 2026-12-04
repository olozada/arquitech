import 'package:arquitectos_movil/app/tema.dart';
import 'package:arquitectos_movil/core/actas/etapa_acta.dart';
import 'package:arquitectos_movil/core/db/consultas.dart';
import 'package:arquitectos_movil/core/errores/mensajes.dart';
import 'package:arquitectos_movil/funciones/actas/detalle_acta.dart';
import 'package:arquitectos_movil/funciones/actas/detalle_acta_acciones.dart';
import 'package:decimal/decimal.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';

final _lineaEjemplo = LineaDetalle(
  localId: 's1',
  construccionId: 7,
  construccion: 'Cimentación',
  conceptoId: 1,
  tipoUsuarioId: 3,
  perfil: 'Contratista',
  descripcion: 'Excavación manual',
  cantidad: '2.0000',
  precio: '750.00',
  subtotal: '1500.00',
  aprobado: true,
  estadoLocal: 'sincronizado',
);

DetalleActa _detalle({
  EtapaActa etapa = EtapaActa.borrador,
  List<LineaDetalle>? lineas,
  Decimal? totalAprobado,
  Decimal? totalPendiente,
}) {
  return DetalleActa(
    numero: 120,
    fechaInicial: '2026-11-01',
    fechaFinal: '2026-11-30',
    arquitecto: 'Ana Arquitecta',
    revisor: 'Rosa Revisor',
    contratista: 'Carlos Contratista',
    observacion: 'Obra norte',
    etapa: etapa,
    totalAprobado: totalAprobado ?? Decimal.parse('1500'),
    totalPendiente: totalPendiente ?? Decimal.zero,
    lineas: lineas ?? [_lineaEjemplo],
  );
}

class _SinAcciones implements DetalleActaAcciones {
  @override
  bool esRevisor() => false;

  @override
  bool puedeAgregarLinea(EtapaActa etapa) => false;

  @override
  bool puedeEditarLinea(LineaDetalle linea, EtapaActa etapa) => false;

  @override
  Future<void> aprobarTodasLineas(int numeroActa) async {}

  @override
  Future<void> eliminarLinea(int numeroActa, String localId) async {}

  @override
  Future<void> revisarLinea(
    int numeroActa,
    String localId,
    bool aprobado,
  ) async {}
}

void main() {
  testWidgets('acta cerrada: sin acciones de edición', (tester) async {
    await tester.pumpWidget(
      MaterialApp(
        home: DetalleActaLayout(
          numero: 120,
          acciones: _SinAcciones(),
          detalle: _detalle(etapa: EtapaActa.cerrada),
        ),
      ),
    );

    expect(find.text('Excavación manual'), findsOneWidget);
    expect(find.text('Cimentación'), findsOneWidget);
    expect(find.text('Cerrada'), findsOneWidget);
    expect(find.text(Mensajes.avisoCerrada), findsOneWidget);
    expect(find.text('Agregar línea'), findsNothing);
    expect(find.text('Editar'), findsNothing);
    expect(find.text('Eliminar'), findsNothing);
    expect(find.byType(Switch), findsNothing);
  });

  testWidgets('fuera de Borrador oculta agregar, editar y eliminar', (
    tester,
  ) async {
    await tester.pumpWidget(
      MaterialApp(
        home: DetalleActaLayout(
          numero: 120,
          acciones: _ArquitectoEdita(),
          detalle: _detalle(etapa: EtapaActa.enRevision),
        ),
      ),
    );
    expect(find.text('En revisión'), findsOneWidget);
    expect(find.text(Mensajes.enRevision), findsOneWidget);
    expect(find.text('Agregar línea'), findsNothing);
    expect(find.text('Editar'), findsNothing);
    expect(find.text('Eliminar'), findsNothing);
  });

  testWidgets('el revisor solo ve Aprobar/Rechazar en En revisión', (
    tester,
  ) async {
    await tester.pumpWidget(
      MaterialApp(
        home: DetalleActaLayout(
          numero: 120,
          acciones: _Revisor(),
          detalle: _detalle(etapa: EtapaActa.borrador),
        ),
      ),
    );
    expect(find.byType(Switch), findsNothing);
    expect(find.text('Aprobar todas'), findsNothing);

    await tester.pumpWidget(
      MaterialApp(
        home: DetalleActaLayout(
          numero: 120,
          acciones: _Revisor(),
          detalle: _detalle(etapa: EtapaActa.enRevision),
        ),
      ),
    );
    expect(find.byType(Switch), findsOneWidget);
    expect(find.text('Aprobar todas'), findsOneWidget);
    expect(find.text('Agregar línea'), findsNothing);
    expect(find.text(Mensajes.enRevision), findsNothing);
  });

  testWidgets('aviso de edición según la etapa', (tester) async {
    Future<void> mostrar(EtapaActa etapa) {
      return tester.pumpWidget(
        MaterialApp(
          home: DetalleActaLayout(
            numero: 120,
            acciones: _ArquitectoEdita(),
            detalle: _detalle(etapa: etapa),
          ),
        ),
      );
    }

    await mostrar(EtapaActa.enRevision);
    expect(find.text(Mensajes.enRevision), findsOneWidget);
    expect(find.text(Mensajes.avisoRevisada), findsNothing);
    expect(find.text(Mensajes.avisoCerrada), findsNothing);

    await mostrar(EtapaActa.revisada);
    expect(find.text(Mensajes.avisoRevisada), findsOneWidget);
    expect(find.text(Mensajes.enRevision), findsNothing);

    await mostrar(EtapaActa.cerrada);
    expect(find.text(Mensajes.avisoCerrada), findsOneWidget);
    expect(find.text(Mensajes.avisoRevisada), findsNothing);
  });

  testWidgets('línea propia sin descripción y sin sincronizar', (tester) async {
    final nueva = LineaDetalle(
      localId: 'c1',
      construccionId: 7,
      construccion: 'Cimentación',
      conceptoId: 1,
      tipoUsuarioId: 2,
      perfil: 'Arquitecto',
      descripcion: '',
      cantidad: '3.5',
      precio: '45000',
      subtotal: '157500',
      aprobado: true,
      estadoLocal: 'nuevo',
    );
    await tester.pumpWidget(
      MaterialApp(
        home: DetalleActaLayout(
          numero: 120,
          acciones: _ArquitectoEdita(),
          detalle: _detalle(
            lineas: [nueva],
            totalAprobado: Decimal.parse('157500'),
          ),
        ),
      ),
    );

    expect(find.text('Sin descripción'), findsOneWidget);
    expect(find.text('Arquitecto'), findsOneWidget);
    expect(find.text('Aprobada'), findsOneWidget);
    expect(find.text('Sin sincronizar'), findsOneWidget);
    expect(find.text('Agregar línea'), findsOneWidget);
    expect(find.text('Editar'), findsOneWidget);
    expect(find.text('Eliminar'), findsOneWidget);
    expect(find.text('Borrador'), findsOneWidget);
  });

  testWidgets('revisor: el interruptor se anuncia como «Aprobar»', (
    tester,
  ) async {
    final manejador = tester.ensureSemantics();
    await tester.pumpWidget(
      MaterialApp(
        home: DetalleActaLayout(
          numero: 120,
          acciones: _Revisor(),
          detalle: _detalle(etapa: EtapaActa.enRevision),
        ),
      ),
    );
    expect(
      tester.getSemantics(find.byType(Switch)),
      matchesSemantics(
        label: 'Aprobar',
        hasToggledState: true,
        isToggled: true,
        hasEnabledState: true,
        isEnabled: true,
        isFocusable: true,
        hasTapAction: true,
        hasFocusAction: true,
      ),
    );
    manejador.dispose();
  });

  testWidgets('línea pendiente: badge y total pendiente visibles', (
    tester,
  ) async {
    final pendiente = LineaDetalle(
      localId: 'p1',
      construccionId: 7,
      construccion: 'Cimentación',
      conceptoId: 1,
      tipoUsuarioId: 3,
      perfil: 'Contratista',
      descripcion: 'Encofrado',
      cantidad: '2.0000',
      precio: '100.00',
      subtotal: '200.00',
      aprobado: null,
      estadoLocal: 'sincronizado',
    );
    await tester.pumpWidget(
      MaterialApp(
        theme: temaArquitectos(),
        home: DetalleActaLayout(
          numero: 88,
          acciones: _Revisor(),
          detalle: _detalle(
            etapa: EtapaActa.enRevision,
            lineas: [pendiente],
            totalAprobado: Decimal.zero,
            totalPendiente: Decimal.parse('200'),
          ),
        ),
      ),
    );

    expect(find.text('Pendiente'), findsOneWidget);
    expect(find.text('Pendiente:'), findsOneWidget);
    expect(find.text(r'$200'), findsNWidgets(2));
  });

  for (final tamano in const [Size(320, 568), Size(1280, 800)]) {
    testWidgets(
      'detalle sin desbordes en ${tamano.width.toInt()}×${tamano.height.toInt()}',
      (tester) async {
        tester.view.physicalSize = tamano;
        tester.view.devicePixelRatio = 1;
        addTearDown(tester.view.reset);
        final rechazada = LineaDetalle(
          localId: 'c2',
          construccionId: 8,
          construccion: 'Estructura en hormigón reforzado',
          conceptoId: 1,
          tipoUsuarioId: 3,
          perfil: 'Contratista',
          descripcion: 'Suministro e instalación de acero de refuerzo',
          cantidad: '1200',
          precio: '708333.33',
          subtotal: '850000000',
          aprobado: false,
          estadoLocal: 'editado',
        );
        await tester.pumpWidget(
          MaterialApp(
            theme: temaArquitectos(),
            home: DetalleActaLayout(
              numero: 1,
              acciones: _RevisorEdita(),
              enLinea: true,
              onPdf: (_) async {},
              detalle: DetalleActa(
                numero: 1,
                fechaInicial: '2026-11-01',
                fechaFinal: '2026-11-30',
                arquitecto: 'Carlos Méndez Rodríguez',
                revisor: 'Laura Gómez',
                contratista: 'Constructora Alfa y Asociados S. A. S.',
                observacion: 'Obra norte',
                etapa: EtapaActa.enRevision,
                totalAprobado: Decimal.parse('45400000'),
                totalPendiente: Decimal.zero,
                lineas: [_lineaEjemplo, rechazada],
              ),
            ),
          ),
        );
        expect(tester.takeException(), isNull);
        expect(find.text('PDF'), findsOneWidget);
        expect(find.text('En revisión'), findsOneWidget);
        await tester.scrollUntilVisible(
          find.text('Rechazada'),
          200,
          scrollable: find.byType(Scrollable).first,
        );
        expect(tester.takeException(), isNull);
        expect(find.text('Rechazada'), findsOneWidget);
      },
    );
  }

  testWidgets('el aviso de datos actualizados no se pinta como error', (
    tester,
  ) async {
    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(
          body: Column(
            children: [
              AvisoTexto(Mensajes.datosActualizados),
              AvisoTexto(Mensajes.sinConexion),
            ],
          ),
        ),
      ),
    );
    final esquema = Theme.of(tester.element(find.byType(Scaffold))).colorScheme;
    final cajas = tester
        .widgetList<DecoratedBox>(
          find.descendant(
            of: find.byType(AvisoTexto),
            matching: find.byType(DecoratedBox),
          ),
        )
        .map((caja) => (caja.decoration as BoxDecoration).color)
        .toList();
    expect(cajas, [esquema.primaryContainer, esquema.errorContainer]);
    expect(find.byIcon(Icons.check_circle_outline), findsOneWidget);
    expect(find.byIcon(Icons.error_outline), findsOneWidget);
  });

  testWidgets('el ícono de sobreprecio y la justificación del revisor', (
    tester,
  ) async {
    final sobrePrecio = LineaDetalle(
      localId: 's9',
      construccionId: 7,
      construccion: 'Cimentación',
      conceptoId: 1,
      tipoUsuarioId: 3,
      perfil: 'Contratista',
      descripcion: 'Acero',
      cantidad: '1.0000',
      precio: '200.00',
      subtotal: '200.00',
      aprobado: null,
      estadoLocal: 'sincronizado',
      superaReferencia: true,
      justificacionPrecio: 'El proveedor subió el precio',
    );

    await tester.pumpWidget(
      MaterialApp(
        home: DetalleActaLayout(
          numero: 120,
          acciones: _Revisor(),
          detalle: _detalle(etapa: EtapaActa.enRevision, lineas: [sobrePrecio]),
        ),
      ),
    );
    expect(find.byKey(const Key('supera-s9')), findsOneWidget);
    expect(find.text('El proveedor subió el precio'), findsOneWidget);

    await tester.pumpWidget(
      MaterialApp(
        home: DetalleActaLayout(
          numero: 120,
          acciones: _SinAcciones(),
          detalle: _detalle(lineas: [sobrePrecio]),
        ),
      ),
    );
    expect(find.byKey(const Key('supera-s9')), findsOneWidget);
    expect(find.text('El proveedor subió el precio'), findsNothing);
  });

  testWidgets('la línea no presupuestada muestra la etiqueta y el motivo', (
    tester,
  ) async {
    final suelta = LineaDetalle(
      localId: 's8',
      construccionId: 7,
      construccion: 'Cimentación',
      conceptoId: 1,
      tipoUsuarioId: 3,
      perfil: 'Contratista',
      descripcion: 'Extra',
      cantidad: '1.0000',
      precio: '10.00',
      subtotal: '10.00',
      aprobado: null,
      estadoLocal: 'sincronizado',
      noPresupuestado: true,
      motivoNoPresupuestado: 'No estaba en el presupuesto',
    );
    await tester.pumpWidget(
      MaterialApp(
        home: DetalleActaLayout(
          numero: 120,
          acciones: _SinAcciones(),
          detalle: _detalle(lineas: [suelta]),
        ),
      ),
    );
    expect(find.byKey(const Key('no-presupuestado-s8')), findsOneWidget);
    expect(find.text('No presupuestado'), findsOneWidget);
    expect(find.text('No estaba en el presupuesto'), findsOneWidget);
  });
}

class _Revisor extends _SinAcciones {
  @override
  bool esRevisor() => true;
}

class _RevisorEdita extends _SinAcciones {
  @override
  bool esRevisor() => true;

  @override
  bool puedeAgregarLinea(EtapaActa etapa) => etapa.permiteEditarLineas;

  @override
  bool puedeEditarLinea(LineaDetalle linea, EtapaActa etapa) =>
      etapa.permiteEditarLineas;
}

class _ArquitectoEdita extends _SinAcciones {
  @override
  bool puedeAgregarLinea(EtapaActa etapa) => etapa.permiteEditarLineas;

  @override
  bool puedeEditarLinea(LineaDetalle linea, EtapaActa etapa) =>
      etapa.permiteEditarLineas && linea.tipoUsuarioId == 2;
}
