using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Arquitectos.Application.Almacenamiento;
using Arquitectos.Application.Usuarios;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Arquitectos.Tests;

[Collection("AnfitrionApi")]
public sealed class RecepcionesMovilTests : IAsyncLifetime
{
    private const string Clave = "Clave12345";
    private const string PrecioOculto = "97531.13";

    private readonly SqliteConnection _conexion = new("Data Source=recepciones-movil;Mode=Memory;Cache=Shared");
    private WebApplicationFactory<Program> _fabrica = null!;
    private HttpClient _cliente = null!;
    private int _ordenPropia;
    private int _detallePropio;
    private int _ordenAjena;
    private int _detalleAjeno;
    private int _insumoId;
    private int _almacenistaId;
    private int _arquitectoId;
    private readonly Guid _dispositivoAlmacen = Guid.NewGuid();
    private readonly Guid _dispositivoArquitecto = Guid.NewGuid();

    public async Task InitializeAsync()
    {
        await _conexion.OpenAsync();
        Environment.SetEnvironmentVariable("Jwt__Key", new string('k', 40));
        Environment.SetEnvironmentVariable(
            "ConnectionStrings__Arquitectos",
            "Server=127.0.0.1;Database=Arquitectos;User ID=ci;Password=ci;TrustServerCertificate=True");
        _fabrica = AuthMovilTests.Fabrica(_conexion, limiteLogin: 100);
        using var alcance = _fabrica.Services.CreateScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<ArquitectosDbContext>();
        await contexto.Database.EnsureCreatedAsync();
        var obra1 = new Construccion { Descripcion = "Obra norte", Activo = true };
        var obra2 = new Construccion { Descripcion = "Obra sur", Activo = true };
        var ajena = new Construccion { Descripcion = "Obra ajena", Activo = true };
        var proveedor = new Proveedor { Nombre = "Aceros del valle", Activo = true };
        var insumo = new Insumo
        {
            Codigo = "ACE-1",
            Descripcion = "Varilla",
            Tipo = TipoInsumo.Material,
            UnidadCompra = "KG",
            PrecioBase = 100,
            PorcentajeIva = 0,
            CantidadPorUnidad = 1,
            UnidadUso = "KG",
            PrecioUnitario = 100,
            FechaPrecio = DateTime.UtcNow,
            Activo = true
        };
        var arquitecto = new Arquitecto { Nombre = "Ana" };
        contexto.AddRange(obra1, obra2, ajena, proveedor, insumo, arquitecto);
        await contexto.SaveChangesAsync();
        contexto.OrdenesCompra.AddRange(
            Orden(123, proveedor.Id, obra1.Id, EstadoOrdenCompra.Emitida, insumo.Id, "Varilla"),
            Orden(124, proveedor.Id, obra2.Id, EstadoOrdenCompra.RecibidaParcial, insumo.Id, "Cemento"),
            Orden(125, proveedor.Id, obra1.Id, EstadoOrdenCompra.Borrador, insumo.Id, "Borrador"),
            Orden(126, proveedor.Id, ajena.Id, EstadoOrdenCompra.Emitida, insumo.Id, "Ajena"));
        await contexto.SaveChangesAsync();
        var servicio = alcance.ServiceProvider.GetRequiredService<IUsuarioServicio>();
        var almacen = await servicio.CrearAsync(new CrearUsuarioSolicitud
        {
            Usuario = "almacen.paq",
            Nombre = "Almacén",
            Password = Clave,
            TipoUsuarioId = PerfilesUsuario.Almacenista,
            ConstruccionIds = [obra1.Id, obra2.Id]
        }, CancellationToken.None);
        var arq = await servicio.CrearAsync(new CrearUsuarioSolicitud
        {
            Usuario = "arq.rec",
            Nombre = "Ana",
            Password = Clave,
            TipoUsuarioId = PerfilesUsuario.Arquitecto,
            PerfilId = arquitecto.Id
        }, CancellationToken.None);
        Assert.Equal(EstadoUsuario.Ok, almacen.Estado);
        Assert.Equal(EstadoUsuario.Ok, arq.Estado);
        _almacenistaId = almacen.Valor!.Id;
        _arquitectoId = arq.Valor!.Id;
        _insumoId = insumo.Id;
        _ordenPropia = await contexto.OrdenesCompra.Where(item => item.Numero == 123).Select(item => item.Id).SingleAsync();
        _detallePropio = await contexto.OrdenCompraDetalles.Where(item => item.OrdenCompraId == _ordenPropia).Select(item => item.Id).SingleAsync();
        _ordenAjena = await contexto.OrdenesCompra.Where(item => item.Numero == 126).Select(item => item.Id).SingleAsync();
        _detalleAjeno = await contexto.OrdenCompraDetalles.Where(item => item.OrdenCompraId == _ordenAjena).Select(item => item.Id).SingleAsync();
        _cliente = _fabrica.CreateClient();
    }

