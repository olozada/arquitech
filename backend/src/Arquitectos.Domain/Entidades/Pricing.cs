namespace Arquitectos.Domain.Entidades;

public class CotizacionPricing
{
    public int Id { get; set; }

    public int Numero { get; set; }

    public string Nombre { get; set; } = "";

    public DateTime CreadaEn { get; set; }

    public int UsuarioId { get; set; }

    public Usuario Usuario { get; set; } = null!;

    public ICollection<CotizacionPricingDetalle> Detalles { get; set; } = new List<CotizacionPricingDetalle>();
}

public class CotizacionPricingDetalle
{
    public int Id { get; set; }

    public int CotizacionPricingId { get; set; }

    public string Ean { get; set; } = "";

    public string Nombre { get; set; } = "";

    public string? Marca { get; set; }

    public string Ciudad { get; set; } = "";

    public decimal Precio { get; set; }

    public decimal Cantidad { get; set; }

    public decimal Subtotal { get; set; }

    public DateOnly? FechaDato { get; set; }

    public string? Enlace { get; set; }

    public CotizacionPricing Cotizacion { get; set; } = null!;
}
