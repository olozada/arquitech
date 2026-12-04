using System.Text.Json;
using Arquitectos.Application.Movil;
using FluentValidation;

namespace Arquitectos.Tests;

public sealed class ContratoMovilTests
{
    [Fact]
    public void La_solicitud_agregar_linea_v3_se_deserializa_y_valida()
    {
        var json = Leer("movil/v3/sincronizar-solicitud-agregar-linea.json");
        var solicitud = JsonSerializer.Deserialize<SincronizacionMovilSolicitud>(json, JsonPruebasApi.Movil)!;
        Assert.Equal(3, solicitud.VersionEsquema);
        Assert.Single(solicitud.Operaciones);
        Assert.Equal("AgregarLinea", solicitud.Operaciones[0].Tipo);
        Assert.Null(solicitud.Operaciones[0].Aprobado);

        var validacion = new SincronizacionMovilValidador().Validate(solicitud);
        Assert.True(validacion.IsValid, string.Join("; ", validacion.Errors.Select(error => error.ErrorMessage)));
    }

    [Fact]
    public void La_respuesta_agregar_linea_v3_declara_aprobado_nulo()
    {
        var json = Leer("movil/v3/sincronizar-respuesta-agregar-linea-aplicada.json");
        var respuesta = JsonSerializer.Deserialize<SincronizacionMovilRespuesta>(json, JsonPruebasApi.Movil)!;
        var resultado = Assert.Single(respuesta.Resultados);
        Assert.Equal("Aplicada", resultado.Estado);
        Assert.Null(resultado.Aprobado);
        Assert.True(respuesta.RequiereNuevoPaquete);

        using var documento = JsonDocument.Parse(json);
        var resultadoJson = documento.RootElement.GetProperty("resultados")[0];
        Assert.True(
            resultadoJson.TryGetProperty("aprobado", out var aprobadoJson),
            "La respuesta debe incluir la propiedad aprobado.");
        Assert.Equal(JsonValueKind.Null, aprobadoJson.ValueKind);
    }

    private static string Leer(string relativo) =>
        File.ReadAllText(RutaContrato(relativo));

    internal static string RutaContrato(string relativo)
    {
        var directorio = new DirectoryInfo(AppContext.BaseDirectory);
        while (directorio is not null && !File.Exists(Path.Combine(directorio.FullName, "backend", "Arquitectos.sln")))
        {
            directorio = directorio.Parent;
        }

        Assert.NotNull(directorio);
        return Path.Combine(directorio!.FullName, "contratos", relativo);
    }
}