    [Fact]
    public async Task El_paquete_del_almacenista_trae_sus_ordenes_sin_precios_ni_actas()
    {
        var sqlite = await DescargarSqliteAsync("almacen.paq", _dispositivoAlmacen);
        var texto = Encoding.Latin1.GetString(sqlite);
        Assert.DoesNotContain(PrecioOculto, texto, StringComparison.Ordinal);
        await using var conexion = await AbrirAsync(sqlite);
        Assert.Equal(0L, await EscalarAsync(conexion, "SELECT COUNT(*) FROM actas"));
        Assert.Equal(0L, await EscalarAsync(conexion, "SELECT COUNT(*) FROM presupuestos"));
        Assert.Equal(2L, await EscalarAsync(conexion, "SELECT COUNT(*) FROM ordenes_compra"));
        Assert.Equal("OC-000123", await EscalarTextoAsync(conexion, "SELECT numero_texto FROM ordenes_compra WHERE numero = 123"));
        Assert.Equal("Aceros del valle", await EscalarTextoAsync(conexion, "SELECT proveedor FROM ordenes_compra WHERE numero = 123"));
        var columnas = await TextosAsync(conexion, "SELECT name FROM pragma_table_info('orden_compra_detalles')");
        Assert.DoesNotContain(columnas, nombre => nombre.Contains("precio", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Registrar_recepcion_valida_queda_aplicada_y_la_orden_parcial()
    {
        var idCliente = Guid.NewGuid();
        var respuesta = await EnviarAsync("almacen.paq", _dispositivoAlmacen, Recepcion("RegistrarRecepcion", _ordenPropia, _detallePropio, idCliente, 4, 0, 0));
        var json = await JsonDocument.ParseAsync(await respuesta.Content.ReadAsStreamAsync());
        var resultado = json.RootElement.GetProperty("resultados")[0];
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("Aplicada", resultado.GetProperty("estado").GetString());
        Assert.True(resultado.GetProperty("recepcionId").GetInt32() > 0);
        Assert.True(json.RootElement.GetProperty("requiereNuevoPaquete").GetBoolean());
        using var alcance = _fabrica.Services.CreateScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<ArquitectosDbContext>();
        Assert.Equal(EstadoOrdenCompra.RecibidaParcial, await contexto.OrdenesCompra.Where(item => item.Id == _ordenPropia).Select(item => item.Estado).SingleAsync());
    }

    [Fact]
    public async Task El_reenvio_por_operacion_o_por_cliente_no_duplica_la_recepcion()
    {
        var idOperacion = Guid.NewGuid();
        var idCliente = Guid.NewGuid();
        var cuerpo = Lote(Recepcion("RegistrarRecepcion", _ordenPropia, _detallePropio, idCliente, 3, 0, 0, idOperacion));
        var primera = await EnviarAsync("almacen.paq", _dispositivoAlmacen, cuerpo);
        var segunda = await EnviarAsync("almacen.paq", _dispositivoAlmacen, cuerpo);
        var otraOperacion = await EnviarAsync(
            "almacen.paq",
            _dispositivoAlmacen,
            Lote(Recepcion("RegistrarRecepcion", _ordenPropia, _detallePropio, idCliente, 3, 0, 0)));
        Assert.Equal(HttpStatusCode.OK, primera.StatusCode);
        Assert.Equal(HttpStatusCode.OK, segunda.StatusCode);
        Assert.Equal(HttpStatusCode.OK, otraOperacion.StatusCode);
        using var alcance = _fabrica.Services.CreateScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<ArquitectosDbContext>();
        Assert.Equal(1, await contexto.Recepciones.CountAsync(item => item.IdCliente == idCliente));
    }

    [Fact]
    public async Task Una_orden_de_otra_obra_se_rechaza()
    {
        var respuesta = await EnviarAsync("almacen.paq", _dispositivoAlmacen, Recepcion("RegistrarRecepcion", _ordenAjena, _detalleAjeno, Guid.NewGuid(), 1, 0, 0));
        var json = await JsonDocument.ParseAsync(await respuesta.Content.ReadAsStreamAsync());
        Assert.Equal("Rechazada", json.RootElement.GetProperty("resultados")[0].GetProperty("estado").GetString());
    }

    [Fact]
    public async Task El_perfil_no_puede_usar_la_operacion_del_otro()
    {
        var acta = await EnviarAsync("almacen.paq", _dispositivoAlmacen, OperacionActa());
        var recepcion = await EnviarAsync("arq.rec", _dispositivoArquitecto, Recepcion("RegistrarRecepcion", _ordenPropia, _detallePropio, Guid.NewGuid(), 1, 0, 0));
        var jsonActa = await JsonDocument.ParseAsync(await acta.Content.ReadAsStreamAsync());
        var jsonRecepcion = await JsonDocument.ParseAsync(await recepcion.Content.ReadAsStreamAsync());
        Assert.Equal("Rechazada", jsonActa.RootElement.GetProperty("resultados")[0].GetProperty("estado").GetString());
        Assert.Equal("Operación no permitida para su perfil.", jsonActa.RootElement.GetProperty("resultados")[0].GetProperty("mensaje").GetString());
        Assert.Equal("Rechazada", jsonRecepcion.RootElement.GetProperty("resultados")[0].GetProperty("estado").GetString());
        using var alcance = _fabrica.Services.CreateScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<ArquitectosDbContext>();
        Assert.Equal(0, await contexto.Recepciones.CountAsync(item => item.UsuarioId == _arquitectoId));
    }

    [Fact]
    public async Task Un_rechazo_sin_motivo_no_pasa_el_validador()
    {
        var respuesta = await EnviarAsync("almacen.paq", _dispositivoAlmacen, Recepcion("RegistrarRecepcion", _ordenPropia, _detallePropio, Guid.NewGuid(), 1, 2, 0));
        var texto = await respuesta.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains("Debe indicar el motivo del rechazo.", texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_adjunto_solo_lo_guarda_el_dueno_y_la_segunda_vez_no_cambia()
    {
        var idCliente = Guid.NewGuid();
        var creada = await EnviarAsync("almacen.paq", _dispositivoAlmacen, Recepcion("RegistrarRecepcion", _ordenPropia, _detallePropio, idCliente, 2, 0, 0));
        Assert.Equal(HttpStatusCode.OK, creada.StatusCode);
        var tokenAlmacen = await TokenAsync("almacen.paq", _dispositivoAlmacen);
        var tokenArquitecto = await TokenAsync("arq.rec", _dispositivoArquitecto);
        var primera = await SubirAsync(tokenAlmacen, idCliente, [1, 2, 3], "soporte.jpg");
        Assert.Equal(HttpStatusCode.OK, primera.StatusCode);
        string? ruta;
        using (var alcance = _fabrica.Services.CreateScope())
        {
            var contexto = alcance.ServiceProvider.GetRequiredService<ArquitectosDbContext>();
            ruta = await contexto.Recepciones.Where(item => item.IdCliente == idCliente).Select(item => item.Adjunto).SingleAsync();
        }

        Assert.False(string.IsNullOrWhiteSpace(ruta));
        string rutaAbsoluta;
        using (var alcanceRutas = _fabrica.Services.CreateScope())
        {
            var rutas = alcanceRutas.ServiceProvider.GetRequiredService<IRutasAlmacenamiento>();
            Assert.True(rutas.TryResolverLectura(ruta, out rutaAbsoluta));
            Assert.False(Path.IsPathRooted(ruta));
        }

        var bytes = await File.ReadAllBytesAsync(rutaAbsoluta);
        var ajena = await SubirAsync(tokenArquitecto, idCliente, [9], "otro.jpg");
        var inexistente = await SubirAsync(tokenAlmacen, Guid.NewGuid(), [9], "nada.jpg");
        var segunda = await SubirAsync(tokenAlmacen, idCliente, [9, 9, 9], "otra.jpg");
        Assert.Equal(HttpStatusCode.Forbidden, ajena.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
        Assert.Equal(HttpStatusCode.OK, segunda.StatusCode);
        Assert.Equal(bytes, await File.ReadAllBytesAsync(rutaAbsoluta));
        using var alcanceFinal = _fabrica.Services.CreateScope();
        var final = alcanceFinal.ServiceProvider.GetRequiredService<ArquitectosDbContext>();
        Assert.Equal(ruta, await final.Recepciones.Where(item => item.IdCliente == idCliente).Select(item => item.Adjunto).SingleAsync());
        _ = _almacenistaId;
    }

    public async Task DisposeAsync()
    {
        _cliente.Dispose();
        await _fabrica.DisposeAsync();
        await _conexion.DisposeAsync();
    }

    private static OrdenCompra Orden(int numero, int proveedorId, int obraId, EstadoOrdenCompra estado, int insumoId, string descripcion) =>
        new()
        {
            Numero = numero,
            ProveedorId = proveedorId,
            ConstruccionId = obraId,
            Fecha = new DateOnly(2026, 11, 1),
            Estado = estado,
            FechaRegistro = DateTime.UtcNow,
            Detalles =
            [
                new OrdenCompraDetalle
                {
                    ConstruccionId = obraId,
                    InsumoId = insumoId,
                    Cantidad = 10,
                    PrecioPactado = 97531.13m,
                    Descripcion = descripcion,
                    Subtotal = 975311.30m
                }
            ]
        };

    private Dictionary<string, object?> Recepcion(string tipo, int ordenId, int detalleId, Guid idCliente, decimal conforme, decimal rechazada, int motivo, Guid? idOperacion = null) =>
        new()
        {
            ["idOperacion"] = idOperacion ?? Guid.NewGuid(),
            ["secuencia"] = 1,
            ["tipo"] = tipo,
            ["numeroActa"] = 0,
            ["creadaEn"] = DateTime.UtcNow,
            ["recepcion"] = new Dictionary<string, object?>
            {
                ["idCliente"] = idCliente,
                ["ordenCompraId"] = ordenId,
                ["tipoSoporte"] = 1,
                ["numeroSoporte"] = "REM-1",
                ["fechaSoporte"] = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd"),
                ["lineas"] = new object[]
                {
                    new Dictionary<string, object?>
                    {
                        ["ordenCompraDetalleId"] = detalleId,
                        ["insumoId"] = _insumoId,
                        ["cantidadConforme"] = conforme,
                        ["cantidadRechazada"] = rechazada,
                        ["motivoRechazo"] = motivo
                    }
                }
            }
        };

    private Dictionary<string, object?> OperacionActa() =>
        new()
        {
            ["idOperacion"] = Guid.NewGuid(),
            ["secuencia"] = 1,
            ["tipo"] = "AgregarLinea",
            ["numeroActa"] = 1,
            ["idCliente"] = Guid.NewGuid(),
            ["creadaEn"] = DateTime.UtcNow,
            ["linea"] = new Dictionary<string, object?>
            {
                ["construccionId"] = 1,
                ["conceptoId"] = 1,
                ["cantidad"] = "1",
                ["precio"] = "10",
                ["descripcion"] = "No corresponde"
            }
        };

    private Dictionary<string, object?> Lote(Dictionary<string, object?> operacion, Guid dispositivo) =>
        new()
        {
            ["dispositivoId"] = dispositivo,
            ["versionEsquema"] = 4,
            ["operaciones"] = new[] { operacion }
        };

    private Dictionary<string, object?> Lote(Dictionary<string, object?> operacion) =>
        Lote(operacion, _dispositivoAlmacen);

    private Task<HttpResponseMessage> EnviarAsync(string usuario, Guid dispositivo, Dictionary<string, object?> operacion) =>
        EnviarCuerpoAsync(usuario, dispositivo, operacion.ContainsKey("dispositivoId") ? operacion : Lote(operacion, dispositivo));

    private async Task<HttpResponseMessage> EnviarCuerpoAsync(string usuario, Guid dispositivo, Dictionary<string, object?> cuerpo)
    {
        var token = await TokenAsync(usuario, dispositivo);
        var peticion = new HttpRequestMessage(HttpMethod.Post, "/api/movil/v1/sincronizar")
        {
            Content = JsonContent.Create(cuerpo)
        };
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        peticion.Headers.TryAddWithoutValidation("X-Version-App", "1.0.0");
        peticion.Headers.TryAddWithoutValidation("X-Requested-With", "arquitectos");
        return await _cliente.SendAsync(peticion);
    }

    private async Task<string> TokenAsync(string usuario, Guid dispositivo)
    {
        var peticion = new HttpRequestMessage(HttpMethod.Post, "/api/movil/v1/auth/login")
        {
            Content = JsonContent.Create(new
            {
                usuario,
                contrasena = Clave,
                dispositivo = new { id = dispositivo, nombre = "Teléfono", plataforma = "android", versionApp = "1.0.0" }
            })
        };
        peticion.Headers.TryAddWithoutValidation("X-Requested-With", "arquitectos");
        peticion.Headers.TryAddWithoutValidation("X-Version-App", "1.0.0");
        var ingreso = await _cliente.SendAsync(peticion);
        var cuerpo = await ingreso.Content.ReadAsStringAsync();
        Assert.True(ingreso.StatusCode == HttpStatusCode.OK, cuerpo);
        using var json = JsonDocument.Parse(cuerpo);
        return json.RootElement.GetProperty("accessToken").GetString()!;
    }

    private async Task<byte[]> DescargarSqliteAsync(string usuario, Guid dispositivo)
    {
        var token = await TokenAsync(usuario, dispositivo);
        var peticion = new HttpRequestMessage(HttpMethod.Get, "/api/movil/v1/paquete");
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        peticion.Headers.TryAddWithoutValidation("X-Version-App", "1.0.0");
        peticion.Headers.TryAddWithoutValidation("X-Requested-With", "arquitectos");
        var respuesta = await _cliente.SendAsync(peticion);
        var error = respuesta.StatusCode == HttpStatusCode.OK ? "" : await respuesta.Content.ReadAsStringAsync();
        Assert.True(respuesta.StatusCode == HttpStatusCode.OK, error);
        var bytes = await respuesta.Content.ReadAsByteArrayAsync();
        await using var gzip = new System.IO.Compression.GZipStream(new MemoryStream(bytes), System.IO.Compression.CompressionMode.Decompress);
        using var plano = new MemoryStream();
        await gzip.CopyToAsync(plano);
        return plano.ToArray();
    }

    private async Task<HttpResponseMessage> SubirAsync(string token, Guid idCliente, byte[] contenido, string nombre)
    {
        using var cuerpo = new MultipartFormDataContent();
        var archivo = new ByteArrayContent(contenido);
        archivo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        cuerpo.Add(archivo, "archivo", nombre);
        var peticion = new HttpRequestMessage(HttpMethod.Post, $"/api/movil/v1/recepciones/{idCliente}/adjunto")
        {
            Content = cuerpo
        };
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        peticion.Headers.TryAddWithoutValidation("X-Version-App", "1.0.0");
        peticion.Headers.TryAddWithoutValidation("X-Requested-With", "arquitectos");
        return await _cliente.SendAsync(peticion);
    }

    private static async Task<SqliteConnection> AbrirAsync(byte[] sqlite)
    {
        var ruta = Path.Combine(Path.GetTempPath(), "arquitectos-movil-test", Guid.NewGuid().ToString("N") + ".sqlite");
        Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
        await File.WriteAllBytesAsync(ruta, sqlite);
        var conexion = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = ruta, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        await conexion.OpenAsync();
        return conexion;
    }

    private static async Task<long> EscalarAsync(SqliteConnection conexion, string sql)
    {
        await using var comando = conexion.CreateCommand();
        comando.CommandText = sql;
        return (long)(await comando.ExecuteScalarAsync())!;
    }

    private static async Task<string?> EscalarTextoAsync(SqliteConnection conexion, string sql)
    {
        await using var comando = conexion.CreateCommand();
        comando.CommandText = sql;
        return (string?)await comando.ExecuteScalarAsync();
    }

    private static async Task<List<string>> TextosAsync(SqliteConnection conexion, string sql)
    {
        await using var comando = conexion.CreateCommand();
        comando.CommandText = sql;
        await using var lector = await comando.ExecuteReaderAsync();
        var filas = new List<string>();
        while (await lector.ReadAsync())
        {
            filas.Add(lector.GetString(0));
        }

        return filas;
    }
}
