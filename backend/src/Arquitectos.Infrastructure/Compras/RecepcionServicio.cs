using Arquitectos.Application.Almacenamiento;
using Arquitectos.Application.Compras;
using Arquitectos.Application.Usuarios;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Infrastructure.Compras;

public sealed class RecepcionServicio : IRecepcionServicio
{
    private readonly ArquitectosDbContext _context;
    private readonly IRutasAlmacenamiento _rutas;

    public RecepcionServicio(ArquitectosDbContext context, IRutasAlmacenamiento rutas)
    {
        _context = context;
        _rutas = rutas;
    }

    public async Task<ResultadoCompra<IReadOnlyList<PendienteRecepcionDto>>> PendientesAsync(
        int usuarioId, CancellationToken cancellationToken)
    {
        var obras = await ObrasPermitidas.IdsAsync(_context, usuarioId, cancellationToken);
        var consulta = _context.OrdenesCompra.AsNoTracking()
            .Where(item => item.Estado == EstadoOrdenCompra.Emitida || item.Estado == EstadoOrdenCompra.RecibidaParcial);
        if (obras is not null)
        {
            consulta = consulta.Where(item => obras.Contains(item.ConstruccionId));
        }

        var filas = await consulta
            .OrderBy(item => item.Fecha)
            .Select(item => new
            {
                item.Id,
                item.Numero,
                Proveedor = item.Proveedor.Nombre,
                Construccion = item.Construccion.Descripcion,
                item.Fecha,
                item.Estado,
                Pedido = item.Detalles.Sum(detalle => detalle.Cantidad),
                Conforme = item.Recepciones.SelectMany(recepcion => recepcion.Detalles).Sum(detalle => (decimal?)detalle.CantidadConforme) ?? 0
            })
            .ToListAsync(cancellationToken);
        var items = filas
            .Where(item => item.Pedido - item.Conforme > 0)
            .Select(item => new PendienteRecepcionDto(
                item.Id,
                OrdenCompraServicio.Texto(item.Numero),
                item.Proveedor,
                item.Construccion,
                item.Fecha,
                item.Estado.ToString(),
                item.Pedido - item.Conforme))
            .ToList();
        return ResultadoCompra<IReadOnlyList<PendienteRecepcionDto>>.Ok(items);
    }

    public async Task<ResultadoCompra<IReadOnlyList<RecepcionDto>>> ListarAsync(
        int ordenId, int usuarioId, CancellationToken cancellationToken)
    {
        var acceso = await PuedeAsync(ordenId, usuarioId, cancellationToken);
        if (acceso is not null)
        {
            return ResultadoCompra<IReadOnlyList<RecepcionDto>>.Prohibido(acceso);
        }

        var filas = await _context.Recepciones.AsNoTracking()
            .Where(item => item.OrdenCompraId == ordenId)
            .Include(item => item.Detalles).ThenInclude(detalle => detalle.Insumo)
            .OrderBy(item => item.FechaRegistro)
            .ToListAsync(cancellationToken);
        return ResultadoCompra<IReadOnlyList<RecepcionDto>>.Ok(filas.Select(Mapear).ToList());
    }

    public Task<ResultadoCompra<RecepcionDto>> RegistrarAsync(
        int ordenId, RecepcionSolicitud solicitud, int usuarioId, Stream? adjunto, string? nombreAdjunto, CancellationToken cancellationToken) =>
        GuardarAsync(ordenId, solicitud, usuarioId, null, adjunto, nombreAdjunto, cancellationToken);

    public Task<ResultadoCompra<RecepcionDto>> AjustarAsync(
        int recepcionId, RecepcionSolicitud solicitud, int usuarioId, CancellationToken cancellationToken) =>
        AjusteInternoAsync(recepcionId, solicitud, usuarioId, cancellationToken);

