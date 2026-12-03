using System.Globalization;
using System.Text.RegularExpressions;

namespace Arquitectos.Application.Mpsi;

public static partial class MedidasMpsi
{
    public static bool TryPulgadaDesdeFraccion(string fragmento, out decimal pulgadas)
    {
        pulgadas = 0;
        var texto = fragmento.Trim().TrimEnd('"', '\'');
        if (texto.Length == 0)
        {
            return false;
        }

        var mixta = Regex.Match(texto, @"^(?<entero>\d+)\s*[-\s](?<num>\d+)\s*/\s*(?<den>\d+)$", RegexOptions.CultureInvariant);
        if (mixta.Success
            && int.TryParse(mixta.Groups["entero"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var entero)
            && int.TryParse(mixta.Groups["num"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var numerador)
            && int.TryParse(mixta.Groups["den"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var denominador)
            && denominador > 0)
        {
            pulgadas = entero + numerador / (decimal)denominador;
            return true;
        }

        var espacio = Regex.Match(texto, @"^(?<entero>\d+)\s+(?<num>\d+)\s*/\s*(?<den>\d+)$", RegexOptions.CultureInvariant);
        if (espacio.Success
            && int.TryParse(espacio.Groups["entero"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out entero)
            && int.TryParse(espacio.Groups["num"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out numerador)
            && int.TryParse(espacio.Groups["den"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out denominador)
            && denominador > 0)
        {
            pulgadas = entero + numerador / (decimal)denominador;
            return true;
        }

        var simple = Regex.Match(texto, @"^(?<num>\d+)\s*/\s*(?<den>\d+)$", RegexOptions.CultureInvariant);
        if (simple.Success
            && int.TryParse(simple.Groups["num"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out numerador)
            && int.TryParse(simple.Groups["den"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out denominador)
            && denominador > 0)
        {
            pulgadas = numerador / (decimal)denominador;
            return true;
        }

        return decimal.TryParse(texto, NumberStyles.Number, CultureInfo.InvariantCulture, out pulgadas);
    }

    public static bool TryPulgadaDesdeNumeroVarilla(int numero, out decimal pulgadas)
    {
        pulgadas = numero / 8m;
        return numero is >= 2 and <= 18;
    }

    public static string UnificarFraccionPulgada(string texto) =>
        FraccionPulgada().Replace(texto, coincidencia =>
        {
            var cuerpo = coincidencia.Groups[1].Value.Trim();
            if (TryPulgadaDesdeFraccion(cuerpo, out var valor))
            {
                return valor.ToString("0.####", CultureInfo.InvariantCulture) + "\"";
            }

            return coincidencia.Value;
        });

    [GeneratedRegex(@"(?<![\d\w/])(\d+\s*-\s*\d+\s*/\s*\d+|\d+\s+\d+\s*/\s*\d+|\d+\s*/\s*\d+)""?", RegexOptions.CultureInvariant)]
    private static partial Regex FraccionPulgada();
}