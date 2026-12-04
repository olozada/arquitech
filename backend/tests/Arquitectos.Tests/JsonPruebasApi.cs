using System.Text.Json;
using System.Text.Json.Serialization;
using Arquitectos.Api.Configuracion;

namespace Arquitectos.Tests;

internal static class JsonPruebasApi
{
    internal static JsonSerializerOptions Movil { get; } = Crear();

    private static JsonSerializerOptions Crear()
    {
        var opciones = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };
        MpsiJson.Registrar(opciones);
        return opciones;
    }
}