import 'package:decimal/decimal.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../app/aplicacion.dart';
import '../../app/formulario_adaptable.dart';
import 'recepciones_modelos.dart';

class VistaOrdenMovil {
  const VistaOrdenMovil({
    required this.orden,
    required this.lineas,
    required this.recepciones,
  });

  final OrdenPendiente orden;
  final List<LineaOrden> lineas;
  final List<RecepcionLocal> recepciones;
}

class DetalleOrdenMovil extends ConsumerStatefulWidget {
  const DetalleOrdenMovil({super.key, required this.ordenId, this.vista});

  final int ordenId;
  final VistaOrdenMovil? vista;

  @override
  ConsumerState<DetalleOrdenMovil> createState() => _EstadoDetalle();
}

class _EstadoDetalle extends ConsumerState<DetalleOrdenMovil> {
  VistaOrdenMovil? _vista;

  @override
  void initState() {
    super.initState();
    _vista = widget.vista;
    if (widget.vista == null) {
      WidgetsBinding.instance.addPostFrameCallback((_) => _cargar());
    }
  }

  Future<void> _cargar() async {
    final datos = await ref
        .read(controladorProvider)
        .detalleRecepcion(widget.ordenId);
    if (!mounted || datos.orden == null) {
      return;
    }
    setState(() {
      _vista = VistaOrdenMovil(
        orden: datos.orden!,
        lineas: datos.lineas,
        recepciones: datos.recepciones,
      );
    });
  }

  @override
  Widget build(BuildContext context) {
    final vista = _vista;
    if (vista == null) {
      return const Scaffold(body: Center(child: Text('Cargando…')));
    }
    final puedeRegistrar =
        !(vista.orden.saldo == Decimal.zero && vista.orden.estado == 4);
    return Scaffold(
      appBar: AppBar(title: Text(vista.orden.numeroTexto)),
      body: CuerpoFormulario(
        anchoMaximo: 720,
        children: [
          Text(vista.orden.proveedor),
          const SizedBox(height: 12),
          for (final linea in vista.lineas)
            Card(
              child: ListTile(
                title: Text(linea.descripcion),
                subtitle: Text(
                  '${linea.unidad ?? ''} · Pedido ${linea.cantidad} · Recibido ${linea.recibido} · Saldo ${linea.saldo}',
                ),
              ),
            ),
          const SizedBox(height: 8),
          Text('Recepciones', style: Theme.of(context).textTheme.titleSmall),
          if (vista.recepciones.isEmpty)
            const Text('Todavía no hay recepciones.'),
          for (final recepcion in vista.recepciones)
            Card(
              child: ListTile(
                title: Text(
                  '${recepcion.tipoSoporte == 2 ? 'Factura' : 'Remisión'} ${recepcion.numeroSoporte}',
                ),
                subtitle: Text(
                  '${recepcion.fechaSoporte} · ${recepcion.estadoLocal}',
                ),
                trailing: recepcion.estadoLocal == 'nuevo'
                    ? TextButton(
                        onPressed: () async {
                          await ref
                              .read(controladorProvider)
                              .descartarRecepcion(recepcion.localId);
                          await _cargar();
                        },
                        child: const Text('Descartar'),
                      )
                    : null,
              ),
            ),
          const SizedBox(height: 16),
          FilledButton(
            onPressed: puedeRegistrar
                ? () => context.push('/recepciones/${widget.ordenId}/nueva')
                : null,
            child: const Text('Registrar recepción'),
          ),
        ],
      ),
    );
  }
}
