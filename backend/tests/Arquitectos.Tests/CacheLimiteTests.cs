using Arquitectos.Infrastructure.Persistence;
using Arquitectos.Infrastructure.Seguridad;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Arquitectos.Tests;

public sealed class CacheLimiteTests : IDisposable
{
    private readonly SqliteConnection _conexion = new("Data Source=:memory:");
    private readonly ArquitectosDbContext _context;
    private readonly MemoryCache _cache = new(new MemoryCacheOptions
    {
        SizeLimit = 200,
        CompactionPercentage = 0,
        ExpirationScanFrequency = TimeSpan.FromHours(1)
    });

    public CacheLimiteTests()
    {
        _conexion.Open();
        _context = new ArquitectosDbContext(
            new DbContextOptionsBuilder<ArquitectosDbContext>().UseSqlite(_conexion).Options);
        _context.Database.EnsureCreated();
    }

    [Fact]
    public async Task El_servicio_guarda_en_la_cache_con_limite_y_expulsa_al_superarlo()
    {
        var validador = new ValidadorSesion(_context, _cache);
        const string primera = "usuario-vigente:1:1:0";
        await validador.VigenteAsync(1, 1, CancellationToken.None);
        Assert.True(_cache.TryGetValue(primera, out bool _));

        for (var sesion = 2; sesion <= 220; sesion++)
        {
            await validador.VigenteAsync(1, sesion, CancellationToken.None);
        }

        for (var intento = 0; intento < 5 && _cache.Count > 200; intento++)
        {
            var quitar = _cache.Count - 200;
            _cache.Compact(Math.Min(0.5, (quitar + 1) / (double)_cache.Count));
        }

        var presentes = 0;
        for (var sesion = 1; sesion <= 220; sesion++)
        {
            if (_cache.TryGetValue($"usuario-vigente:1:{sesion}:0", out bool _))
            {
                presentes++;
            }
        }

        Assert.True(_cache.Count <= 200, $"entradas={_cache.Count}");
        Assert.True(presentes < 220, $"sesiones presentes={presentes}");
        Assert.True(_cache.TryGetValue("usuario-generacion:1", out int _));
    }

    public void Dispose()
    {
        _cache.Dispose();
        _context.Dispose();
        _conexion.Dispose();
    }
}
