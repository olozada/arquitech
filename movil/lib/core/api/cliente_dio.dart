import 'dart:convert';
import 'dart:io';

import 'package:dio/dio.dart';
import 'package:logger/logger.dart';

import '../../app/configuracion.dart';
import '../../sincronizacion/modelos.dart';
import '../errores/mensajes.dart';
import 'cliente_movil.dart';
import 'errores.dart';

Map<String, String> cabecerasMovil(ConfiguracionApp configuracion) {
  return {
    'X-Requested-With': 'arquitectos',
    'X-Version-App': configuracion.versionApp,
    if (configuracion.buildApp.isNotEmpty)
      'X-Build-App': configuracion.buildApp,
    'X-Version-Esquema': '${configuracion.versionEsquema}',
  };
}

class ClienteDio implements ClienteMovil {
  ClienteDio({
    required ConfiguracionApp configuracion,
    required this.dispositivoId,
    Logger? registro,
    Dio? dio,
  }) : _registro = registro ?? Logger(printer: PrettyPrinter(methodCount: 0)),
       _dio =
           dio ??
           Dio(
             BaseOptions(
               baseUrl: configuracion.urlApi,
               connectTimeout: const Duration(seconds: 20),
               receiveTimeout: const Duration(minutes: 2),
               headers: cabecerasMovil(configuracion),
               validateStatus: (estado) => estado != null && estado < 600,
             ),
           );

  static const _cookieAcceso = 'arquitectos.acceso';
  static const _cookieRenovacion = 'arquitectos.renovacion';

  final Dio _dio;
  final Logger _registro;
  final String Function() dispositivoId;

  @override
  Future<Credenciales> iniciar({
    required String usuario,
    required String contrasena,
    required DispositivoEnvio dispositivo,
  }) async {
    final respuesta = await _enviar(
      () => _dio.post<Object?>(
        '/api/auth/login',
        data: {'usuario': usuario, 'password': contrasena},
        options: _opciones(),
      ),
    );
    final mapa = _mapa(respuesta.data);
    final acceso = _cookie(respuesta, _cookieAcceso);
    final renovacion = _cookie(respuesta, _cookieRenovacion);
    final claims = _jwt(acceso);
    return Credenciales(
      accessToken: acceso,
      expiraEn: _expira(claims),
      refreshToken: renovacion,
      debeCambiarContrasena: mapa['debeCambiarContrasena'] == true,
      usuario: UsuarioMovil(
        id: _entero(claims['sub']),
        nombre: _texto(mapa['nombre']),
        tipoUsuarioId: _entero(claims['tipoUsuarioId']),
      ),
    );
  }

  @override
  Future<ParTokens> renovar({
    required String refreshToken,
    required String dispositivoId,
  }) async {
    final respuesta = await _enviar(
      () => _dio.post<Object?>(
        '/api/auth/renovar',
        options: _opciones().copyWith(
          headers: {'Cookie': '$_cookieRenovacion=$refreshToken'},
        ),
      ),
    );
    final acceso = _cookie(respuesta, _cookieAcceso);
    final renovacion = _cookie(respuesta, _cookieRenovacion);
    return ParTokens(
      accessToken: acceso,
      expiraEn: _expira(_jwt(acceso)),
      refreshToken: renovacion,
    );
  }

  @override
  Future<void> cambiarContrasena({
    required String token,
    required String actual,
    required String nueva,
  }) async {
    await _enviar(
      () => _dio.post<Object?>(
        '/api/auth/cambiar-contrasena',
        data: {'contrasenaActual': actual, 'contrasenaNueva': nueva},
        options: _opciones(token),
      ),
    );
  }

  @override
  Future<void> salir({
    required String token,
    required String dispositivoId,
  }) async {
    await _enviar(
      () => _dio.post<Object?>('/api/auth/salir', options: _opciones(token)),
    );
  }