    public async Task<ResultadoCompra<(byte[] Contenido, string Tipo, string Nombre)>> AdjuntoAsync(
        int id, int usuarioId, CancellationToken cancellationToken)
    {
        var recepcion = await _context.Recepciones.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (recepcion is null)
        {
            return ResultadoCompra<(byte[], string, string)>.NoEncontrado("El soporte no está disponible.");
        }

        var acceso = await PuedeAsync(recepcion.OrdenCompraId, usuarioId, cancellationToken);
        if (acceso is not null)
        {
            return ResultadoCompra<(byte[], string, string)>.Prohibido(acceso);
        }

        if (recepcion.Adjunto is null ||
            !_rutas.TryResolverLectura(recepcion.Adjunto, out var rutaAdjunto) ||
            !File.Exists(rutaAdjunto))
        {
            return ResultadoCompra<(byte[], string, string)>.NoEncontrado("El soporte no está disponible.");
        }

        var bytes = await File.ReadAllBytesAsync(rutaAdjunto, cancellationToken);
        var nombre = Path.GetFileName(rutaAdjunto);
        return ResultadoCompra<(byte[], string, string)>.Ok((bytes, TipoAdjunto(nombre), nombre));
    }

    public async Task<ResultadoCompra<bool>> AdjuntarAsync(
        Guid idCliente, int usuarioId, Stream adjunto, string nombre, CancellationToken cancellationToken)
    {
        var recepcion = await _context.Recepciones.SingleOrDefaultAsync(item => item.IdCliente == idCliente, cancellationToken);
        if (recepcion is null)
        {
            return ResultadoCompra<bool>.NoEncontrado("La recepción no está disponible.");
        }

        if (recepcion.UsuarioId != usuarioId)
        {
            return ResultadoCompra<bool>.Prohibido("No tiene acceso a esta recepción.");
        }

        if (recepcion.Adjunto is not null)
        {
            return ResultadoCompra<bool>.Ok(false);
        }

        var escrito = await EscribirAdjuntoAsync(adjunto, nombre, cancellationToken);
        if (escrito.Error is not null)
        {
            return ResultadoCompra<bool>.Invalido(escrito.Error);
        }

        recepcion.Adjunto = escrito.Ruta;
        await _context.SaveChangesAsync(cancellationToken);
        return ResultadoCompra<bool>.Ok(true);
    }

    private async Task<ResultadoCompra<RecepcionDto>> AjusteInternoAsync(
        int recepcionId, RecepcionSolicitud solicitud, int usuarioId, CancellationToken cancellationToken)
    {
        var original = await _context.Recepciones.AsNoTracking().SingleOrDefaultAsync(item => item.Id == recepcionId, cancellationToken);
        if (original is null)
        {
            return ResultadoCompra<RecepcionDto>.NoEncontrado("La recepción no está disponible.");
        }

        if (string.IsNullOrWhiteSpace(solicitud.Observacion))
        {
            return ResultadoCompra<RecepcionDto>.Invalido("El ajuste requiere una justificación.");
        }

        var tipo = await _context.Usuarios.Where(item => item.Id == usuarioId).Select(item => item.TipoUsuarioId).FirstAsync(cancellationToken);
        if (tipo != PerfilesUsuario.Administrador)
        {
            return ResultadoCompra<RecepcionDto>.Prohibido("Solo el administrador puede corregir una recepción.");
        }

        return await GuardarAsync(original.OrdenCompraId, solicitud, usuarioId, original.Id, null, null, cancellationToken);
    }

