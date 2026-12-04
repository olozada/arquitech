namespace Arquitectos.Application.Dashboard;

public static class CalculoReferenciaPrecio
{
    public static decimal PrecioPresupuesto(decimal material, decimal manoObra) => material + manoObra;

    public static decimal? PromedioReciente(
        LineaParaAlerta linea,
        IReadOnlyList<LineaParaAlerta> historico,
        OpcionesDashboard opciones)
    {
        if (linea.UnidadMedidaId is not > 0)
        {
            return null;
        }

        var desde = linea.FechaFinal.AddDays(-opciones.VentanaReferenciaDias);
        var previas = historico.Where(otra =>
            otra.NumeroActa != linea.NumeroActa
            && otra.ConceptoId == linea.ConceptoId
            && otra.UnidadMedidaId == linea.UnidadMedidaId
            && otra.InsumoId == linea.InsumoId
            && otra.FechaFinal < linea.FechaFinal
            && otra.FechaFinal >= desde).ToList();
        if (previas.Count < opciones.MinObservacionesReferencia)
        {
            return null;
        }

        var referencia = previas.Average(otra => otra.Precio);
        return referencia <= 0 ? null : referencia;
    }

    public static IReadOnlyList<PrecioProveedor> MinimosLista(IReadOnlyList<PrecioListaFila> listas) =>
        listas
            .GroupBy(precio => precio.InsumoId)
            .Select(grupo =>
            {
                var minimo = grupo.Min(precio => precio.Precio);
                var proveedor = grupo.Where(precio => precio.Precio == minimo).Select(precio => precio.Proveedor).OrderBy(nombre => nombre).First();
                return new PrecioProveedor(grupo.Key, minimo, proveedor);
            })
            .ToList();

    public static decimal? Elegir(decimal? presupuesto, decimal? promedio, decimal? lista) =>
        Positivo(presupuesto) ?? Positivo(promedio) ?? Positivo(lista);

    public static bool UsaPresupuesto(decimal? presupuesto, decimal? referencia) =>
        Positivo(presupuesto) is decimal valor && referencia == valor;

    public static decimal UmbralPct(bool presupuesto, OpcionesDashboard opciones) =>
        presupuesto ? opciones.UmbralDesvioPresupuestoPct : opciones.UmbralDesvioPrecioPct;

    public static bool Supera(decimal precio, decimal referencia, decimal umbralPct) =>
        referencia > 0 && precio > referencia * (1 + umbralPct / 100m);

    public static decimal Porcentaje(decimal precio, decimal referencia) =>
        Math.Round((precio - referencia) / referencia * 100m, 1, MidpointRounding.AwayFromZero);

    private static decimal? Positivo(decimal? valor) => valor is > 0 ? valor : null;
}

public sealed record PrecioListaFila(int InsumoId, decimal Precio, string Proveedor);
