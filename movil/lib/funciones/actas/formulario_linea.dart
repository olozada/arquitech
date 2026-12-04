import 'dart:async';

import 'package:decimal/decimal.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../app/aplicacion.dart';
import '../../app/formulario_adaptable.dart';
import '../../app/tema.dart';
import '../../core/actas/referencia_precio.dart';
import '../../core/db/consultas.dart';
import '../../core/decimal/dinero.dart';
import '../../core/errores/mensajes.dart';
import '../../sincronizacion/mensaje_conflicto.dart';
import '../../sincronizacion/modelos.dart';

const minimoMotivoNoPresupuestado = 10;
const maximoMotivoNoPresupuestado = 300;

/// Los ítems del concepto elegido quedan primero. El resto conserva el orden
/// alfabético de la descripción.
List<ItemPresupuestoOpcion> ordenarItemsPresupuesto(
  List<ItemPresupuestoOpcion> items,
  int? conceptoId,
) {
  final copia = [...items];
  copia.sort((a, b) {
    final prioridadA = conceptoId != null && a.conceptoId == conceptoId ? 0 : 1;
    final prioridadB = conceptoId != null && b.conceptoId == conceptoId ? 0 : 1;
    final porConcepto = prioridadA.compareTo(prioridadB);
    if (porConcepto != 0) {
      return porConcepto;
    }
    return a.descripcion.toLowerCase().compareTo(b.descripcion.toLowerCase());
  });
  return copia;
}

String? errorItemPresupuesto({
  required bool obraConPresupuesto,
  required bool itemDeVersionAnterior,
  required int? presupuestoItemId,
  required bool noPresupuestado,
  required String motivo,
}) {
  if (!obraConPresupuesto || itemDeVersionAnterior) {
    return null;
  }
  if (presupuestoItemId != null && presupuestoItemId > 0) {
    return null;
  }
  if (!noPresupuestado) {
    return Mensajes.itemPresupuestoRequerido;
  }
  final texto = motivo.trim();
  if (texto.length < minimoMotivoNoPresupuestado) {
    return Mensajes.motivoNoPresupuestado;
  }
  if (texto.length > maximoMotivoNoPresupuestado) {
    return Mensajes.motivoNoPresupuestadoLargo;
  }
  return null;
}

class FormularioLineaPantalla extends ConsumerStatefulWidget {
  const FormularioLineaPantalla({
    required this.numeroActa,
    this.localId,
    this.inicial,
    super.key,
  });

  final int numeroActa;
  final String? localId;
  final LineaSincronizacion? inicial;

  @override
  ConsumerState<FormularioLineaPantalla> createState() => _EstadoFormulario();
}

class _EstadoFormulario extends ConsumerState<FormularioLineaPantalla> {
  final _descripcion = TextEditingController();
  final _cantidad = TextEditingController();
  final _precio = TextEditingController();
  final _justificacion = TextEditingController();
  final _motivo = TextEditingController();
  final _insumoBusqueda = TextEditingController();
  List<OpcionCatalogo> _construcciones = const [];
  List<OpcionCatalogo> _conceptos = const [];
  List<OpcionCatalogo> _unidades = const [];
  List<ItemPresupuestoOpcion> _items = const [];
  var _obraConPresupuesto = false;
  List<InsumoOpcion> _insumosEncontrados = const [];
  final _bloqueInsumo = GlobalKey();
  Timer? _relojInsumo;
  var _buscandoInsumo = false;
  var _consultaInsumo = '';
  var _generacionInsumo = 0;
  var _silenciarBusqueda = false;
  int? _construccionId;
  int? _conceptoId;
  int? _unidadMedidaId;
  int? _insumoId;
  int? _presupuestoItemId;
  var _noPresupuestado = false;
  ReferenciaLocal? _referencia;
  var _generacionReferencia = 0;
  var _cargando = true;
  String? _aviso;

  bool get _edicion => widget.localId != null;

  bool get _itemFueraDePaquete => itemPresupuestoFueraDePaquete(
    presupuestoItemId: _presupuestoItemId,
    idsEnPaquete: _items.map((opcion) => opcion.id),
  );

