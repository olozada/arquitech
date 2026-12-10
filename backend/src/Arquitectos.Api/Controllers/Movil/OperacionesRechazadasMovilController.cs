using System.Security.Claims;
using Arquitectos.Application;
using Arquitectos.Application.Auth;
using Arquitectos.Application.Movil;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Arquitectos.Api.Controllers.Movil;

[ApiController]
[Route("api/movil/operaciones-rechazadas")]
[Authorize(Policy = Politicas.SoloAdministrador)]
public sealed class OperacionesRechazadasMovilController : ControllerBase
{
    private readonly IOperacionesRechazadasMovil _servicio;
    private readonly IValidator<FiltroOperacionesRechazadasMovil> _validadorFiltro;
    private readonly IValidator<AtenderOperacionRechazadaSolicitud> _validadorAtender;

    public OperacionesRechazadasMovilController(
        IOperacionesRechazadasMovil servicio,
        IValidator<FiltroOperacionesRechazadasMovil> validadorFiltro,
        IValidator<AtenderOperacionRechazadaSolicitud> validadorAtender)
    {
        _servicio = servicio;
        _validadorFiltro = validadorFiltro;
        _validadorAtender = validadorAtender;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PaginaOperacionesRechazadasDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Listar(
        [FromQuery] DateOnly? desde,
        [FromQuery] DateOnly? hasta,
        [FromQuery] int? usuarioId,
        [FromQuery] string? tipo,
        [FromQuery] bool? atendidas,
        [FromQuery] int pagina = 1,
        [FromQuery] int tamano = Paginacion.TamanoDefecto,
        CancellationToken cancellationToken = default)
    {
        var filtro = new FiltroOperacionesRechazadasMovil(desde, hasta, usuarioId, tipo, atendidas, pagina, tamano);
        var validacion = await _validadorFiltro.ValidateAsync(filtro, cancellationToken);
        if (!validacion.IsValid)
        {
            return Validacion(validacion);
        }

        return Traducir(await _servicio.ListarAsync(filtro, cancellationToken));
    }

    [HttpPost("{id:guid}/atender")]
    [ProducesResponseType(typeof(OperacionRechazadaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Atender(
        Guid id,
        AtenderOperacionRechazadaSolicitud solicitud,
        CancellationToken cancellationToken)
    {
        var validacion = await _validadorAtender.ValidateAsync(solicitud, cancellationToken);
        if (!validacion.IsValid)
        {
            return Validacion(validacion);
        }

        if (UsuarioId() is not int administradorId)
        {
            return Unauthorized();
        }

        return Traducir(await _servicio.AtenderAsync(id, solicitud, administradorId, cancellationToken));
    }

    private int? UsuarioId()
    {
        var sub = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(sub, out var id) ? id : null;
    }

    private IActionResult Validacion(FluentValidation.Results.ValidationResult validacion)
    {
        foreach (var fallo in validacion.Errors)
        {
            ModelState.AddModelError(ACamelCase(fallo.PropertyName), fallo.ErrorMessage);
        }

        return ValidationProblem(ModelState);
    }

    private IActionResult Traducir<T>(ResultadoRechazoMovil<T> resultado) =>
        resultado.Estado switch
        {
            EstadoRechazoMovil.Ok => Ok(resultado.Valor),
            EstadoRechazoMovil.Validacion => Problem(
                title: "Solicitud inválida",
                detail: resultado.Mensaje,
                statusCode: StatusCodes.Status400BadRequest),
            EstadoRechazoMovil.Prohibido => Problem(
                title: "No autorizado",
                detail: resultado.Mensaje,
                statusCode: StatusCodes.Status403Forbidden),
            EstadoRechazoMovil.NoEncontrado => Problem(
                title: "No encontrado",
                detail: resultado.Mensaje,
                statusCode: StatusCodes.Status404NotFound),
            EstadoRechazoMovil.YaAtendida => Problem(
                title: "Conflicto",
                detail: resultado.Mensaje,
                statusCode: StatusCodes.Status409Conflict),
            _ => Problem(title: "Error", detail: resultado.Mensaje, statusCode: StatusCodes.Status500InternalServerError)
        };

    private static string ACamelCase(string nombre)
    {
        if (string.IsNullOrEmpty(nombre) || char.IsLower(nombre[0]))
        {
            return nombre;
        }

        return char.ToLowerInvariant(nombre[0]) + nombre[1..];
    }
}