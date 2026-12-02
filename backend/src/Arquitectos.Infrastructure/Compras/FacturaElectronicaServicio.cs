using Arquitectos.Application.Compras;
using Arquitectos.Application.Facturas;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Facturas;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Infrastructure.Compras;

public sealed class FacturaElectronicaServicio : IFacturaElectronicaServicio
{
    private readonly ArquitectosDbContext _context;
    private readonly IFuenteFacturasElectronicas _fuente;
    private readonly IFacturaServicio _facturas;

    public FacturaElectronicaServicio(
        ArquitectosDbContext context,
        IFuenteFacturasElectronicas fuente,
        IFacturaServicio facturas)
    {
        _context = context;
        _fuente = fuente;
        _facturas = facturas;
    }

    public async Task<ResultadoCompra<IReadOnlyList<FacturaElectronicaPendienteDto>>> PendientesAsync(CancellationToken cancellationToken)
    {
        var vistas = await _fuente.ListarAsync(cancellationToken);
        var proveedores = await _context.Proveedores.AsNoTracking().Where(item => item.Activo).ToListAsync(cancellationToken);
        var cufes = await _context.Facturas.AsNoTracking()
            .Where(item => item.Cufe != null)
            .Select(item => item.Cufe!)
            .ToListAsync(cancellationToken);
        var pendientes = new List<FacturaElectronicaPendienteDto>();
        foreach (var vista in vistas.Where(item => !string.IsNullOrWhiteSpace(item.Referencia)))
        {
            if (!string.IsNullOrWhiteSpace(vista.Cufe) && cufes.Contains(vista.Cufe))
            {
                continue;
            }

            var nit = NormalizarNit(vista.NitEmisor);
            var proveedor = proveedores.FirstOrDefault(item => NormalizarNit(item.Nit) == nit);
            var sugeridas = proveedor is null
                ? []
                : await SugerirOrdenesAsync(proveedor.Id, vista.OrdenCompraReferida, cancellationToken);
            pendientes.Add(new FacturaElectronicaPendienteDto(
                vista.Referencia!,
                vista.Cufe,
                vista.Numero,
                vista.Fecha,
                vista.Total,
                proveedor?.Nombre ?? vista.RazonSocialEmisor,
                proveedor?.Id,
                sugeridas));
        }

        return ResultadoCompra<IReadOnlyList<FacturaElectronicaPendienteDto>>.Ok(pendientes);
    }

    public async Task<ResultadoCompra<FacturaElectronicaDetalleDto>> ObtenerAsync(string referencia, CancellationToken cancellationToken)
    {
        var vistas = await _fuente.ListarAsync(cancellationToken);
        var vista = vistas.FirstOrDefault(item => item.Referencia == referencia);
        if (vista is null)
        {
            return ResultadoCompra<FacturaElectronicaDetalleDto>.NoEncontrado("La factura electrónica no está disponible.");
        }

        var proveedores = await _context.Proveedores.AsNoTracking().ToListAsync(cancellationToken);
        var proveedor = proveedores.FirstOrDefault(item => NormalizarNit(item.Nit) == NormalizarNit(vista.NitEmisor));
        var detalle = await _fuente.DetalleAsync(referencia, cancellationToken);
        var codigos = proveedor is null
            ? []
            : await _context.ProveedorMateriales.AsNoTracking()
                .Where(item => item.ProveedorId == proveedor.Id && item.CodigoProveedor != null)
                .Include(item => item.Insumo)
                .ToListAsync(cancellationToken);
        var lineas = detalle.Select(item =>
        {
            var oferta = codigos.FirstOrDefault(codigo => codigo.CodigoProveedor == item.CodigoProducto);
            return new LineaElectronicaDto(
                item.Linea ?? 0,
                item.CodigoProducto,
                item.Descripcion,
                item.Cantidad ?? 0,
                item.PrecioUnitario ?? 0,
                oferta?.InsumoId,
                oferta?.Insumo.Descripcion);
        }).ToList();
        var sugeridas = proveedor is null ? [] : await SugerirOrdenesAsync(proveedor.Id, vista.OrdenCompraReferida, cancellationToken);
        return ResultadoCompra<FacturaElectronicaDetalleDto>.Ok(new FacturaElectronicaDetalleDto(
            referencia,
            vista.Cufe,
            vista.Numero,
            vista.Fecha,
            vista.Subtotal ?? 0,
            vista.Iva ?? 0,
            vista.Total ?? 0,
            proveedor?.Id,
            proveedor?.Nombre,
            lineas,
            sugeridas));
    }

