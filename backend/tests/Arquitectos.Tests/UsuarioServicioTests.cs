using Arquitectos.Application.Auth;
using Arquitectos.Application.Compras;
using Arquitectos.Application.Usuarios;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Compras;
using Arquitectos.Infrastructure.Persistence;
using Arquitectos.Infrastructure.Seguridad;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Tests;

public sealed class UsuarioServicioTests : IDisposable
{
    private const string ClaveInicial = "Clave12345";
    private const string ClaveNueva = "Otra123456";

    private readonly SqliteConnection _conexion;
    private readonly ArquitectosDbContext _context;
    private readonly UsuarioServicio _servicio;

    public UsuarioServicioTests()
    {
        _conexion = new SqliteConnection("Data Source=:memory:");
        _conexion.Open();
        var opciones = new DbContextOptionsBuilder<ArquitectosDbContext>()
            .UseSqlite(_conexion)
            .Options;
        _context = new ArquitectosDbContext(opciones);
        _context.Database.EnsureCreated();
        _servicio = new UsuarioServicio(_context, new RevocacionNula());
    }

    [Fact]
    public async Task Cambiar_contrasena_rechaza_la_actual_y_acepta_una_nueva()
    {
        var creado = await _servicio.CrearAsync(Solicitud("ana"), CancellationToken.None);
        var incorrecta = await _servicio.CambiarContrasenaAsync(
            creado.Valor!.Id,
            new CambiarContrasenaSolicitud { ContrasenaActual = "mal", ContrasenaNueva = ClaveNueva },
            CancellationToken.None);
        var igual = await _servicio.CambiarContrasenaAsync(
            creado.Valor.Id,
            new CambiarContrasenaSolicitud { ContrasenaActual = ClaveInicial, ContrasenaNueva = ClaveInicial },
            CancellationToken.None);
        var cambiada = await _servicio.CambiarContrasenaAsync(
            creado.Valor.Id,
            new CambiarContrasenaSolicitud { ContrasenaActual = ClaveInicial, ContrasenaNueva = ClaveNueva },
            CancellationToken.None);
        var hash = await _context.Usuarios.Where(usuario => usuario.Id == creado.Valor.Id)
            .Select(usuario => usuario.PasswordHash)
            .SingleAsync();

        Assert.Equal(EstadoUsuario.Invalido, incorrecta.Estado);
        Assert.Equal(MensajesUsuario.ActualIncorrecta, incorrecta.Mensaje);
        Assert.Equal(MensajesUsuario.Distinta, igual.Mensaje);
        Assert.Equal(EstadoUsuario.Ok, cambiada.Estado);
        Assert.Equal(
            PasswordVerificationResult.Success,
            new PasswordHasher<string>().VerifyHashedPassword("ana", hash, ClaveNueva));
    }

