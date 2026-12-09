using Arquitectos.Application.Almacenamiento;
using Arquitectos.Infrastructure.Almacenamiento;
using Arquitectos.Infrastructure.Compras;
using Arquitectos.Infrastructure.Mpsi;
using Arquitectos.Infrastructure.Persistence;
using Arquitectos.Application.Mpsi;
namespace Arquitectos.Tests;

internal static class PruebasAlmacenamiento
{
    public static IRutasAlmacenamiento Rutas(string? carpetaBase = null)
    {
        carpetaBase ??= Path.Combine(Path.GetTempPath(), "arq-test-alm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(carpetaBase);
        return new RutasAlmacenamiento(carpetaBase);
    }

    public static RecepcionServicio Recepciones(ArquitectosDbContext contexto, string? carpetaBase = null) =>
        new(contexto, Rutas(carpetaBase));

    public static ImportacionMpsiServicio Mpsi(ArquitectosDbContext contexto, OpcionesMpsi? opciones = null, string? carpetaBase = null) =>
        new(contexto, opciones ?? new OpcionesMpsi(), Rutas(carpetaBase));
}