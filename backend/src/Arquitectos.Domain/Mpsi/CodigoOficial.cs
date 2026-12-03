using System.Globalization;

namespace Arquitectos.Domain.Mpsi;

public static class CodigoOficial
{
    public static string Formatear(int valor)
    {
        if (valor < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(valor), "El código oficial sale de una secuencia que empieza en 1.");
        }

        return string.Create(CultureInfo.InvariantCulture, $"MAT-{valor:000000}");
    }
}
