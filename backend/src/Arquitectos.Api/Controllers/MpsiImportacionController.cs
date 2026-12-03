using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Arquitectos.Application;
using Arquitectos.Application.Auth;
using Arquitectos.Application.Mpsi;
using Arquitectos.Domain.Mpsi;
using Arquitectos.Infrastructure.Mpsi;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Arquitectos.Api.Controllers;

[ApiController]
[Route("api/mpsi/suppliers")]
public sealed class MpsiProveedoresController : ControllerBase
{
    private readonly IImportacionMpsi _servicio;

    public MpsiProveedoresController(IImportacionMpsi servicio)
    {
        _servicio = servicio;
    }

    [Authorize(Policy = Politicas.MpsiViewer)]
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ProveedorMpsiDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Listar(CancellationToken cancellationToken) =>
        Traducir(await _servicio.ProveedoresAsync(cancellationToken));

    private static IActionResult Traducir<T>(ResultadoMpsi<T> resultado) => resultado.Estado switch
    {
        EstadoMpsi.Ok => new OkObjectResult(resultado.Valor),
        EstadoMpsi.NoEncontrado => new ObjectResult(new ProblemDetails { Title = "No encontrado", Detail = resultado.Mensaje, Status = StatusCodes.Status404NotFound }) { StatusCode = StatusCodes.Status404NotFound },
        EstadoMpsi.Conflicto => new ObjectResult(new ProblemDetails { Title = "Conflicto", Detail = resultado.Mensaje, Status = StatusCodes.Status409Conflict }) { StatusCode = StatusCodes.Status409Conflict },
        _ => new ObjectResult(new ProblemDetails { Title = "Solicitud inválida", Detail = resultado.Mensaje, Status = StatusCodes.Status400BadRequest }) { StatusCode = StatusCodes.Status400BadRequest }
    };
}

[ApiController]
[Route("api/mpsi/imports")]
public sealed class MpsiImportacionController : ControllerBase
{
    private readonly IImportacionMpsi _servicio;

    public MpsiImportacionController(IImportacionMpsi servicio)
    {
        _servicio = servicio;
    }

