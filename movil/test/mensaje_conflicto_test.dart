import 'package:arquitectos_movil/core/errores/mensajes.dart';
import 'package:arquitectos_movil/sincronizacion/mensaje_conflicto.dart';
import 'package:arquitectos_movil/sincronizacion/modelos.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('detecta reasignación por presupuesto_item_id distinto', () {
    expect(
      conflictoPorReasignacionPresupuesto(
        tipo: 'EditarLinea',
        payloadJson:
            '{"linea":{"presupuestoItemId":10,"cantidad":"1","precio":"1"}}',
        lineaServidor: {'presupuestoItemId': 55},
      ),
      isTrue,
    );
    expect(
      conflictoPorReasignacionPresupuesto(
        tipo: 'EditarLinea',
        payloadJson: '{"linea":{"presupuestoItemId":10}}',
        lineaServidor: {'presupuestoItemId': 10},
      ),
      isFalse,
    );
  });

  test('mensajeConflictoLinea usa texto de reasignación', () {
    final mensaje = mensajeConflictoLinea(
      fila: const FilaColaMensaje(
        tipo: 'EditarLinea',
        payloadJson: '{"linea":{"presupuestoItemId":1}}',
      ),
      resultado: ResultadoOperacion(
        idOperacion: 'op',
        estado: 'Conflicto',
        mensaje: Mensajes.conflictoLinea,
        lineaServidor: {'presupuestoItemId': 2},
      ),
    );
    expect(mensaje, Mensajes.conflictoReasignacionPresupuesto);
  });
}
