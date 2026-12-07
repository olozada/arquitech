using System.Text.Json;
using Arquitectos.Application.Auditoria;
using Arquitectos.Application.Facturas;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Auditoria;
using Arquitectos.Infrastructure.Compras;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Infrastructure.Facturas;

public sealed class NotaCreditoServicio : INotaCreditoServicio
{
    private readonly ArquitectosDbContext _context;
    private readonly IFacturaServicio _facturas;
    private readonly IAuditoria _auditoria;

    public NotaCreditoServicio(ArquitectosDbContext context, IFacturaServicio facturas, IAuditoria? auditoria = null)
    {
        _context = context;
        _facturas = facturas;
        _auditoria = auditoria ?? new AuditoriaServicio(context, new HttpContextAccessor());
    }

    public async Task<ResultadoFactura<IReadOnlyList<NotaCreditoDto>>> ListarAsync(
        int facturaId, CancellationToken cancellationToken)
    {
        if (!await _context.Facturas.AnyAsync(item => item.Id == facturaId, cancellationToken))
        {
            return ResultadoFactura<IReadOnlyList<NotaCreditoDto>>.NoEncontrado(CrearFacturaValidador.MensajeNoDisponible);
        }

        var notas = await _context.NotasCredito.AsNoTracking()
            .Include(item => item.Detalles)
            .Where(item => item.FacturaId == facturaId)
            .OrderByDescending(item => item.FechaRegistro)
            .ToListAsync(cancellationToken);
        return ResultadoFactura<IReadOnlyList<NotaCreditoDto>>.Ok(notas.Select(Mapear).ToList());
    }

