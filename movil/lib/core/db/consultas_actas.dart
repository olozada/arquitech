part of 'consultas.dart';

mixin ConsultasActas on ConsultasBase {
  bool? _estadoAprobado(Object? valor) {
    if (valor == null) {
      return null;
    }
    return _entero(valor) == 1;
  }

  Future<DetalleActa?> detalleActa(int numero) async {
    final actas = await base.consultar(
      '''
SELECT a.numero_acta, a.fecha_inicial, a.fecha_final, a.observacion, a.etapa, a.cerrada,
       ar.nombre AS arquitecto, re.nombre AS revisor, co.nombre AS contratista
FROM actas a
JOIN arquitectos ar ON ar.id = a.arquitecto_id
JOIN revisores re ON re.id = a.revisor_id
JOIN contratistas co ON co.id = a.contratista_id
WHERE a.numero_acta = ?
''',
      [numero],
    );
    if (actas.isEmpty) {
      return null;
    }
    final acta = actas.first;
    final lineas = await base.consultar(
      '''
SELECT d.local_id, d.construccion_id, d.concepto_id, d.unidad_medida_id, d.insumo_id,
       d.presupuesto_item_id, d.tipo_usuario_id, d.cantidad, d.precio, d.subtotal,
       d.descripcion, d.aprobado, d.justificacion_precio, d.no_presupuestado,
       d.motivo_no_presupuestado, d.estado_local,
       COALESCE(c.descripcion, '') AS construccion,
       COALESCE(t.nombre, '') AS perfil
FROM acta_detalles d
LEFT JOIN construcciones c ON c.id = d.construccion_id
LEFT JOIN tipos_usuario t ON t.id = d.tipo_usuario_id
WHERE d.numero_acta = ? AND d.estado_local != 'eliminado'
ORDER BY c.descripcion, d.local_id
''',
      [numero],
    );
    var total = Decimal.zero;
    var pendiente = Decimal.zero;
    final visibles = <LineaDetalle>[];
    final referencias = await _filasReferencia();
    for (final fila in lineas) {
      final subtotal = Decimal.parse(_texto(fila['subtotal']));
      final aprobado = _estadoAprobado(fila['aprobado']);
      if (aprobado == true) {
        total += subtotal;
      } else if (aprobado == null) {
        pendiente += subtotal;
      }
      final referencia = _elegirReferencia(
        referencias,
        construccionId: _entero(fila['construccion_id']),
        conceptoId: _entero(fila['concepto_id']),
        insumoId: _opcional(fila['insumo_id']),
        presupuestoItemId: _opcional(fila['presupuesto_item_id']),
      );
      final evaluacion = evaluarReferencia(
        precioTexto: _texto(fila['precio']),
        referencia: referencia,
      );
      final justificacion = fila['justificacion_precio']?.toString().trim();
      final motivo = fila['motivo_no_presupuestado']?.toString().trim();
      visibles.add(
        LineaDetalle(
          localId: _texto(fila['local_id']),
          construccionId: _entero(fila['construccion_id']),
          construccion: _texto(fila['construccion']),
          conceptoId: _entero(fila['concepto_id']),
          tipoUsuarioId: _entero(fila['tipo_usuario_id']),
          perfil: _texto(fila['perfil']),
          descripcion: _texto(fila['descripcion']),
          cantidad: _texto(fila['cantidad']),
          precio: _texto(fila['precio']),
          subtotal: _texto(fila['subtotal']),
          aprobado: aprobado,
          estadoLocal: _texto(fila['estado_local']),
          unidadMedidaId: _opcional(fila['unidad_medida_id']),
          insumoId: _opcional(fila['insumo_id']),
          presupuestoItemId: _opcional(fila['presupuesto_item_id']),
          justificacionPrecio: justificacion == null || justificacion.isEmpty
              ? null
              : justificacion,
          superaReferencia: evaluacion?.supera ?? false,
          noPresupuestado: _entero(fila['no_presupuestado']) == 1,
          motivoNoPresupuestado: motivo == null || motivo.isEmpty
              ? null
              : motivo,
        ),
      );
    }

    final observacion = acta['observacion']?.toString();
    return DetalleActa(
      numero: _entero(acta['numero_acta']),
      fechaInicial: _texto(acta['fecha_inicial']),
      fechaFinal: _texto(acta['fecha_final']),
      arquitecto: _texto(acta['arquitecto']),
      revisor: _texto(acta['revisor']),
      contratista: _texto(acta['contratista']),
      observacion: observacion == null || observacion.isEmpty
          ? null
          : observacion,
      etapa: EtapaActa.desde(_entero(acta['etapa'])),
      totalAprobado: total,
      totalPendiente: pendiente,
      lineas: visibles,
    );
  }

  /// Primero por ítem de presupuesto. Si no hay fila, por construcción,
  /// concepto e insumo. El insumo nulo también es parte de la clave.
  /// Una sola lectura: el detalle no consulta por cada línea.
  Future<ReferenciaLocal?> referenciaPrecio({
    required int construccionId,
    required int conceptoId,
    int? insumoId,
    int? presupuestoItemId,
  }) async {
    return _elegirReferencia(
      await _filasReferencia(),
      construccionId: construccionId,
      conceptoId: conceptoId,
      insumoId: insumoId,
      presupuestoItemId: presupuestoItemId,
    );
  }

  Future<List<_FilaReferencia>> _filasReferencia() async {
    final filas = await base.consultar('''
SELECT construccion_id, concepto_id, insumo_id, presupuesto_item_id, referencia, umbral_pct
FROM referencias_precio
''');
    final resultado = <_FilaReferencia>[];
    for (final fila in filas) {
      final referencia = Decimal.tryParse(_texto(fila['referencia']));
      final umbral = Decimal.tryParse(_texto(fila['umbral_pct']));
      if (referencia == null || umbral == null) {
        continue;
      }
      resultado.add(
        _FilaReferencia(
          construccionId: _entero(fila['construccion_id']),
          conceptoId: _entero(fila['concepto_id']),
          insumoId: _opcional(fila['insumo_id']),
          presupuestoItemId: _opcional(fila['presupuesto_item_id']),
          valor: ReferenciaLocal(referencia: referencia, umbralPct: umbral),
        ),
      );
    }
    return resultado;
  }

  ReferenciaLocal? _elegirReferencia(
    List<_FilaReferencia> filas, {
    required int construccionId,
    required int conceptoId,
    int? insumoId,
    int? presupuestoItemId,
  }) {
    if (presupuestoItemId != null && presupuestoItemId > 0) {
      for (final fila in filas) {
        if (fila.presupuestoItemId == presupuestoItemId) {
          return fila.valor;
        }
      }
    }
    _FilaReferencia? generica;
    _FilaReferencia? especifica;
    for (final fila in filas) {
      if (fila.construccionId != construccionId ||
          fila.conceptoId != conceptoId ||
          fila.insumoId != insumoId) {
        continue;
      }
      if (fila.presupuestoItemId == null) {
        generica ??= fila;
      } else {
        especifica ??= fila;
      }
    }
    return (generica ?? especifica)?.valor;
  }
}

class _FilaReferencia {
  const _FilaReferencia({
    required this.construccionId,
    required this.conceptoId,
    required this.insumoId,
    required this.presupuestoItemId,
    required this.valor,
  });

  final int construccionId;
  final int conceptoId;
  final int? insumoId;
  final int? presupuestoItemId;
  final ReferenciaLocal valor;
}
