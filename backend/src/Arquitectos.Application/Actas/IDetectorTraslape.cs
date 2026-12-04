namespace Arquitectos.Application.Actas;

public interface IDetectorTraslape
{
    Task<IReadOnlyList<AdvertenciaActaDto>> BuscarAsync(
        int numeroActa,
        int contratistaId,
        DateOnly fechaInicial,
        DateOnly fechaFinal,
        IEnumerable<(int ConstruccionId, int ConceptoId)> combinaciones,
        CancellationToken cancellationToken,
        IEnumerable<(int Id, int ConstruccionId, int ConceptoId)>? lineasPropias = null);
}
