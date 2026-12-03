using Arquitectos.Application.Pricing;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Infrastructure.Pricing;

public sealed class CotizacionPricingServicio : ICotizacionPricingServicio
{
    public const int MaximoLineas = 200;

    private readonly ArquitectosDbContext _context;

    public CotizacionPricingServicio(ArquitectosDbContext context)
    {
        _context = context;
    }

    public static string Texto(int numero) => $"CP-{numero:000000}";

    public async Task<IReadOnlyList<CotizacionPricingResumenDto>> ListarAsync(CancellationToken cancellationToken)
    {
        return await _context.CotizacionesPricing.AsNoTracking()
            .OrderByDescending(item => item.Numero)
            .Select(item => new CotizacionPricingResumenDto(
                item.Id,
                item.Numero,
                Texto(item.Numero),
                item.Nombre,
                item.CreadaEn,
                item.Usuario.Nombre,
                item.Detalles.Sum(linea => linea.Subtotal),
                item.Detalles.Count))
            .ToListAsync(cancellationToken);
    }

    public async Task<CotizacionPricingDto> ObtenerAsync(int id, CancellationToken cancellationToken)
    {
        var cotizacion = await CargarAsync(id, cancellationToken);
        if (cotizacion is null)
        {
            throw new PricingException("No se encontró la cotización.", StatusCodes.Status404NotFound);
        }

        return cotizacion;
    }

    public async Task<CotizacionPricingDto> CrearAsync(
        CrearCotizacionPricingSolicitud solicitud,
        int usuarioId,
        CancellationToken cancellationToken)
    {
        if (!await _context.Usuarios.AnyAsync(item => item.Id == usuarioId, cancellationToken))
        {
            throw new PricingException("El usuario no existe.", StatusCodes.Status400BadRequest);
        }

        var lineas = (solicitud.Lineas ?? []).ToList();
        if (lineas.Count == 0)
        {
            throw new PricingException("Agregue al menos un producto a la cotización.", StatusCodes.Status400BadRequest);
        }

        if (lineas.Count > MaximoLineas)
        {
            throw new PricingException($"La cotización admite hasta {MaximoLineas} productos.", StatusCodes.Status400BadRequest);
        }

        var detalles = lineas.Select(ValidarLinea).ToList();
        var nombre = Nombre(solicitud.Nombre);

        for (var intento = 0; intento < 2; intento++)
        {
            var numero = (await _context.CotizacionesPricing.MaxAsync(item => (int?)item.Numero, cancellationToken) ?? 0) + 1;
            var cotizacion = new CotizacionPricing
            {
                Numero = numero,
                Nombre = nombre,
                CreadaEn = DateTime.UtcNow,
                UsuarioId = usuarioId,
                Detalles = detalles
            };
            _context.CotizacionesPricing.Add(cotizacion);
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
                return (await CargarAsync(cotizacion.Id, cancellationToken))!;
            }
            catch (DbUpdateException) when (intento == 0)
            {
                _context.Entry(cotizacion).State = EntityState.Detached;
                foreach (var detalle in detalles)
                {
                    _context.Entry(detalle).State = EntityState.Detached;
                }
            }
        }

