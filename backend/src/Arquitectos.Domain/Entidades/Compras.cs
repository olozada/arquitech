namespace Arquitectos.Domain.Entidades;

public enum EstadoOrdenCompra
{
    Borrador = 1,
    Emitida = 2,
    RecibidaParcial = 3,
    Recibida = 4,
    Cerrada = 5,
    Anulada = 6
}

public enum TipoSoporteRecepcion
{
    Remision = 1,
    Factura = 2
}

public enum MotivoRechazoRecepcion
{
    Ninguno = 0,
    Dano = 1,
    Faltante = 2,
    NoCorresponde = 3,
    Otro = 4
}

public enum OrigenFactura
{
    Manual = 1,
    Electronica = 2
}

public enum EstadoConciliacionFactura
{
    PendienteCruce = 1,
    Conciliada = 2,
    ConDiferencias = 3,
    Aprobada = 4,
    Rechazada = 5
}

public enum ResultadoCruceLinea
{
    Ok = 1,
    DiferenciaPrecio = 2,
    FacturadoSinRecibir = 3,
    NoPedido = 4
}

public class ListaPrecioProveedor
{
    public int Id { get; set; }

    public int ProveedorId { get; set; }

    public DateOnly VigenteDesde { get; set; }

    public string Archivo { get; set; } = "";

    public int UsuarioId { get; set; }

    public DateTime FechaRegistro { get; set; }

    public int ProductosNuevos { get; set; }

    public int PreciosCambiados { get; set; }

    public int Unificados { get; set; }

    public Proveedor Proveedor { get; set; } = null!;
}

public class ProveedorMaterialHistorial
{
    public int Id { get; set; }

    public int ProveedorId { get; set; }

    public int InsumoId { get; set; }

    public decimal? PrecioAnterior { get; set; }

    public decimal PrecioNuevo { get; set; }

    public int ListaPrecioProveedorId { get; set; }

    public DateTime Fecha { get; set; }

    public ListaPrecioProveedor Lista { get; set; } = null!;
}

public class OrdenCompra
{
    public int Id { get; set; }

    public int Numero { get; set; }

    public int ProveedorId { get; set; }

    public int ConstruccionId { get; set; }

    public DateOnly Fecha { get; set; }

    public DateOnly? FechaEntrega { get; set; }

    public string? LugarEntrega { get; set; }

    public string? Observacion { get; set; }

    public EstadoOrdenCompra Estado { get; set; } = EstadoOrdenCompra.Borrador;

    public DateTime? EmitidaEn { get; set; }

    public int? EmitidaPorId { get; set; }

    public string? MotivoAnulacion { get; set; }

    public byte[] RowVersion { get; set; } = [];

    public DateTime FechaRegistro { get; set; }

    public int? UsuarioRegistroId { get; set; }

    public DateTime? ModificadaEn { get; set; }

    public Proveedor Proveedor { get; set; } = null!;

    public Construccion Construccion { get; set; } = null!;

    public ICollection<OrdenCompraDetalle> Detalles { get; set; } = new List<OrdenCompraDetalle>();

    public ICollection<Recepcion> Recepciones { get; set; } = new List<Recepcion>();
}

public class OrdenCompraDetalle
{
    public int Id { get; set; }

    public int OrdenCompraId { get; set; }

    public int ConstruccionId { get; set; }

    public int InsumoId { get; set; }

    public int? UnidadMedidaId { get; set; }

    public decimal Cantidad { get; set; }

    public decimal PrecioPactado { get; set; }

    public decimal? PrecioLista { get; set; }

    public string? MotivoPrecio { get; set; }

    public int? PresupuestoItemId { get; set; }

    public bool NoPresupuestado { get; set; }

    public string? MotivoNoPresupuestado { get; set; }

    public string Descripcion { get; set; } = "";

    public decimal Subtotal { get; set; }

    public OrdenCompra OrdenCompra { get; set; } = null!;

    public Construccion Construccion { get; set; } = null!;

    public Insumo Insumo { get; set; } = null!;

    public UnidadMedida? UnidadMedida { get; set; }

    public PresupuestoItem? PresupuestoItem { get; set; }
}

public class Recepcion
{
    public int Id { get; set; }

    public int OrdenCompraId { get; set; }

    public TipoSoporteRecepcion TipoSoporte { get; set; }

    public string NumeroSoporte { get; set; } = "";

    public DateOnly FechaSoporte { get; set; }

    public string? Adjunto { get; set; }

    public string? Observacion { get; set; }

    public int UsuarioId { get; set; }

    public DateTime FechaRegistro { get; set; }

    public Guid? IdCliente { get; set; }

    public int? AjustaRecepcionId { get; set; }

    public OrdenCompra OrdenCompra { get; set; } = null!;

    public Usuario Usuario { get; set; } = null!;

    public ICollection<RecepcionDetalle> Detalles { get; set; } = new List<RecepcionDetalle>();
}

public class RecepcionDetalle
{
    public int Id { get; set; }

    public int RecepcionId { get; set; }

    public int? OrdenCompraDetalleId { get; set; }

    public int InsumoId { get; set; }

    public decimal CantidadConforme { get; set; }

    public decimal CantidadRechazada { get; set; }

    public MotivoRechazoRecepcion MotivoRechazo { get; set; }

    public string? Observacion { get; set; }

    public Recepcion Recepcion { get; set; } = null!;

    public OrdenCompraDetalle? OrdenCompraDetalle { get; set; }

    public Insumo Insumo { get; set; } = null!;
}

public class FacturaOrdenCompra
{
    public int FacturaId { get; set; }

    public int OrdenCompraId { get; set; }

    public Factura Factura { get; set; } = null!;

    public OrdenCompra OrdenCompra { get; set; } = null!;
}

public class ParametroCompras
{
    public string Clave { get; set; } = "";

    public decimal Valor { get; set; }

    public string Descripcion { get; set; } = "";

    public int? ModificadoPorId { get; set; }

    public DateTime? ModificadoEn { get; set; }

    public byte[] RowVersion { get; set; } = [];
}

public class UsuarioConstruccion
{
    public int UsuarioId { get; set; }

    public int ConstruccionId { get; set; }

    public Usuario Usuario { get; set; } = null!;

    public Construccion Construccion { get; set; } = null!;
}

public class FacturaElectronicaVista
{
    public string? Referencia { get; set; }

    public string? Cufe { get; set; }

    public string? NitEmisor { get; set; }

    public string? RazonSocialEmisor { get; set; }

    public string? Numero { get; set; }

    public DateOnly? Fecha { get; set; }

    public decimal? Subtotal { get; set; }

    public decimal? Iva { get; set; }

    public decimal? Total { get; set; }

    public string? OrdenCompraReferida { get; set; }
}

public class FacturaElectronicaDetalleVista
{
    public string? Referencia { get; set; }

    public int? Linea { get; set; }

    public string? CodigoProducto { get; set; }

    public string? Descripcion { get; set; }

    public decimal? Cantidad { get; set; }

    public string? Unidad { get; set; }

    public decimal? PrecioUnitario { get; set; }

    public decimal? PorcentajeIva { get; set; }

    public decimal? Subtotal { get; set; }
}
