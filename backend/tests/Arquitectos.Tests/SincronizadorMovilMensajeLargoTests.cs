using Arquitectos.Application.Actas;
using Arquitectos.Application.Movil;
using Arquitectos.Application.Usuarios;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Auditoria;
using Arquitectos.Infrastructure.Movil;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Arquitectos.Tests;

public sealed class SincronizadorMovilMensajeLargoTests : IAsyncLifetime
{
    private readonly SqliteConnection _conexion = new("Data Source=sincronizador-mensaje;Mode=Memory;Cache=Shared");
    private ArquitectosDbContext _contexto = null!;
    private SincronizadorMovil _sincronizador = null!;
    private int _usuarioId;
    private Guid _dispositivoId;
    private int _acta;
    private int _construccionId;
    private int _conceptoId;
    private readonly string _mensajeLargo = new('M', 500);

    public async Task InitializeAsync()
    {
        await _conexion.OpenAsync();
        var acceso = new HttpContextAccessor();
        acceso.HttpContext = new DefaultHttpContext { Request = { Path = "/api/movil/v1/sincronizar" } };
        var opciones = new DbContextOptionsBuilder<ArquitectosDbContext>()
            .UseSqlite(_conexion)
            .AddInterceptors(new AuditoriaInterceptor(acceso))
            .Options;
        _contexto = new ArquitectosDbContext(opciones);
        await _contexto.Database.EnsureCreatedAsync();
        var arquitecto = new Arquitecto { Nombre = "Arq msg" };
        var revisor = new Revisor { Nombre = "Rev msg" };
        var contratista = new Contratista { Nombre = "Con msg" };
        var obra = new Construccion { Descripcion = "Obra msg" };
        var concepto = new Concepto { Descripcion = "Concepto", Unidad = "m" };
        _contexto.AddRange(arquitecto, revisor, contratista, obra, concepto);
        await _contexto.SaveChangesAsync();
        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
        var acta = new Acta
        {
            FechaInicial = hoy,
            FechaFinal = hoy,
            ArquitectoId = arquitecto.Id,
            RevisorId = revisor.Id,
            ContratistaId = contratista.Id,
            FechaRegistro = DateTime.UtcNow
        };
        _contexto.Actas.Add(acta);
        var usuario = new Usuario
        {
            NombreUsuario = "arq.msg",
            Nombre = "Arq",
            PasswordHash = "x",
            TipoUsuarioId = SemillaInicial.TipoArquitectoId,
            ArquitectoId = arquitecto.Id,
            Activo = true,
        };
        _contexto.Usuarios.Add(usuario);
        await _contexto.SaveChangesAsync();
        _dispositivoId = Guid.NewGuid();
        _contexto.Dispositivos.Add(new Dispositivo
        {
            Id = _dispositivoId,
            UsuarioId = usuario.Id,
            Nombre = "Tel",
            Plataforma = "android",
            VersionApp = "1.0.0",
            RegistradoEn = DateTime.UtcNow,
        });
        await _contexto.SaveChangesAsync();
        _usuarioId = usuario.Id;
        _construccionId = obra.Id;
        _conceptoId = concepto.Id;
        _acta = acta.NumeroActa;
        _sincronizador = new SincronizadorMovil(
            _contexto,
            new OperacionesLineaActaMensajeFijo(_mensajeLargo),
            PruebasAlmacenamiento.Recepciones(_contexto),
            Options.Create(new OpcionesMovil { VersionEsquema = 1, MaxOperacionesLote = 500 }),
            TimeProvider.System,
            NullLogger<SincronizadorMovil>.Instance);
    }

    [Fact]
    public async Task Rechazo_con_mensaje_largo_responde_completo_y_guarda_recortado()
    {
        var idOperacion = Guid.NewGuid();
        var solicitud = new SincronizacionMovilSolicitud
        {
            DispositivoId = _dispositivoId,
            VersionEsquema = 1,
            Operaciones =
            [
                new OperacionMovilSolicitud
                {
                    IdOperacion = idOperacion,
                    Secuencia = 1,
                    Tipo = "AgregarLinea",
                    NumeroActa = _acta,
                    IdCliente = Guid.NewGuid(),
                    CreadaEn = DateTime.UtcNow,
                    Linea = new LineaMovilSolicitud
                    {
                        ConstruccionId = _construccionId,
                        ConceptoId = _conceptoId,
                        Cantidad = 1,
                        Precio = 1,
                        Descripcion = "Prueba mensaje largo"
                    }
                }
            ]
        };

        var resultado = await _sincronizador.SincronizarAsync(_usuarioId, null, solicitud, CancellationToken.None);
        Assert.Equal(EstadoSincronizacion.Ok, resultado.Estado);
        var linea = Assert.Single(resultado.Valor!.Resultados);
        Assert.Equal("Rechazada", linea.Estado);
        Assert.Equal(_mensajeLargo, linea.Mensaje);

        var guardada = await _contexto.OperacionesMovil.SingleAsync(item => item.IdOperacion == idOperacion);
        Assert.Equal(_mensajeLargo[..300], guardada.Mensaje);
        Assert.Equal(300, guardada.Mensaje!.Length);
    }

    public async Task DisposeAsync()
    {
        await _contexto.DisposeAsync();
        await _conexion.DisposeAsync();
    }

    private sealed class OperacionesLineaActaMensajeFijo(string mensaje) : IOperacionesLineaActa
    {
        public Task<ResultadoActa<LineaAplicadaDto>> AgregarAsync(
            int numeroActa,
            Guid idCliente,
            LineaActaSolicitud linea,
            ActorActa actor,
            CancellationToken cancellationToken) =>
            Task.FromResult(ResultadoActa<LineaAplicadaDto>.Invalido(mensaje));

        public Task<ResultadoActa<LineaAplicadaDto>> EditarAsync(
            int numeroActa,
            int lineaId,
            string rowVersionLinea,
            LineaActaSolicitud linea,
            ActorActa actor,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<ResultadoActa<LineaAplicadaDto>> EliminarAsync(
            int numeroActa,
            int lineaId,
            string rowVersionLinea,
            ActorActa actor,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<ResultadoActa<LineaAplicadaDto>> RevisarAsync(
            int numeroActa,
            int lineaId,
            string rowVersionLinea,
            bool aprobado,
            ActorActa actor,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}