using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Arquitectos.Application.Auth;
using Arquitectos.Application.Pricing;
using Arquitectos.Infrastructure.Pricing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Arquitectos.Api.Controllers;

[ApiController]
[Authorize(Policy = Politicas.SoloAdministrador)]
[Route("api/pricing")]
public sealed class PricingController : ControllerBase
{
    private readonly IPricingServicio _servicio;
    private readonly ICotizacionPricingServicio _cotizaciones;
    private readonly ICarguePricing _cargue;

    public PricingController(IPricingServicio servicio, ICotizacionPricingServicio cotizaciones, ICarguePricing cargue)
    {
        _servicio = servicio;
        _cotizaciones = cotizaciones;
        _cargue = cargue;
    }

    [HttpGet("productos")]
    [ProducesResponseType(typeof(ConsultaProductosPricing), StatusCodes.Status200OK)]
    public async Task<IActionResult> Buscar(
        [FromQuery] string? nombre,
        [FromQuery] string? sku,
        [FromQuery] string? ciudad,
        [FromQuery] int pagina = 1,
        [FromQuery] int tamano = 20,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return Ok(await _servicio.BuscarAsync(nombre, sku, ciudad, pagina, tamano, cancellationToken));
        }
        catch (PricingException excepcion)
        {
            return Problem(detail: excepcion.Message, statusCode: excepcion.CodigoEstado);
        }
    }

    [HttpGet("productos/{codigo}/historico")]
    [ProducesResponseType(typeof(HistoricoPricing), StatusCodes.Status200OK)]
    public async Task<IActionResult> Historico(
        string codigo,
        [FromQuery] int dias = 30,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return Ok(await _servicio.HistoricoAsync(codigo, dias, cancellationToken));
        }
        catch (PricingException excepcion)
        {
            return Problem(detail: excepcion.Message, statusCode: excepcion.CodigoEstado);
        }
    }

    [HttpPost("excel")]
    [RequestSizeLimit(5_000_000)]
    [ProducesResponseType(typeof(CarguePricingDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Excel(IFormFile archivo, [FromQuery] string? ciudad, CancellationToken cancellationToken)
    {
        if (archivo is null || archivo.Length == 0)
        {
            return Problem(detail: "Seleccione el Excel.", statusCode: StatusCodes.Status400BadRequest);
        }

        try
        {
            await using var contenido = new MemoryStream();
            await archivo.CopyToAsync(contenido, cancellationToken);
            contenido.Position = 0;
            return Ok(await _cargue.CargarAsync(contenido, archivo.FileName, ciudad, cancellationToken));
        }
        catch (PricingException excepcion)
        {
            return Problem(detail: excepcion.Message, statusCode: excepcion.CodigoEstado);
        }
    }

    [HttpPost("pdf")]
    [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK)]
    public IActionResult Pdf(CrearCotizacionPricingSolicitud solicitud, [FromQuery] bool sinPrecios = false)
    {
        try
        {
            var pdf = GeneradorPdfPricing.Generar(solicitud.Nombre, solicitud.Lineas, sinPrecios);
            return File(pdf, "application/pdf", sinPrecios ? "SolicitudCotizacion.pdf" : "InformePricing.pdf");
        }
        catch (PricingException excepcion)
        {
            return Problem(detail: excepcion.Message, statusCode: excepcion.CodigoEstado);
        }
    }

    [HttpGet("cotizaciones")]
    [ProducesResponseType(typeof(IReadOnlyList<CotizacionPricingResumenDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Cotizaciones(CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _cotizaciones.ListarAsync(cancellationToken));
        }
        catch (PricingException excepcion)
        {
            return Problem(detail: excepcion.Message, statusCode: excepcion.CodigoEstado);
        }
    }

    [HttpGet("cotizaciones/{id:int}")]
    [ProducesResponseType(typeof(CotizacionPricingDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Cotizacion(int id, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _cotizaciones.ObtenerAsync(id, cancellationToken));
        }
        catch (PricingException excepcion)
        {
            return Problem(detail: excepcion.Message, statusCode: excepcion.CodigoEstado);
        }
    }

    [HttpPost("cotizaciones")]
    [ProducesResponseType(typeof(CotizacionPricingDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> CrearCotizacion(CrearCotizacionPricingSolicitud solicitud, CancellationToken cancellationToken)
    {
        if (UsuarioId() is not int usuarioId)
        {
            return Unauthorized();
        }

        try
        {
            return Ok(await _cotizaciones.CrearAsync(solicitud, usuarioId, cancellationToken));
        }
        catch (PricingException excepcion)
        {
            return Problem(detail: excepcion.Message, statusCode: excepcion.CodigoEstado);
        }
    }

    [HttpPut("cotizaciones/{id:int}")]
    [ProducesResponseType(typeof(CotizacionPricingDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> RenombrarCotizacion(int id, RenombrarCotizacionPricingSolicitud solicitud, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _cotizaciones.RenombrarAsync(id, solicitud.Nombre, cancellationToken));
        }
        catch (PricingException excepcion)
        {
            return Problem(detail: excepcion.Message, statusCode: excepcion.CodigoEstado);
        }
    }

    [HttpDelete("cotizaciones/{id:int}")]
    public async Task<IActionResult> EliminarCotizacion(int id, CancellationToken cancellationToken)
    {
        try
        {
            await _cotizaciones.EliminarAsync(id, cancellationToken);
            return NoContent();
        }
        catch (PricingException excepcion)
        {
            return Problem(detail: excepcion.Message, statusCode: excepcion.CodigoEstado);
        }
    }

    private int? UsuarioId()
    {
        var valor = User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return int.TryParse(valor, out var usuarioId) ? usuarioId : null;
    }
}
