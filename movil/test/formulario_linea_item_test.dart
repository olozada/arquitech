import 'package:arquitectos_movil/app/tema.dart';
import 'package:arquitectos_movil/funciones/actas/formulario_linea.dart';
import 'package:arquitectos_movil/sincronizacion/mensaje_conflicto.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

void main() {
  test('item fuera del paquete se reconoce', () {
    expect(
      itemPresupuestoFueraDePaquete(
        presupuestoItemId: 99,
        idsEnPaquete: const [44],
      ),
      isTrue,
    );
    expect(
      itemPresupuestoFueraDePaquete(
        presupuestoItemId: 44,
        idsEnPaquete: const [44],
      ),
      isFalse,
    );
    expect(
      itemPresupuestoFueraDePaquete(
        presupuestoItemId: 99,
        idsEnPaquete: const [],
      ),
      isFalse,
    );
  });

  testWidgets('muestra ítem de versión anterior si no está en el paquete', (
    tester,
  ) async {
    await tester.pumpWidget(
      MaterialApp(
        theme: temaArquitectos(),
        home: const Scaffold(body: EtiquetaItemVersionAnterior()),
      ),
    );
    expect(find.text(etiquetaItemVersionAnterior), findsOneWidget);
    expect(find.byKey(const Key('linea-item')), findsNothing);
  });
}
