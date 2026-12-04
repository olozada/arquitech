using Arquitectos.Application.Dashboard;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Dashboard;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Arquitectos.Tests;

public sealed class ReferenciaPrecioServicioTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly ArquitectosDbContext _context;
    private readonly ReferenciaPrecioServicio _servicio;

    public ReferenciaPrecioServicioTests()
    {
        _conexion = new SqliteConnection("Data Source=:memory:");
        _conexion.Open();
        var opciones = new DbContextOptionsBuilder<ArquitectosDbContext>().UseSqlite(_conexion).Options;
        _context = new ArquitectosDbContext(opciones);
        _context.Database.EnsureCreated();
        _servicio = new ReferenciaPrecioServicio(_context, Options.Create(new OpcionesDashboard()));
    }

    [Fact]
    public async Task La_referencia_prioriza_presupuesto_luego_promedio_y_luego_lista()
    {
        var catalogo = await SembrarAsync();
        await AgregarLineasAsync(catalogo, 100m, 3);
        var item = await AgregarItemAsync(catalogo, 100m, 40m);

        var conPresupuesto = await _servicio.ConsultarAsync(
            new ConsultaReferenciaPrecio(catalogo.ObraId, catalogo.ConceptoId, catalogo.InsumoId, item, catalogo.UnidadId),
            false,
            CancellationToken.None);
        Assert.Equal(140m, conPresupuesto.PrecioPresupuesto);
        Assert.Equal(100m, conPresupuesto.PrecioPromedioReciente);
        Assert.Equal(50m, conPresupuesto.PrecioMinimoLista);
        Assert.Equal(140m, conPresupuesto.Referencia);
        Assert.Equal(10m, conPresupuesto.UmbralPct);

        var sinPresupuesto = await _servicio.ConsultarAsync(
            new ConsultaReferenciaPrecio(catalogo.ObraId, catalogo.ConceptoId, catalogo.InsumoId, null, catalogo.UnidadId),
            false,
            CancellationToken.None);
        Assert.Null(sinPresupuesto.PrecioPresupuesto);
        Assert.Equal(100m, sinPresupuesto.Referencia);
        Assert.Equal(15m, sinPresupuesto.UmbralPct);

        var oculto = await _servicio.ConsultarAsync(
            new ConsultaReferenciaPrecio(catalogo.ObraId, catalogo.ConceptoId, catalogo.InsumoId, item, catalogo.UnidadId),
            true,
            CancellationToken.None);
        Assert.Null(oculto.PrecioPresupuesto);
        Assert.Null(oculto.PrecioMinimoLista);
        Assert.Null(oculto.PrecioPromedioReciente);
        Assert.Equal(140m, oculto.Referencia);
    }

    [Fact]
    public async Task Promedio_IgnoraPendientesYRechazadas()
    {
        var catalogo = await SembrarAsync();
        await AgregarLineasAsync(catalogo, 100m, 3, false);
        await AgregarLineasAsync(catalogo, 1000m, 1, false, null);
        await AgregarLineasAsync(catalogo, 1000m, 1, false, false);

        var referencia = await _servicio.ConsultarAsync(
            new ConsultaReferenciaPrecio(catalogo.ObraId, catalogo.ConceptoId, null, null, catalogo.UnidadId),
            false,
            CancellationToken.None);

        Assert.Equal(100m, referencia.PrecioPromedioReciente);
        Assert.Equal(100m, referencia.Referencia);
    }

    [Fact]
    public async Task El_promedio_exige_el_minimo_de_observaciones()
    {
        var catalogo = await SembrarAsync();
        await AgregarLineasAsync(catalogo, 80m, 2, false);

        var pocas = await _servicio.ConsultarAsync(
            new ConsultaReferenciaPrecio(catalogo.ObraId, catalogo.ConceptoId, null, null, catalogo.UnidadId),
            false,
            CancellationToken.None);
        Assert.Null(pocas.PrecioPromedioReciente);
        Assert.Null(pocas.Referencia);

        await AgregarLineasAsync(catalogo, 80m, 1, false);
        var suficientes = await _servicio.ConsultarAsync(
            new ConsultaReferenciaPrecio(catalogo.ObraId, catalogo.ConceptoId, null, null, catalogo.UnidadId),
            false,
            CancellationToken.None);
        Assert.Equal(80m, suficientes.PrecioPromedioReciente);
        Assert.Equal(80m, suficientes.Referencia);
        Assert.True(CalculoReferenciaPrecio.Supera(100m, 80m, suficientes.UmbralPct));
        Assert.False(CalculoReferenciaPrecio.Supera(92m, 80m, suficientes.UmbralPct));
    }

    [Fact]
    public async Task Sin_presupuesto_ni_promedio_usa_el_minimo_de_lista()
    {
        var catalogo = await SembrarAsync();
        var lista = await _servicio.ConsultarAsync(
            new ConsultaReferenciaPrecio(catalogo.ObraId, catalogo.ConceptoId, catalogo.InsumoId, null, catalogo.UnidadId),
            false,
            CancellationToken.None);
        Assert.Null(lista.PrecioPresupuesto);
        Assert.Null(lista.PrecioPromedioReciente);
        Assert.Equal(50m, lista.PrecioMinimoLista);
        Assert.Equal(50m, lista.Referencia);
        Assert.Equal(15m, lista.UmbralPct);
    }

    public void Dispose()
    {
        _context.Dispose();
        _conexion.Dispose();
    }

    private async Task<Catalogo> SembrarAsync()
    {
        var contratista = new Contratista { Nombre = "Contra" };
        var arquitecto = new Arquitecto { Nombre = "Arq" };
        var revisor = new Revisor { Nombre = "Rev" };
        var obra = new Construccion { Descripcion = "Obra" };
        var concepto = new Concepto { Descripcion = "Muro", Unidad = "m2" };
        var unidad = new UnidadMedida { Nombre = "m2", Descripcion = "Metro" };
        var insumo = new Insumo { Descripcion = "Bloque", Tipo = TipoInsumo.Material };
        var proveedor = new Proveedor { Nombre = "Ferretería" };
        _context.AddRange(contratista, arquitecto, revisor, obra, concepto, unidad, insumo, proveedor);
        await _context.SaveChangesAsync();
        _context.ProveedorMateriales.Add(new ProveedorMaterial { ProveedorId = proveedor.Id, InsumoId = insumo.Id, Precio = 50m });
        await _context.SaveChangesAsync();
        return new Catalogo(obra.Id, concepto.Id, unidad.Id, insumo.Id, arquitecto.Id, revisor.Id, contratista.Id);
    }

    private async Task AgregarLineasAsync(Catalogo catalogo, decimal precio, int cantidad, bool conInsumo = true, bool? aprobado = true)
    {
        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
        for (var i = 0; i < cantidad; i++)
        {
            _context.Actas.Add(new Acta
            {
                FechaInicial = hoy.AddDays(-20 - i),
                FechaFinal = hoy.AddDays(-10 - i),
                ArquitectoId = catalogo.ArquitectoId,
                RevisorId = catalogo.RevisorId,
                ContratistaId = catalogo.ContratistaId,
                FechaRegistro = DateTime.UtcNow,
                Detalles =
                [
                    new ActaDetalle
                    {
                        ConstruccionId = catalogo.ObraId,
                        ConceptoId = catalogo.ConceptoId,
                        UnidadMedidaId = catalogo.UnidadId,
                        InsumoId = conInsumo ? catalogo.InsumoId : null,
                        Cantidad = 1,
                        Precio = precio,
                        Descripcion = "Histórica",
                        TipoUsuarioId = SemillaInicial.TipoArquitectoId,
                        Aprobado = aprobado
                    }
                ]
            });
        }

        await _context.SaveChangesAsync();
    }

    private async Task<int> AgregarItemAsync(Catalogo catalogo, decimal material, decimal manoObra)
    {
        var presupuesto = new Presupuesto
        {
            ConstruccionId = catalogo.ObraId,
            Nombre = "Aprobado",
            Estado = EstadoPresupuesto.Aprobado,
            Fecha = new DateOnly(2026, 1, 1),
            Capitulos =
            [
                new PresupuestoCapitulo
                {
                    Numero = 1,
                    Nombre = "Uno",
                    Orden = 1,
                    Items =
                    [
                        new PresupuestoItem
                        {
                            Codigo = "01",
                            Descripcion = "Muro",
                            Unidad = "m2",
                            ConceptoId = catalogo.ConceptoId,
                            UnidadMedidaId = catalogo.UnidadId,
                            Cantidad = 1,
                            ValorMaterialUnitario = material,
                            ValorManoObraUnitario = manoObra,
                            Orden = 1
                        }
                    ]
                }
            ]
        };
        _context.Presupuestos.Add(presupuesto);
        await _context.SaveChangesAsync();
        return presupuesto.Capitulos.Single().Items.Single().Id;
    }

    private sealed record Catalogo(int ObraId, int ConceptoId, int UnidadId, int InsumoId, int ArquitectoId, int RevisorId, int ContratistaId);
}
