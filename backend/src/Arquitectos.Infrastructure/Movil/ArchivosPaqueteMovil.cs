using Arquitectos.Application.Almacenamiento;

namespace Arquitectos.Infrastructure.Movil;

public sealed class ArchivosPaqueteMovil(IRutasAlmacenamiento rutas)
{
    public string Directorio()
    {
        var carpeta = rutas.PaquetesMovil();
        Directory.CreateDirectory(carpeta);
        return carpeta;
    }

    public void Borrar(string? ruta)
    {
        if (string.IsNullOrEmpty(ruta))
        {
            return;
        }

        try
        {
            if (File.Exists(ruta))
            {
                File.Delete(ruta);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    public void LimpiarHuerfanos(TimeSpan antiguedad)
    {
        var carpeta = rutas.PaquetesMovil();
        if (!Directory.Exists(carpeta))
        {
            return;
        }

        var limite = DateTime.UtcNow.Subtract(antiguedad);
        foreach (var archivo in Directory.EnumerateFiles(carpeta))
        {
            var nombre = Path.GetFileName(archivo);
            if (!EsTemporal(nombre) || File.GetLastWriteTimeUtc(archivo) >= limite)
            {
                continue;
            }

            Borrar(archivo);
        }
    }

    private static bool EsTemporal(string nombre) =>
        nombre.EndsWith(".sqlite", StringComparison.OrdinalIgnoreCase) ||
        nombre.EndsWith(".sqlite.gz", StringComparison.OrdinalIgnoreCase) ||
        nombre.EndsWith(".sqlite-journal", StringComparison.OrdinalIgnoreCase) ||
        nombre.EndsWith(".sqlite-wal", StringComparison.OrdinalIgnoreCase);
}