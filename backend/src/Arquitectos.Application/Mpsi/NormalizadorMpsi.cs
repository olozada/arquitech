using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Arquitectos.Domain.Mpsi;

namespace Arquitectos.Application.Mpsi;

/// <summary>
/// Normalización determinista de descripciones de proveedor (§7). La unidad comercial del Excel
/// (<paramref name="unidadTexto"/>) no aporta atributos en esta fase; el importador la usa aparte.
/// </summary>
public static partial class NormalizadorMpsi
{
    public const string NonLatinChar = "NON_LATIN_CHAR";

    private static readonly string[] SustantivosFerreteria =
        ["tornillo", "perno", "chazo", "puntilla", "tuerca"];

    public static ResultadoNormalizacion Procesar(
        string descripcion,
        string? unidadTexto,
        IReadOnlyList<ProductAttributeDefinition> definiciones,
        IReadOnlyList<ProductCategory> categorias,
        DiccionarioNormalizacionMpsi? diccionario = null)
    {
        _ = unidadTexto;
        diccionario ??= DiccionarioNormalizacionMpsi.Predeterminado;
        var original = descripcion ?? "";
        var avisos = new List<AvisoNormalizacion>();
        if (ContieneNoLatino(original))
        {
            avisos.Add(new AvisoNormalizacion(NonLatinChar, "La descripción contiene caracteres fuera del rango latino; se conservan en el original."));
        }

        var preparado = TraducirSimbolosComunes(original);
        var fracciones = MedidasMpsi.UnificarFraccionPulgada(preparado.ToLowerInvariant());
        var busqueda = FormaBusqueda(fracciones, diccionario, avisos);
        var normalizada = string.Join(' ', original.Trim().Split((char[])[' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries));
        var mapaCategorias = categorias
            .Where(item => !string.IsNullOrWhiteSpace(item.Code))
            .ToDictionary(item => item.Code!, item => item.Id, StringComparer.OrdinalIgnoreCase);
        var (categoriaId, reglaId, fuente) = Clasificar(busqueda, diccionario, mapaCategorias);
        var atributos = ExtraccionAtributosMpsi.Extraer(categoriaId, original, busqueda, definiciones, categorias);

        return new ResultadoNormalizacion(
            original,
            busqueda,
            normalizada,
            avisos,
            categoriaId,
            fuente,
            reglaId,
            atributos);
    }

    public static IReadOnlyList<SupplierProductAttribute> AAtributosPersistidos(
        int supplierProductId,
        ResultadoNormalizacion normalizado,
        IReadOnlyList<ProductAttributeDefinition> definiciones,
        int version)
    {
        var alcance = normalizado.CategoryId is int categoria
            ? definiciones.Where(item => item.CategoryId == categoria)
            : definiciones;
        var porCodigo = alcance.ToDictionary(item => item.Code, item => item, StringComparer.OrdinalIgnoreCase);
        return normalizado.Attributes
            .Where(item => porCodigo.ContainsKey(item.Codigo))
            .Select(item =>
            {
                var definicion = porCodigo[item.Codigo];
                return new SupplierProductAttribute
                {
                    SupplierProductId = supplierProductId,
                    AttributeId = definicion.Id,
                    ValueText = item.ValueText,
                    ValueDecimal = item.ValueDecimal,
                    ValueInteger = item.ValueDecimal is decimal entero && decimal.Truncate(entero) == entero ? (int)entero : null,
                    ValueBoolean = null,
                    RawFragment = item.RawFragment,
                    ExtractionRule = item.ExtractionRule,
                    Confidence = item.Confidence,
                    IsUnknown = item.IsUnknown,
                    Source = AttributeSource.Extracted,
                    NormalizationVersion = version
                };
            })
            .ToList();
    }

    public static string TraducirSimbolosComunes(string texto)
    {
        var conFracciones = RegexFraccionUnicode().Replace(texto, coincidencia =>
        {
            var fraccion = coincidencia.Groups[2].Value switch
            {
                "½" => "1/2",
                "¼" => "1/4",
                "¾" => "3/4",
                _ => coincidencia.Groups[2].Value
            };
            var digito = coincidencia.Groups[1].Value;
            return digito.Length > 0 ? digito + " " + fraccion : fraccion;
        });
        return conFracciones.Replace("²", "2", StringComparison.Ordinal).Replace('º', '°');
    }

    private static string FormaBusqueda(string texto, DiccionarioNormalizacionMpsi diccionario, ICollection<AvisoNormalizacion> avisos)
    {
        var sinAcentos = QuitarAcentos(texto.ToLowerInvariant());
        var latin = FiltrarLatino(sinAcentos);
        if (latin.Length < sinAcentos.Length)
        {
            avisos.Add(new AvisoNormalizacion(NonLatinChar, "Se eliminaron caracteres no latinos de la forma de búsqueda."));
        }

        latin = latin.Replace('*', 'x').Replace('×', 'x').Replace('X', 'x');
        latin = RegexEspacios().Replace(latin, " ");
        foreach (var (abreviatura, destino) in diccionario.Abbreviations.OrderByDescending(item => item.Key.Length))
        {
            latin = RegexMpsi.EscapePalabra(abreviatura, latin, destino);
        }

        latin = NormalizarTokensUnidad(latin);
        return latin.Trim();
    }

    private static string NormalizarTokensUnidad(string texto)
    {
        var sustituciones = new (string patron, string destino)[]
        {
            (@"\bkgs\b", "kg"),
            (@"\bkg\b", "kg"),
            (@"\bmts\b", "m"),
            (@"\bmt\b", "m"),
            (@"\bpulg\b", "pulg"),
            (@"\bin\b", "pulg"),
        };
        var salida = texto;
        foreach (var (patron, destino) in sustituciones)
        {
            salida = Regex.Replace(salida, patron, destino, RegexOptions.CultureInvariant);
        }

        return salida;
    }

    private static (int? CategoryId, string? RuleId, CategorySource Source) Clasificar(
        string busqueda,
        DiccionarioNormalizacionMpsi diccionario,
        IReadOnlyDictionary<string, int> categoriasPorCodigo)
    {
        var coincidencias = diccionario.CategoryRules
            .Where(regla => regla.Keywords.Any(palabra => busqueda.Contains(palabra, StringComparison.Ordinal)))
            .ToList();
        if (coincidencias.Count == 0)
        {
            return (null, null, CategorySource.None);
        }

        var distintas = coincidencias.Select(par => par.CategoryCode).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        ReglaCategoriaMpsi elegida;
        if (distintas.Count == 1)
        {
            elegida = coincidencias.OrderByDescending(regla => regla.Priority).First();
        }
        else if (SustantivosFerreteria.Any(sustantivo => busqueda.Contains(sustantivo, StringComparison.Ordinal))
            && coincidencias.Any(regla => regla.CategoryCode.Equals("FERRETERIA", StringComparison.OrdinalIgnoreCase)))
        {
            elegida = coincidencias
                .Where(regla => regla.CategoryCode.Equals("FERRETERIA", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(regla => regla.Priority)
                .First();
        }
        else
        {
            var ordenadas = coincidencias.OrderByDescending(regla => regla.Priority).ToList();
            var prioridadMaxima = ordenadas[0].Priority;
            var enEmpate = ordenadas
                .Where(regla => regla.Priority == prioridadMaxima)
                .Select(regla => regla.CategoryCode)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (enEmpate.Count > 1)
            {
                return (null, null, CategorySource.None);
            }

            elegida = ordenadas[0];
        }

        return categoriasPorCodigo.TryGetValue(elegida.CategoryCode, out var id)
            ? (id, elegida.Id, CategorySource.Rule)
            : (null, null, CategorySource.None);
    }

    private static bool ContieneNoLatino(string texto) =>
        texto.Any(c => !EsSimboloLatinoPermitido(c) && c > 127 && !EsLatinExtendido(c));

    private static bool EsSimboloLatinoPermitido(char c) =>
        c is '½' or '¼' or '¾' or '²' or '°' or 'º';

    private static bool EsLatinExtendido(char c) =>
        c is >= '\u00C0' and <= '\u024F' or >= '\u1E00' and <= '\u1EFF';

    private static string FiltrarLatino(string texto)
    {
        var builder = new StringBuilder(texto.Length);
        foreach (var c in texto)
        {
            if (c <= 127 || EsLatinExtendido(c) || c is '°' || char.IsWhiteSpace(c) || char.IsDigit(c) || c is '.' or ',' or '/' or '-' or '"' or '\'')
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }

    private static string QuitarAcentos(string texto)
    {
        var normalizado = texto.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalizado.Length);
        foreach (var c in normalizado)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(c);
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex RegexEspacios();

    [GeneratedRegex(@"(\d)?([½¼¾])")]
    private static partial Regex RegexFraccionUnicode();
}

file static class RegexMpsi
{
    public static string EscapePalabra(string palabra, string texto, string destino) =>
        Regex.Replace(
            texto,
            $@"\b{Regex.Escape(palabra)}\b",
            destino,
            RegexOptions.CultureInvariant);
}