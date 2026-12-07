using Arquitectos.Application.Compras;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Compras;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Infrastructure.Facturas;

public static class FacturaCruceEjecutor
{
    public sealed record LineaNeta(int FacturaDetalleId, decimal Cantidad, decimal Precio);

    public static async Task EjecutarAsync(
        ArquitectosDbContext context,
        Factura factura,
        IReadOnlyList<LineaNeta>? lineasNetas,
        CancellationToken cancellationToken,
        decimal? subtotalNeta = null,
        decimal? ivaNeta = null,
        decimal? totalNeta = null)
    {
        var ids = factura.OrdenesCompra.Select(item => item.OrdenCompraId).ToArray();
        var detalles = ids.Length == 0
            ? []
            : await context.OrdenCompraDetalles.AsNoTracking()
                .Where(item => ids.Contains(item.OrdenCompraId))
                .ToListAsync(cancellationToken);
        var detalleIds = detalles.Select(item => item.Id).ToArray();
        var recibido = detalleIds.Length == 0
            ? []
            : await context.RecepcionDetalles.AsNoTracking()
                .Where(item => item.OrdenCompraDetalleId != null && detalleIds.Contains(item.OrdenCompraDetalleId.Value))
                .GroupBy(item => item.OrdenCompraDetalleId!.Value)
                .Select(grupo => new { Id = grupo.Key, Cantidad = grupo.Sum(item => item.CantidadConforme) })
                .ToListAsync(cancellationToken);
        var facturado = detalleIds.Length == 0
            ? new Dictionary<int, decimal>()
            : await FacturadoOrdenCompraConsulta.CantidadesNetasPorDetalleAsync(
                context, detalleIds, factura.Id, cancellationToken);
        var oc = detalles.Select(detalle => new LineaOcCruce(
            detalle.Id,
            detalle.InsumoId,
            detalle.PrecioPactado,
            recibido.FirstOrDefault(item => item.Id == detalle.Id)?.Cantidad ?? 0,
            facturado.TryGetValue(detalle.Id, out var cantidad) ? cantidad : 0)).ToList();

        var netas = lineasNetas?.ToDictionary(item => item.FacturaDetalleId) ?? new Dictionary<int, LineaNeta>();
        var lista = factura.Detalles.ToList();
        var lineas = lista.Select((detalle, indice) =>
        {
            if (netas.TryGetValue(detalle.Id, out var neta))
            {
                return new LineaFacturaCruce(indice, detalle.InsumoId, detalle.OrdenCompraDetalleId, neta.Cantidad, neta.Precio);
            }

            return new LineaFacturaCruce(indice, detalle.InsumoId, detalle.OrdenCompraDetalleId, detalle.Cantidad, detalle.Precio);
        }).ToList();

        var subtotal = subtotalNeta ?? factura.Subtotal;
        var iva = ivaNeta ?? factura.Iva;
        var total = totalNeta ?? factura.Total;

        var (tolerancia, toleranciaValor, redondeo) = await LecturaParametrosCompras.ToleranciasAsync(context, cancellationToken);
        var cruce = CruceFactura.Cruzar(oc, lineas, subtotal, iva, total, tolerancia, toleranciaValor, redondeo);
        foreach (var resultado in cruce.Lineas)
        {
            var detalle = lista[resultado.Indice];
            detalle.OrdenCompraDetalleId = resultado.OrdenCompraDetalleId;
            detalle.ResultadoCruce = resultado.Resultado;
            detalle.DiferenciaPrecio = resultado.DiferenciaPrecio;
            detalle.DiferenciaCantidad = resultado.DiferenciaCantidad;
        }

        factura.Estado = cruce.Estado;
        factura.ToleranciaAplicada = tolerancia;
        factura.ToleranciaAplicadaValor = toleranciaValor;
        if (factura.Estado != EstadoConciliacionFactura.Rechazada)
        {
            factura.SoporteRechazo = null;
        }
    }
}