using System.Globalization;
using Arquitectos.Application.Dashboard;

namespace Arquitectos.Application.Dashboard;

public static class ReglasAlertas
{
    public static IReadOnlyList<AlertaDto> PreciosSobreReferencia(
        IReadOnlyList<LineaParaAlerta> candidatas,
        IReadOnlyList<LineaParaAlerta> historico,
        OpcionesDashboard opciones)
    {
        var umbral = opciones.UmbralFraccion;
        var alertas = new List<AlertaDto>();
        foreach (var linea in candidatas)
        {
            var referencia = CalculoReferenciaPrecio.PromedioReciente(linea, historico, opciones);
            if (referencia is not decimal basePrecio)
            {
                continue;
            }

            var ratio = (linea.Precio - basePrecio) / basePrecio;
            if (ratio <= umbral)
            {
                continue;
            }

            var porcentaje = Math.Round(ratio * 100m, 0);
            var nombre = linea.Insumo ?? linea.Concepto;
            alertas.Add(new AlertaDto(
                "A1",
                ratio > umbral * 2 ? "Alta" : "Media",
                $"Precio {porcentaje:0}% sobre referencia: {nombre}",
                $"El precio {linea.Precio:0} supera la referencia {basePrecio:0} del concepto {linea.Concepto}.",
                linea.NumeroActa,
                linea.ConstruccionId,
                linea.Construccion,
                (linea.Precio - basePrecio) * linea.Cantidad));
        }

        return alertas;
    }

    public static IReadOnlyList<AlertaDto> PreciosSobreLista(
        IReadOnlyList<LineaParaAlerta> lineas,
        IReadOnlyList<PrecioProveedor> listas)
    {
        var porMaterial = listas.ToDictionary(lista => lista.InsumoId);
        var alertas = new List<AlertaDto>();
        foreach (var linea in lineas)
        {
            if (linea.InsumoId is not int insumoId || !porMaterial.TryGetValue(insumoId, out var lista))
            {
                continue;
            }

            if (linea.Precio <= lista.PrecioMinimo)
            {
                continue;
            }

            var nombre = linea.Insumo ?? linea.Concepto;
            alertas.Add(new AlertaDto(
                "A2",
                "Media",
                $"Precio sobre la lista de {lista.ProveedorMasBarato}: {nombre}",
                $"El acta cobra {linea.Precio:0} y el menor precio de lista es {lista.PrecioMinimo:0} ({lista.ProveedorMasBarato}). El precio del ítem puede incluir mano de obra: es una referencia para negociar, no un sobrecosto confirmado.",
                linea.NumeroActa,
                linea.ConstruccionId,
                linea.Construccion,
                (linea.Precio - lista.PrecioMinimo) * linea.Cantidad));
        }

        return alertas;
    }

    public static IReadOnlyList<AlertaDto> DoblesCobros(IReadOnlyList<LineaParaAlerta> lineas)
    {
        var alertas = new List<AlertaDto>();
        for (var i = 0; i < lineas.Count; i++)
        {
            var primera = lineas[i];
            for (var j = i + 1; j < lineas.Count; j++)
            {
                var segunda = lineas[j];
                if (primera.NumeroActa == segunda.NumeroActa
                    || primera.ContratistaId != segunda.ContratistaId
                    || primera.ConstruccionId != segunda.ConstruccionId
                    || primera.ConceptoId != segunda.ConceptoId)
                {
                    continue;
                }

                if (!Traslapa(primera.FechaInicial, primera.FechaFinal, segunda.FechaInicial, segunda.FechaFinal))
                {
                    continue;
                }

                alertas.Add(new AlertaDto(
                    "A3",
                    "Alta",
                    $"Posible doble cobro: {primera.Concepto} en {primera.Construccion}",
                    $"Las actas {primera.NumeroActa} y {segunda.NumeroActa} de {primera.Contratista} se cruzan en el mismo concepto.",
                    primera.NumeroActa,
                    primera.ConstruccionId,
                    primera.Construccion,
                    Math.Min(primera.Subtotal, segunda.Subtotal)));
            }
        }

        return alertas;
    }

    public static bool Traslapa(DateOnly inicioA, DateOnly finA, DateOnly inicioB, DateOnly finB) =>
        inicioA <= finB && inicioB <= finA;

    public static IReadOnlyList<AlertaDto> ObrasSinActividad(
        IReadOnlyList<ObraActividad> obras,
        DateOnly hoy,
        OpcionesDashboard opciones)
    {
        var limite = hoy.AddDays(-opciones.DiasSinActividad);
        var alertas = new List<AlertaDto>();
        foreach (var obra in obras)
        {
            if (obra.UltimaFechaFinal is DateOnly ultima && ultima >= limite)
            {
                continue;
            }

            var detalle = obra.UltimaFechaFinal is DateOnly fecha
                ? $"La última acta termina el {fecha:yyyy-MM-dd}."
                : "La construcción no tiene actas.";
            alertas.Add(new AlertaDto(
                "A4",
                "Baja",
                $"Obra sin actividad: {obra.Nombre}",
                detalle,
                null,
                obra.Id,
                obra.Nombre,
                null));
        }

        return alertas;
    }

