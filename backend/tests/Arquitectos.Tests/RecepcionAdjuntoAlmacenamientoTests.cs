using System.Text;
using Arquitectos.Application.Compras;
using Arquitectos.Application.Usuarios;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Compras;
using Arquitectos.Infrastructure.Almacenamiento;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Tests;

public sealed class RecepcionAdjuntoAlmacenamientoTests : IDisposable
{
    private readonly SqliteConnection _conexion = new("Data Source=:memory:");
    private readonly ArquitectosDbContext _contexto;
    private readonly string _baseAlm;
    private readonly RutasAlmacenamiento _rutas;
    private int _adminId;

    public RecepcionAdjuntoAlmacenamientoTests()
    {
        _conexion.Open();
        _contexto = new ArquitectosDbContext(new DbContextOptionsBuilder<ArquitectosDbContext>().UseSqlite(_conexion).Options);
        _contexto.Database.EnsureCreated();
        _baseAlm = Path.Combine(Path.GetTempPath(), "arq-adj-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_baseAlm);
        _rutas = (RutasAlmacenamiento)PruebasAlmacenamiento.Rutas(_baseAlm);
    }

    [Fact]
    public async Task AdjuntoAsync_RutaAbsolutaVieja_SeResuelveBajoRutaBase()
    {
        var escenario = await SembrarRecepcionAsync();
        var nombre = $"{Guid.NewGuid():N}.jpg";
        var destino = Path.Combine(_rutas.Recepciones(), nombre);
        Directory.CreateDirectory(_rutas.Recepciones());
        await File.WriteAllBytesAsync(destino, [1, 2, 3]);
        var vieja = $@"C:\inetpub\wwwroot\arquitectos\api\datos\recepciones\{nombre}";
        escenario.Recepcion.Adjunto = vieja;
        await _contexto.SaveChangesAsync();

        var resultado = await escenario.Servicio.AdjuntoAsync(escenario.Recepcion.Id, _adminId, CancellationToken.None);

        Assert.Equal(EstadoCompra.Ok, resultado.Estado);
        Assert.Equal([1, 2, 3], resultado.Valor!.Contenido);
    }

    [Fact]
    public async Task AdjuntoAsync_RutaRelativa_Ok()
    {
        var escenario = await SembrarRecepcionAsync();
        var nombre = $"{Guid.NewGuid():N}.jpg";
        var destino = Path.Combine(_rutas.Recepciones(), nombre);
        Directory.CreateDirectory(_rutas.Recepciones());
        await File.WriteAllBytesAsync(destino, [4, 5]);
        escenario.Recepcion.Adjunto = _rutas.Relativa(destino);
        await _contexto.SaveChangesAsync();

        var resultado = await escenario.Servicio.AdjuntoAsync(escenario.Recepcion.Id, _adminId, CancellationToken.None);

        Assert.Equal(EstadoCompra.Ok, resultado.Estado);
        Assert.Equal([4, 5], resultado.Valor!.Contenido);
    }

    [Fact]
    public async Task Adjunto_FueraDeRutaBase_Rechazado()
    {
        var escenario = await SembrarRecepcionAsync();
        escenario.Recepcion.Adjunto = @"C:\otro\lugar\secreto.jpg";
        await _contexto.SaveChangesAsync();

        var resultado = await escenario.Servicio.AdjuntoAsync(escenario.Recepcion.Id, _adminId, CancellationToken.None);

        Assert.Equal(EstadoCompra.NoEncontrado, resultado.Estado);
    }

    [Fact]
    public async Task Nuevo_adjunto_se_guarda_relativo()
    {
        var escenario = await SembrarOrdenAsync();
        var servicio = escenario.Servicio;
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes("foto"));
        var registro = await servicio.RegistrarAsync(
            escenario.OrdenId,
            new RecepcionSolicitud
            {
                TipoSoporte = TipoSoporteRecepcion.Remision,
                NumeroSoporte = "1",
                FechaSoporte = new DateOnly(2026, 12, 2),
                Detalles =
                [
                    new LineaRecepcionSolicitud
                    {
                        OrdenCompraDetalleId = escenario.DetalleId,
                        InsumoId = escenario.InsumoId,
                        CantidadConforme = 1
                    }
                ]
            },
            _adminId,
            stream,
            "soporte.jpg",
            CancellationToken.None);
        Assert.Equal(EstadoCompra.Ok, registro.Estado);
        var guardado = await _contexto.Recepciones.AsNoTracking().Select(item => item.Adjunto).SingleAsync();
        Assert.False(string.IsNullOrWhiteSpace(guardado));
        Assert.False(Path.IsPathRooted(guardado!));
        Assert.StartsWith("recepciones", guardado!, StringComparison.OrdinalIgnoreCase);
        Assert.True(_rutas.TryResolverLectura(guardado, out _));
    }

    public void Dispose()
    {
        _contexto.Dispose();
        _conexion.Dispose();
        if (Directory.Exists(_baseAlm))
        {
            Directory.Delete(_baseAlm, recursive: true);
        }
    }

    private async Task<(Recepcion Recepcion, RecepcionServicio Servicio)> SembrarRecepcionAsync()
    {
        var orden = await SembrarOrdenAsync();
        var recepcion = new Recepcion
        {
            OrdenCompraId = orden.OrdenId,
            TipoSoporte = TipoSoporteRecepcion.Remision,
            NumeroSoporte = "A",
            FechaSoporte = new DateOnly(2026, 12, 1),
            UsuarioId = _adminId,
            FechaRegistro = DateTime.UtcNow
        };
        _contexto.Recepciones.Add(recepcion);
        await _contexto.SaveChangesAsync();
        return (recepcion, orden.Servicio);
    }

    private async Task<(int OrdenId, int DetalleId, int InsumoId, RecepcionServicio Servicio)> SembrarOrdenAsync()
    {
        if (_adminId == 0)
        {
            var admin = new Usuario
            {
                NombreUsuario = "admin.adj",
                Nombre = "Admin",
                PasswordHash = "x",
                TipoUsuarioId = PerfilesUsuario.Administrador,
                Activo = true
            };
            _contexto.Usuarios.Add(admin);
            await _contexto.SaveChangesAsync();
            _adminId = admin.Id;
        }

        var proveedor = new Proveedor { Nombre = "Prov", Activo = true };
        var obra = new Construccion { Descripcion = "Obra", Activo = true };
        var insumo = new Insumo
        {
            Codigo = "X-1",
            Descripcion = "Item",
            Tipo = TipoInsumo.Material,
            UnidadCompra = "U",
            PrecioBase = 1,
            PorcentajeIva = 0,
            CantidadPorUnidad = 1,
            UnidadUso = "U",
            PrecioUnitario = 1,
            FechaPrecio = DateTime.UtcNow,
            Activo = true
        };
        var orden = new OrdenCompra
        {
            Numero = 901,
            Proveedor = proveedor,
            Construccion = obra,
            Fecha = new DateOnly(2026, 12, 1),
            Estado = EstadoOrdenCompra.Emitida,
            FechaRegistro = DateTime.UtcNow,
            Detalles =
            [
                new OrdenCompraDetalle
                {
                    Insumo = insumo,
                    Construccion = obra,
                    Cantidad = 2,
                    PrecioPactado = 1,
                    Descripcion = "Item",
                    Subtotal = 2
                }
            ]
        };
        _contexto.Add(orden);
        await _contexto.SaveChangesAsync();
        var servicio = PruebasAlmacenamiento.Recepciones(_contexto, _baseAlm);
        return (orden.Id, orden.Detalles.Single().Id, insumo.Id, servicio);
    }
}