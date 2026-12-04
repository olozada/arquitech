import 'dart:convert';

import 'package:material_ui/material_ui.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../app/aplicacion.dart';
import '../../app/formulario_adaptable.dart';
import '../../core/db/consultas.dart';
import '../../core/db/pendientes_db.dart';
import '../../sincronizacion/modelos.dart';
import 'comparacion_fallida.dart';

class PendientesPantalla extends ConsumerStatefulWidget {
  const PendientesPantalla({super.key});

  @override
  ConsumerState<PendientesPantalla> createState() => _EstadoPendientes();
}

class _EstadoPendientes extends ConsumerState<PendientesPantalla> {
  List<OperacionFallidaRegistro> _fallidas = const [];
  List<ResumenCola> _cola = const [];
  List<AdjuntoPendiente> _fotos = const [];
  var _cargando = true;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _cargar());
  }

  Future<void> _cargar() async {
    final controlador = ref.read(controladorProvider);
    final fallidas = await controlador.listarFallidas();
    final cola = await controlador.listarCola();
    final fotos = await controlador.adjuntosAgotados();
    if (!mounted) {
      return;
    }
    setState(() {
      _fallidas = fallidas;
      _cola = cola;
      _fotos = fotos;
      _cargando = false;
    });
  }

  LineaSincronizacion? _lineaDesde(OperacionFallidaRegistro registro) {
    try {
      final mapa = jsonDecode(registro.payloadJson) as Map<String, Object?>;
      final linea = mapa['linea'];
      if (linea is Map) {
        return LineaSincronizacion.desdeJson(Map<String, Object?>.from(linea));
      }
    } catch (_) {
      return null;
    }
    return null;
  }

  Future<void> _rehacer(OperacionFallidaRegistro registro) async {
    final linea = _lineaDesde(registro);
    if (linea == null) {
      return;
    }
    final controlador = ref.read(controladorProvider);
    await controlador.descartarFallida(registro.idOperacion);
    if (!mounted) {
      return;
    }
    final localId = registro.localId;
    if (registro.tipo == 'AgregarLinea' || localId == null) {
      await context.push(
        '/actas/${registro.numeroActa}/linea/nueva',
        extra: linea,
      );
    } else {
      await context.push(
        '/actas/${registro.numeroActa}/linea/$localId',
        extra: linea,
      );
    }
    await _cargar();
  }

  @override
  Widget build(BuildContext context) {
    final controlador = ref.watch(controladorProvider);
    final tema = Theme.of(context);
    final titulo = tema.textTheme.titleSmall?.copyWith(
      fontWeight: FontWeight.w700,
    );
    const negrita = TextStyle(fontWeight: FontWeight.w700);
    return Scaffold(
      appBar: AppBar(title: const Text('Pendientes')),
      body: _cargando
          ? const Center(child: Text('Cargando…'))
          : CuerpoFormulario(
              anchoMaximo: 720,
              children: [
                Text('En cola: ${controlador.pendientes}'),
                const SizedBox(height: 8),
                Text('Fallidas: ${controlador.fallidas}'),
                const SizedBox(height: 16),
                if (_cola.isNotEmpty) ...[
                  Semantics(
                    header: true,
                    child: Text('Por sincronizar', style: titulo),
                  ),
                  const SizedBox(height: 8),
                  for (final item in _cola)
                    Card(
                      child: ListTile(
                        title: Text(
                          item.tipo == 'RegistrarRecepcion'
                              ? 'Recepción · ${item.tipo}'
                              : 'Acta ${item.numeroActa} · ${item.tipo}',
                          style: negrita,
                        ),
                        subtitle: Text('Secuencia ${item.secuencia}'),
                      ),
                    ),
                  const SizedBox(height: 16),
                ],
                if (_fallidas.isEmpty)
                  const Text('No hay operaciones fallidas.')
                else ...[
                  Semantics(
                    header: true,
                    child: Text('Rechazadas o en conflicto', style: titulo),
                  ),
                  const SizedBox(height: 8),
                  for (final registro in _fallidas) ...[
                    Card(
                      child: Padding(
                        padding: const EdgeInsets.all(12),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(
                              registro.tipo == 'RegistrarRecepcion'
                                  ? 'Recepción'
                                  : 'Acta ${registro.numeroActa}',
                              style: negrita,
                            ),
                            Text('${registro.tipo} · ${registro.estado}'),
                            const SizedBox(height: 4),
                            Text(
                              registro.mensaje,
                              style: tema.textTheme.bodyMedium?.copyWith(
                                color: tema.colorScheme.onSurfaceVariant,
                              ),
                            ),
                            const SizedBox(height: 8),
                            ComparacionFallidaVista(
                              datos: ComparacionFallida.desde(registro),
                            ),
                            const SizedBox(height: 8),
                            // En fila si cabe; si no (texto grande), apilados.
                            OverflowBar(
                              alignment: MainAxisAlignment.spaceBetween,
                              overflowAlignment: OverflowBarAlignment.end,
                              spacing: 8,
                              overflowSpacing: 8,
                              children: [
                                TextButton(
                                  onPressed: () async {
                                    if (registro.tipo == 'RegistrarRecepcion' &&
                                        registro.localId != null) {
                                      await controlador.descartarRecepcion(
                                        registro.localId!,
                                      );
                                      await controlador.descartarFallida(
                                        registro.idOperacion,
                                      );
                                    } else {
                                      await controlador.descartarFallida(
                                        registro.idOperacion,
                                      );
                                    }
                                    await _cargar();
                                  },
                                  child: const Text('Descartar'),
                                ),
                                if (_lineaDesde(registro) != null)
                                  // El tema da a FilledButton ancho mínimo
                                  // infinito; aquí se usa el ancho del texto.
                                  FilledButton(
                                    style: FilledButton.styleFrom(
                                      minimumSize: const Size(88, 48),
                                    ),
                                    onPressed: () => _rehacer(registro),
                                    child: const Text('Rehacer'),
                                  ),
                              ],
                            ),
                          ],
                        ),
                      ),
                    ),
                  ],
                ],
                if (_fotos.isNotEmpty) ...[
                  const SizedBox(height: 16),
                  Text('Fotos sin subir', style: titulo),
                  for (final foto in _fotos)
                    Card(
                      child: ListTile(
                        title: Text(foto.nombre),
                        subtitle: Text(
                          foto.ultimoError ?? 'No se pudo subir el soporte.',
                        ),
                        trailing: OverflowBar(
                          spacing: 8,
                          children: [
                            TextButton(
                              onPressed: () async {
                                await controlador.reintentarAdjunto(
                                  foto.idCliente,
                                );
                                await controlador.sincronizar();
                                await _cargar();
                              },
                              child: const Text('Reintentar'),
                            ),
                            TextButton(
                              onPressed: () async {
                                await controlador.descartarFoto(foto.idCliente);
                                await _cargar();
                              },
                              child: const Text('Descartar foto'),
                            ),
                          ],
                        ),
                      ),
                    ),
                ],
              ],
            ),
    );
  }
}
