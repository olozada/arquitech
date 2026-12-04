import '../errores/mensajes.dart';

/// Etapas del acta en el paquete v4 (`actas.etapa`).
enum EtapaActa {
  borrador(1),
  enRevision(2),
  revisada(3),
  cerrada(4);

  const EtapaActa(this.valor);

  final int valor;

  static EtapaActa desde(int valor) {
    for (final etapa in EtapaActa.values) {
      if (etapa.valor == valor) {
        return etapa;
      }
    }
    return EtapaActa.borrador;
  }

  String get texto => switch (this) {
    EtapaActa.borrador => 'Borrador',
    EtapaActa.enRevision => 'En revisión',
    EtapaActa.revisada => 'Revisada',
    EtapaActa.cerrada => 'Cerrada',
  };

  bool get permiteEditarLineas => this == EtapaActa.borrador;

  bool get permiteRevisarLineas => this == EtapaActa.enRevision;

  /// Mismo texto que `avisoEdicion` en la web. Null en Borrador.
  String? get avisoEdicion => switch (this) {
    EtapaActa.borrador => null,
    EtapaActa.enRevision => Mensajes.enRevision,
    EtapaActa.revisada => Mensajes.avisoRevisada,
    EtapaActa.cerrada => Mensajes.avisoCerrada,
  };
}