    [Fact]
    public async Task Eliminar_y_volver_a_crear_reactiva_el_usuario()
    {
        var creado = await _servicio.CrearAsync(Solicitud("ana"), CancellationToken.None);
        var duplicado = await _servicio.CrearAsync(Solicitud("ana"), CancellationToken.None);
        var eliminado = await _servicio.EliminarAsync(creado.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var recreado = await _servicio.CrearAsync(
            new CrearUsuarioSolicitud
            {
                Usuario = "ana",
                Nombre = "Ana Ruiz",
                Password = ClaveNueva,
                TipoUsuarioId = SemillaInicial.TipoAdministradorId
            },
            CancellationToken.None);
        var listado = await _servicio.ListarAsync(incluirInactivos: false, CancellationToken.None);

        Assert.Equal(EstadoUsuario.Conflicto, duplicado.Estado);
        Assert.Equal(EstadoUsuario.Ok, eliminado.Estado);
        Assert.Equal(creado.Valor.Id, recreado.Valor!.Id);
        Assert.Equal("Ana Ruiz", recreado.Valor.Nombre);
        Assert.True(recreado.Valor.Activo);
        Assert.Contains(listado.Items, usuario => usuario.Id == creado.Valor.Id && usuario.Usuario == "ana");
        Assert.Equal(2, await _context.Usuarios.CountAsync());
    }

    [Fact]
    public async Task No_permite_desactivar_el_usuario_que_inicio_sesion()
    {
        var resultado = await _servicio.EliminarAsync(
            SemillaInicial.UsuarioAdminId,
            SemillaInicial.UsuarioAdminId,
            CancellationToken.None);

        Assert.Equal(EstadoUsuario.Invalido, resultado.Estado);
        Assert.Equal(MensajesUsuario.Propio, resultado.Mensaje);
        Assert.True(await _context.Usuarios.Where(usuario => usuario.Id == SemillaInicial.UsuarioAdminId)
            .Select(usuario => usuario.Activo)
            .SingleAsync());
    }

    [Fact]
    public async Task El_arquitecto_consulta_solo_las_obras_asignadas()
    {
        var casa = new Construccion { Descripcion = "CASA 1", Activo = true };
        var bodega = new Construccion { Descripcion = "BODEGA", Activo = true };
        var arquitecto = new Arquitecto { Nombre = "Ana", Activo = true };
        var proveedor = new Proveedor { Nombre = "Aceros", Activo = true };
        var insumo = InsumoPrueba();
        _context.AddRange(casa, bodega, arquitecto, proveedor, insumo);
        await _context.SaveChangesAsync();

        var creado = await _servicio.CrearAsync(new CrearUsuarioSolicitud
        {
            Usuario = "ana.arq",
            Nombre = "Ana",
            Password = ClaveInicial,
            TipoUsuarioId = PerfilesUsuario.Arquitecto,
            PerfilId = arquitecto.Id,
            ConstruccionIds = [casa.Id, bodega.Id]
        }, CancellationToken.None);

        var obras = await ObrasPermitidas.IdsAsync(_context, creado.Valor!.Id, CancellationToken.None);
        Assert.Equal([casa.Id, bodega.Id], obras!.OrderBy(id => id));

        var ordenes = new OrdenCompraServicio(_context);
        await ordenes.CrearAsync(Orden(proveedor.Id, casa.Id, insumo.Id), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await ordenes.CrearAsync(Orden(proveedor.Id, bodega.Id, insumo.Id), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var otra = new Construccion { Descripcion = "OTRA", Activo = true };
        _context.Construcciones.Add(otra);
        await _context.SaveChangesAsync();
        await ordenes.CrearAsync(Orden(proveedor.Id, otra.Id, insumo.Id), SemillaInicial.UsuarioAdminId, CancellationToken.None);

        var consulta = await ordenes.ConsultarAsync(null, null, null, null, null, 1, 20, creado.Valor.Id, true, CancellationToken.None);
        Assert.Equal(2, consulta.Valor!.Total);
        Assert.All(consulta.Valor.Items, item => Assert.NotEqual("OTRA", item.Construccion));
    }

    [Fact]
    public async Task Cambiar_almacenista_a_contratista_borra_sus_obras()
    {
        var casa = new Construccion { Descripcion = "CASA 1", Activo = true };
        var contratista = new Contratista { Nombre = "Obra Civil", Activo = true };
        _context.AddRange(casa, contratista);
        await _context.SaveChangesAsync();
        var creado = await _servicio.CrearAsync(new CrearUsuarioSolicitud
        {
            Usuario = "almacen",
            Nombre = "Almacén",
            Password = ClaveInicial,
            TipoUsuarioId = PerfilesUsuario.Almacenista,
            ConstruccionIds = [casa.Id]
        }, CancellationToken.None);
        Assert.Equal(EstadoUsuario.Ok, creado.Estado);

        var actualizado = await _servicio.ActualizarAsync(creado.Valor!.Id, new ActualizarUsuarioSolicitud
        {
            Usuario = "almacen",
            Nombre = "Almacén",
            TipoUsuarioId = PerfilesUsuario.Contratista,
            PerfilId = contratista.Id,
            Activo = true
        }, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        Assert.Equal(EstadoUsuario.Ok, actualizado.Estado);
        Assert.Empty(await _context.UsuarioConstrucciones.Where(item => item.UsuarioId == creado.Valor.Id).ToListAsync());
    }

    [Fact]
    public async Task El_almacenista_sin_obras_es_invalido()
    {
        var creado = await _servicio.CrearAsync(new CrearUsuarioSolicitud
        {
            Usuario = "almacen",
            Nombre = "Almacén",
            Password = ClaveInicial,
            TipoUsuarioId = PerfilesUsuario.Almacenista
        }, CancellationToken.None);

        Assert.Equal(EstadoUsuario.Invalido, creado.Estado);
    }

    [Fact]
    public async Task Solo_un_administrador_puede_cambiar_PuedeAprobarCompras()
    {
        var contratista = new Contratista { Nombre = "Obra Civil", Activo = true };
        _context.Contratistas.Add(contratista);
        await _context.SaveChangesAsync();
        var creado = await _servicio.CrearAsync(new CrearUsuarioSolicitud
        {
            Usuario = "obra",
            Nombre = "Obra",
            Password = ClaveInicial,
            TipoUsuarioId = PerfilesUsuario.Contratista,
            PerfilId = contratista.Id
        }, CancellationToken.None);
        var admin = await _context.Usuarios.SingleAsync(item => item.Id == SemillaInicial.UsuarioAdminId);
        admin.PuedeAprobarCompras = false;
        await _context.SaveChangesAsync();
        var solicitud = new ActualizarUsuarioSolicitud
        {
            Usuario = admin.NombreUsuario,
            Nombre = admin.Nombre,
            TipoUsuarioId = PerfilesUsuario.Administrador,
            Activo = true,
            PuedeAprobarCompras = true
        };

        var rechazado = await _servicio.ActualizarAsync(admin.Id, solicitud, creado.Valor!.Id, CancellationToken.None);
        Assert.Equal(EstadoUsuario.Invalido, rechazado.Estado);
        Assert.Equal(MensajesUsuario.AprobadorCompras, rechazado.Mensaje);
        Assert.False((await _context.Usuarios.SingleAsync(item => item.Id == admin.Id)).PuedeAprobarCompras);

        var aceptado = await _servicio.ActualizarAsync(admin.Id, solicitud, admin.Id, CancellationToken.None);
        Assert.Equal(EstadoUsuario.Ok, aceptado.Estado);
        Assert.True(aceptado.Valor!.PuedeAprobarCompras);
    }

    public void Dispose()
    {
        _context.Dispose();
        _conexion.Dispose();
    }

    private sealed class RevocacionNula : IRevocacionSesiones
    {
        public Task RevocarUsuarioAsync(int usuarioId, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private static Insumo InsumoPrueba() => new()
    {
        Codigo = "ACE-1",
        Descripcion = "Varilla",
        Tipo = TipoInsumo.Material,
        UnidadCompra = "KG",
        PrecioBase = 100,
        PorcentajeIva = 0,
        CantidadPorUnidad = 1,
        UnidadUso = "KG",
        PrecioUnitario = 100,
        FechaPrecio = DateTime.UtcNow,
        Activo = true
    };

    private static OrdenCompraSolicitud Orden(int proveedorId, int obraId, int insumoId) => new()
    {
        ProveedorId = proveedorId,
        ConstruccionId = obraId,
        Fecha = new DateOnly(2026, 12, 1),
        Detalles = [new LineaOrdenCompraSolicitud { InsumoId = insumoId, Cantidad = 1, PrecioPactado = 100, MotivoPrecio = "Precio pactado", Descripcion = "Varilla" }]
    };

    private static CrearUsuarioSolicitud Solicitud(string usuario) => new()
    {
        Usuario = usuario,
        Nombre = "Ana",
        Password = ClaveInicial,
        TipoUsuarioId = SemillaInicial.TipoAdministradorId
    };
}
