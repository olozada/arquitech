using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Infrastructure.Compras;

public static class FacturadoOrdenCompraConsulta
{
    public static bool CuentaParaFacturado(EstadoConciliacionFactura estado, SoporteRechazo? soporte) =>
        estado != EstadoConciliacionFactura.Rechazada
        || soporte == SoporteRechazo.Pendiente;

    public static async Task<IReadOnlyDictionary<int, decimal>> CantidadesNetasPorDetalleAsync(
        ArquitectosDbContext context,
        IReadOnlyCollection<int> detalleOcIds,
        int? excluirFacturaId,
        CancellationToken cancellationToken)
    {
        if (detalleOcIds.Count == 0)
        {
            return new Dictionary<int, decimal>();
        }

        var ids = detalleOcIds.Distinct().ToArray();
        var facturado = await context.FacturaDetalles.AsNoTracking()
            .Where(detalle => detalle.OrdenCompraDetalleId != null && ids.Contains(detalle.OrdenCompraDetalleId.Value))
            .Where(detalle => excluirFacturaId == null || detalle.FacturaId != excluirFacturaId)
            .Where(detalle =>
                (detalle.Factura.Estado != EstadoConciliacionFactura.Rechazada
                    || detalle.Factura.SoporteRechazo == SoporteRechazo.Pendiente))
            .GroupBy(detalle => detalle.OrdenCompraDetalleId!.Value)
            .Select(grupo => new { Id = grupo.Key, Cantidad = grupo.Sum(item => item.Cantidad) })
            .ToListAsync(cancellationToken);
        var notas = await context.NotaCreditoDetalles.AsNoTracking()
            .Where(detalle => detalle.FacturaDetalle.OrdenCompraDetalleId != null
                && ids.Contains(detalle.FacturaDetalle.OrdenCompraDetalleId.Value))
            .Where(detalle => excluirFacturaId == null || detalle.NotaCredito.FacturaId != excluirFacturaId)
            .Where(detalle =>
                (detalle.NotaCredito.Factura.Estado != EstadoConciliacionFactura.Rechazada
                    || detalle.NotaCredito.Factura.SoporteRechazo == SoporteRechazo.Pendiente))
            .GroupBy(detalle => detalle.FacturaDetalle.OrdenCompraDetalleId!.Value)
            .Select(grupo => new { Id = grupo.Key, Cantidad = grupo.Sum(item => item.Cantidad) })
            .ToListAsync(cancellationToken);

        return ids.ToDictionary(
            id => id,
            id =>
            {
                var bruto = facturado.FirstOrDefault(item => item.Id == id)?.Cantidad ?? 0;
                var descuento = notas.FirstOrDefault(item => item.Id == id)?.Cantidad ?? 0;
                return Math.Max(0, bruto - descuento);
            });
    }
}