  @override
  Future<PaqueteDescargado> descargarPaquete({
    required String token,
    required String dispositivoId,
    required String rutaArchivoGz,
    void Function(int recibidos, int? total)? onProgreso,
  }) async {
    final destino = File(rutaArchivoGz);
    await destino.parent.create(recursive: true);
    if (await destino.exists()) {
      await destino.delete();
    }

    final respuesta = await _enviar(
      () => _dio.download(
        '/api/movil/v1/paquete',
        destino.path,
        options: _opciones(token),
        deleteOnError: true,
        onReceiveProgress: onProgreso,
      ),
    );
    final sha = respuesta.headers.value('x-paquete-sha256');
    final esquema = int.tryParse(
      respuesta.headers.value('x-paquete-esquema') ?? '',
    );
    final generado = respuesta.headers.value('x-paquete-generado');
    if (sha == null ||
        sha.isEmpty ||
        esquema == null ||
        generado == null ||
        generado.isEmpty) {
      if (await destino.exists()) {
        await destino.delete();
      }
      throw const PaqueteInvalido('El paquete no trae su huella.');
    }
    if (!await destino.exists() || await destino.length() == 0) {
      throw const PaqueteInvalido('El paquete llegó vacío.');
    }
    return PaqueteDescargado(
      archivoGz: destino,
      sha256: sha,
      esquema: esquema,
      generadoEn: generado,
    );
  }

  @override
  Future<RespuestaSincronizacion> sincronizar({
    required String token,
    required String dispositivoId,
    required String dispositivoUuid,
    required int versionEsquema,
    required List<OperacionSalida> operaciones,
  }) async {
    final respuesta = await _enviar(
      () => _dio.post<Object?>(
        '/api/movil/v1/sincronizar',
        data: {
          'dispositivoId': dispositivoUuid,
          'versionEsquema': versionEsquema,
          'operaciones': operaciones.map((op) => op.aSolicitud()).toList(),
        },
        options: _opciones(token),
      ),
    );
    final mapa = _mapa(respuesta.data);
    final resultados = (mapa['resultados'] as List? ?? const [])
        .map(
          (item) => ResultadoOperacion.desdeJson(
            Map<String, Object?>.from(item as Map),
          ),
        )
        .toList();
    return RespuestaSincronizacion(
      resultados: resultados,
      requiereNuevoPaquete: mapa['requiereNuevoPaquete'] == true,
    );
  }

  @override
  Future<int> subirAdjuntoRecepcion({
    required String token,
    required String idCliente,
    required String rutaArchivo,
    required String nombre,
  }) async {
    final respuesta = await _enviar(
      () => _dio.post<Object?>(
        '/api/movil/v1/recepciones/$idCliente/adjunto',
        data: FormData.fromMap({
          'archivo': MultipartFile.fromFileSync(rutaArchivo, filename: nombre),
        }),
        options: _opciones(
          token,
        ).copyWith(validateStatus: (estado) => estado != null && estado < 500),
      ),
    );
    return respuesta.statusCode ?? 0;
  }

  @override
  Future<List<int>> descargarPdfActa({
    required String token,
    required int numeroActa,
  }) => _descargarBytes(
    token,
    '/api/actas/$numeroActa/pdf',
    'El PDF está vacío.',
  );

  @override
  Future<List<int>> descargarPdfPresupuesto({
    required String token,
    required int presupuestoId,
  }) => _descargarBytes(
    token,
    '/api/presupuestos/$presupuestoId/pdf',
    'El PDF está vacío.',
  );

  @override
  Future<List<int>> descargarExcelPresupuesto({
    required String token,
    required int presupuestoId,
  }) => _descargarBytes(
    token,
    '/api/presupuestos/$presupuestoId/excel',
    'El Excel está vacío.',
  );

  Future<List<int>> _descargarBytes(
    String token,
    String ruta,
    String mensajeVacio,
  ) async {
    final respuesta = await _enviar(
      () => _dio.get<Object?>(
        ruta,
        options: _opciones(token).copyWith(responseType: ResponseType.bytes),
      ),
    );
    final datos = respuesta.data;
    if (datos is! List<int> || datos.isEmpty) {
      throw ErrorServidor(mensajeVacio);
    }
    return datos;
  }

  Options _opciones([String? token]) {
    return Options(
      headers: {
        'X-Dispositivo-Id': dispositivoId(),
        if (token != null) 'Authorization': 'Bearer $token',
      },
    );
  }

