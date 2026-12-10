using System.Text.Json;
using Arquitectos.Application;
using Arquitectos.Application.Movil;
using Arquitectos.Application.Usuarios;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Infrastructure.Movil;

public sealed class OperacionesRechazadasMovilServicio : IOperacionesRechazadasMovil
{
    private static readonly string[] EstadosListables = ["Rechazada", "Conflicto"];

    private readonly ArquitectosDbContext _context;
    private readonly TimeProvider _reloj;

    public OperacionesRechazadasMovilServicio(ArquitectosDbContext context, TimeProvider reloj)
    {
        _context = context;
        _reloj = reloj;
    }

    public async Task<ResultadoRechazoMovil<PaginaOperacionesRechazadasDto>> ListarAsync(
        FiltroOperacionesRechazadasMovil filtro,
        CancellationToken cancellationToken)
    {
        var (pagina, tamano) = Paginacion.Normalizar(filtro.Pagina, filtro.Tamano);
        var consulta = ConsultaBase(filtro);

        var total = await consulta.CountAsync(cancellationToken);
        var filas = await consulta
            .OrderByDescending(item => item.RecibidaEn)
            .Skip((pagina - 1) * tamano)
            .Take(tamano)
            .Select(item => new
            {
                item.IdOperacion,
                item.RecibidaEn,
                item.UsuarioId,
                UsuarioNombre = item.Usuario.Nombre,
                Perfil = item.Usuario.TipoUsuario.Nombre,
                TipoUsuarioId = item.Usuario.TipoUsuarioId,
                item.DispositivoId,
                DispositivoNombre = item.Dispositivo.Nombre,
                item.Tipo,
                item.NumeroActa,
                item.OrdenCompraId,
                item.Estado,
                item.Mensaje,
                item.SolicitudJson,
                item.AtendidaEn,
                AtendidaPorNombre = item.AtendidaPor != null ? item.AtendidaPor.Nombre : null,
                item.NotaAtencion
            })
            .ToListAsync(cancellationToken);

        var items = filas.Select(fila => new OperacionRechazadaDto(
            fila.IdOperacion,
            fila.RecibidaEn,
            fila.UsuarioId,
            fila.UsuarioNombre,
            fila.Perfil,
            fila.DispositivoId,
            fila.DispositivoNombre,
            fila.Tipo,
            fila.NumeroActa,
            fila.OrdenCompraId,
            fila.Estado,
            fila.Mensaje,
            LeerContenido(fila.SolicitudJson, fila.TipoUsuarioId),
            fila.AtendidaEn,
            fila.AtendidaPorNombre,
            fila.NotaAtencion)).ToList();

        return ResultadoRechazoMovil<PaginaOperacionesRechazadasDto>.Ok(
            new PaginaOperacionesRechazadasDto(items, total, pagina, tamano));
    }

    public async Task<ResultadoRechazoMovil<OperacionRechazadaDto>> AtenderAsync(
        Guid idOperacion,
        AtenderOperacionRechazadaSolicitud solicitud,
        int administradorId,
        CancellationToken cancellationToken)
    {
        var operacion = await _context.OperacionesMovil
            .Include(item => item.Usuario).ThenInclude(usuario => usuario.TipoUsuario)
            .Include(item => item.Dispositivo)
            .Include(item => item.AtendidaPor)
            .FirstOrDefaultAsync(item => item.IdOperacion == idOperacion, cancellationToken);

        if (operacion is null || !EstadosListables.Contains(operacion.Estado))
        {
            return ResultadoRechazoMovil<OperacionRechazadaDto>.NoEncontrado("La operación no está en la lista de rechazos.");
        }

        if (operacion.AtendidaEn is not null)
        {
            return ResultadoRechazoMovil<OperacionRechazadaDto>.YaAtendida("La operación ya fue marcada como atendida.");
        }

        var ahora = _reloj.GetUtcNow().UtcDateTime;
        operacion.AtendidaPorId = administradorId;
        operacion.AtendidaEn = ahora;
        operacion.NotaAtencion = solicitud.Nota.Trim();
        await _context.SaveChangesAsync(cancellationToken);

        await _context.Entry(operacion).Reference(item => item.AtendidaPor).LoadAsync(cancellationToken);

        return ResultadoRechazoMovil<OperacionRechazadaDto>.Ok(Map(operacion));
    }

    private IQueryable<OperacionMovil> ConsultaBase(FiltroOperacionesRechazadasMovil filtro)
    {
        var consulta = _context.OperacionesMovil.AsNoTracking()
            .Where(item => EstadosListables.Contains(item.Estado));

        if (filtro.Desde is DateOnly desde)
        {
            var inicio = desde.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            consulta = consulta.Where(item => item.RecibidaEn >= inicio);
        }

        if (filtro.Hasta is DateOnly hasta)
        {
            var fin = hasta.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            consulta = consulta.Where(item => item.RecibidaEn < fin);
        }

        if (filtro.UsuarioId is int usuarioId)
        {
            consulta = consulta.Where(item => item.UsuarioId == usuarioId);
        }

        if (!string.IsNullOrWhiteSpace(filtro.Tipo))
        {
            var tipo = filtro.Tipo.Trim();
            consulta = consulta.Where(item => item.Tipo == tipo);
        }

        consulta = filtro.Atendidas switch
        {
            true => consulta.Where(item => item.AtendidaEn != null),
            false => consulta.Where(item => item.AtendidaEn == null),
            _ => consulta
        };

        return consulta;
    }

    private static OperacionRechazadaDto Map(OperacionMovil operacion) =>
        new(
            operacion.IdOperacion,
            operacion.RecibidaEn,
            operacion.UsuarioId,
            operacion.Usuario.Nombre,
            operacion.Usuario.TipoUsuario.Nombre,
            operacion.DispositivoId,
            operacion.Dispositivo.Nombre,
            operacion.Tipo,
            operacion.NumeroActa,
            operacion.OrdenCompraId,
            operacion.Estado,
            operacion.Mensaje,
            LeerContenido(operacion.SolicitudJson, operacion.Usuario.TipoUsuarioId),
            operacion.AtendidaEn,
            operacion.AtendidaPor?.Nombre,
            operacion.NotaAtencion);

    internal static ContenidoOperacionRechazadaDto LeerContenido(string? solicitudJson, int tipoUsuarioId)
    {
        if (string.IsNullOrWhiteSpace(solicitudJson))
        {
            return new ContenidoOperacionRechazadaDto(null, null, null, null, null, null, null, null);
        }

        var operacion = JsonSerializer.Deserialize<OperacionMovilSolicitud>(solicitudJson, JsonPaquete.Opciones);
        if (operacion?.Recepcion is not null)
        {
            var lineas = operacion.Recepcion.Lineas
                .Select(linea => new LineaRecepcionRechazadaDto(
                    linea.InsumoId,
                    linea.CantidadConforme,
                    linea.CantidadRechazada,
                    linea.Observacion))
                .ToList();
            return new ContenidoOperacionRechazadaDto(null, null, null, null, null, null, null, lineas);
        }

        if (operacion?.Linea is not null)
        {
            var linea = operacion.Linea;
            var mostrarPrecio = tipoUsuarioId != PerfilesUsuario.Almacenista;
            return new ContenidoOperacionRechazadaDto(
                linea.Descripcion,
                linea.Cantidad,
                mostrarPrecio ? linea.Precio : null,
                linea.JustificacionPrecio,
                linea.PresupuestoItemId,
                linea.NoPresupuestado,
                linea.MotivoNoPresupuestado,
                null);
        }

        return new ContenidoOperacionRechazadaDto(null, null, null, null, null, null, null, null);
    }
}