namespace Arquitectos.Application.Pricing;

public interface IPricingServicio
{
    Task<ConsultaProductosPricing> BuscarAsync(
        string? nombre,
        string? sku,
        string? ciudad,
        int pagina,
        int tamano,
        CancellationToken cancellationToken);

    Task<HistoricoPricing> HistoricoAsync(string codigo, int dias, CancellationToken cancellationToken);

    Task<LoteProductosPricing> BuscarLoteAsync(
        IReadOnlyList<string> skus,
        string? ciudad,
        CancellationToken cancellationToken);
}
