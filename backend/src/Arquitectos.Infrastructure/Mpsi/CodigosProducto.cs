using System.Data;
using System.Globalization;
using Arquitectos.Domain.Mpsi;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Infrastructure.Mpsi;

public static class CodigosProducto
{
    public static async Task<string> SiguienteAsync(ArquitectosDbContext contexto, CancellationToken cancellationToken)
    {
        var conexion = contexto.Database.GetDbConnection();
        var abiertaAqui = conexion.State != ConnectionState.Open;
        if (abiertaAqui)
        {
            await contexto.Database.OpenConnectionAsync(cancellationToken);
        }

        try
        {
            await using var comando = conexion.CreateCommand();
            comando.CommandText = "SELECT NEXT VALUE FOR mpsi.ProductCodeSeq";
            var escalar = await comando.ExecuteScalarAsync(cancellationToken);
            var valor = Convert.ToInt32(escalar, CultureInfo.InvariantCulture);
            return CodigoOficial.Formatear(valor);
        }
        finally
        {
            if (abiertaAqui)
            {
                await contexto.Database.CloseConnectionAsync();
            }
        }
    }
}
