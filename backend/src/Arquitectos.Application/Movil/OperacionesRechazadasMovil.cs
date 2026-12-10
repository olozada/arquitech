namespace Arquitectos.Application.Movil;

public sealed record FiltroOperacionesRechazadasMovil(
    DateOnly? Desde,
    DateOnly? Hasta,
    int? UsuarioId,
    string? Tipo,
    bool? Atendidas,
    int Pagina = 1,
    int Tamano = Paginacion.TamanoDefecto);

public sealed record LineaRecepcionRechazadaDto(
    int InsumoId,
    string? InsumoNombre,
    decimal CantidadConforme,
    decimal CantidadRechazada,
    string? Observacion);

public sealed record ContenidoOperacionRechazadaDto(
    string? Descripcion,
    decimal? Cantidad,
    decimal? Precio,
    string? JustificacionPrecio,
    int? PresupuestoItemId,
    string? ItemPresupuestoDescripcion,
    bool? NoPresupuestado,
    string? MotivoNoPresupuestado,
    IReadOnlyList<LineaRecepcionRechazadaDto>? LineasRecepcion);

public sealed record OperacionRechazadaDto(
    Guid Id,
    DateTime RecibidaEn,
    int UsuarioId,
    string UsuarioNombre,
    string Perfil,
    Guid DispositivoId,
    string DispositivoNombre,
    string Tipo,
    int? NumeroActa,
    int? OrdenCompraId,
    string Estado,
    string? Mensaje,
    ContenidoOperacionRechazadaDto Contenido,
    DateTime? AtendidaEn,
    string? AtendidaPorNombre,
    string? NotaAtencion);

public sealed record PaginaOperacionesRechazadasDto(
    IReadOnlyList<OperacionRechazadaDto> Items,
    int Total,
    int Pagina,
    int Tamano);

public sealed class AtenderOperacionRechazadaSolicitud
{
    public string Nota { get; set; } = "";
}

public enum EstadoRechazoMovil
{
    Ok,
    Validacion,
    Prohibido,
    NoEncontrado,
    YaAtendida
}

public sealed class ResultadoRechazoMovil<T>
{
    public EstadoRechazoMovil Estado { get; private init; }

    public T? Valor { get; private init; }

    public string? Mensaje { get; private init; }

    public static ResultadoRechazoMovil<T> Ok(T valor) => new() { Estado = EstadoRechazoMovil.Ok, Valor = valor };

    public static ResultadoRechazoMovil<T> Validacion(string mensaje) =>
        new() { Estado = EstadoRechazoMovil.Validacion, Mensaje = mensaje };

    public static ResultadoRechazoMovil<T> Prohibido(string mensaje) =>
        new() { Estado = EstadoRechazoMovil.Prohibido, Mensaje = mensaje };

    public static ResultadoRechazoMovil<T> NoEncontrado(string mensaje) =>
        new() { Estado = EstadoRechazoMovil.NoEncontrado, Mensaje = mensaje };

    public static ResultadoRechazoMovil<T> YaAtendida(string mensaje) =>
        new() { Estado = EstadoRechazoMovil.YaAtendida, Mensaje = mensaje };
}

public interface IOperacionesRechazadasMovil
{
    Task<ResultadoRechazoMovil<PaginaOperacionesRechazadasDto>> ListarAsync(
        FiltroOperacionesRechazadasMovil filtro,
        CancellationToken cancellationToken);

    Task<ResultadoRechazoMovil<OperacionRechazadaDto>> AtenderAsync(
        Guid idOperacion,
        AtenderOperacionRechazadaSolicitud solicitud,
        int administradorId,
        CancellationToken cancellationToken);
}