namespace Arquitectos.Application.Mpsi;

public static class ParesUnidad
{
    public const string Conversion = "conversion";
    public const string NoComparable = "no comparable";

    public static string Estado(string desde, string hacia, IEnumerable<(string Desde, string Hacia)> filas)
    {
        if (string.Equals(desde, hacia, StringComparison.OrdinalIgnoreCase))
        {
            return Conversion;
        }

        var hay = filas.Any(fila =>
            (Misma(fila.Desde, desde) && Misma(fila.Hacia, hacia))
            || (Misma(fila.Desde, hacia) && Misma(fila.Hacia, desde)));
        return hay ? Conversion : NoComparable;
    }

    private static bool Misma(string izquierda, string derecha) =>
        string.Equals(izquierda, derecha, StringComparison.OrdinalIgnoreCase);
}
