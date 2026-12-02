using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Arquitectos.Application.Auth;
using Arquitectos.Application.Compras;
using Arquitectos.Domain.Entidades;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Arquitectos.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/ordenes-compra")]
public sealed class OrdenesCompraController : ControllerBase
{
    private readonly IOrdenCompraServicio _servicio;
    private readonly IRecepcionServicio _recepciones;
    private readonly IWebHostEnvironment _entorno;

    public OrdenesCompraController(IOrdenCompraServicio servicio, IRecepcionServicio recepciones, IWebHostEnvironment entorno)
    {
        _servicio = servicio;
        _recepciones = recepciones;
        _entorno = entorno;
    }

    [Authorize(Policy = Politicas.ConsultaCompras)]
    [HttpGet]
    public async Task<IActionResult> Consultar(
        [FromQuery] int? proveedorId, [FromQuery] int? construccionId, [FromQuery] EstadoOrdenCompra? estado,
        [FromQuery] DateOnly? desde, [FromQuery] DateOnly? hasta, [FromQuery] int pagina = 1, [FromQuery] int tamano = 20,
        CancellationToken cancellationToken = default)
    {
        if (UsuarioId() is not int usuarioId)
        {
            return Unauthorized();
        }

        return Traducir(await _servicio.ConsultarAsync(
            proveedorId, construccionId, estado, desde, hasta, pagina, tamano, usuarioId, VerPrecios(), cancellationToken));
    }

    [Authorize(Policy = Politicas.ConsultaCompras)]
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Obtener(int id, CancellationToken cancellationToken)
    {
        if (UsuarioId() is not int usuarioId)
        {
            return Unauthorized();
        }

        return Traducir(await _servicio.ObtenerAsync(id, usuarioId, VerPrecios(), cancellationToken));
    }

    [Authorize(Policy = Politicas.SoloAdministrador)]
    [HttpPost]
    public async Task<IActionResult> Crear(OrdenCompraSolicitud solicitud, CancellationToken cancellationToken)
    {
        if (UsuarioId() is not int usuarioId)
        {
            return Unauthorized();
        }

        return Traducir(await _servicio.CrearAsync(solicitud, usuarioId, cancellationToken));
    }

    [Authorize(Policy = Politicas.SoloAdministrador)]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Actualizar(int id, OrdenCompraSolicitud solicitud, CancellationToken cancellationToken)
    {
        if (UsuarioId() is not int usuarioId)
        {
            return Unauthorized();
        }

        return Traducir(await _servicio.ActualizarAsync(id, solicitud, usuarioId, cancellationToken));
    }

