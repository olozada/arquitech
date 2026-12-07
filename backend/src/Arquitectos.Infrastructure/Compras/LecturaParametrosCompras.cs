using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Infrastructure.Compras;

public static class LecturaParametrosCompras
{
    public const string ToleranciaPrecio = "ToleranciaPrecioLinea";

    public const string ToleranciaRedondeo = "ToleranciaRedondeo";

    public const string ToleranciaPrecioValor = "ToleranciaPrecioValor";

    public const string UmbralAprobacionDiferencia = "UmbralAprobacionDiferencia";

    public const decimal UmbralAprobacionInicial = 500_000m;

    public static async Task<(decimal Precio, decimal PrecioValor, decimal Redondeo)> ToleranciasAsync(
        ArquitectosDbContext context,
        CancellationToken cancellationToken)
    {
        var filas = await context.ParametrosCompras.AsNoTracking().ToListAsync(cancellationToken);
        var precio = filas.FirstOrDefault(item => item.Clave == ToleranciaPrecio)?.Valor ?? 0;
        var precioValor = filas.FirstOrDefault(item => item.Clave == ToleranciaPrecioValor)?.Valor ?? 0;
        var redondeo = filas.FirstOrDefault(item => item.Clave == ToleranciaRedondeo)?.Valor ?? 100;
        return (precio, precioValor, redondeo);
    }

    public static async Task<decimal> UmbralAprobacionAsync(
        ArquitectosDbContext context,
        CancellationToken cancellationToken)
    {
        var valor = await context.ParametrosCompras.AsNoTracking()
            .Where(item => item.Clave == UmbralAprobacionDiferencia)
            .Select(item => (decimal?)item.Valor)
            .SingleOrDefaultAsync(cancellationToken);
        return valor ?? UmbralAprobacionInicial;
    }
}
