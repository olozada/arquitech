using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Infrastructure.Compras;

public static class LecturaParametrosCompras
{
    public const string ToleranciaPrecio = "ToleranciaPrecioLinea";

    public const string ToleranciaRedondeo = "ToleranciaRedondeo";

    public static async Task<(decimal Precio, decimal Redondeo)> ToleranciasAsync(
        ArquitectosDbContext context,
        CancellationToken cancellationToken)
    {
        var filas = await context.ParametrosCompras.AsNoTracking().ToListAsync(cancellationToken);
        var precio = filas.FirstOrDefault(item => item.Clave == ToleranciaPrecio)?.Valor ?? 0;
        var redondeo = filas.FirstOrDefault(item => item.Clave == ToleranciaRedondeo)?.Valor ?? 100;
        return (precio, redondeo);
    }
}
