namespace Arquitectos.Application.Pricing;

public sealed class PricingException : Exception
{
    public PricingException(string mensaje, int codigoEstado = 502)
        : base(mensaje)
    {
        CodigoEstado = codigoEstado;
    }

    public int CodigoEstado { get; }
}

public sealed class LoteProductosPricing
{
    public List<ProductoPricing> Products { get; set; } = [];

    public List<string> NotFound { get; set; } = [];
}

public sealed class ConsultaProductosPricing
{
    public int Page { get; set; }

    public int PageSize { get; set; }

    public int TotalProducts { get; set; }

    public int TotalPages { get; set; }

    public List<ProductoPricing> Products { get; set; } = [];
}

public sealed class ProductoPricing
{
    public string Ean { get; set; } = "";

    public string Sku { get; set; } = "";

    public string Name { get; set; } = "";

    public string? Brand { get; set; }

    public string? ImageLink { get; set; }

    public List<OfertaPricing> Offers { get; set; } = [];
}

public sealed class OfertaPricing
{
    public string? Enterprise { get; set; }

    public string City { get; set; } = "";

    public string? ScrapeDay { get; set; }

    public decimal? PriceNormal { get; set; }

    public decimal? PriceDiscount { get; set; }

    public decimal? PriceCard { get; set; }

    public decimal? EffectivePrice { get; set; }

    public int? Stock { get; set; }

    public string? ProductLink { get; set; }
}

public sealed class HistoricoPricing
{
    public string Ean { get; set; } = "";

    public string Name { get; set; } = "";

    public string? Brand { get; set; }

    public string? ImageLink { get; set; }

    public string? From { get; set; }

    public string? To { get; set; }

    public List<SeriePrecioPricing> Series { get; set; } = [];
}

public sealed class SeriePrecioPricing
{
    public string? Enterprise { get; set; }

    public string City { get; set; } = "";

    public List<PuntoPrecioPricing> Points { get; set; } = [];
}

public sealed record CotizacionPricingLineaSolicitud(
    string Ean,
    string Nombre,
    string? Marca,
    string Ciudad,
    decimal Precio,
    decimal Cantidad,
    string? FechaDato,
    string? Enlace);

public sealed record CrearCotizacionPricingSolicitud(
    string? Nombre,
    IReadOnlyList<CotizacionPricingLineaSolicitud> Lineas);

public sealed record RenombrarCotizacionPricingSolicitud(string Nombre);

public sealed record CotizacionPricingResumenDto(
    int Id,
    int Numero,
    string NumeroTexto,
    string Nombre,
    DateTime CreadaEn,
    string CreadaPor,
    decimal Total,
    int CantidadLineas);

public sealed record CotizacionPricingLineaDto(
    string Ean,
    string Nombre,
    string? Marca,
    string Ciudad,
    decimal Precio,
    decimal Cantidad,
    decimal Subtotal,
    string? FechaDato,
    string? Enlace);

public sealed record CotizacionPricingDto(
    int Id,
    int Numero,
    string NumeroTexto,
    string Nombre,
    DateTime CreadaEn,
    string CreadaPor,
    decimal Total,
    IReadOnlyList<CotizacionPricingLineaDto> Lineas);

public sealed record LineaCarguePricingDto(
    string Ean,
    string Nombre,
    string? Marca,
    string Ciudad,
    decimal Precio,
    decimal Cantidad,
    string? FechaDato,
    string? Enlace);

public sealed record CarguePricingDto(
    IReadOnlyList<LineaCarguePricingDto> Lineas,
    IReadOnlyList<string> NoEncontrados,
    IReadOnlyList<string> SinPrecio);

public sealed class PuntoPrecioPricing
{
    public string? ScrapeDay { get; set; }

    public decimal? PriceNormal { get; set; }

    public decimal? PriceDiscount { get; set; }

    public decimal? PriceCard { get; set; }

    public decimal? EffectivePrice { get; set; }
}