    private async Task<ResultadoCompra<RecepcionDto>> GuardarAsync(
        int ordenId,
        RecepcionSolicitud solicitud,
        int usuarioId,
        int? ajustaId,
        Stream? adjunto,
        string? nombreAdjunto,
        CancellationToken cancellationToken)
    {
        var orden = await _context.OrdenesCompra.Include(item => item.Detalles)
            .SingleOrDefaultAsync(item => item.Id == ordenId, cancellationToken);
        if (orden is null)
        {
            return ResultadoCompra<RecepcionDto>.NoEncontrado("La orden de compra no está disponible.");
        }

        var acceso = await PuedeAsync(ordenId, usuarioId, cancellationToken);
        if (acceso is not null)
        {
            return ResultadoCompra<RecepcionDto>.Prohibido(acceso);
        }

        if (solicitud.IdCliente is Guid idCliente)
        {
            var previa = await _context.Recepciones.AsNoTracking()
                .Include(item => item.Detalles).ThenInclude(detalle => detalle.Insumo)
                .SingleOrDefaultAsync(item => item.IdCliente == idCliente, cancellationToken);
            if (previa is not null)
            {
                return previa.UsuarioId == usuarioId && previa.OrdenCompraId == ordenId
                    ? ResultadoCompra<RecepcionDto>.Ok(Mapear(previa))
                    : ResultadoCompra<RecepcionDto>.Conflicto("El identificador de la recepción ya fue usado.");
            }
        }

        if (ajustaId is null && orden.Estado is not (EstadoOrdenCompra.Emitida or EstadoOrdenCompra.RecibidaParcial))
        {
            return ResultadoCompra<RecepcionDto>.Invalido("La orden no está disponible para recibir.");
        }

        if (string.IsNullOrWhiteSpace(solicitud.NumeroSoporte) || solicitud.FechaSoporte == default)
        {
            return ResultadoCompra<RecepcionDto>.Invalido("Debe indicar el número y la fecha del soporte.");
        }

        if (solicitud.Detalles.Count == 0)
        {
            return ResultadoCompra<RecepcionDto>.Invalido("Debe indicar las cantidades recibidas.");
        }

        foreach (var linea in solicitud.Detalles)
        {
            if (linea.CantidadConforme < 0 && ajustaId is null || linea.CantidadRechazada < 0)
            {
                return ResultadoCompra<RecepcionDto>.Invalido("Las cantidades no pueden ser negativas.");
            }

            if (linea.CantidadConforme + linea.CantidadRechazada == 0)
            {
                return ResultadoCompra<RecepcionDto>.Invalido("Cada línea debe tener una cantidad.");
            }

            if (linea.CantidadRechazada > 0 && linea.MotivoRechazo == MotivoRechazoRecepcion.Ninguno)
            {
                return ResultadoCompra<RecepcionDto>.Invalido("Debe indicar el motivo del rechazo.");
            }
        }

        string? ruta = null;
        if (adjunto is not null)
        {
            var escrito = await EscribirAdjuntoAsync(adjunto, nombreAdjunto, cancellationToken);
            if (escrito.Error is not null)
            {
                return ResultadoCompra<RecepcionDto>.Invalido(escrito.Error);
            }

            ruta = escrito.Ruta;
        }

        var recepcion = new Recepcion
        {
            OrdenCompraId = ordenId,
            TipoSoporte = solicitud.TipoSoporte,
            NumeroSoporte = solicitud.NumeroSoporte.Trim(),
            FechaSoporte = solicitud.FechaSoporte,
            Observacion = string.IsNullOrWhiteSpace(solicitud.Observacion) ? null : solicitud.Observacion.Trim(),
            UsuarioId = usuarioId,
            FechaRegistro = DateTime.UtcNow,
            IdCliente = solicitud.IdCliente,
            AjustaRecepcionId = ajustaId,
            Adjunto = ruta
        };
        foreach (var linea in solicitud.Detalles)
        {
            recepcion.Detalles.Add(new RecepcionDetalle
            {
                OrdenCompraDetalleId = linea.OrdenCompraDetalleId,
                InsumoId = linea.InsumoId,
                CantidadConforme = linea.CantidadConforme,
                CantidadRechazada = linea.CantidadRechazada,
                MotivoRechazo = linea.CantidadRechazada > 0 ? linea.MotivoRechazo : MotivoRechazoRecepcion.Ninguno,
                Observacion = string.IsNullOrWhiteSpace(linea.Observacion) ? null : linea.Observacion.Trim()
            });
        }

        _context.Recepciones.Add(recepcion);
        await RecalcularEstadoAsync(orden, recepcion, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        await _context.Entry(recepcion).Collection(item => item.Detalles).Query().Include(detalle => detalle.Insumo).LoadAsync(cancellationToken);
        return ResultadoCompra<RecepcionDto>.Ok(Mapear(recepcion));
    }

    private async Task RecalcularEstadoAsync(OrdenCompra orden, Recepcion nueva, CancellationToken cancellationToken)
    {
        var previas = await _context.RecepcionDetalles.AsNoTracking()
            .Where(item => item.Recepcion.OrdenCompraId == orden.Id && item.OrdenCompraDetalleId != null)
            .Select(item => new { item.OrdenCompraDetalleId, item.CantidadConforme })
            .ToListAsync(cancellationToken);
        var pares = orden.Detalles.Select(detalle =>
        {
            var conforme = previas.Where(item => item.OrdenCompraDetalleId == detalle.Id).Sum(item => item.CantidadConforme)
                + nueva.Detalles.Where(item => item.OrdenCompraDetalleId == detalle.Id).Sum(item => item.CantidadConforme);
            return (detalle.Cantidad, conforme);
        });
        if (orden.Estado is not (EstadoOrdenCompra.Cerrada or EstadoOrdenCompra.Anulada))
        {
            orden.Estado = EstadoRecepcionOrden.EstadoPorRecepcion(pares);
        }
    }

    private async Task<string?> PuedeAsync(int ordenId, int usuarioId, CancellationToken cancellationToken)
    {
        if (await ObrasPermitidas.PuedeVerOrdenAsync(_context, usuarioId, ordenId, cancellationToken))
        {
            return null;
        }

        var existe = await _context.OrdenesCompra.AnyAsync(item => item.Id == ordenId, cancellationToken);
        return existe ? "No tiene acceso a esta obra." : "La orden de compra no está disponible.";
    }

    private async Task<(string? Ruta, string? Error)> EscribirAdjuntoAsync(
        Stream adjunto, string? nombre, CancellationToken cancellationToken)
    {
        if (adjunto.Length > 10_000_000)
        {
            return (null, "El soporte no puede superar 10 MB.");
        }

        string absoluta;
        try
        {
            absoluta = _rutas.NuevoArchivoAdjunto(nombre);
        }
        catch (InvalidOperationException excepcion)
        {
            return (null, excepcion.Message);
        }

        await using var archivo = File.Create(absoluta);
        await adjunto.CopyToAsync(archivo, cancellationToken);
        return (_rutas.Relativa(absoluta), null);
    }

    private static string TipoAdjunto(string nombre) =>
        Path.GetExtension(nombre).ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".png" => "image/png",
            ".webp" => "image/webp",
            ".jpg" or ".jpeg" => "image/jpeg",
            _ => "application/octet-stream"
        };

    private static RecepcionDto Mapear(Recepcion recepcion) =>
        new(
            recepcion.Id,
            recepcion.OrdenCompraId,
            recepcion.TipoSoporte.ToString(),
            recepcion.NumeroSoporte,
            recepcion.FechaSoporte,
            recepcion.Observacion,
            recepcion.IdCliente,
            recepcion.AjustaRecepcionId,
            recepcion.Adjunto is not null,
            recepcion.Detalles.Select(detalle => new LineaRecepcionDto(
                detalle.Id,
                detalle.OrdenCompraDetalleId,
                detalle.InsumoId,
                detalle.Insumo?.Descripcion ?? "",
                detalle.CantidadConforme,
                detalle.CantidadRechazada,
                detalle.MotivoRechazo.ToString(),
                detalle.Observacion)).ToList());
}
