using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Arquitectos.Domain.Mpsi;

namespace Arquitectos.Application.Mpsi;

public static partial class NormalizadorMpsi
{
    public const string NonLatinChar = "NON_LATIN_CHAR";

    private static readonly Dictionary<string, int> CategoriaPorCodigo = new(StringComparer.OrdinalIgnoreCase)
    {
        ["CEMENTO"] = 1,
        ["ACERO"] = 2,
        ["PVC"] = 3,
        ["FERRETERIA"] = 4,
        ["PVC_PRESION"] = 5,
        ["PVC_SANITARIO"] = 6,
        ["PVC_CONDUIT"] = 7
    };

    public static ResultadoNormalizacion Procesar(
        string descripcion,
        string? unidadTexto,
        IReadOnlyList<ProductAttributeDefinition> definiciones,
        DiccionarioNormalizacionMpsi? diccionario = null)
    {
        diccionario ??= DiccionarioNormalizacionMpsi.Predeterminado;
        var original = descripcion ?? "";
        var avisos = new List<AvisoNormalizacion>();
        if (ContieneNoLatino(original))
        {
            avisos.Add(new AvisoNormalizacion(NonLatinChar, "La descripción contiene caracteres fuera del rango latino; se conservan en el original."));
        }

        var fracciones = MedidasMpsi.UnificarFraccionPulgada(original.ToLowerInvariant());
        var busqueda = FormaBusqueda(fracciones, diccionario, avisos);
        var normalizada = string.Join(' ', original.Trim().Split((char[])[' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries));
        var (categoriaId, reglaId, fuente) = Clasificar(busqueda, diccionario);
        var atributos = ExtraccionAtributosMpsi.Extraer(categoriaId, original, busqueda, definiciones);
        if (!string.IsNullOrWhiteSpace(unidadTexto))
        {
            atributos = atributos.Concat(ExtraerPresentacionUnidad(unidadTexto.Trim())).ToList();
        }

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

    private static IEnumerable<AtributoExtraido> ExtraerPresentacionUnidad(string unidad)
    {
        yield break;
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
        var reemplazos = new (string patron, string destino)[]
        {
            (@"\b\d+\s*mm\b", " mm"),
            (@"\b\d+\s*cm\b", " cm"),
            (@"\b\d+\s*m\b", " m"),
            (@"\bkg\b", " kg"),
            (@"\bkgs\b", " kg"),
            (@"\bmt\b", " m"),
            (@"\bmts\b", " m"),
            (@"\bpulg\b", " pulg"),
            (@"\bin\b", " pulg"),
            (@"\b""""", " pulg")
        };
        var salida = texto;
        foreach (var (patron, destino) in reemplazos)
        {
            salida = Regex.Replace(salida, patron, destino, RegexOptions.CultureInvariant);
        }

        return salida;
    }

    private static (int? CategoryId, string? RuleId, CategorySource Source) Clasificar(string busqueda, DiccionarioNormalizacionMpsi diccionario)
    {
        var coincidencias = diccionario.CategoryRules
            .OrderByDescending(regla => regla.Priority)
            .Select(regla => (regla, coincide: regla.Keywords.Any(palabra => busqueda.Contains(palabra, StringComparison.Ordinal))))
            .Where(par => par.coincide)
            .ToList();
        if (coincidencias.Count == 0)
        {
            return (null, null, CategorySource.None);
        }

        var distintas = coincidencias.Select(par => par.regla.CategoryCode).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (distintas.Count > 1)
        {
            return (null, null, CategorySource.None);
        }

        var elegida = coincidencias[0].regla;
        return CategoriaPorCodigo.TryGetValue(elegida.CategoryCode, out var id)
            ? (id, elegida.Id, CategorySource.Rule)
            : (null, null, CategorySource.None);
    }

    private static bool ContieneNoLatino(string texto) =>
        texto.Any(c => c > 127 && !EsLatinExtendido(c));

    private static bool EsLatinExtendido(char c) =>
        c is >= '\u00C0' and <= '\u024F' or >= '\u1E00' and <= '\u1EFF';

    private static string FiltrarLatino(string texto)
    {
        var builder = new StringBuilder(texto.Length);
        foreach (var c in texto)
        {
            if (c <= 127 || EsLatinExtendido(c) || char.IsWhiteSpace(c) || char.IsDigit(c) || c is '.' or ',' or '/' or '-' or '"' or '\'')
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

    [System.Text.RegularExpressions.GeneratedRegex(@"\s+")]
    private static partial System.Text.RegularExpressions.Regex RegexEspacios();
}

file static class RegexMpsi
{
    public static string EscapePalabra(string palabra, string texto, string destino) =>
        System.Text.RegularExpressions.Regex.Replace(
            texto,
            $@"\b{System.Text.RegularExpressions.Regex.Escape(palabra)}\b",
            destino,
            System.Text.RegularExpressions.RegexOptions.CultureInvariant);
}