    [Authorize(Policy = Politicas.SoloAdministrador)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Eliminar(int id, CancellationToken cancellationToken)
    {
        var resultado = await _servicio.EliminarAsync(id, cancellationToken);
        return resultado.Estado == EstadoCompra.Ok ? NoContent() : Traducir(resultado);
    }

    [Authorize(Policy = Politicas.SoloAdministrador)]
    [HttpPost("{id:int}/emitir")]
    public async Task<IActionResult> Emitir(int id, CancellationToken cancellationToken)
    {
        if (UsuarioId() is not int usuarioId)
        {
            return Unauthorized();
        }

        return Traducir(await _servicio.EmitirAsync(id, usuarioId, cancellationToken));
    }

    [Authorize(Policy = Politicas.SoloAdministrador)]
    [HttpPost("{id:int}/anular")]
    public async Task<IActionResult> Anular(int id, MotivoSolicitud solicitud, CancellationToken cancellationToken) =>
        Traducir(await _servicio.AnularAsync(id, solicitud.Motivo, cancellationToken));

    [Authorize(Policy = Politicas.SoloAdministrador)]
    [HttpPost("{id:int}/cerrar")]
    public async Task<IActionResult> Cerrar(int id, MotivoSolicitud solicitud, CancellationToken cancellationToken) =>
        Traducir(await _servicio.CerrarAsync(id, solicitud.Motivo, cancellationToken));

    [Authorize(Policy = Politicas.ConsultaCompras)]
    [HttpGet("{id:int}/pdf")]
    public async Task<IActionResult> Pdf(int id, CancellationToken cancellationToken)
    {
        if (UsuarioId() is not int usuarioId)
        {
            return Unauthorized();
        }

        var resultado = await _servicio.PdfAsync(id, usuarioId, VerPrecios(), cancellationToken);
        return resultado.Estado == EstadoCompra.Ok
            ? File(resultado.Valor!, "application/pdf", $"OrdenCompra-{id}.pdf")
            : Traducir(resultado);
    }

    [Authorize(Policy = Politicas.ConsultaCompras)]
    [HttpGet("{id:int}/saldos")]
    public async Task<IActionResult> Saldos(int id, CancellationToken cancellationToken)
    {
        if (UsuarioId() is not int usuarioId)
        {
            return Unauthorized();
        }

        return Traducir(await _servicio.SaldosAsync(id, usuarioId, cancellationToken));
    }

    [Authorize(Policy = Politicas.RecepcionCompras)]
    [HttpGet("pendientes-recepcion")]
    public async Task<IActionResult> Pendientes(CancellationToken cancellationToken)
    {
        if (UsuarioId() is not int usuarioId)
        {
            return Unauthorized();
        }

        return Traducir(await _recepciones.PendientesAsync(usuarioId, cancellationToken));
    }

    [Authorize(Policy = Politicas.ConsultaCompras)]
    [HttpGet("{id:int}/recepciones")]
    public async Task<IActionResult> Recepciones(int id, CancellationToken cancellationToken)
    {
        if (UsuarioId() is not int usuarioId)
        {
            return Unauthorized();
        }

        return Traducir(await _recepciones.ListarAsync(id, usuarioId, cancellationToken));
    }

    [Authorize(Policy = Politicas.RecepcionCompras)]
    [HttpPost("{id:int}/recepciones")]
    [RequestSizeLimit(12_000_000)]
    public async Task<IActionResult> Registrar(int id, [FromForm] string datos, IFormFile? adjunto, CancellationToken cancellationToken)
    {
        if (UsuarioId() is not int usuarioId)
        {
            return Unauthorized();
        }

        var solicitud = System.Text.Json.JsonSerializer.Deserialize<RecepcionSolicitud>(datos, new System.Text.Json.JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });
        if (solicitud is null)
        {
            return Problem(title: "Solicitud inválida", detail: "No se pudo leer la recepción.", statusCode: 400);
        }

        Stream? stream = null;
        if (adjunto is not null)
        {
            stream = adjunto.OpenReadStream();
        }

        var carpeta = Path.Combine(_entorno.ContentRootPath, "datos", "recepciones");
        var resultado = await _recepciones.RegistrarAsync(id, solicitud, usuarioId, stream, adjunto?.FileName, carpeta, cancellationToken);
        if (stream is not null)
        {
            await stream.DisposeAsync();
        }

        return Traducir(resultado);
    }

    private bool VerPrecios() => !User.IsInRole(Perfiles.Almacenista);

    private int? UsuarioId()
    {
        var valor = User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return int.TryParse(valor, out var id) ? id : null;
    }

    private IActionResult Traducir<T>(ResultadoCompra<T> resultado) =>
        resultado.Estado switch
        {
            EstadoCompra.Ok => Ok(resultado.Valor),
            EstadoCompra.NoEncontrado => Problem(title: "No encontrado", detail: resultado.Mensaje, statusCode: 404),
            EstadoCompra.Conflicto => Problem(title: "Conflicto", detail: resultado.Mensaje, statusCode: 409),
            EstadoCompra.Prohibido => Problem(title: "Prohibido", detail: resultado.Mensaje, statusCode: 403),
            _ => Problem(title: "Solicitud inválida", detail: resultado.Mensaje, statusCode: 400)
        };
}

[ApiController]
[Authorize]
[Route("api/recepciones")]
public sealed class AjustesRecepcionController : ControllerBase
{
    private readonly IRecepcionServicio _servicio;

    public AjustesRecepcionController(IRecepcionServicio servicio)
    {
        _servicio = servicio;
    }

    [Authorize(Policy = Politicas.ConsultaCompras)]
    [HttpGet("{id:int}/adjunto")]
    public async Task<IActionResult> Adjunto(int id, CancellationToken cancellationToken)
    {
        var valor = User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (!int.TryParse(valor, out var usuarioId))
        {
            return Unauthorized();
        }

        var resultado = await _servicio.AdjuntoAsync(id, usuarioId, cancellationToken);
        return resultado.Estado switch
        {
            EstadoCompra.Ok => File(resultado.Valor.Contenido, resultado.Valor.Tipo, resultado.Valor.Nombre),
            EstadoCompra.Prohibido => Problem(title: "Prohibido", detail: resultado.Mensaje, statusCode: 403),
            EstadoCompra.Conflicto => Problem(title: "Conflicto", detail: resultado.Mensaje, statusCode: 409),
            _ => Problem(title: "No encontrado", detail: resultado.Mensaje, statusCode: 404)
        };
    }

