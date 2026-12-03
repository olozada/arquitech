using Arquitectos.Domain.Mpsi;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Arquitectos.Infrastructure.Persistence;

internal static class MpsiTabla
{
    public const string Esquema = "mpsi";

    public static void En<T>(EntityTypeBuilder<T> builder, string nombre, Action<TableBuilder<T>>? restricciones = null)
        where T : class
    {
        if (restricciones is null)
        {
            builder.ToTable(nombre, Esquema);
            return;
        }

        builder.ToTable(nombre, Esquema, restricciones);
    }
}