        throw new PricingException("No se pudo asignar el número de la cotización.");
    }

    public async Task<CotizacionPricingDto> RenombrarAsync(int id, string nombre, CancellationToken cancellationToken)
    {
        var cotizacion = await _context.CotizacionesPricing.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (cotizacion is null)
        {
            throw new PricingException("No se encontró la cotización.", StatusCodes.Status404NotFound);
        }

        cotizacion.Nombre = Nombre(nombre);
        await _context.SaveChangesAsync(cancellationToken);
        return (await CargarAsync(id, cancellationToken))!;
    }

    public async Task EliminarAsync(int id, CancellationToken cancellationToken)
    {
        var cotizacion = await _context.CotizacionesPricing.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (cotizacion is null)
        {
            throw new PricingException("No se encontró la cotización.", StatusCodes.Status404NotFound);
        }

        _context.CotizacionesPricing.Remove(cotizacion);
        await _context.SaveChangesAsync(cancellationToken);
    }

    private async Task<CotizacionPricingDto?> CargarAsync(int id, CancellationToken cancellationToken)
    {
        var cotizacion = await _context.CotizacionesPricing.AsNoTracking()
            .Include(item => item.Usuario)
            .Include(item => item.Detalles)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (cotizacion is null)
        {
            return null;
        }

        var lineas = cotizacion.Detalles
            .OrderBy(item => item.Id)
            .Select(item => new CotizacionPricingLineaDto(
                item.Ean,
                item.Nombre,
                item.Marca,
                item.Ciudad,
                item.Precio,
                item.Cantidad,
                item.Subtotal,
                item.FechaDato?.ToString("yyyy-MM-dd"),
                item.Enlace))
            .ToList();
        return new CotizacionPricingDto(
            cotizacion.Id,
            cotizacion.Numero,
            Texto(cotizacion.Numero),
            cotizacion.Nombre,
            cotizacion.CreadaEn,
            cotizacion.Usuario.Nombre,
            lineas.Sum(item => item.Subtotal),
            lineas);
    }

    private static CotizacionPricingDetalle ValidarLinea(CotizacionPricingLineaSolicitud linea)
    {
        var ean = TextoObligatorio(linea.Ean, 40, "Indique el código del producto.");
        var nombre = TextoObligatorio(linea.Nombre, 200, "Indique el nombre del producto.");
        var ciudad = TextoObligatorio(linea.Ciudad, 40, "Indique la ciudad del precio.");
        if (linea.Cantidad <= 0)
        {
            throw new PricingException("La cantidad debe ser mayor que cero.", StatusCodes.Status400BadRequest);
        }

        if (linea.Precio < 0)
        {
            throw new PricingException("El precio no puede ser negativo.", StatusCodes.Status400BadRequest);
        }

        DateOnly? fecha = null;
        if (!string.IsNullOrWhiteSpace(linea.FechaDato))
        {
            if (!DateOnly.TryParse(linea.FechaDato, out var parseada))
            {
                throw new PricingException("La fecha del precio no es válida.", StatusCodes.Status400BadRequest);
            }

            fecha = parseada;
        }

        var precio = decimal.Round(linea.Precio, 2, MidpointRounding.AwayFromZero);
        var cantidad = decimal.Round(linea.Cantidad, 4, MidpointRounding.AwayFromZero);
        return new CotizacionPricingDetalle
        {
            Ean = ean,
            Nombre = nombre,
            Marca = Recortar(linea.Marca, 80),
            Ciudad = ciudad,
            Precio = precio,
            Cantidad = cantidad,
            Subtotal = decimal.Round(precio * cantidad, 2, MidpointRounding.AwayFromZero),
            FechaDato = fecha,
            Enlace = Recortar(linea.Enlace, 500)
        };
    }

    internal static string Nombre(string? valor)
    {
        var limpio = valor?.Trim();
        if (string.IsNullOrEmpty(limpio))
        {
            var zona = TimeZoneInfo.FindSystemTimeZoneById(
                OperatingSystem.IsWindows() ? "SA Pacific Standard Time" : "America/Bogota");
            var hoy = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zona);
            return $"Cotización {hoy:dd/MM/yyyy}";
        }

        if (limpio.Length > 120)
        {
            throw new PricingException("El nombre de la cotización admite hasta 120 caracteres.", StatusCodes.Status400BadRequest);
        }

        return limpio;
    }

    private static string TextoObligatorio(string? valor, int maximo, string mensaje)
    {
        var limpio = valor?.Trim();
        if (string.IsNullOrEmpty(limpio))
        {
            throw new PricingException(mensaje, StatusCodes.Status400BadRequest);
        }

        return limpio.Length <= maximo ? limpio : limpio[..maximo];
    }

    private static string? Recortar(string? valor, int maximo)
    {
        var limpio = valor?.Trim();
        if (string.IsNullOrEmpty(limpio))
        {
            return null;
        }

        return limpio.Length <= maximo ? limpio : limpio[..maximo];
    }
}
