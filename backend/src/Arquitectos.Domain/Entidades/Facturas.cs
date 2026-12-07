namespace Arquitectos.Domain.Entidades;

public class Factura
{
    public int Id { get; set; }

    public string Numero { get; set; } = "";

    public DateOnly Fecha { get; set; }

    public int ProveedorId { get; set; }

    public string? OrdenCompra { get; set; }

    public OrigenFactura Origen { get; set; } = OrigenFactura.Manual;

    public string? Cufe { get; set; }

    public string? FacturaElectronicaRef { get; set; }

    public decimal Subtotal { get; set; }

    public decimal Iva { get; set; }

    public decimal Total { get; set; }

    public EstadoConciliacionFactura Estado { get; set; } = EstadoConciliacionFactura.PendienteCruce;

    public decimal? ToleranciaAplicada { get; set; }

    public decimal? ToleranciaAplicadaValor { get; set; }

    public string? JustificacionAprobacion { get; set; }

    public int? AprobadaPorId { get; set; }

    public DateTime? AprobadaEn { get; set; }

    public string? Observacion { get; set; }

    public byte[] RowVersion { get; set; } = [];

    public DateTime? ModificadaEn { get; set; }

    public DateTime FechaRegistro { get; set; }

    public int? UsuarioRegistroId { get; set; }

    public bool AprobacionSinSegregacion { get; set; }

    public SoporteRechazo? SoporteRechazo { get; set; }

    public int? ReemplazadaPorFacturaId { get; set; }

    public Proveedor Proveedor { get; set; } = null!;

    public Factura? ReemplazadaPorFactura { get; set; }

    public ICollection<NotaCredito> NotasCredito { get; set; } = [];

    public Usuario? UsuarioRegistro { get; set; }

    public ICollection<FacturaDetalle> Detalles { get; set; } = new List<FacturaDetalle>();

    public ICollection<FacturaOrdenCompra> OrdenesCompra { get; set; } = new List<FacturaOrdenCompra>();
}

public class FacturaDetalle
{
    public int Id { get; set; }

    public int FacturaId { get; set; }

    public int ConstruccionId { get; set; }

    public int InsumoId { get; set; }

    public int? UnidadMedidaId { get; set; }

    public decimal Cantidad { get; set; }

    public decimal Precio { get; set; }

    public string Descripcion { get; set; } = "";

    public decimal Subtotal { get; set; }

    public int? OrdenCompraDetalleId { get; set; }

    public ResultadoCruceLinea? ResultadoCruce { get; set; }

    public decimal? DiferenciaPrecio { get; set; }

    public decimal? DiferenciaCantidad { get; set; }

    public Factura Factura { get; set; } = null!;

    public OrdenCompraDetalle? OrdenCompraDetalle { get; set; }

    public Construccion Construccion { get; set; } = null!;

    public Insumo Insumo { get; set; } = null!;

    public UnidadMedida? UnidadMedida { get; set; }
}
