using System.IO.Compression;
using System.Text;

namespace Arquitectos.Infrastructure.Mpsi;

public static class ValidadorLibroMpsi
{
    public const int TamanoMaximo = 10 * 1024 * 1024;
    public const int HojasMaximas = 20;
    public const int ColumnasMaximas = 200;
    public const int FilasMaximas = 20_000;
    public const long DescomprimidoMaximo = 100L * 1024 * 1024;
    public const int RelacionMaxima = 100;

    public static string? Revisar(string? nombre, Stream archivo)
    {
        if (!string.Equals(Path.GetExtension(nombre), ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            return "El archivo debe ser un libro .xlsx.";
        }

        if (!archivo.CanSeek)
        {
            return "No se pudo leer el archivo.";
        }

        if (archivo.Length == 0 || archivo.Length > TamanoMaximo)
        {
            return "El archivo supera el tamaño permitido de 10 MB.";
        }

        try
        {
            var firma = new byte[4];
            var leidos = archivo.Read(firma, 0, firma.Length);
            if (leidos < 4 || firma[0] != 0x50 || firma[1] != 0x4B || firma[2] != 0x03 || firma[3] != 0x04)
            {
                return "El archivo no es un libro de Excel válido.";
            }

            archivo.Position = 0;
            using var zip = new ZipArchive(archivo, ZipArchiveMode.Read, leaveOpen: true);
            long total = 0;
            foreach (var entrada in zip.Entries)
            {
                if (RutaAnomala(entrada.FullName))
                {
                    return "El libro contiene una ruta interna no permitida.";
                }

                if (entrada.Length > DescomprimidoMaximo || total > DescomprimidoMaximo - entrada.Length)
                {
                    return "El libro descomprimido supera 100 MB.";
                }

                if (entrada.CompressedLength > 0 && entrada.Length / entrada.CompressedLength > RelacionMaxima)
                {
                    return "El libro supera la relación de compresión permitida.";
                }

                total += entrada.Length;
                if (TieneDtd(entrada))
                {
                    return "El libro contiene una definición de documento no permitida.";
                }
            }

            return null;
        }
        catch (InvalidDataException)
        {
            return "El archivo no es un libro de Excel válido.";
        }
        finally
        {
            if (archivo.CanSeek)
            {
                archivo.Position = 0;
            }
        }
    }

    private static bool RutaAnomala(string ruta) =>
        ruta.Contains("..", StringComparison.Ordinal)
        || ruta.Contains(':', StringComparison.Ordinal)
        || ruta.StartsWith('/')
        || ruta.StartsWith('\\');

    private static bool TieneDtd(ZipArchiveEntry entrada)
    {
        if (!entrada.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) || entrada.Length == 0)
        {
            return false;
        }

        using var flujo = entrada.Open();
        var buffer = new byte[Math.Min(entrada.Length, 65_536)];
        var leidos = flujo.Read(buffer, 0, buffer.Length);
        var texto = Encoding.UTF8.GetString(buffer, 0, leidos);
        return texto.Contains("<!DOCTYPE", StringComparison.OrdinalIgnoreCase)
            || texto.Contains("<!ENTITY", StringComparison.OrdinalIgnoreCase);
    }
}
