using Arquitectos.Application.Actas;
using Arquitectos.Application.Dashboard;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Actas;
using Arquitectos.Infrastructure.Dashboard;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Arquitectos.Tests;

public sealed class ValidadorLineaActaTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly ArquitectosDbContext _context;
    private readonly ReferenciaPrecioServicio _referencias;

    public ValidadorLineaActaTests()
    {
        _conexion = new SqliteConnection("Data Source=:memory:");
        _conexion.Open();
        var opciones = new DbContextOptionsBuilder<ArquitectosDbContext>().UseSqlite(_conexion).Options;
        _context = new ArquitectosDbContext(opciones);
        _context.Database.EnsureCreated();
        _referencias = new ReferenciaPrecioServicio(_context, Options.Create(new OpcionesDashboard()));
    }

    [Fact]
    public async Task Sobre_el_umbral_exige_justificacion_y_sin_referencia_no()
    {
        var obra = new Construccion { Descripcion = "Obra" };
        var concepto = new Concepto { Descripcion = "Muro", Unidad = "m2" };
        var unidad = new UnidadMedida { Nombre = "m2" };
        var insumo = new Insumo { Descripcion = "Bloque", Tipo = TipoInsumo.Material };
        var proveedor = new Proveedor { Nombre = "Lista" };
        _context.AddRange(obra, concepto, unidad, insumo, proveedor);
        await _context.SaveChangesAsync();
        _context.ProveedorMateriales.Add(new ProveedorMaterial { ProveedorId = proveedor.Id, InsumoId = insumo.Id, Precio = 100m });
        await _context.SaveChangesAsync();

        var cara = Linea(obra.Id, concepto.Id, unidad.Id, insumo.Id, 130m, null);
        var sinTexto = await ValidadorLineaActa.ValidarAsync(_context, cara, _referencias, CancellationToken.None);
        Assert.Equal(CrearActaValidador.TextoJustificacionPrecio(30m), sinTexto);

        cara.JustificacionPrecio = "Subió el flete";
        Assert.Null(await ValidadorLineaActa.ValidarAsync(_context, cara, _referencias, CancellationToken.None));

        var libre = Linea(obra.Id, concepto.Id, unidad.Id, null, 900m, null);
        Assert.Null(await ValidadorLineaActa.ValidarAsync(_context, libre, _referencias, CancellationToken.None));
    }

    public void Dispose()
    {
        _context.Dispose();
        _conexion.Dispose();
    }

    private static LineaActaSolicitud Linea(int obra, int concepto, int unidad, int? insumo, decimal precio, string? justificacion) =>
        new()
        {
            ConstruccionId = obra,
            ConceptoId = concepto,
            UnidadMedidaId = unidad,
            InsumoId = insumo,
            Cantidad = 1,
            Precio = precio,
            Descripcion = "Línea",
            JustificacionPrecio = justificacion
        };
}
