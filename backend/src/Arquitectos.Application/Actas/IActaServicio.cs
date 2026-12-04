using Arquitectos.Domain.Entidades;

namespace Arquitectos.Application.Actas;

public interface IActaServicio
{
    Task<ResultadoActa<ActaCreadaDto>> CrearAsync(
        CrearActaSolicitud solicitud,
        int? usuarioId,
        CancellationToken cancellationToken);

    Task<ResultadoActa<ActaDto>> ActualizarAsync(
        int numeroActa,
        CrearActaSolicitud solicitud,
        int usuarioId,
        CancellationToken cancellationToken);

    Task<ResultadoActa<ActaDto>> CambiarCierreAsync(
        int numeroActa,
        bool cerrada,
        int usuarioId,
        CancellationToken cancellationToken,
        string? rowVersion = null);

    Task<ResultadoActa<ActaDto>> EnviarRevisionAsync(
        int numeroActa,
        int usuarioId,
        CancellationToken cancellationToken,
        string? rowVersion = null);

    Task<ResultadoActa<ActaDto>> DevolverAsync(
        int numeroActa,
        string comentario,
        int usuarioId,
        CancellationToken cancellationToken,
        string? rowVersion = null);

    Task<ResultadoActa<ActaDto>> TerminarRevisionAsync(
        int numeroActa,
        int usuarioId,
        CancellationToken cancellationToken,
        string? rowVersion = null);

    Task<ResultadoActa<ConsultaActasDto>> ConsultarAsync(
        DateOnly? desde,
        DateOnly? hasta,
        int? arquitectoId,
        int? revisorId,
        int? contratistaId,
        int? construccionId,
        bool? cerrada,
        int usuarioId,
        CancellationToken cancellationToken,
        int pagina = 1,
        int tamano = Paginacion.TamanoDefecto,
        string? numero = null,
        string? nombreArquitecto = null,
        string? nombreRevisor = null,
        string? nombreContratista = null,
        string? orden = null,
        bool descendente = true,
        EtapaActa? etapa = null);

    Task<ResultadoActa<ActaDto>> ObtenerAsync(int numeroActa, int usuarioId, CancellationToken cancellationToken);

    Task<ResultadoActa<byte[]>> GenerarPdfAsync(int numeroActa, int usuarioId, CancellationToken cancellationToken);

    Task<ResultadoActa<InformeItemsDto>> ConsultarItemsAsync(
        DateOnly? desde,
        DateOnly? hasta,
        int? arquitectoId,
        int? revisorId,
        int? contratistaId,
        int? construccionId,
        bool? cerrada,
        bool agrupado,
        int usuarioId,
        string? orden,
        bool descendente,
        bool romperPorActa,
        CancellationToken cancellationToken,
        int pagina = 0,
        int tamano = 0);

    Task<ResultadoActa<InformeMaterialesDto>> ConsultarMaterialesAsync(
        DateOnly? desde,
        DateOnly? hasta,
        int? arquitectoId,
        int? revisorId,
        int? contratistaId,
        int? construccionId,
        bool? cerrada,
        int? proveedorId,
        int usuarioId,
        CancellationToken cancellationToken,
        string? orden = null,
        bool descendente = false,
        bool agrupado = true,
        int pagina = 0,
        int tamano = 0,
        bool porConcepto = false);

    Task<ResultadoActa<byte[]>> ExportarMaterialesAsync(
        DateOnly? desde,
        DateOnly? hasta,
        int? arquitectoId,
        int? revisorId,
        int? contratistaId,
        int? construccionId,
        bool? cerrada,
        int? proveedorId,
        int usuarioId,
        CancellationToken cancellationToken,
        bool agrupado = true,
        bool subtotales = false);

    Task<ResultadoActa<byte[]>> ImprimirMaterialesAsync(
        DateOnly? desde,
        DateOnly? hasta,
        int? arquitectoId,
        int? revisorId,
        int? contratistaId,
        int? construccionId,
        bool? cerrada,
        int? proveedorId,
        int usuarioId,
        string? orden,
        bool descendente,
        CancellationToken cancellationToken,
        bool agrupado = true,
        bool subtotales = false);

    Task<ResultadoActa<InformeMaterialesDto>> ConsultarConceptosAsync(
        DateOnly? desde,
        DateOnly? hasta,
        int? arquitectoId,
        int? revisorId,
        int? contratistaId,
        int? construccionId,
        bool? cerrada,
        int usuarioId,
        CancellationToken cancellationToken,
        string? orden = null,
        bool descendente = false,
        bool agrupado = true,
        int pagina = 0,
        int tamano = 0);

    Task<ResultadoActa<byte[]>> ExportarConceptosAsync(
        DateOnly? desde,
        DateOnly? hasta,
        int? arquitectoId,
        int? revisorId,
        int? contratistaId,
        int? construccionId,
        bool? cerrada,
        int usuarioId,
        CancellationToken cancellationToken,
        bool agrupado = true,
        bool subtotales = false);

    Task<ResultadoActa<byte[]>> ImprimirConceptosAsync(
        DateOnly? desde,
        DateOnly? hasta,
        int? arquitectoId,
        int? revisorId,
        int? contratistaId,
        int? construccionId,
        bool? cerrada,
        int usuarioId,
        string? orden,
        bool descendente,
        CancellationToken cancellationToken,
        bool agrupado = true,
        bool subtotales = false);

    Task<ResultadoActa<byte[]>> ImprimirItemsAsync(
        DateOnly? desde,
        DateOnly? hasta,
        int? arquitectoId,
        int? revisorId,
        int? contratistaId,
        int? construccionId,
        bool? cerrada,
        bool agrupado,
        int usuarioId,
        string? orden,
        bool descendente,
        bool romperPorActa,
        CancellationToken cancellationToken);

    Task<ResultadoActa<byte[]>> ExportarAsync(
        DateOnly? desde,
        DateOnly? hasta,
        int? arquitectoId,
        int? revisorId,
        int? contratistaId,
        int? construccionId,
        bool? cerrada,
        int usuarioId,
        CancellationToken cancellationToken);
}
