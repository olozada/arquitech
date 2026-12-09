using Arquitectos.Infrastructure.Almacenamiento;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Arquitectos.Tests;

public sealed class AlmacenamientoHealthCheckTests
{
    [Fact]
    public async Task Ready_falla_si_RutaBase_no_es_escribible()
    {
        var archivo = Path.GetTempFileName();
        try
        {
            var rutas = new RutasAlmacenamiento(archivo);
            var chequeo = new AlmacenamientoHealthCheck(rutas);
            var resultado = await chequeo.CheckHealthAsync(new HealthCheckContext());
            Assert.Equal(HealthStatus.Unhealthy, resultado.Status);
        }
        finally
        {
            File.Delete(archivo);
        }
    }

    [Fact]
    public async Task Ready_ok_cuando_RutaBase_es_escribible()
    {
        var carpeta = Path.Combine(Path.GetTempPath(), "arq-health-" + Guid.NewGuid().ToString("N"));
        var rutas = PruebasAlmacenamiento.Rutas(carpeta);
        var chequeo = new AlmacenamientoHealthCheck(rutas);
        var resultado = await chequeo.CheckHealthAsync(new HealthCheckContext());
        Assert.Equal(HealthStatus.Healthy, resultado.Status);
    }
}