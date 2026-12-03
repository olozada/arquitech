using Arquitectos.Domain.Mpsi;

namespace Arquitectos.Application.Mpsi;

public enum EstadoMpsi
{
    Ok,
    NoEncontrado,
    Prohibido,
    Validacion,
    Conflicto
}

public sealed record ResultadoMpsi<T>(EstadoMpsi Estado, T? Valor, string? Mensaje)
{
    public static ResultadoMpsi<T> Ok(T valor) => new(EstadoMpsi.Ok, valor, null);

    public static ResultadoMpsi<T> NoEncontrado(string mensaje) => new(EstadoMpsi.NoEncontrado, default, mensaje);

    public static ResultadoMpsi<T> Validacion(string mensaje) => new(EstadoMpsi.Validacion, default, mensaje);

    public static ResultadoMpsi<T> Conflicto(string mensaje) => new(EstadoMpsi.Conflicto, default, mensaje);
}

public sealed record VistaImportacionDto(IReadOnlyList<HojaVistaDto> Hojas);

public sealed record HojaVistaDto(
    string Nombre,
    int EncabezadoSugerido,
    IReadOnlyList<string> Encabezados,
    IReadOnlyDictionary<string, int?> MapeoSugerido,
    IReadOnlyList<IReadOnlyList<string?>> Muestra);

public sealed record SolicitudImportacion(
    int ProveedorId,
    string Hoja,
    int FilaEncabezado,
    int ColumnaCodigo,
    int ColumnaDescripcion,
    int ColumnaUnidad,
    int ColumnaPrecio,
    int? ColumnaGtin,
    int? ColumnaMarca,
    int? ColumnaReferenciaFabricante,
    bool Forzar,
    string? CorrelationId);

public sealed record LoteImportacionDto(
    int Id,
    int ProveedorId,
    string Archivo,
    string Hash,
    string? Hoja,
    ImportBatchStatus Estado,
    int Total,
    int Validas,
    int Invalidas,
    int Duplicadas,
    int Omitidas,
    string? Aviso);

public sealed record FilaImportacionDto(
    int Id,
    int Numero,
    string? Codigo,
    string? Descripcion,
    string? Unidad,
    string? PrecioCrudo,
    ValidationStatus Estado,
    string? Mensaje,
    decimal? PrecioOriginal,
    decimal? PrecioVigente,
    ConfirmationStatus Confirmacion,
    int? ProductoProveedorId);

public sealed record SolicitudConfirmacionPrecio(string Accion, decimal? Precio, string Razon);

public sealed record PrecioConfirmadoDto(int FilaId, decimal Precio, int? PrecioId);

public sealed record ProveedorMpsiDto(int Id, string Codigo, string Nombre);
