namespace Arquitectos.Application.Facturas;

public interface IFacturaServicio
{
    Task<ResultadoFactura<ConsultaFacturasDto>> ConsultarAsync(
        DateOnly? desde,
        DateOnly? hasta,
        int? proveedorId,
        int? construccionId,
        string? numero,
        string? nombreProveedor,
        int pagina,
        int tamano,
        CancellationToken cancellationToken,
        int? estado = null,
        bool? sinSegregacion = null,
        byte? soporteRechazo = null);

    Task<ResultadoFactura<FacturaDto>> ObtenerAsync(int id, CancellationToken cancellationToken, int? usuarioId = null);

    Task<ResultadoFactura<FacturaDto>> CrearAsync(
        CrearFacturaSolicitud solicitud,
        int usuarioId,
        CancellationToken cancellationToken);

    Task<ResultadoFactura<FacturaDto>> ActualizarAsync(
        int id,
        CrearFacturaSolicitud solicitud,
        CancellationToken cancellationToken);

    Task<ResultadoFactura<bool>> EliminarAsync(int id, CancellationToken cancellationToken);

    Task<ResultadoFactura<byte[]>> PdfAsync(int id, CancellationToken cancellationToken);

    Task<ResultadoFactura<InformeFacturasDto>> ConsultarItemsAsync(
        DateOnly? desde,
        DateOnly? hasta,
        int? proveedorId,
        int? construccionId,
        bool agrupado,
        int pagina,
        int tamano,
        bool todo,
        CancellationToken cancellationToken);

    Task<ResultadoFactura<byte[]>> ExcelItemsAsync(
        DateOnly? desde,
        DateOnly? hasta,
        int? proveedorId,
        int? construccionId,
        bool agrupado,
        CancellationToken cancellationToken);

    Task<ResultadoFactura<byte[]>> PdfItemsAsync(
        DateOnly? desde,
        DateOnly? hasta,
        int? proveedorId,
        int? construccionId,
        bool agrupado,
        CancellationToken cancellationToken);

    Task<ResultadoFactura<IReadOnlyList<Application.Compras.PrecargaFacturaDto>>> PrecargaAsync(
        IReadOnlyList<int> ordenesCompraIds,
        CancellationToken cancellationToken);

    Task<ResultadoFactura<FacturaDto>> CruzarAsync(int id, CancellationToken cancellationToken);

    Task<ResultadoFactura<FacturaDto>> AprobarAsync(int id, string justificacion, int usuarioId, CancellationToken cancellationToken);

    Task<ResultadoFactura<FacturaDto>> RechazarAsync(int id, string motivo, int usuarioId, CancellationToken cancellationToken);
}
