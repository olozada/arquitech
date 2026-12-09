using Arquitectos.Infrastructure.Almacenamiento;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Hosting;

namespace Arquitectos.Tests;

[Collection("AnfitrionApi")]
public sealed class ConfiguracionAlmacenamientoTests : IDisposable
{
    private readonly string _base;
    private readonly string _raiz;
    private readonly string _api;
    private readonly string? _cadenaAnterior;
    private readonly string? _jwtAnterior;
    private readonly string? _almacenamientoAnterior;

    public ConfiguracionAlmacenamientoTests()
    {
        _base = Path.Combine(Path.GetTempPath(), "arquitectos-alm-" + Guid.NewGuid().ToString("N"));
        _raiz = Path.Combine(_base, "repo");
        _api = Path.Combine(_raiz, "backend", "src", "Arquitectos.Api");
        Directory.CreateDirectory(_api);
        File.WriteAllText(Path.Combine(_raiz, ".git"), "gitdir: test");
        File.WriteAllText(Path.Combine(_raiz, "backend", "Arquitectos.sln"), "");
        _cadenaAnterior = Environment.GetEnvironmentVariable("ConnectionStrings__Arquitectos");
        _jwtAnterior = Environment.GetEnvironmentVariable("Jwt__Key");
        _almacenamientoAnterior = Environment.GetEnvironmentVariable("Almacenamiento__RutaBase");
    }

    [Fact]
    public void En_produccion_ruta_relativa_no_arranca()
    {
        PrepararProduccion("datos");
        Environment.SetEnvironmentVariable("Almacenamiento__RutaBase", "datos");

        var excepcion = Assert.ThrowsAny<Exception>(() =>
        {
            using var fabrica = Fabrica(Environments.Production);
            using var cliente = fabrica.CreateClient();
        });

        Assert.Contains("Almacenamiento__RutaBase", Texto(excepcion), StringComparison.Ordinal);
    }

    [Fact]
    public void En_produccion_ruta_dentro_del_content_root_no_arranca()
    {
        var dentro = Path.Combine(_api, "datos-internos");
        PrepararProduccion(dentro);
        Environment.SetEnvironmentVariable("Almacenamiento__RutaBase", dentro);

        var excepcion = Assert.ThrowsAny<Exception>(() =>
        {
            using var fabrica = Fabrica(Environments.Production);
            using var cliente = fabrica.CreateClient();
        });

        Assert.Contains("Almacenamiento__RutaBase", Texto(excepcion), StringComparison.Ordinal);
    }

    [Fact]
    public void En_produccion_ruta_absoluta_fuera_del_content_root_arranca()
    {
        var externa = Path.Combine(Path.GetTempPath(), "arq-datos-prod-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(externa);
        PrepararProduccion(externa);
        Environment.SetEnvironmentVariable("Almacenamiento__RutaBase", externa);

        using var fabrica = Fabrica(Environments.Production);
        using var cliente = fabrica.CreateClient();
        Assert.NotNull(cliente);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("ConnectionStrings__Arquitectos", _cadenaAnterior);
        Environment.SetEnvironmentVariable("Jwt__Key", _jwtAnterior);
        Environment.SetEnvironmentVariable("Almacenamiento__RutaBase", _almacenamientoAnterior);
        if (Directory.Exists(_base))
        {
            Directory.Delete(_base, recursive: true);
        }
    }

    private void PrepararProduccion(string? rutaAlmacenamiento)
    {
        Environment.SetEnvironmentVariable("Jwt__Key", new string('k', 40));
        Environment.SetEnvironmentVariable("ConnectionStrings__Arquitectos", Cadena("ALMACENAMIENTO"));
        if (rutaAlmacenamiento is not null)
        {
            Environment.SetEnvironmentVariable("Almacenamiento__RutaBase", rutaAlmacenamiento);
        }
    }

    private WebApplicationFactory<Program> Fabrica(string entorno) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting(WebHostDefaults.EnvironmentKey, entorno);
            builder.UseContentRoot(_api);
        });

    private static string Cadena(string catalogo) =>
        new SqlConnectionStringBuilder
        {
            DataSource = "variable.local",
            InitialCatalog = catalogo,
            UserID = "variable",
            Password = "variable-secreto",
            TrustServerCertificate = true
        }.ConnectionString;

    private static string Texto(Exception excepcion)
    {
        var partes = new List<string>();
        for (Exception? actual = excepcion; actual is not null; actual = actual.InnerException)
        {
            partes.Add(actual.Message);
        }

        return string.Join(" ", partes);
    }
}