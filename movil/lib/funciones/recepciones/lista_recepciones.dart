import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../app/aplicacion.dart';
import '../../app/formulario_adaptable.dart';
import 'recepciones_modelos.dart';

class ListaRecepciones extends ConsumerStatefulWidget {
  const ListaRecepciones({super.key});

  @override
  ConsumerState<ListaRecepciones> createState() => _EstadoLista();
}

class _EstadoLista extends ConsumerState<ListaRecepciones> {
  final _busqueda = TextEditingController();
  List<OrdenPendiente> _ordenes = const [];
  var _cargando = true;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _cargar());
  }

  @override
  void dispose() {
    _busqueda.dispose();
    super.dispose();
  }

  Future<void> _cargar() async {
    final ordenes = await ref
        .read(controladorProvider)
        .listarOrdenesRecepcion(_busqueda.text);
    if (!mounted) {
      return;
    }
    setState(() {
      _ordenes = ordenes;
      _cargando = false;
    });
  }

  @override
  Widget build(BuildContext context) {
    final grupos = <String, List<OrdenPendiente>>{};
    for (final orden in _ordenes) {
      grupos.putIfAbsent(orden.construccion, () => []).add(orden);
    }
    return Scaffold(
      appBar: AppBar(title: const Text('Recepciones')),
      body: RefreshIndicator(
        onRefresh: () => ref.read(controladorProvider).sincronizar(),
        child: _cargando
            ? const Center(child: Text('Cargando…'))
            : CuerpoFormulario(
                anchoMaximo: 720,
                children: [
                  TextField(
                    key: const Key('buscar-orden'),
                    controller: _busqueda,
                    decoration: const InputDecoration(
                      labelText: 'Buscar por número o proveedor',
                    ),
                    onChanged: (_) => _cargar(),
                  ),
                  const SizedBox(height: 16),
                  if (_ordenes.isEmpty)
                    const Text('No hay órdenes pendientes de recibir.')
                  else
                    for (final entrada in grupos.entries) ...[
                      Text(
                        entrada.key,
                        style: Theme.of(context).textTheme.titleSmall,
                      ),
                      const SizedBox(height: 8),
                      for (final orden in entrada.value)
                        Card(
                          child: ListTile(
                            title: Text(orden.numeroTexto),
                            subtitle: Text(
                              '${orden.proveedor}\nEntrega: ${orden.fechaEntrega ?? 'sin fecha'} · ${orden.porcentaje}% recibido',
                            ),
                            trailing: orden.pendienteEnvio
                                ? const Text('Pendiente de enviar')
                                : null,
                            onTap: () =>
                                context.push('/recepciones/${orden.id}'),
                          ),
                        ),
                    ],
                ],
              ),
      ),
    );
  }
}