  @override
  void initState() {
    super.initState();
    final inicial = widget.inicial;
    if (inicial != null) {
      _construccionId = inicial.construccionId;
      _conceptoId = inicial.conceptoId;
      _presupuestoItemId = inicial.presupuestoItemId;
      _unidadMedidaId = inicial.unidadMedidaId;
      _insumoId = inicial.insumoId;
      _descripcion.text = inicial.descripcion;
      _cantidad.text = inicial.cantidad;
      _precio.text = inicial.precio;
      _justificacion.text = inicial.justificacionPrecio ?? '';
      _noPresupuestado =
          inicial.noPresupuestado && inicial.presupuestoItemId == null;
      _motivo.text = inicial.motivoNoPresupuestado ?? '';
    }
    WidgetsBinding.instance.addPostFrameCallback((_) => _cargar());
  }

  @override
  void dispose() {
    _descripcion.dispose();
    _cantidad.dispose();
    _precio.dispose();
    _justificacion.dispose();
    _motivo.dispose();
    _relojInsumo?.cancel();
    _insumoBusqueda.dispose();
    super.dispose();
  }

  void _actualizarSubtotal() {
    if (mounted) {
      setState(() {});
    }
  }

  String? get _subtotalVisible {
    final cantidad = Decimal.tryParse(
      _cantidad.text.trim().replaceAll(',', '.'),
    );
    final precio = Decimal.tryParse(_precio.text.trim().replaceAll(',', '.'));
    if (cantidad == null || precio == null) {
      return null;
    }
    return dinero(subtotalLinea(cantidad, precio));
  }

  Future<void> _cargar() async {
    final controlador = ref.read(controladorProvider);
    final construcciones = await controlador.construcciones();
    final conceptos = await controlador.conceptos();
    final unidades = await controlador.unidadesMedida();
    var items = const <ItemPresupuestoOpcion>[];
    var obraConPresupuesto = false;
    if (_construccionId != null) {
      items = await controlador.itemsPresupuesto(_construccionId!);
      obraConPresupuesto = await controlador.obraConPresupuesto(
        _construccionId!,
      );
    }
    final referencia = await _leerReferencia();
    if (!mounted) {
      return;
    }
    setState(() {
      _construcciones = construcciones;
      _conceptos = conceptos;
      _unidades = unidades;
      _items = items;
      _obraConPresupuesto = obraConPresupuesto;
      _referencia = referencia;
      _cargando = false;
    });
  }

  Future<ReferenciaLocal?> _leerReferencia() {
    final construccionId = _construccionId;
    final conceptoId = _conceptoId;
    if (construccionId == null || conceptoId == null) {
      return Future.value();
    }
    return ref
        .read(controladorProvider)
        .referenciaPrecio(
          construccionId: construccionId,
          conceptoId: conceptoId,
          insumoId: _insumoId,
          presupuestoItemId: _presupuestoItemId,
        );
  }

  Future<void> _refrescarReferencia() async {
    final generacion = ++_generacionReferencia;
    final referencia = await _leerReferencia();
    if (!mounted || generacion != _generacionReferencia) {
      return;
    }
    setState(() => _referencia = referencia);
  }

  EvaluacionReferencia? get _evaluacion =>
      evaluarReferencia(precioTexto: _precio.text, referencia: _referencia);

  void _buscarInsumo(String texto) {
    if (_silenciarBusqueda) {
      return;
    }
    _relojInsumo?.cancel();
    final generacion = ++_generacionInsumo;
    final consulta = texto.trim();
    if (consulta.length < 2) {
      if (_insumosEncontrados.isNotEmpty ||
          _buscandoInsumo ||
          _consultaInsumo.isNotEmpty) {
        setState(() {
          _insumosEncontrados = const [];
          _buscandoInsumo = false;
          _consultaInsumo = '';
        });
      }
      return;
    }
    _relojInsumo = Timer(const Duration(milliseconds: 250), () async {
      if (!mounted || generacion != _generacionInsumo) {
        return;
      }
      setState(() {
        _buscandoInsumo = true;
        _consultaInsumo = consulta;
      });
      final lista = await ref.read(controladorProvider).buscarInsumos(consulta);
      if (!mounted || generacion != _generacionInsumo) {
        return;
      }
      setState(() {
        _insumosEncontrados = lista;
        _buscandoInsumo = false;
      });
      WidgetsBinding.instance.addPostFrameCallback((_) {
        final contexto = _bloqueInsumo.currentContext;
        if (contexto == null || !contexto.mounted) {
          return;
        }
        Scrollable.ensureVisible(
          contexto,
          alignment: 1,
          duration: const Duration(milliseconds: 200),
        );
      });
    });
  }