    public async Task<ResultadoFactura<NotaCreditoDto>> RegistrarAsync(
        int facturaId,
        RegistrarNotaCreditoSolicitud solicitud,
        int usuarioId,
        CancellationToken cancellationToken)
    {
        var factura = await _context.Facturas
            .Include(item => item.Detalles)
            .Include(item => item.OrdenesCompra)
            .Include(item => item.NotasCredito).ThenInclude(item => item.Detalles)
            .SingleOrDefaultAsync(item => item.Id == facturaId, cancellationToken);
        if (factura is null)
        {
            return ResultadoFactura<NotaCreditoDto>.NoEncontrado(CrearFacturaValidador.MensajeNoDisponible);
        }

        if (factura.Estado is not (EstadoConciliacionFactura.Rechazada or EstadoConciliacionFactura.Aprobada
            or EstadoConciliacionFactura.Conciliada or EstadoConciliacionFactura.ConDiferencias))
        {
            return ResultadoFactura<NotaCreditoDto>.Invalido("Solo se registra nota crédito sobre facturas rechazadas o ya conciliadas.");
        }

        if (factura.SoporteRechazo is SoporteRechazo.NotaCreditoTotal or SoporteRechazo.Reemplazada)
        {
            return ResultadoFactura<NotaCreditoDto>.Invalido("Esta factura ya tiene soporte de rechazo cerrado.");
        }

        if (string.IsNullOrWhiteSpace(solicitud.Numero))
        {
            return ResultadoFactura<NotaCreditoDto>.Invalido("Indique el número de la nota crédito.");
        }

        var numero = solicitud.Numero.Trim();
        if (await _context.NotasCredito.AnyAsync(
            item => item.ProveedorId == factura.ProveedorId && item.Numero == numero, cancellationToken))
        {
            return ResultadoFactura<NotaCreditoDto>.Conflicto("Ya existe una nota crédito con ese número para el proveedor.");
        }

        if (!string.IsNullOrWhiteSpace(solicitud.Cufe)
            && await _context.NotasCredito.AnyAsync(item => item.Cufe == solicitud.Cufe, cancellationToken))
        {
            return ResultadoFactura<NotaCreditoDto>.Conflicto("Ya existe una nota crédito con ese CUFE.");
        }

        var notasPrevias = factura.NotasCredito.SelectMany(item => item.Detalles)
            .GroupBy(item => item.FacturaDetalleId)
            .ToDictionary(grupo => grupo.Key, grupo => (Cantidad: grupo.Sum(x => x.Cantidad), Valor: grupo.Sum(x => x.Valor)));
        var detallePorId = factura.Detalles.ToDictionary(item => item.Id);
        foreach (var linea in solicitud.Detalles)
        {
            if (!detallePorId.TryGetValue(linea.FacturaDetalleId, out var detalle))
            {
                return ResultadoFactura<NotaCreditoDto>.Invalido("Hay líneas que no pertenecen a la factura.");
            }

            if (linea.Cantidad < 0 || linea.Valor < 0)
            {
                return ResultadoFactura<NotaCreditoDto>.Invalido("Cantidad y valor de la nota deben ser cero o positivos.");
            }

            notasPrevias.TryGetValue(linea.FacturaDetalleId, out var previo);
            if (previo.Cantidad + linea.Cantidad > detalle.Cantidad + 0.0001m)
            {
                return ResultadoFactura<NotaCreditoDto>.Invalido("La nota supera la cantidad facturada en una línea.");
            }

            var valorMaximo = SubtotalLinea(detalle);
            if (previo.Valor + linea.Valor > valorMaximo + 0.01m)
            {
                return ResultadoFactura<NotaCreditoDto>.Invalido("La nota supera el valor facturado en una línea.");
            }
        }

        var (_, redondeo) = await LecturaParametrosCompras.ToleranciasAsync(_context, cancellationToken);
        var totalFactura = factura.Total > 0
            ? factura.Total
            : factura.Detalles.Sum(SubtotalLinea) + factura.Iva;
        var acumuladoNotas = factura.NotasCredito.Sum(item => item.Total) + solicitud.Total;
        var esTotal = Math.Abs(acumuladoNotas - totalFactura) <= redondeo
            && solicitud.Detalles.Sum(item => item.Cantidad) >= factura.Detalles.Sum(item => item.Cantidad) - 0.0001m;

        var nota = new NotaCredito
        {
            FacturaId = factura.Id,
            ProveedorId = factura.ProveedorId,
            Numero = numero,
            Fecha = solicitud.Fecha,
            Cufe = string.IsNullOrWhiteSpace(solicitud.Cufe) ? null : solicitud.Cufe.Trim(),
            Origen = solicitud.Origen,
            Subtotal = solicitud.Subtotal,
            Iva = solicitud.Iva,
            Total = solicitud.Total,
            FechaRegistro = DateTime.UtcNow,
            UsuarioRegistroId = usuarioId,
            Detalles = solicitud.Detalles.Select(item => new NotaCreditoDetalle
            {
                FacturaDetalleId = item.FacturaDetalleId,
                Cantidad = decimal.Round(item.Cantidad, 4, MidpointRounding.AwayFromZero),
                Valor = decimal.Round(item.Valor, 2, MidpointRounding.AwayFromZero)
            }).ToList()
        };
        _context.NotasCredito.Add(nota);
        factura.UsuarioRegistroId = usuarioId;

        if (esTotal)
        {
            if (factura.Estado == EstadoConciliacionFactura.Rechazada)
            {
                factura.SoporteRechazo = SoporteRechazo.NotaCreditoTotal;
            }
        }
        else
        {
            var notasLinea = factura.NotasCredito.SelectMany(item => item.Detalles).Concat(nota.Detalles)
                .GroupBy(item => item.FacturaDetalleId)
                .ToDictionary(
                    grupo => grupo.Key,
                    grupo => (Cantidad: grupo.Sum(x => x.Cantidad), Valor: grupo.Sum(x => x.Valor)));
            var lineasNetas = factura.Detalles.Select(detalle =>
            {
                notasLinea.TryGetValue(detalle.Id, out var descuento);
                var cantidad = Math.Max(0, detalle.Cantidad - descuento.Cantidad);
                var subtotalLinea = Math.Max(0, SubtotalLinea(detalle) - descuento.Valor);
                var precio = cantidad > 0
                    ? decimal.Round(subtotalLinea / cantidad, 2, MidpointRounding.AwayFromZero)
                    : 0;
                return new FacturaCruceEjecutor.LineaNeta(detalle.Id, cantidad, precio);
            }).ToList();
            var ivaNeto = Math.Max(0, factura.Iva - factura.NotasCredito.Sum(item => item.Iva) - nota.Iva);
            var subtotalNeto = lineasNetas.Sum(item =>
                decimal.Round(item.Cantidad * item.Precio, 2, MidpointRounding.AwayFromZero));
            var totalNeto = subtotalNeto + ivaNeto;
            await FacturaCruceEjecutor.EjecutarAsync(
                _context,
                factura,
                lineasNetas,
                cancellationToken,
                subtotalNeto,
                ivaNeto,
                totalNeto);
        }

        await _auditoria.RegistrarAsync(
            "Factura",
            factura.Id.ToString(),
            AccionAuditoria.Modificar,
            usuarioId,
            JsonSerializer.Serialize(new { notaCreditoId = nota.Numero, esTotal, solicitud.Total }),
            cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        await _context.Entry(nota).Collection(item => item.Detalles).LoadAsync(cancellationToken);
        return ResultadoFactura<NotaCreditoDto>.Ok(Mapear(nota));
    }

    public async Task<ResultadoFactura<FacturaDto>> ReemplazarAsync(
        int facturaId, int facturaNuevaId, int usuarioId, CancellationToken cancellationToken)
    {
        if (facturaId == facturaNuevaId)
        {
            return ResultadoFactura<FacturaDto>.Invalido("Elija una factura distinta para el reemplazo.");
        }

        var factura = await _context.Facturas
            .Include(item => item.OrdenesCompra)
            .SingleOrDefaultAsync(item => item.Id == facturaId, cancellationToken);
        var nueva = await _context.Facturas
            .Include(item => item.OrdenesCompra)
            .SingleOrDefaultAsync(item => item.Id == facturaNuevaId, cancellationToken);
        if (factura is null || nueva is null)
        {
            return ResultadoFactura<FacturaDto>.NoEncontrado(CrearFacturaValidador.MensajeNoDisponible);
        }

        if (factura.Estado != EstadoConciliacionFactura.Rechazada || factura.SoporteRechazo != SoporteRechazo.Pendiente)
        {
            return ResultadoFactura<FacturaDto>.Invalido("Solo se reemplaza una factura rechazada pendiente de soporte.");
        }

        if (nueva.ProveedorId != factura.ProveedorId)
        {
            return ResultadoFactura<FacturaDto>.Invalido("La factura de reemplazo debe ser del mismo proveedor.");
        }

        var ordenesOriginales = factura.OrdenesCompra.Select(item => item.OrdenCompraId).OrderBy(id => id).ToArray();
        var ordenesNueva = nueva.OrdenesCompra.Select(item => item.OrdenCompraId).OrderBy(id => id).ToArray();
        if (!ordenesOriginales.SequenceEqual(ordenesNueva))
        {
            return ResultadoFactura<FacturaDto>.Invalido("La factura de reemplazo debe estar ligada a las mismas órdenes de compra.");
        }

        if (nueva.Estado is not (EstadoConciliacionFactura.PendienteCruce or EstadoConciliacionFactura.ConDiferencias))
        {
            return ResultadoFactura<FacturaDto>.Invalido("La factura de reemplazo debe estar pendiente de cruce.");
        }

        factura.SoporteRechazo = SoporteRechazo.Reemplazada;
        factura.ReemplazadaPorFacturaId = nueva.Id;
        await _auditoria.RegistrarAsync(
            "Factura",
            factura.Id.ToString(),
            AccionAuditoria.Modificar,
            usuarioId,
            JsonSerializer.Serialize(new { reemplazoPor = nueva.Id }),
            cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        if (nueva.Estado == EstadoConciliacionFactura.PendienteCruce)
        {
            await _facturas.CruzarAsync(nueva.Id, cancellationToken);
        }

        return await _facturas.ObtenerAsync(facturaId, cancellationToken, usuarioId);
    }

    private static decimal SubtotalLinea(FacturaDetalle detalle) =>
        detalle.Subtotal > 0 ? detalle.Subtotal : decimal.Round(detalle.Cantidad * detalle.Precio, 2, MidpointRounding.AwayFromZero);

    private static NotaCreditoDto Mapear(NotaCredito nota) =>
        new(
            nota.Id,
            nota.Numero,
            nota.Fecha,
            nota.Cufe,
            nota.Origen.ToString(),
            nota.Subtotal,
            nota.Iva,
            nota.Total,
            nota.FechaRegistro,
            nota.UsuarioRegistroId,
            nota.Detalles.Select(detalle => new LineaNotaCreditoDto(
                detalle.Id,
                detalle.FacturaDetalleId,
                detalle.Cantidad,
                detalle.Valor)).ToList(),
            Convert.ToBase64String(nota.RowVersion ?? []));
}