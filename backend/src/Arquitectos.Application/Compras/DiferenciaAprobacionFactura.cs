using System.Globalization;
using Arquitectos.Domain.Entidades;

namespace Arquitectos.Application.Compras;

public readonly record struct LineaDiferenciaAprobacion(
    decimal Cantidad,
    decimal? DiferenciaPrecio,
    decimal? DiferenciaCantidad,
    decimal PrecioPactado,
    ResultadoCruceLinea? Resultado,
    decimal PrecioFacturado,
    decimal Subtotal);

public static class DiferenciaAprobacionFactura
{
    public const string MensajeMismoResponsable =
        "No puede aprobar una factura que usted registró o cuya orden de compra emitió.";

    public static decimal Calcular(
        IEnumerable<LineaDiferenciaAprobacion> lineas,
        decimal? subtotalDocumento = null,
        decimal? ivaDocumento = null,
        decimal? totalDocumento = null,
        decimal toleranciaRedondeo = 0)
    {
        var lista = lineas.ToList();
        decimal total = 0;
        decimal sumaLineas = 0;
        foreach (var linea in lista)
        {
            sumaLineas += ValorFacturado(linea);
            total += DiferenciaLinea(linea);
        }

        if (subtotalDocumento is decimal subtotal)
        {
            total += Exceso(sumaLineas, subtotal, toleranciaRedondeo);
        }

        if (totalDocumento is decimal totalDoc)
        {
            var esperado = (subtotalDocumento ?? sumaLineas) + (ivaDocumento ?? 0);
            total += Exceso(esperado, totalDoc, toleranciaRedondeo);
        }

        return total;
    }

    public static string MensajeSuperaUmbral(decimal diferencia, decimal umbral)
    {
        var cultura = CultureInfo.GetCultureInfo("es-CO");
        return
            $"La diferencia de ${diferencia.ToString("N0", cultura)} supera ${umbral.ToString("N0", cultura)}. Debe aprobarla un aprobador de compras.";
    }

    private static decimal DiferenciaLinea(LineaDiferenciaAprobacion linea)
    {
        if (linea.Resultado == ResultadoCruceLinea.NoPedido)
        {
            return ValorFacturado(linea);
        }

        var porPrecio = Math.Abs((linea.DiferenciaPrecio ?? 0m) * linea.Cantidad);
        if (linea.Resultado == ResultadoCruceLinea.FacturadoSinRecibir)
        {
            var cantidad = linea.DiferenciaCantidad ?? linea.Cantidad;
            var precio = Math.Max(linea.PrecioPactado, linea.PrecioFacturado);
            return porPrecio + Math.Abs(cantidad * precio);
        }

        return porPrecio + Math.Abs((linea.DiferenciaCantidad ?? 0m) * linea.PrecioPactado);
    }

    private static decimal ValorFacturado(LineaDiferenciaAprobacion linea) =>
        linea.Subtotal != 0 ? Math.Abs(linea.Subtotal) : Math.Abs(linea.Cantidad * linea.PrecioFacturado);

    private static decimal Exceso(decimal esperado, decimal declarado, decimal tolerancia)
    {
        var brecha = Math.Abs(esperado - declarado);
        return brecha > tolerancia ? brecha : 0;
    }
}
