import 'dart:convert';

import 'package:arquitectos_movil/app/tema.dart';
import 'package:arquitectos_movil/funciones/presupuestos/detalle_presupuesto.dart';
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
}
