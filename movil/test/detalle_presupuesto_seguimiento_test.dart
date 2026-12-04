import 'dart:convert';

import 'package:arquitectos_movil/app/tema.dart';
import 'package:arquitectos_movil/core/decimal/dinero.dart';
import 'package:arquitectos_movil/funciones/presupuestos/detalle_presupuesto.dart';
import 'package:arquitectos_movil/funciones/presupuestos/grafico_acumulado_mensual.dart';
import 'package:arquitectos_movil/funciones/presupuestos/presupuesto_modelos.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

import 'presupuesto_modelos_test.dart';

void main() {
  testWidgets('seguimiento muestra retirados y total ejecutado cuadra', (
    tester,
  ) async {
    final seguimientoJson = jsonEncode({
      'presupuestoId': 1,
      'construccion': 'Cimentación',
      'resumen': detallePresupuestoPrueba['resumen'],
      'ejecutado': 500,
      'proyeccion': 900,
      'noPresupuestado': 0,
      'capitulos': [],
      'items': [
        {
          'itemId': 44,
          'capituloId': 9,
          'capitulo': 'Obra gris',
          'codigo': '1.1',
          'descripcion': 'Excavación',
          'unidad': 'm³',
          'cantidadPresupuestada': 12.5,
          'cantidadEjecutada': 6,
          'avanceFisico': 0.48,
          'valorPresupuestado': 1000,
          'valorEjecutado': 480,
          'avanceFinanciero': 0.48,
          'saldo': 520,
          'precioPresupuestado': 80,
          'precioActas': 80,
          'proyeccionCierre': 1000,
        },
      ],
      'noPresupuestados': [],
      'retirados': [
        {
          'itemId': 45,
          'capitulo': 'Ejecutado de ítems retirados',
          'codigo': '1.2',
          'descripcion': 'Retirado',
          'unidad': 'm³',
          'cantidadPresupuestada': 0,
          'cantidadEjecutada': 1,
          'avanceFisico': 0,
          'valorPresupuestado': 0,
          'valorEjecutado': 20,
          'avanceFinanciero': 0,
          'saldo': -20,
          'precioPresupuestado': 0,
          'precioActas': 20,
          'proyeccionCierre': 20,
        },
      ],
      'acumuladoMensual': [],
    });
    final seguimiento = SeguimientoPresupuestoVista.desdeJson(seguimientoJson);
    expect(seguimiento.totalEjecutadoVisible, seguimiento.ejecutado);

    await tester.pumpWidget(
      MaterialApp(
        theme: temaArquitectos(),
        home: Scaffold(body: vistaSeguimientoPresupuestoPrueba(seguimiento)),
      ),
    );

    expect(find.text('Ejecutado de ítems retirados'), findsOneWidget);
    expect(find.textContaining('Retirado'), findsOneWidget);
    expect(find.textContaining('500'), findsWidgets);
  });

  testWidgets('el material recibido se muestra aparte del ejecutado', (
    tester,
  ) async {
    final seguimiento = SeguimientoPresupuestoVista.desdeJson(
      jsonEncode({
        'construccion': 'Cimentación',
        'resumen': detallePresupuestoPrueba['resumen'],
        'ejecutado': 480,
        'proyeccion': 900,
        'noPresupuestado': 0,
        'items': [
          {
            'itemId': 44,
            'capituloId': 9,
            'capitulo': 'Obra gris',
            'codigo': '1.1',
            'descripcion': 'Excavación',
            'unidad': 'm³',
            'cantidadPresupuestada': 12.5,
            'cantidadEjecutada': 6,
            'avanceFisico': 0.48,
            'valorPresupuestado': 1000,
            'valorEjecutado': 480,
            'saldo': 520,
            'precioActas': 80,
            'proyeccionCierre': 1000,
            'materialRecibido': 40,
          },
        ],
        'noPresupuestados': [],
        'retirados': [],
        'acumuladoMensual': [
          {'anio': 2025, 'mes': 10, 'ejecutado': 300, 'acumulado': 500},
        ],
        'materialRecibido': 70,
      }),
    );
    expect(seguimiento.totalEjecutadoVisible, 480);

    await tester.pumpWidget(
      MaterialApp(
        theme: temaArquitectos(),
        home: Scaffold(body: vistaSeguimientoPresupuestoPrueba(seguimiento)),
      ),
    );
    await tester.pump();

    expect(find.byKey(const Key('material-recibido-total')), findsOneWidget);
    expect(find.byKey(const Key('material-recibido-44')), findsOneWidget);
    expect(
      find.textContaining('Material recibido (informativo)'),
      findsNWidgets(2),
    );
    final ejecutado = tester.widget<Text>(
      find.byKey(const Key('ejecutado-visible')),
    );
    expect(ejecutado.data, contains(dineroPresupuesto(480)));
    expect(ejecutado.data, isNot(contains(dineroPresupuesto(70))));
    expect(ejecutado.data, isNot(contains(dineroPresupuesto(40))));
    expect(find.byType(GraficoAcumuladoMensual), findsOneWidget);
    expect(
      find.descendant(
        of: find.byType(GraficoAcumuladoMensual),
        matching: find.textContaining('Material recibido'),
      ),
      findsNothing,
    );
  });
}
