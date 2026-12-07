using Arquitectos.Application.Compras;
using Arquitectos.Application.Dashboard;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Compras;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Infrastructure.Dashboard;

public sealed partial class DashboardServicio
{
    /// <summary>Solo para pruebas: restringe obras como <see cref="ObrasPermitidas"/>.</summary>
    internal int[]? ObrasPermitidasPrueba { get; set; }

    private async Task<IReadOnlyList<AlertaDto>> AlertasComprasAsync(
        FiltroDashboard filtro,
        DateOnly hoy,
        CancellationToken cancellationToken)
    {
        var a11 = await OcEmitidaSinRecepcionAsync(filtro, hoy, cancellationToken);
        var a12 = await RecibidoSinFacturarAsync(filtro, hoy, cancellationToken);
        var a13 = await FacturaSinDecidirAsync(filtro, hoy, cancellationToken);
        var a14 = await ParcialDetenidaAsync(filtro, hoy, cancellationToken);
        var a15 = await RechazoSinReposicionAsync(filtro, hoy, cancellationToken);
        return a11
            .Concat(a12)
            .Concat(a13)
            .Concat(a14)
            .Concat(a15)
            .ToList();
    }

    private IQueryable<OrdenCompra> OrdenesVisibles(FiltroDashboard filtro) =>
        FiltrarOrdenesCompra(_context.OrdenesCompra.AsNoTracking(), filtro);

    private IQueryable<OrdenCompra> FiltrarOrdenesCompra(IQueryable<OrdenCompra> consulta, FiltroDashboard filtro)
    {
        if (filtro.ConstruccionId is > 0)
        {
            consulta = consulta.Where(orden => orden.ConstruccionId == filtro.ConstruccionId);
        }
        else if (ObrasPermitidasPrueba is { Length: > 0 } permitidas)
        {
            consulta = consulta.Where(orden => permitidas.Contains(orden.ConstruccionId));
        }

        return consulta;
    }

    private async Task<IReadOnlyList<AlertaDto>> OcEmitidaSinRecepcionAsync(
        FiltroDashboard filtro,
        DateOnly hoy,
        CancellationToken cancellationToken)
    {
        var candidatas = await OrdenesVisibles(filtro)
            .Where(orden => orden.Estado == EstadoOrdenCompra.Emitida)
            .Where(orden => !orden.Recepciones.Any())
            .Select(orden => new
            {
                orden.Id,
                orden.Numero,
                orden.ConstruccionId,
                Construccion = orden.Construccion.Descripcion,
                Proveedor = orden.Proveedor.Nombre,
                orden.FechaEntrega,
                orden.EmitidaEn,
                Subtotal = orden.Detalles.Sum(detalle => detalle.Subtotal)
            })
            .ToListAsync(cancellationToken);
        var entradas = candidatas.Select(orden => new OcEmitidaSinRecepcion(
            orden.Id,
            orden.Numero,
            orden.ConstruccionId,
            orden.Construccion,
            orden.Proveedor,
            orden.Subtotal,
            orden.FechaEntrega,
            orden.EmitidaEn is { } emitida
                ? ZonaHorariaDashboard.FechaLocal(emitida, _zona)
                : null)).ToList();
        return ReglasAlertasCompras.OcEmitidaSinRecepcion(entradas, hoy, _opciones);
    }

    private async Task<IReadOnlyList<AlertaDto>> RecibidoSinFacturarAsync(
        FiltroDashboard filtro,
        DateOnly hoy,
        CancellationToken cancellationToken)
    {
        var baseQuery = _context.RecepcionDetalles.AsNoTracking()
            .Where(detalle => detalle.CantidadConforme > 0 && detalle.OrdenCompraDetalleId != null)
            .Where(detalle => detalle.Recepcion.OrdenCompra.Estado != EstadoOrdenCompra.Anulada);
        if (filtro.ConstruccionId is > 0)
        {
            baseQuery = baseQuery.Where(detalle => detalle.OrdenCompraDetalle!.ConstruccionId == filtro.ConstruccionId);
        }
        else if (ObrasPermitidasPrueba is { Length: > 0 } permitidas)
        {
            baseQuery = baseQuery.Where(detalle => permitidas.Contains(detalle.OrdenCompraDetalle!.ConstruccionId));
        }

        var agrupado = await baseQuery
            .GroupBy(detalle => detalle.OrdenCompraDetalleId!.Value)
            .Select(grupo => new
            {
                DetalleId = grupo.Key,
                Conforme = grupo.Sum(item => item.CantidadConforme),
                FechaSoporte = grupo.Min(item => item.Recepcion.FechaSoporte)
            })
            .ToListAsync(cancellationToken);
        if (agrupado.Count == 0)
        {
            return [];
        }

        var detalleIds = agrupado.Select(item => item.DetalleId).ToList();
        var facturado = await FacturadoOrdenCompraConsulta.CantidadesNetasPorDetalleAsync(
            _context, detalleIds, null, cancellationToken);
        var pendientes = agrupado
            .Select(item =>
            {
                var cantidad = Math.Max(0, item.Conforme - facturado.GetValueOrDefault(item.DetalleId));
                return (item.DetalleId, item.FechaSoporte, cantidad);
            })
            .Where(item => item.cantidad > 0)
            .ToList();
        if (pendientes.Count == 0)
        {
            return [];
        }

        var idsPendientes = pendientes.Select(item => item.DetalleId).ToList();
        var meta = await _context.OrdenCompraDetalles.AsNoTracking()
            .Where(detalle => idsPendientes.Contains(detalle.Id))
            .Select(detalle => new
            {
                detalle.Id,
                detalle.OrdenCompraId,
                detalle.OrdenCompra.Numero,
                detalle.ConstruccionId,
                Construccion = detalle.Construccion.Descripcion,
                Insumo = detalle.Insumo.Descripcion,
                detalle.PrecioPactado
            })
            .ToDictionaryAsync(item => item.Id, cancellationToken);
        var lineas = pendientes
            .Where(item => meta.ContainsKey(item.DetalleId))
            .Select(item =>
            {
                var datos = meta[item.DetalleId];
                return new LineaRecibidoSinFacturar(
                    datos.OrdenCompraId,
                    datos.Numero,
                    datos.ConstruccionId,
                    datos.Construccion,
                    item.DetalleId,
                    datos.Insumo,
                    item.cantidad,
                    datos.PrecioPactado,
                    item.FechaSoporte);
            })
            .ToList();
        return ReglasAlertasCompras.RecibidoSinFacturar(lineas, hoy, _opciones);
    }

