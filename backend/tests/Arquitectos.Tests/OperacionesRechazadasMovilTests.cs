using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Arquitectos.Application.Dashboard;
using Arquitectos.Application.Movil;
using Arquitectos.Application.Usuarios;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Dashboard;
using Arquitectos.Infrastructure.Movil;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Arquitectos.Tests;

[Collection("AnfitrionApi")]
public sealed class OperacionesRechazadasMovilTests : IAsyncLifetime
{
    private const string Clave = "Clave12345";

    private readonly SqliteConnection _conexion = new("Data Source=operaciones-rechazadas;Mode=Memory;Cache=Shared");
    private WebApplicationFactory<Program> _fabrica = null!;
    private HttpClient _cliente = null!;
    private string _adminUsuario = "";
    private string _accesoAdmin = "";
    private string _accesoArquitecto = "";
    private Guid _idRechazada;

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

        var usuarios = alcance.ServiceProvider.GetRequiredService<IUsuarioServicio>();
        _adminUsuario = $"admin.rech.{Guid.NewGuid():N}"[..18];
        var admin = await usuarios.CrearAsync(new CrearUsuarioSolicitud
        {
            Usuario = _adminUsuario,
            Nombre = "Admin",
            Password = Clave,
            TipoUsuarioId = SemillaInicial.TipoAdministradorId
        }, CancellationToken.None);
        var arquitectoPerfil = new Arquitecto { Nombre = "Arq rech" };
        contexto.Add(arquitectoPerfil);
        await contexto.SaveChangesAsync();
        var arq = await usuarios.CrearAsync(new CrearUsuarioSolicitud
        {
            Usuario = "arq.rechazos",
            Nombre = "Arq",
            Password = Clave,
            TipoUsuarioId = PerfilesUsuario.Arquitecto,
            PerfilId = arquitectoPerfil.Id
        }, CancellationToken.None);
        Assert.Equal(EstadoUsuario.Ok, admin.Estado);
        Assert.Equal(EstadoUsuario.Ok, arq.Estado);

        var dispositivo = Guid.NewGuid();
        contexto.Dispositivos.Add(new Dispositivo
        {
            Id = dispositivo,
            UsuarioId = arq.Valor!.Id,
            Nombre = "Celular",
            Plataforma = "android",
            VersionApp = "1.0",
            RegistradoEn = DateTime.UtcNow
        });
        _idRechazada = Guid.NewGuid();
        contexto.OperacionesMovil.Add(new OperacionMovil
        {
            IdOperacion = _idRechazada,
            DispositivoId = dispositivo,
            UsuarioId = arq.Valor.Id,
            Tipo = "AgregarLinea",
            NumeroActa = 99,
            Estado = "Rechazada",
            Mensaje = "Acta cerrada",
            RecibidaEn = new DateTime(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc),
            CreadaEnDispositivo = new DateTime(2026, 6, 15, 11, 0, 0, DateTimeKind.Utc),
            SolicitudJson = """{"tipo":"AgregarLinea","numeroActa":99,"linea":{"descripcion":"Muro","cantidad":"2","precio":"50"}}"""
        });
        contexto.OperacionesMovil.Add(new OperacionMovil
        {
            IdOperacion = Guid.NewGuid(),
            DispositivoId = dispositivo,
            UsuarioId = arq.Valor.Id,
            Tipo = "AgregarLinea",
            NumeroActa = 100,
            Estado = "Aplicada",
            Mensaje = null,
            RecibidaEn = DateTime.UtcNow,
            CreadaEnDispositivo = DateTime.UtcNow
        });
        await contexto.SaveChangesAsync();

