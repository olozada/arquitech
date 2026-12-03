namespace Arquitectos.Application.Pricing;

public interface ICotizacionPricingServicio
{
    Task<IReadOnlyList<CotizacionPricingResumenDto>> ListarAsync(CancellationToken cancellationToken);

    Task<CotizacionPricingDto> ObtenerAsync(int id, CancellationToken cancellationToken);

    Task<CotizacionPricingDto> CrearAsync(CrearCotizacionPricingSolicitud solicitud, int usuarioId, CancellationToken cancellationToken);

    Task<CotizacionPricingDto> RenombrarAsync(int id, string nombre, CancellationToken cancellationToken);

    Task EliminarAsync(int id, CancellationToken cancellationToken);
}