  Future<void> _cambiarConstruccion(int? id) async {
    setState(() {
      _construccionId = id;
      _presupuestoItemId = null;
      _items = const [];
      _obraConPresupuesto = false;
    });
    if (id == null) {
      await _refrescarReferencia();
      return;
    }
    final controlador = ref.read(controladorProvider);
    final items = await controlador.itemsPresupuesto(id);
    final obraConPresupuesto = await controlador.obraConPresupuesto(id);
    if (!mounted) {
      return;
    }
    setState(() {
      _items = items;
      _obraConPresupuesto = obraConPresupuesto;
    });
    await _refrescarReferencia();
  }

  Future<void> _guardar() async {
    final controlador = ref.read(controladorProvider);
    if (_construccionId == null || _conceptoId == null) {
      setState(() {
        _aviso = _construccionId == null
            ? Mensajes.construccion
            : Mensajes.concepto;
      });
      return;
    }
    setState(() => _aviso = null);
    final referencia = await _leerReferencia();
    if (!mounted) {
      return;
    }
    final evaluacion = evaluarReferencia(
      precioTexto: _precio.text,
      referencia: referencia,
    );
    final errorItem = errorItemPresupuesto(
      obraConPresupuesto: _obraConPresupuesto,
      itemDeVersionAnterior: _itemFueraDePaquete,
      presupuestoItemId: _presupuestoItemId,
      noPresupuestado: _noPresupuestado,
      motivo: _motivo.text,
    );
    if (errorItem != null) {
      setState(() {
        _referencia = referencia;
        _aviso = errorItem;
      });
      return;
    }
    final errorJustificacion = errorJustificacionPrecio(
      evaluacion,
      _justificacion.text,
    );
    if (errorJustificacion != null) {
      setState(() {
        _referencia = referencia;
        _aviso = errorJustificacion;
      });
      return;
    }
    ItemPresupuestoOpcion? item;
    if (_presupuestoItemId != null) {
      for (final candidato in _items) {
        if (candidato.id == _presupuestoItemId) {
          item = candidato;
          break;
        }
      }
    }
    final linea = LineaSincronizacion(
      construccionId: _construccionId!,
      conceptoId: item?.conceptoId ?? _conceptoId!,
      unidadMedidaId: item?.unidadMedidaId ?? _unidadMedidaId,
      insumoId: _insumoId,
      presupuestoItemId: item?.id ?? _presupuestoItemId,
      cantidad: _cantidad.text.trim().replaceAll(',', '.'),
      precio: _precio.text.trim().replaceAll(',', '.'),
      descripcion: _descripcion.text,
      justificacionPrecio: _justificacion.text.trim().isEmpty
          ? null
          : _justificacion.text.trim(),
      noPresupuestado:
          _noPresupuestado && (item?.id ?? _presupuestoItemId) == null,
      motivoNoPresupuestado: _motivo.text.trim().isEmpty
          ? null
          : _motivo.text.trim(),
    );
    if (controlador.edicionBloqueada) {
      return;
    }
    if (_edicion) {
      await controlador.editarLinea(widget.numeroActa, widget.localId!, linea);
    } else {
      await controlador.agregarLinea(widget.numeroActa, linea);
    }
    if (!mounted) {
      return;
    }
    if (controlador.aviso == null) {
      Navigator.maybePop(context);
    }
  }

