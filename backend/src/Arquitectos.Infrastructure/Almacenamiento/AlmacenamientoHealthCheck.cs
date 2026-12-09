using Arquitectos.Application.Almacenamiento;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Arquitectos.Infrastructure.Almacenamiento;

public sealed class AlmacenamientoHealthCheck(IRutasAlmacenamiento rutas) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var baseAlmacen = rutas.RutaBaseResuelta;
            Directory.CreateDirectory(baseAlmacen);
            var prueba = Path.Combine(baseAlmacen, $".health-{Guid.NewGuid():N}");
            await File.WriteAllTextAsync(prueba, "ok", cancellationToken);
            File.Delete(prueba);
            return HealthCheckResult.Healthy();
        }
        catch (Exception excepcion)
        {
            return HealthCheckResult.Unhealthy("El almacenamiento no está disponible o no es escribible.", excepcion);
        }
    }
}