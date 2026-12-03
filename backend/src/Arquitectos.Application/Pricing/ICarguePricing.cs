namespace Arquitectos.Application.Pricing;

public interface ICarguePricing
{
    Task<CarguePricingDto> CargarAsync(Stream archivo, string nombreArchivo, string? ciudad, CancellationToken cancellationToken);
}