    public static IReadOnlyList<AlertaDto> ActasTardias(
        IReadOnlyList<ActaRegistro> actas,
        OpcionesDashboard opciones)
    {
        var alertas = new List<AlertaDto>();
        foreach (var acta in actas)
        {
            var dias = acta.FechaRegistroLocal.DayNumber - acta.FechaFinal.DayNumber;
            if (dias <= opciones.DiasRegistroTardio)
            {
                continue;
            }

            alertas.Add(new AlertaDto(
                "A5",
                "Baja",
                $"Acta registrada tarde: N° {acta.NumeroActa}",
                $"Se registró {dias} días después del fin del periodo ({acta.FechaFinal:yyyy-MM-dd}).",
                acta.NumeroActa,
                acta.ConstruccionId,
                acta.Construccion,
                null));
        }

        return alertas;
    }

    public static IReadOnlyList<AlertaDto> PrecioSobrePresupuesto(
        IReadOnlyList<LineaContraPresupuesto> lineas,
        decimal umbralFraccion)
    {
        var alertas = new List<AlertaDto>();
        foreach (var linea in lineas)
        {
            if (!CalculoReferenciaPrecio.Supera(linea.PrecioActa, linea.PrecioPresupuesto, umbralFraccion * 100m))
            {
                continue;
            }

            alertas.Add(new AlertaDto(
                "A6",
                "Media",
                $"Precio de acta sobre el presupuesto: {linea.Codigo}",
                $"{linea.Construccion}: el acta paga {linea.PrecioActa:N0} y el presupuesto trae {linea.PrecioPresupuesto:N0}.",
                linea.NumeroActa,
                linea.ConstruccionId,
                linea.Construccion,
                (linea.PrecioActa - linea.PrecioPresupuesto) * linea.CantidadActa));
        }

        return alertas;
    }

    public static IReadOnlyList<AlertaDto> SobreEjecucion(IReadOnlyList<LineaContraPresupuesto> items)
    {
        var alertas = new List<AlertaDto>();
        foreach (var item in items)
        {
            if (item.CantidadPresupuesto <= 0 || item.CantidadEjecutada <= item.CantidadPresupuesto * 1.05m)
            {
                continue;
            }

            var alta = item.CantidadEjecutada > item.CantidadPresupuesto * 1.20m;
            alertas.Add(new AlertaDto(
                "A7",
                alta ? "Alta" : "Media",
                $"Sobre-ejecución: {item.Codigo}",
                $"{item.Construccion}: se ejecutaron {item.CantidadEjecutada:N2} de {item.CantidadPresupuesto:N2} presupuestados.",
                item.NumeroActa,
                item.ConstruccionId,
                item.Construccion,
                (item.CantidadEjecutada - item.CantidadPresupuesto) * item.PrecioPresupuesto));
        }

        return alertas;
    }

    public static IReadOnlyList<AlertaDto> EjecutadoNoPresupuestado(IReadOnlyList<LineaContraPresupuesto> lineas) =>
        lineas.Select(linea => new AlertaDto(
            "A8",
            "Media",
            $"Ejecutado no presupuestado: acta {linea.NumeroActa}",
            linea.NoPresupuestado
                ? $"{linea.Construccion}: {linea.Codigo}. {linea.MotivoNoPresupuestado}"
                : $"{linea.Construccion}: {linea.Codigo} sin ítem (anterior a la regla).",
            linea.NumeroActa,
            linea.ConstruccionId,
            linea.Construccion,
            linea.PrecioActa * linea.CantidadActa)).ToList();

    public static IReadOnlyList<AlertaDto> DobleCobroMaterial(
        IReadOnlyList<CobroMaterial> actas,
        IReadOnlyList<RecepcionConforme> compras)
    {
        var porActa = actas
            .Where(linea => linea.Aprobada && linea.EsMaterial)
            .GroupBy(linea => (linea.ConstruccionId, linea.InsumoId))
            .ToDictionary(grupo => grupo.Key, grupo => (Nombre: grupo.First().Insumo, Obra: grupo.First().Construccion, Suma: grupo.Sum(linea => linea.Subtotal)));
        var porCompra = compras
            .GroupBy(linea => (linea.ConstruccionId, linea.InsumoId))
            .ToDictionary(grupo => grupo.Key, grupo => grupo.Sum(linea => linea.Valor));
        var alertas = new List<AlertaDto>();
        foreach (var (clave, acta) in porActa)
        {
            if (acta.Suma == 0 || !porCompra.TryGetValue(clave, out var recibido) || recibido == 0)
            {
                continue;
            }

            alertas.Add(new AlertaDto(
                "A10",
                "Media",
                $"Posible doble cobro de material: {acta.Nombre}",
                $"El material {acta.Nombre} en {acta.Obra} se cobró en actas (${Dinero(acta.Suma)}) y también se recibió por compras (${Dinero(recibido)}). Revise si se pagó dos veces.",
                null,
                clave.ConstruccionId,
                acta.Obra,
                Math.Min(acta.Suma, recibido)));
        }

        return alertas;
    }

    private static readonly CultureInfo CulturaCo = CultureInfo.GetCultureInfo("es-CO");

    private static string Dinero(decimal valor) => valor.ToString("N0", CulturaCo);

    public static IReadOnlyList<AlertaDto> Ordenar(IEnumerable<AlertaDto> alertas) =>
        alertas
            .OrderByDescending(alerta => PesoSeveridad(alerta.Severidad))
            .ThenByDescending(alerta => alerta.Impacto ?? decimal.MinValue)
            .ThenBy(alerta => alerta.Tipo)
            .ThenBy(alerta => alerta.NumeroActa)
            .ToList();

    private static int PesoSeveridad(string severidad) => severidad switch
    {
        "Alta" => 3,
        "Media" => 2,
        _ => 1
    };
}
