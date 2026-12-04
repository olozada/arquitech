import 'package:decimal/decimal.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:image_picker/image_picker.dart';
import 'package:material_ui/material_ui.dart';

import '../../app/aplicacion.dart';
import '../../app/formulario_adaptable.dart';
import 'recepciones_modelos.dart';

class _BorradorLinea {
  _BorradorLinea({
    required this.insumoId,
    required this.descripcion,
    this.detalleId,
    required this.pedido,
    required this.saldo,
    required this.conforme,
    required this.rechazado,
    TextEditingController? observacion,
  }) : observacion = observacion ?? TextEditingController();

  final int insumoId;
  final String descripcion;
  final int? detalleId;
  final String pedido;
  final String saldo;
  final TextEditingController conforme;
  final TextEditingController rechazado;
  int motivo = 0;
  final TextEditingController observacion;
}

class TomarRecepcion extends ConsumerStatefulWidget {
  const TomarRecepcion({
    super.key,
    required this.ordenId,
    this.lineasIniciales,
    this.insumos = const [],
    this.tomarFoto,
    this.elegirFoto,
  });

  final int ordenId;
  final List<LineaOrden>? lineasIniciales;
  final List<InsumoRecepcion> insumos;
  final Future<String?> Function()? tomarFoto;
  final Future<String?> Function()? elegirFoto;

  @override
  ConsumerState<TomarRecepcion> createState() => _EstadoToma();
}

class _EstadoToma extends ConsumerState<TomarRecepcion> {
  final _numero = TextEditingController();
  final _observacion = TextEditingController();
  var _tipo = 1;
  DateTime _fecha = DateTime.now();
  String? _foto;
  String? _error;
  final _lineas = <_BorradorLinea>[];
  List<InsumoRecepcion> _insumos = const [];

  @override
  void initState() {
    super.initState();
    _insumos = widget.insumos;
    final iniciales = widget.lineasIniciales;
    if (iniciales != null) {
      _cargarLineas(iniciales);
    } else {
      WidgetsBinding.instance.addPostFrameCallback((_) => _cargar());
    }
  }

  Future<void> _cargar() async {
    final datos = await ref
        .read(controladorProvider)
        .detalleRecepcion(widget.ordenId);
    if (!mounted) {
      return;
    }
    setState(() {
      _insumos = datos.insumos;
      _cargarLineas(datos.lineas);
    });
  }

  void _cargarLineas(List<LineaOrden> lineas) {
    for (final linea in _lineas) {
      linea.conforme.dispose();
      linea.rechazado.dispose();
      linea.observacion.dispose();
    }
    _lineas
      ..clear()
      ..addAll(
        lineas.map(
          (linea) => _BorradorLinea(
            insumoId: linea.insumoId,
            descripcion: linea.descripcion,
            detalleId: linea.id,
            pedido: linea.cantidad.toString(),
            saldo: linea.saldo.toString(),
            conforme: TextEditingController(text: linea.saldo.toString()),
            rechazado: TextEditingController(text: '0'),
          ),
        ),
      );
  }

  @override
  void dispose() {
    _numero.dispose();
    _observacion.dispose();
    for (final linea in _lineas) {
      linea.conforme.dispose();
      linea.rechazado.dispose();
      linea.observacion.dispose();
    }
    super.dispose();
  }

  Decimal _decimal(String texto) =>
      Decimal.tryParse(texto.trim().replaceAll(',', '.')) ?? Decimal.zero;

  List<LineaRecepcion> _armadas() => [
    for (final linea in _lineas)
      LineaRecepcion(
        ordenCompraDetalleId: linea.detalleId,
        insumoId: linea.insumoId,
        descripcion: linea.descripcion,
        cantidadConforme: _decimal(linea.conforme.text),
        cantidadRechazada: _decimal(linea.rechazado.text),
        motivoRechazo: _decimal(linea.rechazado.text) > Decimal.zero
            ? linea.motivo
            : 0,
        observacion: linea.observacion.text,
      ),
  ];

  Future<void> _elegirFoto(Future<String?> Function() elegir) async {
    final ruta = await elegir();
    if (!mounted || ruta == null) {
      return;
    }
    setState(() => _foto = ruta);
  }