  void _elegirInsumo(InsumoOpcion insumo) {
    _relojInsumo?.cancel();
    _generacionInsumo++;
    _silenciarBusqueda = true;
    setState(() {
      _insumoId = insumo.id;
      _insumosEncontrados = const [];
      _buscandoInsumo = false;
      _consultaInsumo = '';
      _insumoBusqueda.text = insumo.etiqueta;
    });
    _silenciarBusqueda = false;
    _refrescarReferencia();
  }

  void _quitarInsumo() {
    setState(() {
      _relojInsumo?.cancel();
      _insumoId = null;
      _insumoBusqueda.clear();
      _insumosEncontrados = const [];
      _buscandoInsumo = false;
      _consultaInsumo = '';
    });
    _refrescarReferencia();
  }

  Future<void> _elegirItem(int? valor) async {
    setState(() {
      _presupuestoItemId = valor;
      if (valor != null) {
        _noPresupuestado = false;
        _motivo.clear();
      }
    });
    if (valor == null) {
      return;
    }
    ItemPresupuestoOpcion? elegido;
    for (final candidato in _items) {
      if (candidato.id == valor) {
        elegido = candidato;
        break;
      }
    }
    if (elegido == null) {
      return;
    }
    setState(() {
      _conceptoId = elegido!.conceptoId;
      _unidadMedidaId = elegido.unidadMedidaId;
      if (elegido.precio != null) {
        _precio.text = elegido.precio!;
      }
    });
    _actualizarSubtotal();
    await _refrescarReferencia();
  }

