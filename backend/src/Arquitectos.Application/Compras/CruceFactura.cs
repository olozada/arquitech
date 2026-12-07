using Arquitectos.Domain.Entidades;

namespace Arquitectos.Application.Compras;

public sealed record LineaOcCruce(
    int OrdenCompraDetalleId,
    int InsumoId,
    decimal PrecioPactado,
    decimal RecibidoConforme,
    decimal FacturadoEnOtrasFacturas);

public sealed record LineaFacturaCruce(
    int Indice,
    int InsumoId,
    int? OrdenCompraDetalleId,
    decimal Cantidad,
    decimal Precio);

public sealed record ResultadoLineaCruce(
    int Indice,
    int? OrdenCompraDetalleId,
    ResultadoCruceLinea Resultado,
    decimal? DiferenciaPrecio,
    decimal? DiferenciaCantidad);

public sealed record ResultadoCruce(
    IReadOnlyList<ResultadoLineaCruce> Lineas,
    bool TotalCuadra,
    EstadoConciliacionFactura Estado);

public static class CruceFactura
{
    public static ResultadoCruce Cruzar(
        IReadOnlyList<LineaOcCruce> oc,
        IReadOnlyList<LineaFacturaCruce> factura,
        decimal subtotalDocumento,
        decimal ivaDocumento,
        decimal totalDocumento,
        decimal toleranciaPrecioPct,
        decimal toleranciaPrecioValor,
        decimal toleranciaRedondeo)
    {
        var disponible = oc.ToDictionary(
            linea => linea.OrdenCompraDetalleId,
            linea => linea.RecibidoConforme - linea.FacturadoEnOtrasFacturas);
        var resultados = new List<ResultadoLineaCruce>();

        foreach (var lineaFactura in factura)
        {
            var lineaOc = lineaFactura.OrdenCompraDetalleId is int id
                ? oc.FirstOrDefault(linea => linea.OrdenCompraDetalleId == id)
                : oc.FirstOrDefault(linea => linea.InsumoId == lineaFactura.InsumoId && disponible[linea.OrdenCompraDetalleId] > 0)
                  ?? oc.FirstOrDefault(linea => linea.InsumoId == lineaFactura.InsumoId);

            if (lineaOc is null)
            {
                resultados.Add(new ResultadoLineaCruce(lineaFactura.Indice, null, ResultadoCruceLinea.NoPedido, null, null));
                continue;
            }

            var diferenciaPrecio = lineaFactura.Precio - lineaOc.PrecioPactado;
            var limite = Math.Max(
                Math.Abs(lineaOc.PrecioPactado) * toleranciaPrecioPct / 100m,
                toleranciaPrecioValor);
            var resto = disponible[lineaOc.OrdenCompraDetalleId];
            var diferenciaCantidad = lineaFactura.Cantidad - resto;
            disponible[lineaOc.OrdenCompraDetalleId] = resto - lineaFactura.Cantidad;

            var resultado = diferenciaCantidad > 0
                ? ResultadoCruceLinea.FacturadoSinRecibir
                : Math.Abs(diferenciaPrecio) > limite
                    ? ResultadoCruceLinea.DiferenciaPrecio
                    : ResultadoCruceLinea.Ok;

            resultados.Add(new ResultadoLineaCruce(
                lineaFactura.Indice,
                lineaOc.OrdenCompraDetalleId,
                resultado,
                diferenciaPrecio == 0 ? null : diferenciaPrecio,
                diferenciaCantidad > 0 ? diferenciaCantidad : null));
        }

        var sumaLineas = factura.Sum(linea => Math.Round(linea.Cantidad * linea.Precio, 2, MidpointRounding.AwayFromZero));
        var totalCuadra = Math.Abs(sumaLineas - subtotalDocumento) <= toleranciaRedondeo
            && Math.Abs(subtotalDocumento + ivaDocumento - totalDocumento) <= toleranciaRedondeo;
        var estado = totalCuadra && resultados.All(linea => linea.Resultado == ResultadoCruceLinea.Ok)
            ? EstadoConciliacionFactura.Conciliada
            : EstadoConciliacionFactura.ConDiferencias;

        return new ResultadoCruce(resultados, totalCuadra, estado);
    }
}

public static class EstadoRecepcionOrden
{
    public static EstadoOrdenCompra EstadoPorRecepcion(IEnumerable<(decimal Pedido, decimal Conforme)> lineas)
    {
        var lista = lineas.ToList();
        if (lista.Count == 0 || lista.All(linea => linea.Conforme <= 0))
        {
            return EstadoOrdenCompra.Emitida;
        }

        return lista.All(linea => linea.Conforme >= linea.Pedido)
            ? EstadoOrdenCompra.Recibida
            : EstadoOrdenCompra.RecibidaParcial;
    }
}