  Future<void> _confirmar() async {
    final lineas = _armadas();
    final error = validarRecepcion(
      numeroSoporte: _numero.text,
      fechaSoporte: _fecha,
      hoy: DateTime.now(),
      lineas: lineas,
    );
    if (error != null) {
      setState(() => _error = error);
      return;
    }
    final seguir = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: const Text('Confirmar recepción'),
        content: Text(
          'Soporte ${_numero.text.trim()} · ${lineas.length} líneas',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context, false),
            child: const Text('Volver'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(context, true),
            child: const Text('Guardar'),
          ),
        ],
      ),
    );
    if (seguir != true || !mounted) {
      return;
    }
    final fallo = await ref
        .read(controladorProvider)
        .guardarRecepcion(
          ordenId: widget.ordenId,
          tipoSoporte: _tipo,
          numeroSoporte: _numero.text,
          fechaSoporte: _fecha.toIso8601String().substring(0, 10),
          observacion: _observacion.text,
          lineas: lineas,
          rutaFoto: _foto,
        );
    if (!mounted) {
      return;
    }
    if (fallo != null) {
      setState(() => _error = fallo);
      return;
    }
    context.pop();
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('Registrar recepción')),
      body: CuerpoFormulario(
        anchoMaximo: 720,
        children: [
          DropdownButtonFormField<int>(
            initialValue: _tipo,
            decoration: const InputDecoration(labelText: 'Tipo de soporte'),
            items: const [
              DropdownMenuItem(value: 1, child: Text('Remisión')),
              DropdownMenuItem(value: 2, child: Text('Factura')),
            ],
            onChanged: (valor) => setState(() => _tipo = valor ?? 1),
          ),
          TextField(
            key: const Key('numero-soporte'),
            controller: _numero,
            decoration: const InputDecoration(labelText: 'Número'),
          ),
          ListTile(
            title: Text('Fecha ${_fecha.toIso8601String().substring(0, 10)}'),
            trailing: const Icon(Icons.event),
            onTap: () async {
              final elegida = await showDatePicker(
                context: context,
                initialDate: _fecha,
                firstDate: DateTime(2020),
                lastDate: DateTime.now(),
              );
              if (elegida != null) {
                setState(() => _fecha = elegida);
              }
            },
          ),
          TextField(
            controller: _observacion,
            decoration: const InputDecoration(labelText: 'Observación'),
          ),
          OverflowBar(
            spacing: 8,
            children: [
              OutlinedButton(
                onPressed: () => _elegirFoto(
                  widget.tomarFoto ?? () => _picker(ImageSource.camera),
                ),
                child: const Text('Tomar foto'),
              ),
              OutlinedButton(
                onPressed: () => _elegirFoto(
                  widget.elegirFoto ?? () => _picker(ImageSource.gallery),
                ),
                child: const Text('Elegir de galería'),
              ),
            ],
          ),
          if (_foto != null)
            Row(
              children: [
                Expanded(child: Text(_foto!.split('/').last.split('\\').last)),
                IconButton(
                  onPressed: () => setState(() => _foto = null),
                  icon: const Icon(Icons.close),
                  tooltip: 'Quitar foto',
                ),
              ],
            ),
          const SizedBox(height: 12),
          for (final linea in _lineas) ...[
            Text(linea.descripcion),
            Text('Pedido ${linea.pedido} · Saldo ${linea.saldo}'),
            TextField(
              key: Key('conforme-${linea.detalleId ?? linea.insumoId}'),
              controller: linea.conforme,
              decoration: const InputDecoration(labelText: 'Conforme'),
              keyboardType: TextInputType.number,
            ),
            TextField(
              key: Key('rechazado-${linea.detalleId ?? linea.insumoId}'),
              controller: linea.rechazado,
              decoration: const InputDecoration(labelText: 'Rechazado'),
              keyboardType: TextInputType.number,
              onChanged: (_) => setState(() {}),
            ),
            if (_decimal(linea.rechazado.text) > Decimal.zero)
              DropdownButtonFormField<int>(
                key: Key('motivo-rechazo-${linea.detalleId ?? linea.insumoId}'),
                initialValue: linea.motivo,
                decoration: const InputDecoration(labelText: 'Motivo'),
                items: [
                  const DropdownMenuItem(value: 0, child: Text('Seleccione')),
                  for (final motivo in motivosRechazo.entries)
                    DropdownMenuItem(
                      value: motivo.key,
                      child: Text(motivo.value),
                    ),
                ],
                onChanged: (valor) => setState(() => linea.motivo = valor ?? 0),
              ),
            if (linea.detalleId == null)
              TextField(
                controller: linea.observacion,
                decoration: const InputDecoration(
                  labelText: 'Observación de la línea',
                ),
              ),
            const SizedBox(height: 8),
          ],
          if (_insumos.isNotEmpty)
            OutlinedButton(
              onPressed: () {
                final insumo = _insumos.first;
                setState(() {
                  _lineas.add(
                    _BorradorLinea(
                      insumoId: insumo.id,
                      descripcion: insumo.descripcion,
                      pedido: '0',
                      saldo: '0',
                      conforme: TextEditingController(text: '0'),
                      rechazado: TextEditingController(text: '0'),
                    ),
                  );
                });
              },
              child: const Text('Agregar línea no pedida'),
            ),
          if (_error != null) Text(_error!),
          const SizedBox(height: 12),
          FilledButton(
            key: const Key('confirmar-recepcion'),
            onPressed: _confirmar,
            child: const Text('Confirmar'),
          ),
        ],
      ),
    );
  }

  Future<String?> _picker(ImageSource origen) async {
    final archivo = await ImagePicker().pickImage(source: origen);
    return archivo?.path;
  }
}
