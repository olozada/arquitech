using System.Globalization;

namespace Arquitectos.Application.Dashboard;

public static class ReglasAlertasCompras
{
    private static readonly CultureInfo CulturaCo = CultureInfo.GetCultureInfo("es-CO");

    public static IReadOnlyList<AlertaDto> OcEmitidaSinRecepcion(
        IReadOnlyList<OcEmitidaSinRecepcion> ordenes,
        DateOnly hoy,
        OpcionesDashboard opciones)
    {
        var alertas = new List<AlertaDto>();
        foreach (var oc in ordenes)
        {
            var referencia = oc.FechaEntrega
                ?? oc.EmitidaEnLocal?.AddDays(opciones.DiasEntregaSinFecha);
            if (referencia is null)
            {
                continue;
            }

            var dias = hoy.DayNumber - referencia.Value.DayNumber;
            if (dias <= opciones.DiasOcSinRecepcion)
            {
                continue;
            }

            var severidad = dias > opciones.DiasOcSinRecepcion * 2 ? "Alta" : "Media";
            alertas.Add(new AlertaDto(
                "A11",
                severidad,
                $"OC emitida sin recepción: N° {oc.Numero}",
                $"{oc.Proveedor} en {oc.Construccion}: entrega vencida hace {dias} días (${Dinero(oc.Subtotal)} en pedido).",
                null,
                oc.ConstruccionId,
                oc.Construccion,
                oc.Subtotal,
                oc.OrdenCompraId));
        }

        return alertas;
    }

    public static IReadOnlyList<AlertaDto> RecibidoSinFacturar(
        IReadOnlyList<LineaRecibidoSinFacturar> lineas,
        DateOnly hoy,
        OpcionesDashboard opciones)
    {
        var alertas = new List<AlertaDto>();
        foreach (var linea in lineas)
        {
            var dias = hoy.DayNumber - linea.FechaSoporte.DayNumber;
            if (dias <= opciones.DiasRecibidoSinFacturar)
            {
                continue;
            }

            var impacto = linea.CantidadPendiente * linea.PrecioPactado;
            alertas.Add(new AlertaDto(
                "A12",
                "Media",
                $"Recibido sin facturar: OC N° {linea.Numero}",
                $"{linea.Insumo} en {linea.Construccion}: conforme pendiente de facturar desde {linea.FechaSoporte:yyyy-MM-dd} ({dias} días, ${Dinero(impacto)}).",
                null,
                linea.ConstruccionId,
                linea.Construccion,
                impacto,
                linea.OrdenCompraId));
        }

        return alertas;
    }

    public static IReadOnlyList<AlertaDto> FacturaSinDecidir(
        IReadOnlyList<FacturaPendienteDecision> facturas,
        DateOnly hoy,
        OpcionesDashboard opciones)
    {
        var alertas = new List<AlertaDto>();
        foreach (var factura in facturas)
        {
            var dias = hoy.DayNumber - factura.FechaReferencia.DayNumber;
            if (dias <= opciones.DiasFacturaSinDecidir)
            {
                continue;
            }

            var titulo = factura.EsRechazadaPendienteSoporte
                ? $"Factura rechazada sin soporte: {factura.Numero}"
                : $"Factura con diferencias sin decidir: {factura.Numero}";
            var detalle = factura.EsRechazadaPendienteSoporte
                ? $"{factura.Construccion}: rechazada hace {dias} días sin nota crédito ni reemplazo (${Dinero(factura.Impacto)})."
                : $"{factura.Construccion}: en diferencias hace {dias} días (${Dinero(factura.Impacto)}).";
            alertas.Add(new AlertaDto(
                "A13",
                "Alta",
                titulo,
                detalle,
                null,
                factura.ConstruccionId,
                factura.Construccion,
                factura.Impacto,
                FacturaId: factura.FacturaId));
        }

        return alertas;
    }

    public static IReadOnlyList<AlertaDto> ParcialDetenida(
        IReadOnlyList<OcParcialDetenida> ordenes,
        DateOnly hoy,
        OpcionesDashboard opciones)
    {
        var alertas = new List<AlertaDto>();
        foreach (var oc in ordenes)
        {
            var dias = hoy.DayNumber - oc.UltimaRecepcion.DayNumber;
            if (dias <= opciones.DiasParcialDetenida)
            {
                continue;
            }

            alertas.Add(new AlertaDto(
                "A14",
                "Media",
                $"OC recibida parcial detenida: N° {oc.Numero}",
                $"{oc.Construccion}: sin recepción nueva desde {oc.UltimaRecepcion:yyyy-MM-dd} ({dias} días, saldo ${Dinero(oc.SaldoValor)}).",
                null,
                oc.ConstruccionId,
                oc.Construccion,
                oc.SaldoValor,
                oc.OrdenCompraId));
        }

        return alertas;
    }

    public static IReadOnlyList<AlertaDto> RechazoSinReposicion(
        IReadOnlyList<LineaRechazoSinReposicion> lineas,
        DateOnly hoy,
        OpcionesDashboard opciones)
    {
        var alertas = new List<AlertaDto>();
        foreach (var linea in lineas)
        {
            if (linea.TieneReposicionOAjuste)
            {
                continue;
            }

            var dias = hoy.DayNumber - linea.FechaSoporte.DayNumber;
            if (dias <= opciones.DiasReposicion)
            {
                continue;
            }

            var impacto = linea.CantidadRechazada * linea.PrecioPactado;
            alertas.Add(new AlertaDto(
                "A15",
                "Baja",
                $"Rechazo en recepción sin reposición: OC N° {linea.Numero}",
                $"{linea.Insumo} en {linea.Construccion}: {linea.CantidadRechazada} rechazados hace {dias} días (${Dinero(impacto)}).",
                null,
                linea.ConstruccionId,
                linea.Construccion,
                impacto,
                linea.OrdenCompraId));
        }

        return alertas;
    }

    private static string Dinero(decimal valor) => valor.ToString("N0", CulturaCo);
}