    public async Task<ResultadoCompra<int>> ImportarAsync(
        string referencia, ImportarFacturaElectronicaSolicitud solicitud, int usuarioId, CancellationToken cancellationToken)
    {
        var detalle = await ObtenerAsync(referencia, cancellationToken);
        if (detalle.Estado != EstadoCompra.Ok)
        {
            return ResultadoCompra<int>.NoEncontrado(detalle.Mensaje ?? "");
        }

        var vista = detalle.Valor!;
        if (vista.ProveedorId is not int proveedorId)
        {
            return ResultadoCompra<int>.Invalido("El NIT del emisor no coincide con un proveedor.");
        }

        if (!string.IsNullOrWhiteSpace(vista.Cufe) && await _context.Facturas.AnyAsync(item => item.Cufe == vista.Cufe, cancellationToken))
        {
            return ResultadoCompra<int>.Conflicto("Esta factura electrónica ya fue importada.");
        }

        if (solicitud.Lineas.Count != vista.Lineas.Count || solicitud.Lineas.Any(item => item.InsumoId <= 0))
        {
            return ResultadoCompra<int>.Invalido("Cada línea de la factura debe tener un insumo.");
        }

        foreach (var linea in solicitud.Lineas)
        {
            var origen = vista.Lineas.FirstOrDefault(item => item.Linea == linea.Linea);
            if (origen is null || string.IsNullOrWhiteSpace(origen.CodigoProducto))
            {
                continue;
            }

            var oferta = await _context.ProveedorMateriales
                .SingleOrDefaultAsync(item => item.ProveedorId == proveedorId && item.InsumoId == linea.InsumoId, cancellationToken);
            if (oferta is null)
            {
                _context.ProveedorMateriales.Add(new ProveedorMaterial
                {
                    ProveedorId = proveedorId,
                    InsumoId = linea.InsumoId,
                    Precio = origen.PrecioUnitario,
                    CodigoProveedor = origen.CodigoProducto,
                    Activo = true,
                    FechaPrecio = DateTime.UtcNow
                });
            }
            else if (string.IsNullOrWhiteSpace(oferta.CodigoProveedor))
            {
                oferta.CodigoProveedor = origen.CodigoProducto;
            }
        }

        var factura = new CrearFacturaSolicitud
        {
            Numero = vista.Numero ?? referencia,
            Fecha = vista.Fecha ?? DateOnly.FromDateTime(DateTime.UtcNow),
            ProveedorId = proveedorId,
            Subtotal = vista.Subtotal,
            Iva = vista.Iva,
            Total = vista.Total,
            Origen = OrigenFactura.Electronica,
            OrdenesCompraIds = solicitud.OrdenesCompraIds,
            Detalles = solicitud.Lineas.Select(linea =>
            {
                var origen = vista.Lineas.First(item => item.Linea == linea.Linea);
                return new LineaFacturaSolicitud
                {
                    ConstruccionId = linea.ConstruccionId,
                    InsumoId = linea.InsumoId,
                    Cantidad = origen.Cantidad,
                    Precio = origen.PrecioUnitario,
                    Descripcion = origen.Descripcion ?? "",
                    OrdenCompraDetalleId = linea.OrdenCompraDetalleId
                };
            }).ToList()
        };
        var creada = await _facturas.CrearAsync(factura, usuarioId, cancellationToken);
        if (creada.Estado != EstadoFactura.Ok)
        {
            return creada.Estado == EstadoFactura.Conflicto
                ? ResultadoCompra<int>.Conflicto(creada.Mensaje ?? "")
                : ResultadoCompra<int>.Invalido(creada.Mensaje ?? "");
        }

        var entidad = await _context.Facturas.SingleAsync(item => item.Id == creada.Valor!.Id, cancellationToken);
        entidad.Origen = OrigenFactura.Electronica;
        entidad.Cufe = vista.Cufe;
        entidad.FacturaElectronicaRef = referencia;
        await _context.SaveChangesAsync(cancellationToken);
        return ResultadoCompra<int>.Ok(entidad.Id);
    }

    public static string NormalizarNit(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return "";
        }

        var texto = valor.Trim();
        var guion = texto.IndexOf('-');
        if (guion >= 0)
        {
            texto = texto[..guion];
        }

        return new string(texto.Where(char.IsDigit).ToArray());
    }

    private async Task<IReadOnlyList<int>> SugerirOrdenesAsync(int proveedorId, string? referida, CancellationToken cancellationToken)
    {
        var ordenes = await _context.OrdenesCompra.AsNoTracking()
            .Where(item => item.ProveedorId == proveedorId
                && (item.Estado == EstadoOrdenCompra.Emitida
                    || item.Estado == EstadoOrdenCompra.RecibidaParcial
                    || item.Estado == EstadoOrdenCompra.Recibida))
            .Select(item => new { item.Id, item.Numero })
            .ToListAsync(cancellationToken);
        if (int.TryParse(referida?.Replace("OC-", "", StringComparison.OrdinalIgnoreCase), out var numero))
        {
            var primero = ordenes.FirstOrDefault(item => item.Numero == numero);
            if (primero is not null)
            {
                return ordenes.OrderByDescending(item => item.Id == primero.Id).Select(item => item.Id).ToList();
            }
        }

        return ordenes.Select(item => item.Id).ToList();
    }
}
