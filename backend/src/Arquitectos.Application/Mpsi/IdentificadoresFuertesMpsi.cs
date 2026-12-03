using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Arquitectos.Domain.Mpsi;

namespace Arquitectos.Application.Mpsi;

public static class IdentificadoresFuertesMpsi
{
    public const string ContradiccionIdentificador = "ID_ATTRIBUTE_CONTRADICTION";

    public static SupplierProductIdentifier NormalizarGtin(string valor, string? columna)
    {
        var digitos = new string(valor.Where(char.IsDigit).ToArray());
        digitos = digitos.Length is 8 or 12 or 13 or 14 ? digitos.PadLeft(14, '0') : digitos;
        var valido = digitos.Length == 14 && DigitoControlGtin(digitos);
        return new SupplierProductIdentifier
        {
            Type = IdentifierType.Gtin,
            Value = digitos,
            SourceColumn = columna,
            IsValid = valido,
            ValidationMessage = valido ? null : "El GTIN no pasó el dígito de control."
        };
    }

    public static SupplierProductIdentifier NormalizarMpn(string valor, string marca, string? columna)
    {
        var mpn = Regex.Replace(valor.ToUpperInvariant(), @"[\s\-]+", "");
        var brand = RegexMpsiLimpio.QuitarAcentos(marca).Trim().ToUpperInvariant();
        return new SupplierProductIdentifier
        {
            Type = IdentifierType.Mpn,
            Value = mpn,
            Brand = brand,
            SourceColumn = columna,
            IsValid = mpn.Length > 0 && brand.Length > 0,
            ValidationMessage = brand.Length == 0 ? "Falta la marca para el MPN." : null
        };
    }

    public static bool CoincidenIdentificadoresFuertes(
        IEnumerable<SupplierProductIdentifier> izquierda,
        IEnumerable<SupplierProductIdentifier> derecha,
        out bool coincidenciaGtin)
    {
        coincidenciaGtin = false;
        var validosA = izquierda.Where(item => item.IsValid).ToList();
        var validosB = derecha.Where(item => item.IsValid).ToList();
        foreach (var a in validosA)
        {
            foreach (var b in validosB)
            {
                if (a.Type != b.Type)
                {
                    continue;
                }

                if (a.Type == IdentifierType.Gtin && a.Value == b.Value)
                {
                    coincidenciaGtin = true;
                    return true;
                }

                if (a.Type == IdentifierType.Mpn
                    && a.Value == b.Value
                    && string.Equals(a.Brand, b.Brand, StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool DigitoControlGtin(string gtin14)
    {
        var suma = 0;
        for (var i = 0; i < 13; i++)
        {
            var digito = gtin14[i] - '0';
            suma += (i % 2 == 0 ? 3 : 1) * digito;
        }

        var esperado = (10 - (suma % 10)) % 10;
        return gtin14[13] - '0' == esperado;
    }
}

file static class RegexMpsiLimpio
{
    public static string QuitarAcentos(string texto)
    {
        var normalizado = texto.Normalize(NormalizationForm.FormD);
        var builder = new System.Text.StringBuilder(normalizado.Length);
        foreach (var c in normalizado)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(c);
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}