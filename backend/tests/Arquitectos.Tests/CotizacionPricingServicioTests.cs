using Arquitectos.Application.Pricing;
using Arquitectos.Infrastructure.Persistence;
using Arquitectos.Infrastructure.Pricing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Tests;

public sealed class CotizacionPricingServicioTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly ArquitectosDbContext _context;
    private readonly CotizacionPricingServicio _servicio;

    public CotizacionPricingServicioTests()
    {
        _conexion = new SqliteConnection("Data Source=:memory:");
        _conexion.Open();
        _context = new ArquitectosDbContext(new DbContextOptionsBuilder<ArquitectosDbContext>().UseSqlite(_conexion).Options);
        _context.Database.EnsureCreated();
        _servicio = new CotizacionPricingServicio(_context);
    }

    [Fact]
    public async Task Guarda_renombra_y_elimina_la_cotizacion()
    {
        var creada = await _servicio.CrearAsync(Solicitud("Obra norte"), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var segunda = await _servicio.CrearAsync(Solicitud(null), SemillaInicial.UsuarioAdminId, CancellationToken.None);

        Assert.Equal("CP-000001", creada.NumeroTexto);
        Assert.Equal("Obra norte", creada.Nombre);
        Assert.Equal(279800, creada.Total);
        Assert.Equal("CP-000002", segunda.NumeroTexto);
        Assert.StartsWith("Cotización ", segunda.Nombre);

        var renombrada = await _servicio.RenombrarAsync(creada.Id, "  Pulidoras Bogotá  ", CancellationToken.None);
        Assert.Equal("Pulidoras Bogotá", renombrada.Nombre);

        var lista = await _servicio.ListarAsync(CancellationToken.None);
        Assert.Equal([segunda.Numero, creada.Numero], lista.Select(item => item.Numero).ToArray());

        await _servicio.EliminarAsync(creada.Id, CancellationToken.None);
        var error = await Assert.ThrowsAsync<PricingException>(() =>
            _servicio.ObtenerAsync(creada.Id, CancellationToken.None));
        Assert.Equal(404, error.CodigoEstado);
    }

    [Fact]
    public async Task No_guarda_un_carrito_vacio()
    {
        var error = await Assert.ThrowsAsync<PricingException>(() =>
            _servicio.CrearAsync(new CrearCotizacionPricingSolicitud("Sin productos", []), SemillaInicial.UsuarioAdminId, CancellationToken.None));

        Assert.Equal(400, error.CodigoEstado);
        Assert.Empty(await _servicio.ListarAsync(CancellationToken.None));
    }

    public void Dispose()
    {
        _context.Dispose();
        _conexion.Dispose();
    }

    private static CrearCotizacionPricingSolicitud Solicitud(string? nombre) => new(
        nombre,
        [
            new CotizacionPricingLineaSolicitud("SIN-1", "Pulidora", "BAUKER", "Bogotá", 139900, 1, "2026-12-01", "https://ejemplo"),
            new CotizacionPricingLineaSolicitud("SIN-2", "Otra pulidora", null, "Bogotá", 69950, 2, null, null)
        ]);
}
