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

    [Fact]
    public async Task ConPresupuesto_SinItemNiMarca_Falla()
    {
        var (obra, concepto) = await ObraAsync();
        await PresupuestoAsync(obra, plantilla: false, EstadoPresupuesto.Aprobado);
        var linea = Linea(obra, concepto, 0, null, 10m, null);

        Assert.Equal(
            CrearActaValidador.MensajeItemPresupuestoRequerido,
            await ValidadorLineaActa.ValidarAsync(_context, linea, _referencias, CancellationToken.None));
    }

    [Fact]
    public async Task ConPresupuesto_MarcaSinMotivo_Falla()
    {
        var (obra, concepto) = await ObraAsync();
        await PresupuestoAsync(obra, plantilla: false, EstadoPresupuesto.Aprobado);
        var linea = Linea(obra, concepto, 0, null, 10m, null);
        linea.NoPresupuestado = true;
        linea.MotivoNoPresupuestado = "corto";

        Assert.Equal(
            CrearActaValidador.MensajeMotivoNoPresupuestado,
            await ValidadorLineaActa.ValidarAsync(_context, linea, _referencias, CancellationToken.None));
    }

    [Fact]
    public async Task ConPresupuesto_ConMotivo_Pasa()
    {
        var (obra, concepto) = await ObraAsync();
        await PresupuestoAsync(obra, plantilla: false, EstadoPresupuesto.Aprobado);
        var linea = Linea(obra, concepto, 0, null, 10m, null);
        linea.NoPresupuestado = true;
        linea.MotivoNoPresupuestado = "No estaba en el presupuesto";

        Assert.Null(await ValidadorLineaActa.ValidarAsync(_context, linea, _referencias, CancellationToken.None));
    }

    [Fact]
    public async Task SinPresupuesto_SinItem_Pasa()
    {
        var (obra, concepto) = await ObraAsync();
        await PresupuestoAsync(obra, plantilla: true, EstadoPresupuesto.Aprobado);
        var linea = Linea(obra, concepto, 0, null, 10m, null);

        Assert.Null(await ValidadorLineaActa.ValidarAsync(_context, linea, _referencias, CancellationToken.None));
    }

    [Fact]
    public async Task EdicionDeLineaVieja_SinItem_ExigeMarcaOItem()
    {
        var (obra, concepto) = await ObraAsync();
        await PresupuestoAsync(obra, plantilla: false, EstadoPresupuesto.Aprobado);
        var detalle = new ActaDetalle
        {
            ConstruccionId = obra,
            ConceptoId = concepto,
            Cantidad = 1,
            Precio = 10,
            Descripcion = "Línea vieja",
            TipoUsuarioId = 1,
            PresupuestoItemId = null,
            NoPresupuestado = false
        };
        var linea = Linea(obra, concepto, 0, null, 10m, null);
        linea.Id = 8;
        linea.Descripcion = detalle.Descripcion;

        Assert.Equal(
            CrearActaValidador.MensajeItemPresupuestoRequerido,
            await ValidadorLineaActa.ValidarAsync(_context, linea, _referencias, CancellationToken.None));

        linea.NoPresupuestado = true;
        linea.MotivoNoPresupuestado = "La actividad apareció después del presupuesto";
        Assert.Null(await ValidadorLineaActa.ValidarAsync(_context, linea, _referencias, CancellationToken.None));
        Assert.False(LineaActaMapeo.CambiaValor(detalle, linea));
    }

    [Fact]
    public void ConItem_LaMarcaSeBorra_YNoReabreLaRevision()
    {
        var detalle = new ActaDetalle
        {
            ConstruccionId = 1,
            ConceptoId = 1,
            Cantidad = 1,
            Precio = 10,
            Descripcion = "Línea",
            NoPresupuestado = true,
            MotivoNoPresupuestado = "No estaba en el presupuesto"
        };
        var linea = new LineaActaSolicitud
        {
            ConstruccionId = 1,
            ConceptoId = 1,
            Cantidad = 1,
            Precio = 10,
            Descripcion = "Línea",
            PresupuestoItemId = 4,
            NoPresupuestado = true,
            MotivoNoPresupuestado = "No estaba en el presupuesto"
        };

        LineaActaMapeo.Copiar(detalle, linea);
        Assert.False(detalle.NoPresupuestado);
        Assert.Null(detalle.MotivoNoPresupuestado);
        Assert.True(LineaActaMapeo.CambiaValor(new ActaDetalle
        {
            ConstruccionId = 1,
            ConceptoId = 1,
            Cantidad = 1,
            Precio = 10,
            Descripcion = "Línea"
        }, linea));

        linea.PresupuestoItemId = null;
        var marcada = new ActaDetalle
        {
            ConstruccionId = 1,
            ConceptoId = 1,
            Cantidad = 1,
            Precio = 10,
            Descripcion = "Línea"
        };
        Assert.False(LineaActaMapeo.CambiaValor(marcada, linea));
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

    private async Task<(int Obra, int Concepto)> ObraAsync()
    {
        var obra = new Construccion { Descripcion = "Obra" };
        var concepto = new Concepto { Descripcion = "Muro", Unidad = "m2" };
        _context.AddRange(obra, concepto);
        await _context.SaveChangesAsync();
        return (obra.Id, concepto.Id);
    }

    private async Task PresupuestoAsync(int obra, bool plantilla, EstadoPresupuesto estado)
    {
        _context.Presupuestos.Add(new Presupuesto
        {
            ConstruccionId = obra,
            Nombre = plantilla ? "Plantilla" : "Aprobado",
            EsPlantilla = plantilla,
            Estado = estado,
            Fecha = new DateOnly(2026, 3, 1)
        });
        await _context.SaveChangesAsync();
    }
}
