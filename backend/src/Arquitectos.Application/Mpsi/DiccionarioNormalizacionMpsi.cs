using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Arquitectos.Application.Mpsi;

public sealed class DiccionarioNormalizacionMpsi
{
    public const string ArchivoPredeterminado = "mpsi-normalization.v1.json";

    private static readonly Lazy<DiccionarioNormalizacionMpsi> Instancia = new(CargarPredeterminado);

    public int Version { get; init; }

    public IReadOnlyDictionary<string, string> Abbreviations { get; init; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<ReglaCategoriaMpsi> CategoryRules { get; init; } = [];

    public static DiccionarioNormalizacionMpsi Predeterminado => Instancia.Value;

    public static DiccionarioNormalizacionMpsi CargarDesdeArchivo(string ruta)
    {
        var json = File.ReadAllText(ruta);
        return Deserializar(json);
    }

    public static DiccionarioNormalizacionMpsi Deserializar(string json)
    {
        var opciones = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var documento = JsonSerializer.Deserialize<DiccionarioNormalizacionMpsi>(json, opciones)
            ?? throw new InvalidOperationException("El diccionario de normalización MPSI no se pudo leer.");
        return documento;
    }

    private static DiccionarioNormalizacionMpsi CargarPredeterminado()
    {
        var ensamblado = Assembly.GetExecutingAssembly();
        var nombre = ensamblado.GetManifestResourceNames()
            .FirstOrDefault(item => item.EndsWith(ArchivoPredeterminado, StringComparison.OrdinalIgnoreCase));
        if (nombre is null)
        {
            var junto = Path.Combine(AppContext.BaseDirectory, "Mpsi", ArchivoPredeterminado);
            if (File.Exists(junto))
            {
                return CargarDesdeArchivo(junto);
            }

            throw new InvalidOperationException($"No se encontró {ArchivoPredeterminado} embebido ni en Mpsi/.");
        }

        using var flujo = ensamblado.GetManifestResourceStream(nombre)!;
        using var lector = new StreamReader(flujo);
        return Deserializar(lector.ReadToEnd());
    }
}

public sealed class ReglaCategoriaMpsi
{
    [JsonPropertyName("id")]
    public string Id { get; init; } = "";

    [JsonPropertyName("categoryCode")]
    public string CategoryCode { get; init; } = "";

    [JsonPropertyName("priority")]
    public int Priority { get; init; }

    [JsonPropertyName("keywords")]
    public string[] Keywords { get; init; } = [];
}