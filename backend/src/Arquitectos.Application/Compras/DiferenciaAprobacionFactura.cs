using System.Globalization;

namespace Arquitectos.Application.Compras;

public readonly record struct LineaDiferenciaAprobacion(
    decimal Cantidad,
    decimal? DiferenciaPrecio,
    decimal? DiferenciaCantidad,
    decimal PrecioPactado);

public static class DiferenciaAprobacionFactura
{
    public const string MensajeMismoResponsable =
        "No puede aprobar una factura que usted registró o cuya orden de compra emitió.";

    public static decimal Calcular(IEnumerable<LineaDiferenciaAprobacion> lineas)
    {
        decimal total = 0;
        foreach (var linea in lineas)
        {
            total += Math.Abs((linea.DiferenciaPrecio ?? 0m) * linea.Cantidad);
            total += Math.Abs((linea.DiferenciaCantidad ?? 0m) * linea.PrecioPactado);
        }

        return total;
    }

    public static string MensajeSuperaUmbral(decimal diferencia, decimal umbral)
    {
        var cultura = CultureInfo.GetCultureInfo("es-CO");
        return
            $"La diferencia de ${diferencia.ToString("N0", cultura)} supera ${umbral.ToString("N0", cultura)}. Debe aprobarla un aprobador de compras.";
    }
}
