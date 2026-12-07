namespace Arquitectos.Domain.Entidades;

public enum SoporteRechazo : byte
{
    Pendiente = 1,
    NotaCreditoTotal = 2,
    NotaCreditoParcial = 3,
    Reemplazada = 4
}

public class NotaCredito
{
    public int Id { get; set; }

    public int FacturaId { get; set; }

    public int ProveedorId { get; set; }

    public string Numero { get; set; } = "";

    public DateOnly Fecha { get; set; }

    public string? Cufe { get; set; }

    public OrigenFactura Origen { get; set; }

    public decimal Subtotal { get; set; }

    public decimal Iva { get; set; }

    public decimal Total { get; set; }

    public DateTime FechaRegistro { get; set; }

    public int UsuarioRegistroId { get; set; }

    public byte[] RowVersion { get; set; } = [];

    public Factura Factura { get; set; } = null!;

    public Usuario UsuarioRegistro { get; set; } = null!;

    public ICollection<NotaCreditoDetalle> Detalles { get; set; } = [];
}

public class NotaCreditoDetalle
{
    public int Id { get; set; }

    public int NotaCreditoId { get; set; }

    public int FacturaDetalleId { get; set; }

    public decimal Cantidad { get; set; }

    public decimal Valor { get; set; }

    public NotaCredito NotaCredito { get; set; } = null!;

    public FacturaDetalle FacturaDetalle { get; set; } = null!;
}