    [Authorize(Policy = Politicas.SoloAdministrador)]
    [HttpPost("{id:int}/ajuste")]
    public async Task<IActionResult> Ajustar(int id, RecepcionSolicitud solicitud, CancellationToken cancellationToken)
    {
        var valor = User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (!int.TryParse(valor, out var usuarioId))
        {
            return Unauthorized();
        }

        var resultado = await _servicio.AjustarAsync(id, solicitud, usuarioId, cancellationToken);
        return resultado.Estado switch
        {
            EstadoCompra.Ok => Ok(resultado.Valor),
            EstadoCompra.Prohibido => Problem(title: "Prohibido", detail: resultado.Mensaje, statusCode: 403),
            EstadoCompra.NoEncontrado => Problem(title: "No encontrado", detail: resultado.Mensaje, statusCode: 404),
            _ => Problem(title: "Solicitud inválida", detail: resultado.Mensaje, statusCode: 400)
        };
    }
}

[ApiController]
[Authorize(Policy = Politicas.SoloAdministrador)]
[Route("api/parametros/compras")]
public sealed class ParametrosComprasController : ControllerBase
{
    private readonly IParametroComprasServicio _servicio;

    public ParametrosComprasController(IParametroComprasServicio servicio)
    {
        _servicio = servicio;
    }

    [HttpGet]
    public async Task<IActionResult> Listar(CancellationToken cancellationToken) =>
        Ok(await _servicio.ListarAsync(cancellationToken));

    [HttpPut("{clave}")]
    public async Task<IActionResult> Guardar(string clave, GuardarParametroSolicitud solicitud, CancellationToken cancellationToken)
    {
        var valor = User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (!int.TryParse(valor, out var usuarioId))
        {
            return Unauthorized();
        }

        var resultado = await _servicio.GuardarAsync(clave, solicitud.Valor, solicitud.RowVersion, usuarioId, cancellationToken);
        return resultado.Estado switch
        {
            EstadoCompra.Ok => Ok(resultado.Valor),
            EstadoCompra.Conflicto => Problem(title: "Conflicto", detail: resultado.Mensaje, statusCode: 409),
            EstadoCompra.NoEncontrado => Problem(title: "No encontrado", detail: resultado.Mensaje, statusCode: 404),
            _ => Problem(title: "Solicitud inválida", detail: resultado.Mensaje, statusCode: 400)
        };
    }
}

[ApiController]
[Authorize(Policy = Politicas.SoloAdministrador)]
[Route("api/facturas-electronicas")]
public sealed class FacturasElectronicasController : ControllerBase
{
    private readonly IFacturaElectronicaServicio _servicio;

    public FacturasElectronicasController(IFacturaElectronicaServicio servicio)
    {
        _servicio = servicio;
    }

    [HttpGet("pendientes")]
    public async Task<IActionResult> Pendientes(CancellationToken cancellationToken) =>
        Ok((await _servicio.PendientesAsync(cancellationToken)).Valor);

    [HttpGet("{referencia}")]
    public async Task<IActionResult> Obtener(string referencia, CancellationToken cancellationToken)
    {
        var resultado = await _servicio.ObtenerAsync(referencia, cancellationToken);
        return resultado.Estado == EstadoCompra.Ok
            ? Ok(resultado.Valor)
            : Problem(title: "No encontrado", detail: resultado.Mensaje, statusCode: 404);
    }

    [HttpPost("{referencia}/importar")]
    public async Task<IActionResult> Importar(string referencia, ImportarFacturaElectronicaSolicitud solicitud, CancellationToken cancellationToken)
    {
        var valor = User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (!int.TryParse(valor, out var usuarioId))
        {
            return Unauthorized();
        }

        var resultado = await _servicio.ImportarAsync(referencia, solicitud, usuarioId, cancellationToken);
        return resultado.Estado switch
        {
            EstadoCompra.Ok => Ok(new { id = resultado.Valor }),
            EstadoCompra.Conflicto => Problem(title: "Conflicto", detail: resultado.Mensaje, statusCode: 409),
            _ => Problem(title: "Solicitud inválida", detail: resultado.Mensaje, statusCode: 400)
        };
    }
}
