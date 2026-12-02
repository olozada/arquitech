import 'dart:io';

import 'package:flutter/services.dart';

import 'base_local.dart';
import 'esquema.dart';

class PendientesDb {
  PendientesDb({required this.abrir, required this.ruta});

  final AbrirBase abrir;
  final Future<String> Function() ruta;
  BaseLocal? _abierta;

  Future<BaseLocal> abrirDb(String? clave) async {
    final abierta = _abierta;
    if (abierta != null) {
      return abierta;
    }
    final archivo = File(await ruta());
    if (!await archivo.exists()) {
      final base = await abrir.abrir(archivo.path, clave: clave);
      await aplicarEsquema(
        base,
        await rootBundle.loadString('assets/esquema_pendientes_v2.sql'),
      );
      await base.cerrar();
    }
    final base = await abrir.abrir(archivo.path, clave: clave);
    await base.ejecutar('''
CREATE TABLE IF NOT EXISTS adjuntos_pendientes (
  id_cliente TEXT PRIMARY KEY,
  ruta_local TEXT NOT NULL,
  nombre TEXT NOT NULL,
  intentos INTEGER NOT NULL DEFAULT 0,
  ultimo_error TEXT,
  creado_en TEXT NOT NULL
)
''');
    _abierta = base;
    return base;
  }

  Future<void> cerrar() async {
    final abierta = _abierta;
    _abierta = null;
    if (abierta != null) {
      await abierta.cerrar();
    }
  }

  Future<int> contar() async {
    final base = _abierta;
    if (base == null) {
      return 0;
    }
    final filas = await base.consultar(
      'SELECT COUNT(*) AS total FROM operaciones_fallidas',
    );
    final total = filas.first['total'];
    return total is int ? total : int.parse(total.toString());
  }

  Future<List<OperacionFallidaRegistro>> listar() async {
    final base = _abierta;
    if (base == null) {
      return const [];
    }
    final filas = await base.consultar('''
SELECT id_operacion, secuencia, tipo, numero_acta, local_id, estado, mensaje,
       payload_json, resultado_json, registrada_en
FROM operaciones_fallidas
ORDER BY secuencia
''');
    return filas.map(OperacionFallidaRegistro.desdeFila).toList();
  }

  Future<void> insertar(OperacionFallidaRegistro registro) async {
    final base = _abierta!;
    await base.ejecutar(
      '''
INSERT OR REPLACE INTO operaciones_fallidas (
  id_operacion, secuencia, tipo, numero_acta, local_id, estado, mensaje,
  payload_json, resultado_json, registrada_en
) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
''',
      [
        registro.idOperacion,
        registro.secuencia,
        registro.tipo,
        registro.numeroActa,
        registro.localId,
        registro.estado,
        registro.mensaje,
        registro.payloadJson,
        registro.resultadoJson,
        registro.registradaEn,
      ],
    );
  }

  Future<void> borrar(String idOperacion) async {
    await _abierta!.ejecutar(
      'DELETE FROM operaciones_fallidas WHERE id_operacion = ?',
      [idOperacion],
    );
  }

  Future<void> guardarAdjunto({
    required String idCliente,
    required String rutaLocal,
    required String nombre,
    required String creadoEn,
  }) async {
    await _abierta!.ejecutar(
      '''
INSERT OR REPLACE INTO adjuntos_pendientes (id_cliente, ruta_local, nombre, intentos, creado_en)
VALUES (?, ?, ?, 0, ?)
''',
      [idCliente, rutaLocal, nombre, creadoEn],
    );
  }

  Future<List<AdjuntoPendiente>> listarAdjuntos() async {
    final base = _abierta;
    if (base == null) {
      return const [];
    }
    final filas = await base.consultar('''
SELECT id_cliente, ruta_local, nombre, intentos, ultimo_error, creado_en
FROM adjuntos_pendientes
ORDER BY creado_en
''');
    return filas
        .map(
          (fila) => AdjuntoPendiente(
            idCliente: fila['id_cliente']?.toString() ?? '',
            rutaLocal: fila['ruta_local']?.toString() ?? '',
            nombre: fila['nombre']?.toString() ?? '',
            intentos: fila['intentos'] is int
                ? fila['intentos']! as int
                : int.parse(fila['intentos'].toString()),
            ultimoError: fila['ultimo_error']?.toString(),
            creadoEn: fila['creado_en']?.toString() ?? '',
          ),
        )
        .toList();
  }

  Future<void> borrarAdjunto(String idCliente) async {
    await _abierta!.ejecutar(
      'DELETE FROM adjuntos_pendientes WHERE id_cliente = ?',
      [idCliente],
    );
  }

  Future<void> registrarFalloAdjunto(String idCliente, String error) async {
    await _abierta!.ejecutar(
      '''
UPDATE adjuntos_pendientes
SET intentos = intentos + 1, ultimo_error = ?
WHERE id_cliente = ?
''',
      [error, idCliente],
    );
  }

  Future<void> reiniciarAdjunto(String idCliente) async {
    await _abierta!.ejecutar(
      'UPDATE adjuntos_pendientes SET intentos = 0, ultimo_error = NULL WHERE id_cliente = ?',
      [idCliente],
    );
  }
}

class AdjuntoPendiente {
  const AdjuntoPendiente({
    required this.idCliente,
    required this.rutaLocal,
    required this.nombre,
    required this.intentos,
    this.ultimoError,
    required this.creadoEn,
  });

  final String idCliente;
  final String rutaLocal;
  final String nombre;
  final int intentos;
  final String? ultimoError;
  final String creadoEn;
}

class OperacionFallidaRegistro {
  const OperacionFallidaRegistro({
    required this.idOperacion,
    required this.secuencia,
    required this.tipo,
    required this.numeroActa,
    this.localId,
    required this.estado,
    required this.mensaje,
    required this.payloadJson,
    required this.resultadoJson,
    required this.registradaEn,
  });

  final String idOperacion;
  final int secuencia;
  final String tipo;
  final int numeroActa;
  final String? localId;
  final String estado;
  final String mensaje;
  final String payloadJson;
  final String resultadoJson;
  final String registradaEn;

  factory OperacionFallidaRegistro.desdeFila(Map<String, Object?> fila) {
    return OperacionFallidaRegistro(
      idOperacion: fila['id_operacion']?.toString() ?? '',
      secuencia: _entero(fila['secuencia']),
      tipo: fila['tipo']?.toString() ?? '',
      numeroActa: _entero(fila['numero_acta']),
      localId: fila['local_id']?.toString(),
      estado: fila['estado']?.toString() ?? '',
      mensaje: fila['mensaje']?.toString() ?? '',
      payloadJson: fila['payload_json']?.toString() ?? '',
      resultadoJson: fila['resultado_json']?.toString() ?? '',
      registradaEn: fila['registrada_en']?.toString() ?? '',
    );
  }

  static int _entero(Object? valor) =>
      valor is int ? valor : int.parse(valor.toString());
}
