namespace Arquitectos.Application.ProveedorMateriales;

public interface IProveedorMaterialServicio
{
    Task<ResultadoProveedorMaterial<IReadOnlyList<MaterialAgregadoDto>>> ListarAgregadosAsync(
        int proveedorId,
        CancellationToken cancellationToken);

    Task<ResultadoProveedorMaterial<IReadOnlyList<MaterialDisponibleDto>>> ListarDisponiblesAsync(
        int proveedorId,
        CancellationToken cancellationToken);

    Task<ResultadoProveedorMaterial<bool>> AgregarAsync(
        int proveedorId,
        IReadOnlyList<AgregarMaterialSolicitud> materiales,
        CancellationToken cancellationToken);

    Task<ResultadoProveedorMaterial<bool>> QuitarAsync(
        int proveedorId,
        IReadOnlyList<int> materialIds,
        CancellationToken cancellationToken);

    Task<ResultadoProveedorMaterial<MapeoProductosDto>> ObtenerMapeoAsync(
        int proveedorId,
        CancellationToken cancellationToken);

    Task<ResultadoProveedorMaterial<VistaCargueDto>> PrevisualizarCargueAsync(
        int proveedorId,
        Stream archivo,
        string nombreArchivo,
        string? hoja,
        CancellationToken cancellationToken);

    Task<ResultadoProveedorMaterial<ResultadoCargueDto>> CargarProductosAsync(
        int proveedorId,
        Stream archivo,
        string nombreArchivo,
        MapeoProductosDto mapeo,
        DateOnly vigenteDesde,
        int usuarioId,
        CancellationToken cancellationToken);

    Task<ResultadoProveedorMaterial<IReadOnlyList<ListaPrecioDto>>> ListarListasAsync(
        int proveedorId,
        CancellationToken cancellationToken);

    Task<ResultadoProveedorMaterial<IReadOnlyList<HistorialPrecioProveedorDto>>> HistorialPrecioAsync(
        int proveedorId,
        int insumoId,
        CancellationToken cancellationToken);
}
