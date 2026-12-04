using Arquitectos.Application.Actas;
using Arquitectos.Domain.Entidades;

namespace Arquitectos.Infrastructure.Actas;

internal static class LineaActaMapeo
{
    public static ActaDetalle Crear(LineaActaSolicitud linea, int tipoUsuarioId, Guid? idCliente)
    {
        var detalle = new ActaDetalle
        {
            Descripcion = (linea.Descripcion ?? "").Trim(),
            TipoUsuarioId = tipoUsuarioId,
            Aprobado = null,
            IdCliente = idCliente
        };
        Copiar(detalle, linea);
        return detalle;
    }

    public static bool CambiaValor(ActaDetalle detalle, LineaActaSolicitud linea) =>
        detalle.ConstruccionId != linea.ConstruccionId ||
        detalle.ConceptoId != linea.ConceptoId ||
        detalle.UnidadMedidaId != (linea.UnidadMedidaId is > 0 ? linea.UnidadMedidaId : null) ||
        detalle.InsumoId != (linea.InsumoId is > 0 ? linea.InsumoId : null) ||
        detalle.PresupuestoItemId != (linea.PresupuestoItemId is > 0 ? linea.PresupuestoItemId : null) ||
        detalle.Cantidad != decimal.Round(linea.Cantidad, 4, MidpointRounding.AwayFromZero) ||
        detalle.Precio != decimal.Round(linea.Precio, 2, MidpointRounding.AwayFromZero);

    public static void Copiar(ActaDetalle detalle, LineaActaSolicitud linea)
    {
        detalle.ConstruccionId = linea.ConstruccionId;
        detalle.ConceptoId = linea.ConceptoId;
        detalle.UnidadMedidaId = linea.UnidadMedidaId is > 0 ? linea.UnidadMedidaId : null;
        detalle.InsumoId = linea.InsumoId is > 0 ? linea.InsumoId : null;
        detalle.Cantidad = decimal.Round(linea.Cantidad, 4, MidpointRounding.AwayFromZero);
        detalle.Precio = decimal.Round(linea.Precio, 2, MidpointRounding.AwayFromZero);
        detalle.Descripcion = (linea.Descripcion ?? "").Trim();
        detalle.PresupuestoItemId = linea.PresupuestoItemId is > 0 ? linea.PresupuestoItemId : null;
        detalle.JustificacionPrecio = string.IsNullOrWhiteSpace(linea.JustificacionPrecio)
            ? null
            : linea.JustificacionPrecio.Trim();
        if (detalle.PresupuestoItemId is > 0)
        {
            detalle.NoPresupuestado = false;
            detalle.MotivoNoPresupuestado = null;
        }
        else
        {
            detalle.NoPresupuestado = linea.NoPresupuestado;
            var motivo = (linea.MotivoNoPresupuestado ?? "").Trim();
            detalle.MotivoNoPresupuestado = motivo.Length == 0 ? null : motivo;
        }
    }

    public static bool Igual(ActaDetalle detalle, LineaActaSolicitud linea) =>
        detalle.ConstruccionId == linea.ConstruccionId &&
        detalle.ConceptoId == linea.ConceptoId &&
        detalle.UnidadMedidaId == (linea.UnidadMedidaId is > 0 ? linea.UnidadMedidaId : null) &&
        detalle.InsumoId == (linea.InsumoId is > 0 ? linea.InsumoId : null) &&
        detalle.PresupuestoItemId == (linea.PresupuestoItemId is > 0 ? linea.PresupuestoItemId : null) &&
        detalle.Cantidad == decimal.Round(linea.Cantidad, 4, MidpointRounding.AwayFromZero) &&
        detalle.Precio == decimal.Round(linea.Precio, 2, MidpointRounding.AwayFromZero) &&
        detalle.Descripcion == (linea.Descripcion ?? "").Trim() &&
        (detalle.JustificacionPrecio ?? "") == (string.IsNullOrWhiteSpace(linea.JustificacionPrecio) ? "" : linea.JustificacionPrecio.Trim()) &&
        detalle.NoPresupuestado == (linea.PresupuestoItemId is > 0 ? false : linea.NoPresupuestado) &&
        (detalle.MotivoNoPresupuestado ?? "") == (linea.PresupuestoItemId is > 0 ? "" : (linea.MotivoNoPresupuestado ?? "").Trim());
}