  Future<Response<Object?>> _enviar(
    Future<Response<Object?>> Function() llamada,
  ) async {
    final Response<Object?> respuesta;
    try {
      respuesta = await llamada();
    } on DioException catch (error) {
      _registro.w('Error de red (${error.type})', error: error);
      final mensaje = switch (error.type) {
        DioExceptionType.connectionTimeout ||
        DioExceptionType.receiveTimeout ||
        DioExceptionType.sendTimeout => Mensajes.servidorLento,
        DioExceptionType.badCertificate => Mensajes.conexionInsegura,
        DioExceptionType.connectionError => Mensajes.sinConexion,
        _ => Mensajes.sinConexion,
      };
      throw ErrorServidor(mensaje, estado: 0);
    }

    final estado = respuesta.statusCode ?? 0;
    if (estado >= 200 && estado < 300) {
      return respuesta;
    }
    throw _fallo(respuesta.data, estado);
  }

  FalloMovil _fallo(Object? data, int estado) {
    final mapa = data is Map
        ? Map<String, Object?>.from(data)
        : const <String, Object?>{};
    if (mapa['codigo'] == 'dispositivo_revocado') {
      return DispositivoRevocado(
        _detalle(mapa) ?? 'Este dispositivo fue revocado.',
      );
    }
    if (estado == 403) {
      final detalle = _detalle(mapa) ?? '';
      if (detalle.toLowerCase().contains('registrado')) {
        return ErrorServidor(Mensajes.dispositivoReingreso, estado: estado);
      }
    }
    if (estado == 426) {
      return const ActualizacionRequerida(Mensajes.actualice);
    }
    return ErrorServidor(
      _detalle(mapa) ?? 'No se pudo completar la solicitud.',
      estado: estado,
    );
  }

  String? _detalle(Map<String, Object?> mapa) {
    final errores = mapa['errors'];
    if (errores is Map) {
      final textos = <String>[];
      for (final valor in errores.values) {
        if (valor is List) {
          textos.addAll(valor.map((item) => item.toString()));
        } else if (valor != null) {
          textos.add(valor.toString());
        }
      }
      if (textos.isNotEmpty) {
        return textos.join('\n');
      }
    }
    final detalle = mapa['detail'] ?? mapa['title'];
    if (detalle is String && detalle.isNotEmpty) {
      return detalle;
    }
    return null;
  }

  String _cookie(Response<Object?> respuesta, String nombre) {
    final cabeceras = respuesta.headers['set-cookie'];
    if (cabeceras == null) {
      throw const ErrorServidor('La respuesta del servidor no es válida.');
    }
    final marca = '$nombre=';
    for (final cruda in cabeceras) {
      final inicio = cruda.indexOf(marca);
      if (inicio < 0) {
        continue;
      }
      final desde = inicio + marca.length;
      final fin = cruda.indexOf(';', desde);
      final valor =
          (fin < 0 ? cruda.substring(desde) : cruda.substring(desde, fin))
              .trim();
      if (valor.isNotEmpty) {
        return valor;
      }
    }
    throw const ErrorServidor('La respuesta del servidor no es válida.');
  }

  Map<String, Object?> _jwt(String token) {
    final partes = token.split('.');
    if (partes.length < 2) {
      throw const ErrorServidor('La respuesta del servidor no es válida.');
    }
    try {
      final json = utf8.decode(
        base64Url.decode(base64Url.normalize(partes[1])),
      );
      final mapa = jsonDecode(json);
      if (mapa is Map) {
        return Map<String, Object?>.from(mapa);
      }
    } on FormatException {
      throw const ErrorServidor('La respuesta del servidor no es válida.');
    }
    throw const ErrorServidor('La respuesta del servidor no es válida.');
  }

  DateTime _expira(Map<String, Object?> claims) {
    final exp = claims['exp'];
    final segundos = exp is int ? exp : int.tryParse('$exp');
    if (segundos == null) {
      throw const ErrorServidor('La respuesta del servidor no es válida.');
    }
    return DateTime.fromMillisecondsSinceEpoch(segundos * 1000, isUtc: true);
  }

  Map<String, Object?> _mapa(Object? valor) {
    if (valor is Map) {
      return Map<String, Object?>.from(valor);
    }
    throw const ErrorServidor('La respuesta del servidor no es válida.');
  }

  String _texto(Object? valor) => valor?.toString() ?? '';

  int _entero(Object? valor) =>
      valor is int ? valor : int.parse(valor.toString());
}
