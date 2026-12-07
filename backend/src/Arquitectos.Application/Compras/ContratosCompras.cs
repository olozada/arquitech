using Arquitectos.Domain.Entidades;

namespace Arquitectos.Application.Compras;

public enum EstadoCompra
{
    Ok,
    NoEncontrado,
    Invalido,
    Conflicto,
    Prohibido
}

public sealed class ResultadoCompra<T>
{
    public EstadoCompra Estado { get; private init; }

    public string? Mensaje { get; private init; }

    public T? Valor { get; private init; }

    public static ResultadoCompra<T> Ok(T valor) => new() { Estado = EstadoCompra.Ok, Valor = valor };

    public static ResultadoCompra<T> NoEncontrado(string mensaje) =>
        new() { Estado = EstadoCompra.NoEncontrado, Mensaje = mensaje };

    public static ResultadoCompra<T> Invalido(string mensaje) =>
        new() { Estado = EstadoCompra.Invalido, Mensaje = mensaje };

    public static ResultadoCompra<T> Conflicto(string mensaje) =>
        new() { Estado = EstadoCompra.Conflicto, Mensaje = mensaje };

    public static ResultadoCompra<T> Prohibido(string mensaje) =>
        new() { Estado = EstadoCompra.Prohibido, Mensaje = mensaje };
}

public sealed class LineaOrdenCompraSolicitud
{
    public int ConstruccionId { get; set; }

    public int InsumoId { get; set; }

    public decimal Cantidad { get; set; }

    public decimal PrecioPactado { get; set; }

    public string? MotivoPrecio { get; set; }

    public int? PresupuestoItemId { get; set; }

    public bool NoPresupuestado { get; set; }

    public string? MotivoNoPresupuestado { get; set; }

    public string Descripcion { get; set; } = "";
}

public sealed class OrdenCompraSolicitud
{
    public int ProveedorId { get; set; }

    public int ConstruccionId { get; set; }

    public DateOnly Fecha { get; set; }

    public DateOnly? FechaEntrega { get; set; }

    public string? LugarEntrega { get; set; }

    public string? Observacion { get; set; }

    public string? RowVersion { get; set; }

    public List<LineaOrdenCompraSolicitud> Detalles { get; set; } = [];
}

public sealed class MotivoSolicitud
{
    public string Motivo { get; set; } = "";
}

public sealed record LineaOrdenCompraDto(
    int Id,
    int ConstruccionId,
    string Construccion,
    int InsumoId,
    string? Codigo,
    string Insumo,
    string Descripcion,
    string Unidad,
    decimal Cantidad,
    decimal? PrecioLista,
    decimal? PrecioPactado,
    string? MotivoPrecio,
    decimal? Subtotal,
    int? PresupuestoItemId,
    decimal? PrecioMinimoOtroProveedor,
    string? ProveedorMasBarato,
    decimal? SaldoPresupuesto,
    bool PrecioListaCambio,
    bool NoPresupuestado = false,
    string? MotivoNoPresupuestado = null);

public sealed record OrdenCompraDto(
    int Id,
    int Numero,
    string NumeroTexto,
    int ProveedorId,
    string Proveedor,
    int ConstruccionId,
    string Construccion,
    DateOnly Fecha,
    DateOnly? FechaEntrega,
    string? LugarEntrega,
    string? Observacion,
    string Estado,
    decimal? Total,
    string RowVersion,
    IReadOnlyList<LineaOrdenCompraDto> Detalles);

public sealed record OrdenCompraResumenDto(
    int Id,
    int Numero,
    string NumeroTexto,
    string Proveedor,
    string Construccion,
    DateOnly Fecha,
    string Estado,
    decimal? Total,
    decimal PorcentajeRecibido);

public sealed record ConsultaOrdenesDto(
    IReadOnlyList<OrdenCompraResumenDto> Items,
    int Total,
    int Pagina,
    int Tamano);