    private async Task<IReadOnlyList<AlertaDto>> FacturaSinDecidirAsync(
        FiltroDashboard filtro,
        DateOnly hoy,
        CancellationToken cancellationToken)
    {
        var consulta = _context.Facturas.AsNoTracking()
            .Where(factura =>
                factura.Estado == EstadoConciliacionFactura.ConDiferencias
                || (factura.Estado == EstadoConciliacionFactura.Rechazada
                    && factura.SoporteRechazo == SoporteRechazo.Pendiente));
        if (filtro.ConstruccionId is > 0)
        {
            consulta = consulta.Where(factura =>
                factura.Detalles.Any(detalle => detalle.ConstruccionId == filtro.ConstruccionId));
        }
        else if (ObrasPermitidasPrueba is { Length: > 0 } permitidas)
        {
            consulta = consulta.Where(factura =>
                factura.Detalles.Any(detalle => permitidas.Contains(detalle.ConstruccionId)));
        }

        var facturas = await consulta
            .Select(factura => new
            {
                factura.Id,
                factura.Numero,
                factura.Estado,
                factura.SoporteRechazo,
                factura.FechaRegistro,
                factura.AprobadaEn,
                factura.Subtotal,
                factura.Iva,
                factura.Total,
                ConstruccionId = factura.Detalles.Select(detalle => detalle.ConstruccionId).First(),
                Construccion = factura.Detalles.Select(detalle => detalle.Construccion.Descripcion).First(),
                Detalles = factura.Detalles.Select(detalle => new
                {
                    detalle.Cantidad,
                    detalle.DiferenciaPrecio,
                    detalle.DiferenciaCantidad,
                    detalle.Precio,
                    detalle.Subtotal,
                    detalle.ResultadoCruce,
                    PrecioPactado = detalle.OrdenCompraDetalle != null ? detalle.OrdenCompraDetalle.PrecioPactado : 0m
                }).ToList()
            })
            .ToListAsync(cancellationToken);

        var entradas = new List<FacturaPendienteDecision>();
        foreach (var factura in facturas)
        {
            var rechazadaPendiente = factura.Estado == EstadoConciliacionFactura.Rechazada;
            var fechaReferencia = rechazadaPendiente && factura.AprobadaEn is { } rechazo
                ? ZonaHorariaDashboard.FechaLocal(rechazo, _zona)
                : ZonaHorariaDashboard.FechaLocal(factura.FechaRegistro, _zona);
            var lineasDiferencia = factura.Detalles.Select(detalle => new LineaDiferenciaAprobacion(
                detalle.Cantidad,
                detalle.DiferenciaPrecio,
                detalle.DiferenciaCantidad,
                detalle.PrecioPactado,
                detalle.ResultadoCruce,
                detalle.Precio,
                detalle.Subtotal));
            var impacto = rechazadaPendiente
                ? factura.Total
                : DiferenciaAprobacionFactura.Calcular(lineasDiferencia, factura.Subtotal, factura.Iva, factura.Total);
            entradas.Add(new FacturaPendienteDecision(
                factura.Id,
                factura.Numero,
                factura.ConstruccionId,
                factura.Construccion,
                rechazadaPendiente,
                fechaReferencia,
                impacto));
        }

        return ReglasAlertasCompras.FacturaSinDecidir(entradas, hoy, _opciones);
    }