  @override
  Widget build(BuildContext context) {
    final controlador = ref.watch(controladorProvider);
    final bloqueado = controlador.edicionBloqueada;
    final titulo = Text(_edicion ? 'Editar línea' : 'Nueva línea');
    if (_cargando) {
      return Scaffold(
        appBar: AppBar(title: titulo),
        body: const Center(child: Text('Cargando catálogos…')),
      );
    }
    final concepto = _Desplegable<int>(
      clave: const Key('linea-concepto'),
      etiqueta: 'Concepto',
      valor: _conceptoId,
      opciones: [
        for (final opcion in _conceptos) (opcion.id, opcion.descripcion),
      ],
      onChanged: (valor) {
        setState(() => _conceptoId = valor);
        _refrescarReferencia();
      },
    );
    // Orden de la maqueta: construcción, ítem (o concepto), unidad, insumo,
    // descripción, cantidad, precio y subtotal.
    final obra = SeccionFormulario(
      children: [
        FilaAdaptable(
          children: [
            _Desplegable<int>(
              clave: const Key('linea-construccion'),
              etiqueta: 'Construcción',
              valor: _construccionId,
              opciones: [
                for (final opcion in _construcciones)
                  (opcion.id, opcion.descripcion),
              ],
              onChanged: bloqueado ? null : _cambiarConstruccion,
            ),
            if (_items.isEmpty)
              concepto
            else if (_itemFueraDePaquete)
              const EtiquetaItemVersionAnterior()
            else
              _Desplegable<int>(
                clave: const Key('linea-item'),
                etiqueta: 'Ítem de presupuesto',
                valor: _presupuestoItemId,
                vacio: 'Sin ítem de presupuesto',
                opciones: [
                  for (final opcion in ordenarItemsPresupuesto(
                    _items,
                    _conceptoId,
                  ))
                    (opcion.id, opcion.descripcion),
                ],
                onChanged: bloqueado ? null : _elegirItem,
              ),
          ],
        ),
        if (_obraConPresupuesto &&
            !_itemFueraDePaquete &&
            _presupuestoItemId == null)
          Material(
            type: MaterialType.transparency,
            child: CheckboxListTile(
              key: const Key('linea-no-presupuestado'),
              contentPadding: EdgeInsets.zero,
              title: const Text('No presupuestado'),
              value: _noPresupuestado,
              onChanged: bloqueado
                  ? null
                  : (valor) {
                      setState(() {
                        _noPresupuestado = valor ?? false;
                        if (_noPresupuestado) {
                          _presupuestoItemId = null;
                        } else {
                          _motivo.clear();
                        }
                        _aviso = null;
                      });
                    },
            ),
          ),
        if (_noPresupuestado && _presupuestoItemId == null)
          CampoEtiquetado(
            etiqueta: 'Motivo',
            child: TextField(
              key: const Key('linea-motivo'),
              controller: _motivo,
              decoration: InputDecoration(
                hintText: 'Por qué la línea no está en el presupuesto',
                errorText: errorItemPresupuesto(
                  obraConPresupuesto: _obraConPresupuesto,
                  itemDeVersionAnterior: false,
                  presupuestoItemId: null,
                  noPresupuestado: true,
                  motivo: _motivo.text,
                ),
              ),
              minLines: 2,
              maxLines: 4,
              maxLength: maximoMotivoNoPresupuestado,
              textCapitalization: TextCapitalization.sentences,
              onChanged: (_) => _actualizarSubtotal(),
            ),
          ),
        if (_items.isNotEmpty && _presupuestoItemId == null) concepto,
        if (_unidades.isNotEmpty)
          _Desplegable<int>(
            clave: const Key('linea-unidad'),
            etiqueta: 'Unidad de medida',
            valor: _unidadMedidaId,
            vacio: 'Sin unidad',
            opciones: [
              for (final opcion in _unidades) (opcion.id, opcion.descripcion),
            ],
            onChanged: bloqueado
                ? null
                : (valor) => setState(() => _unidadMedidaId = valor),
          ),
      ],
    );
    final insumoYDescripcion = SeccionFormulario(
      children: [
        Column(
          key: _bloqueInsumo,
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            _ResultadosInsumo(
              buscando: _buscandoInsumo,
              consulta: _consultaInsumo,
              encontrados: _insumosEncontrados,
              onElegir: bloqueado ? null : _elegirInsumo,
            ),
            CampoEtiquetado(
              etiqueta: 'Buscar insumo (opcional)',
              child: TextField(
                key: const Key('linea-insumo'),
                controller: _insumoBusqueda,
                decoration: const InputDecoration(
                  hintText: 'Escriba al menos 2 letras',
                  prefixIcon: Icon(Icons.search),
                ),
                textInputAction: TextInputAction.search,
                onChanged: bloqueado ? null : _buscarInsumo,
              ),
            ),
            if (_insumoId != null)
              Padding(
                padding: const EdgeInsets.only(top: 8),
                child: Align(
                  alignment: AlignmentDirectional.centerStart,
                  child: InputChip(
                    avatar: const Icon(Icons.check_circle_outline),
                    label: Text('Insumo seleccionado (#$_insumoId)'),
                    deleteButtonTooltipMessage: 'Quitar insumo',
                    onDeleted: bloqueado ? null : _quitarInsumo,
                  ),
                ),
              ),
          ],
        ),
        CampoEtiquetado(
          etiqueta: 'Descripción',
          child: TextField(
            key: const Key('linea-descripcion'),
            controller: _descripcion,
            decoration: const InputDecoration(
              hintText: 'Suministro e instalación…',
            ),
            minLines: 1,
            maxLines: 5,
            maxLength: 500,
            keyboardType: TextInputType.multiline,
            textCapitalization: TextCapitalization.sentences,
          ),
        ),
      ],
    );
    final subtotal = _subtotalVisible;
    final evaluacion = _evaluacion;
    final errorJustificacion = errorJustificacionPrecio(
      evaluacion,
      _justificacion.text,
    );
    final valores = SeccionFormulario(
      children: [
        FilaAdaptable(
          anchoMinimoFila: 320,
          children: [
            _CampoNumero(
              clave: const Key('linea-cantidad'),
              controller: _cantidad,
              etiqueta: 'Cantidad',
              pista: '0',
              onChanged: (_) => _actualizarSubtotal(),
            ),
            _CampoNumero(
              clave: const Key('linea-precio'),
              controller: _precio,
              etiqueta: 'Precio',
              pista: r'$0',
              onChanged: (_) => _actualizarSubtotal(),
            ),
          ],
        ),
        if (evaluacion != null) ...[
          Text(
            evaluacion.textoReferencia,
            key: const Key('linea-referencia'),
            style: Theme.of(context).textTheme.bodyMedium,
          ),
          if (evaluacion.textoSupera != null)
            Text(
              evaluacion.textoSupera!,
              key: const Key('linea-supera'),
              style: Theme.of(context).textTheme.bodyMedium?.copyWith(
                color: Theme.of(context).colorScheme.error,
                fontWeight: FontWeight.w600,
              ),
            ),
          if (evaluacion.supera)
            CampoEtiquetado(
              etiqueta: 'Justificación',
              child: TextField(
                key: const Key('linea-justificacion'),
                controller: _justificacion,
                decoration: InputDecoration(
                  hintText: 'Por qué el precio supera la referencia',
                  errorText: errorJustificacion,
                ),
                minLines: 2,
                maxLines: 4,
                maxLength: maximoJustificacionPrecio,
                textCapitalization: TextCapitalization.sentences,
                onChanged: (_) => _actualizarSubtotal(),
              ),
            ),
        ],
        if (subtotal != null) _Subtotal(subtotal),
      ],
    );
    final blanco = Theme.of(context).colorScheme.surface;
    return Scaffold(
      backgroundColor: blanco,
      appBar: AppBar(title: titulo, centerTitle: true, backgroundColor: blanco),
      body: AbsorbPointer(
        absorbing: bloqueado,
        child: CuerpoFormulario(
          anchoMaximo: 1080,
          children: [
            if (bloqueado) const _AvisoSincronizando(),
            AvisoTexto(_aviso ?? controlador.aviso),
            ColumnasAdaptables(
              izquierda: [obra, insumoYDescripcion],
              derecha: [valores],
            ),
            const SizedBox(height: 8),
            AccionesFormulario(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                mainAxisSize: MainAxisSize.min,
                children: [
                  FilledButton(
                    onPressed: bloqueado ? null : _guardar,
                    child: const Text('Guardar'),
                  ),
                  const SizedBox(height: 8),
                  TextButton(
                    onPressed: () => Navigator.maybePop(context),
                    child: const Text('Cancelar'),
                  ),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }
}

/// Desplegable con una opción vacía opcional ([vacio]) y textos que se
/// cortan con puntos suspensivos en lugar de desbordar.
class _Desplegable<T> extends StatelessWidget {
  const _Desplegable({
    required this.etiqueta,
    required this.valor,
    required this.opciones,
    required this.onChanged,
    this.vacio,
    this.clave,
  });

  final String etiqueta;
  final T? valor;
  final String? vacio;
  final List<(T, String)> opciones;
  final ValueChanged<T?>? onChanged;
  final Key? clave;

  @override
  Widget build(BuildContext context) {
    // La clave va en el desplegable (la usan las pruebas), no en la etiqueta.
    return CampoEtiquetado(
      etiqueta: etiqueta,
      child: DropdownButtonFormField<T>(
        key: clave,
        initialValue: valor,
        isExpanded: true,
        hint: const Text('Seleccione', overflow: TextOverflow.ellipsis),
        decoration: const InputDecoration(),
        items: [
          if (vacio != null)
            DropdownMenuItem<T>(
              value: null,
              child: Text(vacio!, overflow: TextOverflow.ellipsis),
            ),
          for (final (id, descripcion) in opciones)
            DropdownMenuItem<T>(
              value: id,
              child: Text(descripcion, overflow: TextOverflow.ellipsis),
            ),
        ],
        onChanged: onChanged,
      ),
    );
  }
}

class _CampoNumero extends StatelessWidget {
  const _CampoNumero({
    required this.controller,
    required this.etiqueta,
    required this.pista,
    required this.onChanged,
    this.clave,
  });

  final TextEditingController controller;
  final String etiqueta;
  final String pista;
  final ValueChanged<String> onChanged;
  final Key? clave;

  @override
  Widget build(BuildContext context) {
    // La clave va en el campo (la usan las pruebas), no en la etiqueta.
    return CampoEtiquetado(
      etiqueta: etiqueta,
      child: TextField(
        key: clave,
        controller: controller,
        decoration: InputDecoration(hintText: pista),
        keyboardType: const TextInputType.numberWithOptions(decimal: true),
        textInputAction: TextInputAction.next,
        onChanged: onChanged,
      ),
    );
  }
}

class EtiquetaItemVersionAnterior extends StatelessWidget {
  const EtiquetaItemVersionAnterior({super.key});

  @override
  Widget build(BuildContext context) {
    return CampoEtiquetado(
      etiqueta: 'Ítem de presupuesto',
      child: Text(
        etiquetaItemVersionAnterior,
        style: Theme.of(context).textTheme.bodyLarge,
      ),
    );
  }
}

class _ResultadosInsumo extends StatelessWidget {
  const _ResultadosInsumo({
    required this.buscando,
    required this.consulta,
    required this.encontrados,
    required this.onElegir,
  });

  final bool buscando;
  final String consulta;
  final List<InsumoOpcion> encontrados;
  final ValueChanged<InsumoOpcion>? onElegir;

  @override
  Widget build(BuildContext context) {
    final esquema = Theme.of(context).colorScheme;
    final secundario = Theme.of(context).textTheme.bodyMedium
        ?.copyWith(color: esquema.onSurfaceVariant);
    if (buscando) {
      return Padding(
        padding: const EdgeInsets.only(bottom: 8),
        child: Text('Buscando insumos…', style: secundario),
      );
    }
    if (consulta.length >= 2 && encontrados.isEmpty) {
      return Padding(
        padding: const EdgeInsets.only(bottom: 8),
        child: Text(
          'No hay insumos que coincidan con «$consulta».',
          style: secundario,
        ),
      );
    }
    if (encontrados.isEmpty) {
      return const SizedBox.shrink();
    }
    final alto = encontrados.length * 56.0 > 220
        ? 220.0
        : encontrados.length * 56.0;
    return Padding(
      padding: const EdgeInsets.only(bottom: 8),
      child: DecoratedBox(
        decoration: BoxDecoration(
          border: Border.all(color: esquema.outlineVariant),
          borderRadius: radioTarjeta,
        ),
        child: ClipRRect(
          borderRadius: radioTarjeta,
          child: SizedBox(
            height: alto,
            child: ListView.builder(
              padding: EdgeInsets.zero,
              itemCount: encontrados.length,
              itemBuilder: (context, indice) {
                final insumo = encontrados[indice];
                return ListTile(
                  leading: const Icon(Icons.inventory_2_outlined),
                  title: Text(insumo.etiqueta, overflow: TextOverflow.ellipsis),
                  onTap: onElegir == null ? null : () => onElegir!(insumo),
                );
              },
            ),
          ),
        ),
      ),
    );
  }
}

class _Subtotal extends StatelessWidget {
  const _Subtotal(this.valor);

  final String valor;

  @override
  Widget build(BuildContext context) {
    final estilo = Theme.of(context).textTheme.titleLarge;
    return Semantics(
      label: 'Subtotal: $valor COP',
      excludeSemantics: true,
      child: Padding(
        padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 8),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              'Subtotal:',
              style: estilo?.copyWith(fontWeight: FontWeight.w600),
            ),
            const SizedBox(width: 12),
            Expanded(
              child: Text(
                '$valor COP',
                style: estilo,
                textAlign: TextAlign.end,
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _AvisoSincronizando extends StatelessWidget {
  const _AvisoSincronizando();

  @override
  Widget build(BuildContext context) {
    final esquema = Theme.of(context).colorScheme;
    return Padding(
      padding: const EdgeInsets.only(bottom: 12),
      child: DecoratedBox(
        decoration: BoxDecoration(
          color: esquema.secondaryContainer,
          borderRadius: radioTarjeta,
        ),
        child: Padding(
          padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
          child: Row(
            children: [
              Icon(Icons.sync, size: 20, color: esquema.onSecondaryContainer),
              const SizedBox(width: 8),
              Expanded(
                child: Text(
                  'Sincronizando… No edite hasta terminar.',
                  style: TextStyle(color: esquema.onSecondaryContainer),
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
