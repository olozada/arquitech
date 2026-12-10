using System.Text.Json;
using Arquitectos.Application;
using Arquitectos.Application.Dashboard;
using Arquitectos.Application.Movil;
using Arquitectos.Application.Usuarios;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Arquitectos.Infrastructure.Movil;

public sealed class OperacionesRechazadasMovilServicio : IOperacionesRechazadasMovil
{
    private static readonly string[] EstadosListables = ["Rechazada", "Conflicto"];

    private readonly ArquitectosDbContext _context;
    private readonly TimeProvider _reloj;
    private readonly TimeZoneInfo _zona;

    public OperacionesRechazadasMovilServicio(
        ArquitectosDbContext context,
        TimeProvider reloj,
        IOptions<OpcionesDashboard> opcionesDashboard)
    {
        _context = context;
        _reloj = reloj;
        _zona = ZonaHorariaDashboard.Resolver(opcionesDashboard.Value.ZonaHoraria);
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

        var contenidos = filas
            .Select(fila => LeerContenido(fila.SolicitudJson, fila.TipoUsuarioId))
            .ToList();
        var (nombresInsumos, descripcionesItems) = await CargarNombresContenidoAsync(contenidos, cancellationToken);

        var items = filas.Select((fila, indice) => new OperacionRechazadaDto(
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
            EnriquecerContenido(contenidos[indice], nombresInsumos, descripcionesItems),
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
        var nota = solicitud.Nota.Trim();
        var ahora = _reloj.GetUtcNow().UtcDateTime;
        var filas = await _context.OperacionesMovil
            .Where(item => item.IdOperacion == idOperacion
                && item.AtendidaEn == null
                && EstadosListables.Contains(item.Estado))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(item => item.AtendidaPorId, administradorId)
                    .SetProperty(item => item.AtendidaEn, ahora)
                    .SetProperty(item => item.NotaAtencion, nota),
                cancellationToken);

        if (filas == 1)
        {
            var operacion = await _context.OperacionesMovil
                .Include(item => item.Usuario).ThenInclude(usuario => usuario.TipoUsuario)
                .Include(item => item.Dispositivo)
                .Include(item => item.AtendidaPor)
                .AsNoTracking()
                .SingleAsync(item => item.IdOperacion == idOperacion, cancellationToken);
            return ResultadoRechazoMovil<OperacionRechazadaDto>.Ok(await MapEnriquecidoAsync(operacion, cancellationToken));
        }

        var existe = await _context.OperacionesMovil.AsNoTracking()
            .AnyAsync(item => item.IdOperacion == idOperacion && EstadosListables.Contains(item.Estado), cancellationToken);
        return !existe
            ? ResultadoRechazoMovil<OperacionRechazadaDto>.NoEncontrado("La operación no está en la lista de rechazos.")
            : ResultadoRechazoMovil<OperacionRechazadaDto>.YaAtendida("La operación ya fue marcada como atendida.");
    }

    private IQueryable<OperacionMovil> ConsultaBase(FiltroOperacionesRechazadasMovil filtro)
    {
        var consulta = _context.OperacionesMovil.AsNoTracking()
            .Where(item => EstadosListables.Contains(item.Estado));

        if (filtro.Desde is DateOnly desde)
        {
            var inicio = ZonaHorariaDashboard.InicioDiaUtc(desde, _zona);
            consulta = consulta.Where(item => item.RecibidaEn >= inicio);
        }

        if (filtro.Hasta is DateOnly hasta)
        {
            var fin = ZonaHorariaDashboard.FinDiaUtcExclusivo(hasta, _zona);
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

    private async Task<OperacionRechazadaDto> MapEnriquecidoAsync(
        OperacionMovil operacion,
        CancellationToken cancellationToken)
    {
        var contenido = LeerContenido(operacion.SolicitudJson, operacion.Usuario.TipoUsuarioId);
        var (nombresInsumos, descripcionesItems) = await CargarNombresContenidoAsync([contenido], cancellationToken);
        return Map(operacion, EnriquecerContenido(contenido, nombresInsumos, descripcionesItems));
    }

    private static OperacionRechazadaDto Map(
        OperacionMovil operacion,
        ContenidoOperacionRechazadaDto contenido) =>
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
            contenido,
            operacion.AtendidaEn,
            operacion.AtendidaPor?.Nombre,
            operacion.NotaAtencion);

    private async Task<(
        IReadOnlyDictionary<int, string> Insumos,
        IReadOnlyDictionary<int, string> ItemsPresupuesto)> CargarNombresContenidoAsync(
        IReadOnlyList<ContenidoOperacionRechazadaDto> contenidos,
        CancellationToken cancellationToken)
    {
        var idsInsumos = new HashSet<int>();
        var idsItems = new HashSet<int>();
        foreach (var contenido in contenidos)
        {
            AgregarIds(contenido, idsInsumos, idsItems);
        }

        var insumos = idsInsumos.Count == 0
            ? new Dictionary<int, string>()
            : await _context.Insumos.AsNoTracking()
                .Where(item => idsInsumos.Contains(item.Id))
                .Select(item => new { item.Id, item.Descripcion })
                .ToDictionaryAsync(item => item.Id, item => item.Descripcion, cancellationToken);

        var items = idsItems.Count == 0
            ? new Dictionary<int, string>()
            : await _context.Set<PresupuestoItem>().AsNoTracking()
                .Where(item => idsItems.Contains(item.Id))
                .Select(item => new { item.Id, item.Descripcion })
                .ToDictionaryAsync(item => item.Id, item => item.Descripcion, cancellationToken);

        return (insumos, items);
    }

    private static void AgregarIds(
        ContenidoOperacionRechazadaDto contenido,
        ISet<int> idsInsumos,
        ISet<int> idsItems)
    {
        if (contenido.LineasRecepcion is not null)
        {
            foreach (var linea in contenido.LineasRecepcion)
            {
                idsInsumos.Add(linea.InsumoId);
            }
        }

        if (contenido.PresupuestoItemId is int itemId)
        {
            idsItems.Add(itemId);
        }
    }

    private static ContenidoOperacionRechazadaDto EnriquecerContenido(
        ContenidoOperacionRechazadaDto contenido,
        IReadOnlyDictionary<int, string> nombresInsumos,
        IReadOnlyDictionary<int, string> descripcionesItems)
    {
        IReadOnlyList<LineaRecepcionRechazadaDto>? lineas = contenido.LineasRecepcion;
        if (lineas is { Count: > 0 })
        {
            lineas = lineas
                .Select(linea => linea with
                {
                    InsumoNombre = nombresInsumos.GetValueOrDefault(linea.InsumoId)
                })
                .ToList();
        }

        string? descripcionItem = contenido.ItemPresupuestoDescripcion;
        if (contenido.PresupuestoItemId is int itemId
            && descripcionesItems.TryGetValue(itemId, out var descripcion))
        {
            descripcionItem = descripcion;
        }

        if (lineas == contenido.LineasRecepcion && descripcionItem == contenido.ItemPresupuestoDescripcion)
        {
            return contenido;
        }

        return contenido with
        {
            LineasRecepcion = lineas,
            ItemPresupuestoDescripcion = descripcionItem
        };
    }

    internal static ContenidoOperacionRechazadaDto LeerContenido(string? solicitudJson, int tipoUsuarioId)
    {
        if (string.IsNullOrWhiteSpace(solicitudJson))
        {
            return new ContenidoOperacionRechazadaDto(null, null, null, null, null, null, null, null, null);
        }

        var operacion = JsonSerializer.Deserialize<OperacionMovilSolicitud>(solicitudJson, JsonPaquete.Opciones);
        if (operacion?.Recepcion is not null)
        {
            var lineas = operacion.Recepcion.Lineas
                .Select(linea => new LineaRecepcionRechazadaDto(
                    linea.InsumoId,
                    null,
                    linea.CantidadConforme,
                    linea.CantidadRechazada,
                    linea.Observacion))
                .ToList();
            return new ContenidoOperacionRechazadaDto(null, null, null, null, null, null, null, null, lineas);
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
                null,
                linea.NoPresupuestado,
                linea.MotivoNoPresupuestado,
                null);
        }

        return new ContenidoOperacionRechazadaDto(null, null, null, null, null, null, null, null, null);
    }
}