    private async Task<IReadOnlyList<AlertaDto>> ParcialDetenidaAsync(
        FiltroDashboard filtro,
        DateOnly hoy,
        CancellationToken cancellationToken)
    {
        var ordenes = await OrdenesVisibles(filtro)
            .Where(orden => orden.Estado == EstadoOrdenCompra.RecibidaParcial && orden.Recepciones.Any())
            .Select(orden => new
            {
                orden.Id,
                orden.Numero,
                orden.ConstruccionId,
                Construccion = orden.Construccion.Descripcion,
                UltimaRecepcion = orden.Recepciones.Max(recepcion => recepcion.FechaSoporte),
                Detalles = orden.Detalles.Select(detalle => new
                {
                    detalle.Id,
                    detalle.Cantidad,
                    detalle.PrecioPactado
                }).ToList()
            })
            .ToListAsync(cancellationToken);
        if (ordenes.Count == 0)
        {
            return [];
        }

        var detalleIds = ordenes.SelectMany(orden => orden.Detalles.Select(detalle => detalle.Id)).ToList();
        var conformePorDetalle = await _context.RecepcionDetalles.AsNoTracking()
            .Where(detalle => detalle.OrdenCompraDetalleId != null && detalleIds.Contains(detalle.OrdenCompraDetalleId.Value))
            .GroupBy(detalle => detalle.OrdenCompraDetalleId!.Value)
            .Select(grupo => new { Id = grupo.Key, Cantidad = grupo.Sum(item => item.CantidadConforme) })
            .ToDictionaryAsync(item => item.Id, item => item.Cantidad, cancellationToken);

        var entradas = new List<OcParcialDetenida>();
        foreach (var orden in ordenes)
        {
            decimal saldo = 0;
            foreach (var detalle in orden.Detalles)
            {
                var recibido = conformePorDetalle.GetValueOrDefault(detalle.Id);
                saldo += detalle.PrecioPactado * Math.Max(0, detalle.Cantidad - recibido);
            }

            if (saldo > 0)
            {
                entradas.Add(new OcParcialDetenida(
                    orden.Id,
                    orden.Numero,
                    orden.ConstruccionId,
                    orden.Construccion,
                    orden.UltimaRecepcion,
                    saldo));
            }
        }

        return ReglasAlertasCompras.ParcialDetenida(entradas, hoy, _opciones);
    }

    private async Task<IReadOnlyList<AlertaDto>> RechazoSinReposicionAsync(
        FiltroDashboard filtro,
        DateOnly hoy,
        CancellationToken cancellationToken)
    {
        var consulta = _context.RecepcionDetalles.AsNoTracking()
            .Where(detalle => detalle.CantidadRechazada > 0 && detalle.OrdenCompraDetalleId != null)
            .Where(detalle => detalle.Recepcion.OrdenCompra.Estado != EstadoOrdenCompra.Anulada);
        if (filtro.ConstruccionId is > 0)
        {
            consulta = consulta.Where(detalle => detalle.OrdenCompraDetalle!.ConstruccionId == filtro.ConstruccionId);
        }
        else if (ObrasPermitidasPrueba is { Length: > 0 } permitidas)
        {
            consulta = consulta.Where(detalle => permitidas.Contains(detalle.OrdenCompraDetalle!.ConstruccionId));
        }

        var rechazos = await consulta
            .Select(detalle => new
            {
                detalle.OrdenCompraDetalleId,
                detalle.CantidadRechazada,
                detalle.Recepcion.FechaSoporte,
                detalle.Recepcion.FechaRegistro,
                detalle.Recepcion.OrdenCompraId,
                detalle.Recepcion.OrdenCompra.Numero,
                detalle.Recepcion.OrdenCompra.ConstruccionId,
                Construccion = detalle.Recepcion.OrdenCompra.Construccion.Descripcion,
                Insumo = detalle.Insumo.Descripcion,
                PrecioPactado = detalle.OrdenCompraDetalle!.PrecioPactado,
                ModificadaEn = detalle.Recepcion.OrdenCompra.ModificadaEn,
                TieneRecepcionPosterior = detalle.Recepcion.OrdenCompra.Recepciones.Any(recepcion =>
                    recepcion.Detalles.Any(linea =>
                        linea.OrdenCompraDetalleId == detalle.OrdenCompraDetalleId
                        && (recepcion.FechaSoporte > detalle.Recepcion.FechaSoporte
                            || (recepcion.FechaSoporte == detalle.Recepcion.FechaSoporte
                                && recepcion.FechaRegistro > detalle.Recepcion.FechaRegistro))))
            })
            .ToListAsync(cancellationToken);

        var entradas = rechazos.Select(item => new LineaRechazoSinReposicion(
            item.OrdenCompraId,
            item.Numero,
            item.ConstruccionId,
            item.Construccion,
            item.Insumo,
            item.CantidadRechazada,
            item.PrecioPactado,
            item.FechaSoporte,
            item.TieneRecepcionPosterior
            || (item.ModificadaEn is { } modificado && modificado > item.FechaRegistro))).ToList();
        return ReglasAlertasCompras.RechazoSinReposicion(entradas, hoy, _opciones);
    }
}