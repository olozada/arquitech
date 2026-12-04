import 'package:material_ui/material_ui.dart';

import '../../app/tema.dart';
import '../../core/actas/etapa_acta.dart';

/// Número de acta como en las maquetas: «#001».
String numeroActaVisible(int numero) => '#${numero.toString().padLeft(3, '0')}';

/// Insignia de etapa del acta (Borrador, En revisión, Revisada, Cerrada).
class EtiquetaEstadoActa extends StatelessWidget {
  const EtiquetaEstadoActa({required this.etapa, super.key});

  final EtapaActa etapa;

  @override
  Widget build(BuildContext context) {
    final esquema = Theme.of(context).colorScheme;
    final marca = ColoresMarca.de(context);
    final (fondo, frente) = switch (etapa) {
      EtapaActa.borrador => (marca.exito, Colors.white),
      EtapaActa.enRevision => (
        esquema.secondaryContainer,
        esquema.onSecondaryContainer,
      ),
      EtapaActa.revisada => (
        esquema.tertiaryContainer,
        esquema.onTertiaryContainer,
      ),
      EtapaActa.cerrada => (esquema.error, esquema.onError),
    };
    return EtiquetaEstado(texto: etapa.texto, fondo: fondo, frente: frente);
  }
}

/// Insignia Pendiente, Aprobada o Rechazada de una línea.
class EtiquetaAprobacion extends StatelessWidget {
  const EtiquetaAprobacion({required this.aprobado, super.key});

  final bool? aprobado;

  @override
  Widget build(BuildContext context) {
    final esquema = Theme.of(context).colorScheme;
    final pendiente = aprobado == null;
    return EtiquetaEstado(
      texto: pendiente
          ? 'Pendiente'
          : aprobado!
          ? 'Aprobada'
          : 'Rechazada',
      icono: pendiente
          ? Icons.hourglass_empty
          : aprobado!
          ? Icons.check
          : Icons.close,
      fondo: pendiente
          ? esquema.surfaceContainerHighest
          : aprobado!
          ? ColoresMarca.de(context).exito
          : esquema.error,
      frente: pendiente
          ? esquema.onSurface
          : aprobado!
          ? Colors.white
          : esquema.onError,
    );
  }
}