    [Authorize(Policy = Politicas.MpsiImporter)]
    [HttpPost("preview")]
    [RequestSizeLimit(ValidadorLibroMpsi.TamanoMaximo)]
    [ProducesResponseType(typeof(VistaImportacionDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Previsualizar(IFormFile archivo, CancellationToken cancellationToken)
    {
        if (archivo is null || archivo.Length == 0)
        {
            return Problem(title: "Solicitud inválida", detail: "Seleccione un archivo.", statusCode: StatusCodes.Status400BadRequest);
        }

        await using var contenido = archivo.OpenReadStream();
        return Traducir(await _servicio.PrevisualizarAsync(contenido, archivo.FileName, cancellationToken));
    }

    [Authorize(Policy = Politicas.MpsiImporter)]
    [HttpPost]
    [RequestSizeLimit(ValidadorLibroMpsi.TamanoMaximo)]
    [ProducesResponseType(typeof(LoteImportacionDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Crear(
        IFormFile archivo,
        [FromForm] int proveedorId,
        [FromForm] string hoja,
        [FromForm] int filaEncabezado,
        [FromForm] int columnaCodigo,
        [FromForm] int columnaDescripcion,
        [FromForm] int columnaUnidad,
        [FromForm] int columnaPrecio,
        [FromForm] int? columnaGtin,
        [FromForm] int? columnaMarca,
        [FromForm] int? columnaReferenciaFabricante,
        [FromForm] bool forzar,
        [FromForm] string? correlationId,
        CancellationToken cancellationToken)
    {
        if (UsuarioId() is not int usuarioId)
        {
            return Unauthorized();
        }

        if (archivo is null || archivo.Length == 0)
        {
            return Problem(title: "Solicitud inválida", detail: "Seleccione un archivo.", statusCode: StatusCodes.Status400BadRequest);
        }

        var solicitud = new SolicitudImportacion(
            proveedorId, hoja, filaEncabezado, columnaCodigo, columnaDescripcion, columnaUnidad, columnaPrecio,
            columnaGtin, columnaMarca, columnaReferenciaFabricante, forzar, correlationId);
        await using var contenido = archivo.OpenReadStream();
        var resultado = await _servicio.CrearAsync(solicitud, contenido, archivo.FileName, usuarioId, cancellationToken);
        return Traducir(resultado, creado: true);
    }

    [Authorize(Policy = Politicas.MpsiViewer)]
    [HttpGet]
    [ProducesResponseType(typeof(PaginaDto<LoteImportacionDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Listar([FromQuery] int pagina = 1, [FromQuery] int tamano = 50, CancellationToken cancellationToken = default) =>
        Traducir(await _servicio.ListarAsync(pagina, tamano, cancellationToken));

    [Authorize(Policy = Politicas.MpsiViewer)]
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(LoteImportacionDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Obtener(int id, CancellationToken cancellationToken) =>
        Traducir(await _servicio.ObtenerAsync(id, cancellationToken));

    [Authorize(Policy = Politicas.MpsiViewer)]
    [HttpGet("{id:int}/rows")]
    [ProducesResponseType(typeof(PaginaDto<FilaImportacionDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Filas(int id, [FromQuery] ValidationStatus? estado, [FromQuery] int pagina = 1, [FromQuery] int tamano = 50, CancellationToken cancellationToken = default) =>
        Traducir(await _servicio.FilasAsync(id, estado, pagina, tamano, cancellationToken));

    [Authorize(Policy = Politicas.MpsiImporter)]
    [HttpPost("{id:int}/process")]
    [ProducesResponseType(typeof(LoteImportacionDto), StatusCodes.Status202Accepted)]
    public async Task<IActionResult> Procesar(int id, CancellationToken cancellationToken)
    {
        if (UsuarioId() is not int usuarioId)
        {
            return Unauthorized();
        }

        var resultado = await _servicio.ProcesarAsync(id, usuarioId, cancellationToken);
        if (resultado.Estado == EstadoMpsi.Ok && resultado.Valor!.Estado is ImportBatchStatus.Ready or ImportBatchStatus.Processing)
        {
            return Accepted(resultado.Valor);
        }

        return Traducir(resultado);
    }

    [Authorize(Policy = Politicas.MpsiCatalogAdmin)]
    [HttpPost("{id:int}/retry")]
    [ProducesResponseType(typeof(LoteImportacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Reintentar(int id, CancellationToken cancellationToken)
    {
        if (UsuarioId() is not int usuarioId)
        {
            return Unauthorized();
        }

        return Traducir(await _servicio.ReintentarAsync(id, usuarioId, cancellationToken));
    }

    [Authorize(Policy = Politicas.MpsiViewer)]
    [HttpGet("{id:int}/report")]
    public async Task<IActionResult> Reporte(int id, CancellationToken cancellationToken)
    {
        var resultado = await _servicio.ReporteCsvAsync(id, cancellationToken);
        if (resultado.Estado != EstadoMpsi.Ok)
        {
            return Traducir(resultado);
        }

        return File(System.Text.Encoding.UTF8.GetBytes(resultado.Valor!), "text/csv", $"importacion-{id}.csv");
    }

    [Authorize(Policy = Politicas.MpsiImporter)]
    [HttpPost("{id:int}/rows/{filaId:int}/confirm-price")]
    [ProducesResponseType(typeof(PrecioConfirmadoDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Confirmar(int id, int filaId, [FromBody] SolicitudConfirmacionPrecio solicitud, CancellationToken cancellationToken)
    {
        if (UsuarioId() is not int usuarioId)
        {
            return Unauthorized();
        }

        return Traducir(await _servicio.ConfirmarPrecioAsync(id, filaId, solicitud, usuarioId, cancellationToken));
    }

    private int? UsuarioId()
    {
        var valor = User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return int.TryParse(valor, out var id) ? id : null;
    }

    private IActionResult Traducir<T>(ResultadoMpsi<T> resultado, bool creado = false) => resultado.Estado switch
    {
        EstadoMpsi.Ok when creado => StatusCode(StatusCodes.Status201Created, resultado.Valor),
        EstadoMpsi.Ok => Ok(resultado.Valor),
        EstadoMpsi.NoEncontrado => Problem(title: "No encontrado", detail: resultado.Mensaje, statusCode: StatusCodes.Status404NotFound),
        EstadoMpsi.Conflicto => Problem(title: "Conflicto", detail: resultado.Mensaje, statusCode: StatusCodes.Status409Conflict),
        _ => Problem(title: "Solicitud inválida", detail: resultado.Mensaje, statusCode: StatusCodes.Status400BadRequest)
    };
}
