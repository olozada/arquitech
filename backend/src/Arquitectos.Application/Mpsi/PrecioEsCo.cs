using System.Globalization;

namespace Arquitectos.Application.Mpsi;

public enum ClasePrecio
{
    Numero,
    Ambiguo,
    Invalido
}

public sealed record PrecioLeido(ClasePrecio Clase, decimal? Valor, string? Aviso);

public static class PrecioEsCo
{
    public const string Ambiguo = "AMBIGUOUS_DECIMAL";

    public static PrecioLeido LeerNativo(decimal valor) =>
        valor < 0 ? new PrecioLeido(ClasePrecio.Invalido, null, null) : new PrecioLeido(ClasePrecio.Numero, Redondear(valor), null);

    public static PrecioLeido Leer(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return new PrecioLeido(ClasePrecio.Invalido, null, null);
        }

        var limpio = texto.Trim().Replace(" ", "", StringComparison.Ordinal).Replace("$", "", StringComparison.Ordinal);
        if (limpio.StartsWith('-'))
        {
            return new PrecioLeido(ClasePrecio.Invalido, null, null);
        }

        if (limpio.Length == 0 || limpio.Any(caracter => !char.IsDigit(caracter) && caracter is not ('.' or ',')))
        {
            return new PrecioLeido(ClasePrecio.Invalido, null, null);
        }

        var puntos = limpio.Count(caracter => caracter == '.');
        var comas = limpio.Count(caracter => caracter == ',');
        if (puntos == 0 && comas == 0)
        {
            return Numero(limpio, false);
        }

        if (comas == 1 && puntos == 0)
        {
            return Numero(limpio.Replace(',', '.'), false);
        }

        if (comas == 0 && puntos == 1)
        {
            var decimales = limpio[(limpio.IndexOf('.') + 1)..];
            return decimales.Length == 3
                ? Numero(limpio.Replace(".", "", StringComparison.Ordinal), true)
                : Numero(limpio, false);
        }

        if (comas == 0 && puntos > 1)
        {
            return Numero(limpio.Replace(".", "", StringComparison.Ordinal), false);
        }

        if (comas == 1 && puntos >= 1 && limpio.LastIndexOf(',') > limpio.LastIndexOf('.'))
        {
            return Numero(limpio.Replace(".", "", StringComparison.Ordinal).Replace(',', '.'), false);
        }

        return new PrecioLeido(ClasePrecio.Invalido, null, null);
    }

    private static PrecioLeido Numero(string texto, bool ambiguo)
    {
        if (!decimal.TryParse(texto, NumberStyles.Number, CultureInfo.InvariantCulture, out var valor) || valor < 0)
        {
            return new PrecioLeido(ClasePrecio.Invalido, null, null);
        }

        return ambiguo
            ? new PrecioLeido(ClasePrecio.Ambiguo, Redondear(valor), Ambiguo)
            : new PrecioLeido(ClasePrecio.Numero, Redondear(valor), valor == 0 ? "PRECIO_CERO" : null);
    }

    private static decimal Redondear(decimal valor) => decimal.Round(valor, 4, MidpointRounding.AwayFromZero);
}
