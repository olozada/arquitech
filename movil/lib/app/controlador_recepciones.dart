part of 'controlador.dart';

mixin ControladorRecepciones on ControladorBase {
  Future<List<OrdenPendiente>> listarOrdenesRecepcion(String texto) async {
    final base = await _base();
    if (base == null) {
      return const [];
    }
    return ConsultasCompras(base).listarOrdenes(texto: texto);
  }

  Future<
    ({
      OrdenPendiente? orden,
      List<LineaOrden> lineas,
      List<RecepcionLocal> recepciones,
      List<InsumoRecepcion> insumos,
    })
  >
  detalleRecepcion(int ordenId) async {
    final base = await _base();
    if (base == null) {
      return (
        orden: null,
        lineas: const <LineaOrden>[],
        recepciones: const <RecepcionLocal>[],
        insumos: const <InsumoRecepcion>[],
      );
    }
    final consultas = ConsultasCompras(base);
    return (
      orden: await consultas.orden(ordenId),
      lineas: await consultas.lineasDe(ordenId),
      recepciones: await consultas.recepcionesDe(ordenId),
      insumos: await consultas.insumos(),
    );
  }

  Future<String?> guardarRecepcion({
    required int ordenId,
    required int tipoSoporte,
    required String numeroSoporte,
    required String fechaSoporte,
    String? observacion,
    required List<LineaRecepcion> lineas,
    String? rutaFoto,
  }) async {
    final error = validarRecepcion(
      numeroSoporte: numeroSoporte,
      fechaSoporte: DateTime.parse(fechaSoporte),
      hoy: DateTime.now(),
      lineas: lineas,
    );
    if (error != null) {
      return error;
    }
    final base = await _base();
    if (base == null) {
      return 'No hay datos en el dispositivo.';
    }
    await dependencias.pendientes.abrirDb(await _claveSql());
    final raiz = await dependencias.directorio();
    await GuardadoRecepcion(uuid: _uuid).guardar(
      base: base,
      cola: dependencias.cola,
      pendientes: dependencias.pendientes,
      ordenId: ordenId,
      tipoSoporte: tipoSoporte,
      numeroSoporte: numeroSoporte,
      fechaSoporte: fechaSoporte,
      observacion: observacion,
      lineas: lineas,
      rutaFoto: rutaFoto,
      ahora: DateTime.now(),
      carpetaAdjuntos: Directory(
        '${raiz.path}${Platform.pathSeparator}adjuntos',
      ),
    );
    pendientes = await _contarPendientes();
    notifyListeners();
    return null;
  }

  Future<void> descartarRecepcion(String localId) async {
    final base = await _base();
    if (base == null) {
      return;
    }
    await dependencias.pendientes.abrirDb(await _claveSql());
    await GuardadoRecepcion().descartar(
      base: base,
      pendientes: dependencias.pendientes,
      localId: localId,
    );
    pendientes = await _contarPendientes();
    notifyListeners();
  }

  Future<List<AdjuntoPendiente>> adjuntosAgotados() async {
    await dependencias.pendientes.abrirDb(await _claveSql());
    final fotos = await dependencias.pendientes.listarAdjuntos();
    return fotos.where((foto) => foto.intentos >= 5).toList();
  }

  Future<void> reintentarAdjunto(String idCliente) async {
    await dependencias.pendientes.abrirDb(await _claveSql());
    await dependencias.pendientes.reiniciarAdjunto(idCliente);
  }

  Future<void> descartarFoto(String idCliente) async {
    await dependencias.pendientes.abrirDb(await _claveSql());
    final fotos = await dependencias.pendientes.listarAdjuntos();
    for (final foto in fotos.where((item) => item.idCliente == idCliente)) {
      final archivo = File(foto.rutaLocal);
      if (await archivo.exists()) {
        await archivo.delete();
      }
    }
    await dependencias.pendientes.borrarAdjunto(idCliente);
  }
}