public sealed record SaldoLineaDto(
    int OrdenCompraDetalleId,
    int InsumoId,
    string Descripcion,
    decimal Pedido,
    decimal Conforme,
    decimal Rechazado,
    decimal Facturado,
    decimal PorRecibir,
    decimal PorFacturar);

public sealed class LineaRecepcionSolicitud
{
    public int? OrdenCompraDetalleId { get; set; }

    public int InsumoId { get; set; }

    public decimal CantidadConforme { get; set; }

    public decimal CantidadRechazada { get; set; }

    public MotivoRechazoRecepcion MotivoRechazo { get; set; }

    public string? Observacion { get; set; }
}

public sealed class RecepcionSolicitud
{
    public TipoSoporteRecepcion TipoSoporte { get; set; }

    public string NumeroSoporte { get; set; } = "";

    public DateOnly FechaSoporte { get; set; }

    public string? Observacion { get; set; }

    public Guid? IdCliente { get; set; }

    public List<LineaRecepcionSolicitud> Detalles { get; set; } = [];
}

public sealed record LineaRecepcionDto(
    int Id,
    int? OrdenCompraDetalleId,
    int InsumoId,
    string Descripcion,
    decimal CantidadConforme,
    decimal CantidadRechazada,
    string MotivoRechazo,
    string? Observacion);

public sealed record RecepcionDto(
    int Id,
    int OrdenCompraId,
    string TipoSoporte,
    string NumeroSoporte,
    DateOnly FechaSoporte,
    string? Observacion,
    Guid? IdCliente,
    int? AjustaRecepcionId,
    bool TieneAdjunto,
    IReadOnlyList<LineaRecepcionDto> Detalles);

public sealed record PendienteRecepcionDto(
    int Id,
    string NumeroTexto,
    string Proveedor,
    string Construccion,
    DateOnly Fecha,
    string Estado,
    decimal PorRecibir);

public sealed record ParametroComprasDto(
    string Clave,
    decimal Valor,
    string Descripcion,
    string? ModificadoPor,
    DateTime? ModificadoEn,
    string RowVersion);

public sealed class GuardarParametroSolicitud
{
    public decimal Valor { get; set; }

    public string RowVersion { get; set; } = "";
}

public sealed record PrecargaFacturaDto(
    int? OrdenCompraDetalleId,
    int OrdenCompraId,
    int ConstruccionId,
    int InsumoId,
    string Descripcion,
    decimal Cantidad,
    decimal Precio);

public sealed record FacturaElectronicaPendienteDto(
    string Referencia,
    string? Cufe,
    string? Numero,
    DateOnly? Fecha,
    decimal? Total,
    string? Proveedor,
    int? ProveedorId,
    IReadOnlyList<int> OrdenesSugeridas);

public sealed record LineaElectronicaDto(
    int Linea,
    string? CodigoProducto,
    string? Descripcion,
    decimal Cantidad,
    decimal PrecioUnitario,
    int? InsumoId,
    string? Insumo);

public sealed record FacturaElectronicaDetalleDto(
    string Referencia,
    string? Cufe,
    string? Numero,
    DateOnly? Fecha,
    decimal Subtotal,
    decimal Iva,
    decimal Total,
    int? ProveedorId,
    string? Proveedor,
    IReadOnlyList<LineaElectronicaDto> Lineas,
    IReadOnlyList<int> OrdenesSugeridas);

public sealed class LineaImportacionSolicitud
{
    public int Linea { get; set; }

    public int InsumoId { get; set; }

    public int? OrdenCompraDetalleId { get; set; }

    public int ConstruccionId { get; set; }
}

public sealed class ImportarFacturaElectronicaSolicitud
{
    public List<int> OrdenesCompraIds { get; set; } = [];

    public List<LineaImportacionSolicitud> Lineas { get; set; } = [];
}

public interface IOrdenCompraServicio
{
    Task<ResultadoCompra<ConsultaOrdenesDto>> ConsultarAsync(
        int? proveedorId, int? construccionId, EstadoOrdenCompra? estado, DateOnly? desde, DateOnly? hasta,
        int pagina, int tamano, int usuarioId, bool verPrecios, CancellationToken cancellationToken);