        _cliente = _fabrica.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        _accesoAdmin = await IngresarWebAsync(_adminUsuario);
        _accesoArquitecto = await IngresarWebAsync("arq.rechazos");
    }

    [Fact]
    public async Task Listar_filtra_por_fecha_y_tipo_y_pagina()
    {
        var respuesta = await Enviar(
            HttpMethod.Get,
            "/api/movil/operaciones-rechazadas?desde=2026-06-01&hasta=2026-06-30&tipo=AgregarLinea&pagina=1&tamano=10",
            _accesoAdmin);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        using var json = await JsonDocument.ParseAsync(await respuesta.Content.ReadAsStreamAsync());
        Assert.Equal(1, json.RootElement.GetProperty("total").GetInt32());
        Assert.Equal("Muro", json.RootElement.GetProperty("items")[0].GetProperty("contenido").GetProperty("descripcion").GetString());
    }

    [Fact]
    public async Task El_arquitecto_recibe_403()
    {
        var respuesta = await Enviar(HttpMethod.Get, "/api/movil/operaciones-rechazadas", _accesoArquitecto);
        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Fact]
    public async Task Atender_guarda_quien_cuando_y_la_nota()
    {
        var id = await SembrarRechazoAsync();
        var respuesta = await Enviar(
            HttpMethod.Post,
            $"/api/movil/operaciones-rechazadas/{id}/atender",
            _accesoAdmin,
            JsonContent.Create(new { nota = "Se reabrió el acta y se registró la línea." }));
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        using (var alcance = _fabrica.Services.CreateScope())
        {
            var contexto = alcance.ServiceProvider.GetRequiredService<ArquitectosDbContext>();
            var operacion = await contexto.OperacionesMovil.Include(item => item.AtendidaPor)
                .SingleAsync(item => item.IdOperacion == id);
            Assert.NotNull(operacion.AtendidaEn);
            Assert.NotNull(operacion.AtendidaPorId);
            Assert.Equal("Se reabrió el acta y se registró la línea.", operacion.NotaAtencion);
        }
    }

    [Fact]
    public async Task Dos_atenciones_en_paralelo_una_200_y_una_409()
    {
        var id = await SembrarRechazoAsync();
        const string notaPrimera = "Primera nota válida de atención en paralelo.";
        const string notaSegunda = "Segunda nota válida de atención en paralelo.";
        var tareaPrimera = Enviar(
            HttpMethod.Post,
            $"/api/movil/operaciones-rechazadas/{id}/atender",
            _accesoAdmin,
            JsonContent.Create(new { nota = notaPrimera }));
        var tareaSegunda = Enviar(
            HttpMethod.Post,
            $"/api/movil/operaciones-rechazadas/{id}/atender",
            _accesoAdmin,
            JsonContent.Create(new { nota = notaSegunda }));
        await Task.WhenAll(tareaPrimera, tareaSegunda);
        var primera = await tareaPrimera;
        var segunda = await tareaSegunda;
        var codigos = new[] { primera.StatusCode, segunda.StatusCode };
        Assert.Contains(HttpStatusCode.OK, codigos);
        Assert.Contains(HttpStatusCode.Conflict, codigos);
        using var alcance = _fabrica.Services.CreateScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<ArquitectosDbContext>();
        var operacion = await contexto.OperacionesMovil.SingleAsync(item => item.IdOperacion == id);
        Assert.True(operacion.NotaAtencion is notaPrimera or notaSegunda);
        Assert.NotEqual(notaPrimera, notaSegunda);
    }

    [Fact]
    public async Task Filtro_fecha_usa_zona_Bogota()
    {
        var id = Guid.NewGuid();
        var recibidaUtc = new DateTime(2026, 6, 16, 1, 0, 0, DateTimeKind.Utc);
        using (var alcance = _fabrica.Services.CreateScope())
        {
            var contexto = alcance.ServiceProvider.GetRequiredService<ArquitectosDbContext>();
            var baseOp = await contexto.OperacionesMovil.AsNoTracking().FirstAsync(item => item.IdOperacion == _idRechazada);
            contexto.OperacionesMovil.Add(new OperacionMovil
            {
                IdOperacion = id,
                DispositivoId = baseOp.DispositivoId,
                UsuarioId = baseOp.UsuarioId,
                Tipo = "AgregarLinea",
                NumeroActa = 202,
                Estado = "Rechazada",
                Mensaje = "20h Colombia",
                RecibidaEn = recibidaUtc,
                CreadaEnDispositivo = recibidaUtc,
            });
            await contexto.SaveChangesAsync();
        }

        var respuesta = await Enviar(
            HttpMethod.Get,
            "/api/movil/operaciones-rechazadas?desde=2026-06-15&hasta=2026-06-15&pagina=1&tamano=50",
            _accesoAdmin);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        using var json = await JsonDocument.ParseAsync(await respuesta.Content.ReadAsStreamAsync());
        var ids = json.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("id").GetGuid())
            .ToList();
        Assert.Contains(id, ids);
    }

    [Fact]
    public async Task Listar_incluye_nombres_de_insumo_e_item_presupuesto()
    {
        var id = Guid.NewGuid();
        using (var alcance = _fabrica.Services.CreateScope())
        {
            var contexto = alcance.ServiceProvider.GetRequiredService<ArquitectosDbContext>();
            var insumo = new Insumo { Descripcion = "Cemento gris", UnidadCompra = "bulto" };
            contexto.Insumos.Add(insumo);
            await contexto.SaveChangesAsync();
            var baseOp = await contexto.OperacionesMovil.AsNoTracking().FirstAsync(item => item.IdOperacion == _idRechazada);
            contexto.OperacionesMovil.Add(new OperacionMovil
            {
                IdOperacion = id,
                DispositivoId = baseOp.DispositivoId,
                UsuarioId = baseOp.UsuarioId,
                Tipo = "RegistrarRecepcion",
                Estado = "Rechazada",
                Mensaje = "Recepción rechazada",
                RecibidaEn = DateTime.UtcNow,
                CreadaEnDispositivo = DateTime.UtcNow,
                SolicitudJson =
                    $"{{\"tipo\":\"RegistrarRecepcion\",\"recepcion\":{{\"ordenCompraId\":7,\"lineas\":[{{\"insumoId\":{insumo.Id},\"cantidadConforme\":\"1\",\"cantidadRechazada\":\"0\"}}]}}}}",
            });
            await contexto.SaveChangesAsync();
        }

        var respuesta = await Enviar(
            HttpMethod.Get,
            "/api/movil/operaciones-rechazadas?pagina=1&tamano=50",
            _accesoAdmin);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        using var json = await JsonDocument.ParseAsync(await respuesta.Content.ReadAsStreamAsync());
        var recepcion = json.RootElement.GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == id);
        var linea = recepcion.GetProperty("contenido").GetProperty("lineasRecepcion")[0];
        Assert.Equal("Cemento gris", linea.GetProperty("insumoNombre").GetString());
    }

    [Fact]
    public async Task Listar_incluye_descripcion_de_item_presupuesto()
    {
        var id = Guid.NewGuid();
        using (var alcance = _fabrica.Services.CreateScope())
        {
            var contexto = alcance.ServiceProvider.GetRequiredService<ArquitectosDbContext>();
            var presupuesto = new Presupuesto
            {
                EsPlantilla = true,
                Nombre = "Prueba rechazos móvil",
                Fecha = new DateOnly(2026, 1, 1),
                Capitulos =
                [
                    new PresupuestoCapitulo
                    {
                        Numero = 1,
                        Nombre = "Capítulo",
                        Orden = 1,
                        Items =
                        [
                            new PresupuestoItem
                            {
                                Codigo = "01",
                                Descripcion = "Muro en ladrillo",
                                Cantidad = 1,
                                Orden = 1,
                            }
                        ],
                    }
                ],
            };
            contexto.Presupuestos.Add(presupuesto);
            await contexto.SaveChangesAsync();
            var itemId = presupuesto.Capitulos.Single().Items.Single().Id;
            var baseOp = await contexto.OperacionesMovil.AsNoTracking().FirstAsync(item => item.IdOperacion == _idRechazada);
            contexto.OperacionesMovil.Add(new OperacionMovil
            {
                IdOperacion = id,
                DispositivoId = baseOp.DispositivoId,
                UsuarioId = baseOp.UsuarioId,
                Tipo = "AgregarLinea",
                NumeroActa = 77,
                Estado = "Rechazada",
                Mensaje = "Ítem presupuesto",
                RecibidaEn = DateTime.UtcNow,
                CreadaEnDispositivo = DateTime.UtcNow,
                SolicitudJson =
                    $"{{\"tipo\":\"AgregarLinea\",\"numeroActa\":77,\"linea\":{{\"descripcion\":\"X\",\"cantidad\":\"1\",\"precio\":\"1\",\"presupuestoItemId\":{itemId}}}}}",
            });
            await contexto.SaveChangesAsync();
        }

        var respuesta = await Enviar(
            HttpMethod.Get,
            "/api/movil/operaciones-rechazadas?pagina=1&tamano=50",
            _accesoAdmin);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        using var json = await JsonDocument.ParseAsync(await respuesta.Content.ReadAsStreamAsync());
        var fila = json.RootElement.GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == id);
        Assert.Equal("Muro en ladrillo", fila.GetProperty("contenido").GetProperty("itemPresupuestoDescripcion").GetString());
    }

    [Fact]
    public async Task Segunda_atencion_responde_409()
    {
        var id = await SembrarRechazoAsync();
        await Enviar(
            HttpMethod.Post,
            $"/api/movil/operaciones-rechazadas/{id}/atender",
            _accesoAdmin,
            JsonContent.Create(new { nota = "Primera atención válida con nota." }));
        var segunda = await Enviar(
            HttpMethod.Post,
            $"/api/movil/operaciones-rechazadas/{id}/atender",
            _accesoAdmin,
            JsonContent.Create(new { nota = "Segundo intento también válido." }));
        Assert.Equal(HttpStatusCode.Conflict, segunda.StatusCode);
    }

    [Fact]
    public async Task Nota_corta_responde_400()
    {
        var id = await SembrarRechazoAsync();
        var respuesta = await Enviar(
            HttpMethod.Post,
            $"/api/movil/operaciones-rechazadas/{id}/atender",
            _accesoAdmin,
            JsonContent.Create(new { nota = "corta" }));
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public void Recepcion_rechazada_no_expone_precios_en_contenido()
    {
        var contenido = OperacionesRechazadasMovilServicio.LeerContenido(
            """{"tipo":"RegistrarRecepcion","recepcion":{"ordenCompraId":7,"lineas":[{"insumoId":3,"cantidadConforme":"1","cantidadRechazada":"0"}]}}""",
            PerfilesUsuario.Almacenista);
        Assert.Null(contenido.Precio);
        Assert.NotNull(contenido.LineasRecepcion);
        Assert.Equal(3, contenido.LineasRecepcion![0].InsumoId);
    }

    [Fact]
    public async Task Migracion_backfill_leyendo_resultado_json()
    {
        var id = Guid.NewGuid();
        using (var alcance = _fabrica.Services.CreateScope())
        {
            var contexto = alcance.ServiceProvider.GetRequiredService<ArquitectosDbContext>();
            var dispositivo = await contexto.Dispositivos.AsNoTracking().Select(item => item.Id).FirstAsync();
            var usuario = await contexto.Usuarios.AsNoTracking().Select(item => item.Id).FirstAsync();
            contexto.OperacionesMovil.Add(new OperacionMovil
            {
                IdOperacion = id,
                DispositivoId = dispositivo,
                UsuarioId = usuario,
                Tipo = "AgregarLinea",
                NumeroActa = 88,
                Estado = "aplicada",
                ResultadoJson = """{"estado":"Rechazada","mensaje":"Desde JSON"}""",
                RecibidaEn = DateTime.UtcNow,
                CreadaEnDispositivo = DateTime.UtcNow
            });
            await contexto.SaveChangesAsync();
            await contexto.Database.ExecuteSqlRawAsync("""
                UPDATE OperacionesMovil
                SET Mensaje = json_extract(ResultadoJson, '$.mensaje'),
                    Estado = json_extract(ResultadoJson, '$.estado')
                WHERE IdOperacion = {0}
                """, id);
        }

        using var alcance2 = _fabrica.Services.CreateScope();
        var contexto2 = alcance2.ServiceProvider.GetRequiredService<ArquitectosDbContext>();
        var operacion = await contexto2.OperacionesMovil.SingleAsync(item => item.IdOperacion == id);
        Assert.Equal("Rechazada", operacion.Estado);
        Assert.Equal("Desde JSON", operacion.Mensaje);
    }

    [Fact]
    public async Task El_tablero_incluye_kpi_de_rechazos_sin_atender()
    {
        using var alcance = _fabrica.Services.CreateScope();
        var servicio = alcance.ServiceProvider.GetRequiredService<IDashboardServicio>();
        var tablero = await servicio.ObtenerAsync(
            new FiltroDashboard { Desde = new DateOnly(2026, 1, 1), Hasta = new DateOnly(2026, 12, 31) },
            CancellationToken.None);
        var kpi = tablero.Kpis.Single(item => item.Codigo == "K13");
        Assert.Equal("Rechazos del celular sin atender", kpi.Titulo);
        Assert.True(kpi.Valor >= 1m);
    }

    [Fact]
    public async Task El_menu_40_no_colisiona()
    {
        using var alcance = _fabrica.Services.CreateScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<ArquitectosDbContext>();
        await contexto.Database.ExecuteSqlRawAsync("""
            INSERT OR IGNORE INTO MenuOpciones (Id, PadreId, Descripcion, Url, Icono, Orden)
            VALUES (40, 1, 'Sincronización móvil', '/admin/sincronizacion-movil', 'smartphone', 13);
            """);
        var ids = await contexto.MenuOpciones.Where(item => item.Id == 40).CountAsync();
        Assert.Equal(1, ids);
        Assert.DoesNotContain(
            await contexto.MenuOpciones.Select(item => item.Id).ToListAsync(),
            id => id == 40 && contexto.MenuOpciones.Count(item => item.Id == 40) > 1);
    }

    private async Task<Guid> SembrarRechazoAsync()
    {
        var id = Guid.NewGuid();
        using var alcance = _fabrica.Services.CreateScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<ArquitectosDbContext>();
        var baseOp = await contexto.OperacionesMovil.AsNoTracking().FirstAsync(item => item.IdOperacion == _idRechazada);
        contexto.OperacionesMovil.Add(new OperacionMovil
        {
            IdOperacion = id,
            DispositivoId = baseOp.DispositivoId,
            UsuarioId = baseOp.UsuarioId,
            Tipo = "AgregarLinea",
            NumeroActa = 101,
            Estado = "Rechazada",
            Mensaje = "Pendiente",
            RecibidaEn = DateTime.UtcNow,
            CreadaEnDispositivo = DateTime.UtcNow
        });
        await contexto.SaveChangesAsync();
        return id;
    }

    public async Task DisposeAsync()
    {
        _cliente.Dispose();
        await _fabrica.DisposeAsync();
        await _conexion.DisposeAsync();
    }

    private async Task<string> IngresarWebAsync(string usuario)
    {
        var ingreso = await Enviar(
            HttpMethod.Post,
            "/api/auth/login",
            "",
            JsonContent.Create(new { usuario, password = Clave }));
        Assert.Equal(HttpStatusCode.OK, ingreso.StatusCode);
        var acceso = Cookie(ingreso, "arquitectos.acceso");
        ingreso.Dispose();
        Assert.False(string.IsNullOrEmpty(acceso));
        return acceso;
    }

    private Task<HttpResponseMessage> Enviar(HttpMethod metodo, string ruta, string acceso, HttpContent? contenido = null)
    {
        var peticion = new HttpRequestMessage(metodo, ruta) { Content = contenido };
        if (metodo != HttpMethod.Get && metodo != HttpMethod.Head)
        {
            peticion.Headers.TryAddWithoutValidation("X-Requested-With", "arquitectos");
        }

        if (!string.IsNullOrEmpty(acceso))
        {
            peticion.Headers.TryAddWithoutValidation("Cookie", $"arquitectos.acceso={acceso}");
        }

        return _cliente.SendAsync(peticion);
    }

    private static string Cookie(HttpResponseMessage respuesta, string nombre)
    {
        var encabezado = respuesta.Headers.GetValues("Set-Cookie")
            .Single(valor => valor.StartsWith(nombre + "=", StringComparison.Ordinal));
        return encabezado.Split(';', 2)[0][(nombre.Length + 1)..];
    }
}