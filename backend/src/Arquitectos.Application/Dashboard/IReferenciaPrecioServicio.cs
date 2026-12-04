using Arquitectos.Application.Actas;

namespace Arquitectos.Application.Dashboard;

public interface IReferenciaPrecioServicio
{
    Task<ReferenciaPrecioDto> ConsultarAsync(ConsultaReferenciaPrecio consulta, bool ocultarDesglose, CancellationToken cancellationToken);

    Task<ReferenciaPrecioDto> ConsultarParaUsuarioAsync(int usuarioId, ConsultaReferenciaPrecio consulta, CancellationToken cancellationToken);

    decimal? PromedioReciente(LineaParaAlerta linea, IReadOnlyList<LineaParaAlerta> historico);

    Task<IReadOnlyList<PrecioProveedor>> ListasAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<ReferenciaPaqueteFila>> ParaPaqueteAsync(
        IReadOnlyList<ConsultaReferenciaPrecio> consultas,
        CancellationToken cancellationToken);
}

public sealed record ReferenciaPaqueteFila(
    int ConstruccionId,
    int ConceptoId,
    int? InsumoId,
    int? PresupuestoItemId,
    decimal Referencia,
    decimal UmbralPct);

public sealed record ConsultaReferenciaPrecio(
    int ConstruccionId,
    int ConceptoId,
    int? InsumoId,
    int? PresupuestoItemId,
    int? UnidadMedidaId,
    int? ExcluirDetalleId = null,
    DateOnly? FechaFinal = null);