    Task<ResultadoCompra<OrdenCompraDto>> ObtenerAsync(int id, int usuarioId, bool verPrecios, CancellationToken cancellationToken);

    Task<ResultadoCompra<OrdenCompraDto>> CrearAsync(OrdenCompraSolicitud solicitud, int usuarioId, CancellationToken cancellationToken);

    Task<ResultadoCompra<OrdenCompraDto>> ActualizarAsync(int id, OrdenCompraSolicitud solicitud, int usuarioId, CancellationToken cancellationToken);

    Task<ResultadoCompra<bool>> EliminarAsync(int id, CancellationToken cancellationToken);

    Task<ResultadoCompra<OrdenCompraDto>> EmitirAsync(int id, int usuarioId, CancellationToken cancellationToken);

    Task<ResultadoCompra<OrdenCompraDto>> AnularAsync(int id, string motivo, CancellationToken cancellationToken);

    Task<ResultadoCompra<OrdenCompraDto>> CerrarAsync(int id, string motivo, CancellationToken cancellationToken);

    Task<ResultadoCompra<byte[]>> PdfAsync(int id, int usuarioId, bool verPrecios, CancellationToken cancellationToken);

    Task<ResultadoCompra<IReadOnlyList<SaldoLineaDto>>> SaldosAsync(int id, int usuarioId, CancellationToken cancellationToken);
}

public interface IRecepcionServicio
{
    Task<ResultadoCompra<IReadOnlyList<PendienteRecepcionDto>>> PendientesAsync(int usuarioId, CancellationToken cancellationToken);

    Task<ResultadoCompra<IReadOnlyList<RecepcionDto>>> ListarAsync(int ordenId, int usuarioId, CancellationToken cancellationToken);

    Task<ResultadoCompra<RecepcionDto>> RegistrarAsync(
        int ordenId, RecepcionSolicitud solicitud, int usuarioId, Stream? adjunto, string? nombreAdjunto, string carpeta, CancellationToken cancellationToken);

    Task<ResultadoCompra<RecepcionDto>> AjustarAsync(
        int recepcionId, RecepcionSolicitud solicitud, int usuarioId, CancellationToken cancellationToken);

    Task<ResultadoCompra<(byte[] Contenido, string Tipo, string Nombre)>> AdjuntoAsync(int id, int usuarioId, CancellationToken cancellationToken);

    Task<ResultadoCompra<bool>> AdjuntarAsync(
        Guid idCliente, int usuarioId, Stream adjunto, string nombre, string carpeta, CancellationToken cancellationToken);
}

public interface IParametroComprasServicio
{
    Task<IReadOnlyList<ParametroComprasDto>> ListarAsync(CancellationToken cancellationToken);

    Task<ResultadoCompra<ParametroComprasDto>> GuardarAsync(string clave, decimal valor, string rowVersion, int usuarioId, CancellationToken cancellationToken);

    Task<(decimal Precio, decimal PrecioValor, decimal Redondeo)> ToleranciasAsync(CancellationToken cancellationToken);
}

public interface IFacturaElectronicaServicio
{
    Task<ResultadoCompra<IReadOnlyList<FacturaElectronicaPendienteDto>>> PendientesAsync(CancellationToken cancellationToken);

    Task<ResultadoCompra<FacturaElectronicaDetalleDto>> ObtenerAsync(string referencia, CancellationToken cancellationToken);

    Task<ResultadoCompra<int>> ImportarAsync(string referencia, ImportarFacturaElectronicaSolicitud solicitud, int usuarioId, CancellationToken cancellationToken);
}

public interface IFuenteFacturasElectronicas
{
    Task<IReadOnlyList<FacturaElectronicaVista>> ListarAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<FacturaElectronicaDetalleVista>> DetalleAsync(string referencia, CancellationToken cancellationToken);
}
