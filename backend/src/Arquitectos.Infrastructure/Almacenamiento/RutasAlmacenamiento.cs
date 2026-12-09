using Arquitectos.Application.Almacenamiento;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Arquitectos.Infrastructure.Almacenamiento;

public sealed class RutasAlmacenamiento : IRutasAlmacenamiento
{
    private readonly string _base;

    public RutasAlmacenamiento(IOptions<OpcionesAlmacenamiento> opciones, IHostEnvironment entorno)
    {
        _base = ResolverRutaBase(opciones.Value.RutaBase, entorno.ContentRootPath);
    }

    internal RutasAlmacenamiento(string rutaBaseResuelta)
    {
        _base = Path.GetFullPath(rutaBaseResuelta);
    }

    public string RutaBaseResuelta => _base;

    public string Recepciones() => AsegurarSubcarpeta("recepciones");

    public string MpsiImportaciones() => AsegurarSubcarpeta("mpsi", "import");

    public string MpsiImportacionProveedor(int proveedorId) =>
        AsegurarSubcarpeta("mpsi", "import", proveedorId.ToString());

    public string PaquetesMovil() => AsegurarSubcarpeta("paquetes-movil");

    public bool PerteneceABase(string rutaAbsoluta)
    {
        if (string.IsNullOrWhiteSpace(rutaAbsoluta))
        {
            return false;
        }

        var normalizada = Path.GetFullPath(rutaAbsoluta);
        return EsPrefijo(_base, normalizada);
    }

    public void VerificarDentroDeBase(string rutaAbsoluta)
    {
        if (!PerteneceABase(rutaAbsoluta))
        {
            throw new InvalidOperationException("La ruta del archivo queda fuera del almacenamiento configurado.");
        }
    }

    public string Relativa(string rutaAbsoluta)
    {
        var normalizada = Path.GetFullPath(rutaAbsoluta);
        VerificarDentroDeBase(normalizada);
        return Path.GetRelativePath(_base, normalizada);
    }

    public string Absoluta(string rutaRelativa)
    {
        if (string.IsNullOrWhiteSpace(rutaRelativa))
        {
            throw new InvalidOperationException("La ruta relativa del archivo no es válida.");
        }

        if (Path.IsPathRooted(rutaRelativa))
        {
            throw new InvalidOperationException("La ruta relativa del archivo no es válida.");
        }

        var segmentos = rutaRelativa.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
        ValidarSegmentos(segmentos);
        var ruta = Path.GetFullPath(Path.Combine([_base, .. segmentos]));
        VerificarDentroDeBase(ruta);
        return ruta;
    }

    public bool TryResolverLectura(string? valorGuardado, out string rutaAbsoluta)
    {
        rutaAbsoluta = "";
        if (string.IsNullOrWhiteSpace(valorGuardado))
        {
            return false;
        }

        try
        {
            if (Path.IsPathRooted(valorGuardado))
            {
                var legada = ExtraerRelativaLegada(valorGuardado);
                if (legada is null)
                {
                    return false;
                }

                rutaAbsoluta = Absoluta(legada);
                return true;
            }

            rutaAbsoluta = Absoluta(valorGuardado);
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    public string NuevoArchivoAdjunto(string? nombreUsuario)
    {
        var extension = ExtensionAdjuntoPermitida(nombreUsuario);
        var carpeta = Recepciones();
        var ruta = Path.Combine(carpeta, $"{Guid.NewGuid():N}{extension}");
        VerificarDentroDeBase(ruta);
        return ruta;
    }

    internal static string? ExtraerRelativaLegada(string rutaAbsoluta)
    {
        var normalizada = rutaAbsoluta.Replace('/', '\\');
        string[] marcadores = ["recepciones\\", "mpsi\\import\\"];
        foreach (var marcador in marcadores)
        {
            var indice = normalizada.IndexOf(marcador, StringComparison.OrdinalIgnoreCase);
            if (indice >= 0)
            {
                return normalizada[indice..];
            }
        }

        return null;
    }

    public static string ResolverRutaBase(string rutaConfigurada, string contentRootPath)
    {
        var configurada = string.IsNullOrWhiteSpace(rutaConfigurada) ? "datos" : rutaConfigurada.Trim();
        var resuelta = Path.IsPathRooted(configurada)
            ? Path.GetFullPath(configurada)
            : Path.GetFullPath(Path.Combine(contentRootPath, configurada));
        return resuelta;
    }

    public static void ValidarAlInicio(string rutaConfigurada, IHostEnvironment entorno)
    {
        if (!entorno.IsProduction())
        {
            return;
        }

        var configurada = string.IsNullOrWhiteSpace(rutaConfigurada) ? "datos" : rutaConfigurada.Trim();
        if (!Path.IsPathRooted(configurada))
        {
            throw new InvalidOperationException(
                "Almacenamiento:RutaBase no es válida en producción: debe ser una ruta absoluta fuera de la carpeta de la API. " +
                "Defínala como variable de entorno Almacenamiento__RutaBase (por ejemplo D:\\ArquitectosDatos).");
        }

        var resuelta = Path.GetFullPath(configurada);
        var raiz = Path.GetFullPath(entorno.ContentRootPath);
        if (EsPrefijo(raiz, resuelta))
        {
            throw new InvalidOperationException(
                "Almacenamiento:RutaBase no es válida en producción: la ruta no puede quedar dentro de la carpeta publicada de la API. " +
                "Use una carpeta externa, por ejemplo D:\\ArquitectosDatos, con la variable de entorno Almacenamiento__RutaBase.");
        }
    }

    private string AsegurarSubcarpeta(params string[] segmentos)
    {
        ValidarSegmentos(segmentos);
        var ruta = Path.GetFullPath(Path.Combine([_base, .. segmentos]));
        VerificarDentroDeBase(ruta);
        Directory.CreateDirectory(ruta);
        return ruta;
    }

    private static void ValidarSegmentos(string[] segmentos)
    {
        foreach (var segmento in segmentos)
        {
            if (string.IsNullOrWhiteSpace(segmento) || segmento.Contains("..", StringComparison.Ordinal) ||
                segmento.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            {
                throw new InvalidOperationException("Segmento de ruta de almacenamiento no válido.");
            }
        }
    }

    private static string ExtensionAdjuntoPermitida(string? nombreUsuario)
    {
        if (!string.IsNullOrEmpty(nombreUsuario) &&
            (nombreUsuario.Contains("..", StringComparison.Ordinal) ||
             nombreUsuario.Contains('/') ||
             nombreUsuario.Contains('\\') ||
             Path.IsPathRooted(nombreUsuario)))
        {
            throw new InvalidOperationException("El nombre del soporte no es válido.");
        }

        var extension = Path.GetExtension(nombreUsuario ?? "").ToLowerInvariant();
        if (extension is not (".pdf" or ".jpg" or ".jpeg" or ".png" or ".webp"))
        {
            throw new InvalidOperationException("El soporte debe ser PDF o imagen.");
        }

        return extension;
    }

    private static bool EsPrefijo(string directorio, string ruta)
    {
        var prefijo = directorio.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        var comparacion = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return ruta.StartsWith(prefijo, comparacion) ||
               string.Equals(ruta.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), directorio, comparacion);
    }
}