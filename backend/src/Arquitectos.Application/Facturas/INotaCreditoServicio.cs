namespace Arquitectos.Application.Facturas;

public interface INotaCreditoServicio
{
    Task<ResultadoFactura<IReadOnlyList<NotaCreditoDto>>> ListarAsync(int facturaId, CancellationToken cancellationToken);

    Task<ResultadoFactura<NotaCreditoDto>> RegistrarAsync(
        int facturaId,
        RegistrarNotaCreditoSolicitud solicitud,
        int usuarioId,
        CancellationToken cancellationToken);

    Task<ResultadoFactura<FacturaDto>> ReemplazarAsync(
        int facturaId,
        int facturaNuevaId,
        int usuarioId,
        CancellationToken cancellationToken);
}