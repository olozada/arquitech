using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Arquitectos.Application.Auth;
using Arquitectos.Application.Compras;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Arquitectos.Api.Controllers.Movil;

[ApiController]
[Route("api/movil/v1/recepciones")]
[Authorize(Policy = Politicas.UsuarioMovil)]
[ExigirVersionApp]
public sealed class RecepcionesMovilController : ControllerBase
{
    private readonly IRecepcionServicio _recepciones;
    private readonly IWebHostEnvironment _entorno;

    public RecepcionesMovilController(IRecepcionServicio recepciones, IWebHostEnvironment entorno)
    {
        _recepciones = recepciones;
        _entorno = entorno;
    }

    [HttpPost("{idCliente:guid}/adjunto")]
    [RequestSizeLimit(10_000_000)]
    public async Task<IActionResult> Adjunto(Guid idCliente, IFormFile? archivo, CancellationToken cancellationToken)
    {
        var sub = User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (!int.TryParse(sub, out var usuarioId))
        {
            return Unauthorized();
        }

        if (archivo is null || archivo.Length == 0)
        {
            return Problem(title: "Debe adjuntar el soporte.", detail: "Debe adjuntar el soporte.", statusCode: StatusCodes.Status400BadRequest);
        }

        await using var stream = archivo.OpenReadStream();
        var carpeta = Path.Combine(_entorno.ContentRootPath, "datos", "recepciones");
        var resultado = await _recepciones.AdjuntarAsync(idCliente, usuarioId, stream, archivo.FileName, carpeta, cancellationToken);
        return resultado.Estado switch
        {
            EstadoCompra.Ok => Ok(),
            EstadoCompra.NoEncontrado => NotFound(),
            EstadoCompra.Prohibido => Problem(title: resultado.Mensaje, detail: resultado.Mensaje, statusCode: StatusCodes.Status403Forbidden),
            _ => Problem(title: resultado.Mensaje, detail: resultado.Mensaje, statusCode: StatusCodes.Status400BadRequest)
        };
    }
}
