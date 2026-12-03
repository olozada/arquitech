using System.Globalization;
using System.Text.RegularExpressions;
using Arquitectos.Domain.Mpsi;

namespace Arquitectos.Application.Mpsi;

public static partial class ExtraccionAtributosMpsi
{
    private static readonly string[] CalibresConocidos = ["8", "10", "12", "14", "16", "18", "20", "1/4", "3/8", "1/2", "5/8", "3/4"];

    public static IReadOnlyList<AtributoExtraido> Extraer(
        int? categoryId,
        string original,
        string busqueda,
        IReadOnlyList<ProductAttributeDefinition> definiciones)
    {
        if (categoryId is not int categoria)
        {
            return [];
        }

        var mapa = definiciones.Where(item => item.CategoryId == categoria && item.IsActive)
            .ToDictionary(item => item.Code, item => item, StringComparer.OrdinalIgnoreCase);
        var extraidos = categoria switch
        {
            1 => ExtraerCemento(busqueda, mapa),
            2 => ExtraerAcero(busqueda, mapa),
            5 or 6 or 7 => ExtraerPvc(busqueda, mapa, categoria),
            4 => ExtraerFerreteria(busqueda, original, mapa),
            _ => []
        };

        return EnriquecerRoles(extraidos, mapa);
    }

    private static List<AtributoExtraido> EnriquecerRoles(IEnumerable<AtributoExtraido> filas, IReadOnlyDictionary<string, ProductAttributeDefinition> mapa) =>
        filas.Select(fila =>
        {
            if (!mapa.TryGetValue(fila.Codigo, out var definicion))
            {
                return fila;
            }

            return fila with { Role = definicion.Role };
        }).ToList();

    private static List<AtributoExtraido> ExtraerCemento(string busqueda, IReadOnlyDictionary<string, ProductAttributeDefinition> mapa)
    {
        var lista = new List<AtributoExtraido>();
        if (mapa.ContainsKey("TIPO"))
        {
            var tipo = busqueda.Contains("blanco", StringComparison.Ordinal) ? "blanco"
                : busqueda.Contains("gris", StringComparison.Ordinal) ? "gris" : null;
            if (tipo is not null)
            {
                lista.Add(Texto("TIPO", tipo, tipo, "tipo-color", 0.9m));
            }
        }

        if (mapa.ContainsKey("CLASIFICACION"))
        {
            var clas = busqueda.Contains("estructural", StringComparison.Ordinal) ? "estructural"
                : Regex.IsMatch(busqueda, @"\bug\b", RegexOptions.CultureInvariant) ? "ug"
                : Regex.IsMatch(busqueda, @"\bart\b", RegexOptions.CultureInvariant) ? "art" : null;
            if (clas is not null)
            {
                lista.Add(Texto("CLASIFICACION", clas, clas, "clasificacion", 0.85m));
            }
        }

        if (mapa.ContainsKey("RESISTENCIA") && Regex.Match(busqueda, @"\b(\d{2,3})\s*(mpa|kg/cm2|kg/cm²)?\b", RegexOptions.CultureInvariant) is { Success: true } resistencia)
        {
            lista.Add(Texto("RESISTENCIA", resistencia.Groups[1].Value, resistencia.Value, "resistencia", 0.8m));
        }

        if (mapa.ContainsKey("PESO_EMPAQUE_KG") && Regex.Match(busqueda, @"\bx\s*(\d+(?:[.,]\d+)?)\s*kg\b", RegexOptions.CultureInvariant) is { Success: true } peso)
        {
            var valor = decimal.Parse(peso.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
            lista.Add(Decimal("PESO_EMPAQUE_KG", valor, peso.Value, "peso-empaque"));
        }

        return lista;
    }

    private static List<AtributoExtraido> ExtraerAcero(string busqueda, IReadOnlyDictionary<string, ProductAttributeDefinition> mapa)
    {
        var lista = new List<AtributoExtraido>();
        if (mapa.ContainsKey("TIPO"))
        {
            var tipo = busqueda.Contains("corrug", StringComparison.Ordinal) ? "corrugada"
                : busqueda.Contains("lisa", StringComparison.Ordinal) ? "lisa"
                : busqueda.Contains("alambre", StringComparison.Ordinal) || busqueda.Contains("alambron", StringComparison.Ordinal) ? "alambre"
                : busqueda.Contains("malla", StringComparison.Ordinal) ? "malla" : null;
            if (tipo is not null)
            {
                lista.Add(Texto("TIPO", tipo, tipo, "tipo-acero", 0.9m));
            }
        }

        if (mapa.ContainsKey("DIAMETRO"))
        {
            var coincidencia = Regex.Match(busqueda, @"(?:n[°o.]?\s*)?(\d+\s*/\s*\d+|\d+(?:[.,]\d+)?)\s*(?:""|pulg|in\b)", RegexOptions.CultureInvariant);
            if (coincidencia.Success)
            {
                var fragmento = coincidencia.Groups[1].Value;
                if (MedidasMpsi.TryPulgadaDesdeFraccion(fragmento, out var pulgadas))
                {
                    lista.Add(Texto("DIAMETRO", pulgadas.ToString("0.####", CultureInfo.InvariantCulture), coincidencia.Value, "diametro", 0.9m));
                }
                else
                {
                    lista.Add(Texto("DIAMETRO", fragmento, coincidencia.Value, "diametro", 0.75m));
                }
            }
        }

        if (mapa.ContainsKey("GRADO") && Regex.Match(busqueda, @"\bgrado\s*(\d+)\b|\b(\d{2,3})\s*mpa\b", RegexOptions.CultureInvariant) is { Success: true } grado)
        {
            var valor = grado.Groups[1].Success ? grado.Groups[1].Value : grado.Groups[2].Value;
            lista.Add(Texto("GRADO", valor, grado.Value, "grado", 0.85m));
        }

        if (mapa.ContainsKey("LONGITUD_BARRA_M") && Regex.Match(busqueda, @"\b(\d+(?:[.,]\d+)?)\s*m\b", RegexOptions.CultureInvariant) is { Success: true } largo)
        {
            var valor = decimal.Parse(largo.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
            lista.Add(Decimal("LONGITUD_BARRA_M", valor, largo.Value, "longitud-barra"));
        }

        return lista;
    }

    private static List<AtributoExtraido> ExtraerPvc(string busqueda, IReadOnlyDictionary<string, ProductAttributeDefinition> mapa, int categoryId)
    {
        var lista = new List<AtributoExtraido>();
        if (mapa.ContainsKey("USO"))
        {
            var uso = categoryId switch
            {
                5 => "presion",
                6 => "sanitario",
                7 => "conduit",
                _ => null
            };
            if (uso is not null)
            {
                lista.Add(Texto("USO", uso, uso, "uso-pvc-categoria", 1m));
            }
        }

        if (mapa.ContainsKey("DIAMETRO") && Regex.Match(busqueda, @"\b(\d+(?:[.,]\d+)?)\s*(?:""|pulg|in\b|mm\b)\b", RegexOptions.CultureInvariant) is { Success: true } diametro)
        {
            lista.Add(Texto("DIAMETRO", diametro.Groups[1].Value, diametro.Value, "diametro-pvc", 0.9m));
        }

        if (mapa.ContainsKey("RDE_CLASE") && Regex.Match(busqueda, @"\brde\s*(\d+(?:[.,]\d+)?)|clase\s*(\d+)\b", RegexOptions.CultureInvariant) is { Success: true } rde)
        {
            var valor = rde.Groups[1].Success ? rde.Groups[1].Value : rde.Groups[2].Value;
            lista.Add(Texto("RDE_CLASE", valor, rde.Value, "rde", 0.85m));
        }

        if (mapa.ContainsKey("TIPO_UNION"))
        {
            var union = busqueda.Contains("soldad", StringComparison.Ordinal) || busqueda.Contains("soldable", StringComparison.Ordinal) ? "soldada"
                : busqueda.Contains("rosc", StringComparison.Ordinal) || busqueda.Contains("roscable", StringComparison.Ordinal) ? "roscada"
                : busqueda.Contains("cepill", StringComparison.Ordinal) ? "cepillada" : null;
            if (union is not null)
            {
                lista.Add(Texto("TIPO_UNION", union, union, "tipo-union", 0.9m));
            }
        }

        if (mapa.ContainsKey("LONGITUD_TUBO_M") && Regex.Match(busqueda, @"\b(\d+(?:[.,]\d+)?)\s*m\b", RegexOptions.CultureInvariant) is { Success: true } largo)
        {
            var valor = decimal.Parse(largo.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
            lista.Add(Decimal("LONGITUD_TUBO_M", valor, largo.Value, "longitud-tubo"));
        }

        return lista;
    }

    private static List<AtributoExtraido> ExtraerFerreteria(string busqueda, string original, IReadOnlyDictionary<string, ProductAttributeDefinition> mapa)
    {
        var lista = new List<AtributoExtraido>();
        if (mapa.ContainsKey("TIPO"))
        {
            var tipo = busqueda.Contains("tornillo", StringComparison.Ordinal) ? "tornillo"
                : busqueda.Contains("puntilla", StringComparison.Ordinal) ? "puntilla"
                : busqueda.Contains("chazo", StringComparison.Ordinal) ? "chazo"
                : busqueda.Contains("perno", StringComparison.Ordinal) ? "perno" : null;
            if (tipo is not null)
            {
                lista.Add(Texto("TIPO", tipo, tipo, "tipo-ferreteria", 0.9m));
            }
        }

        if (mapa.ContainsKey("MEDIDA") && Regex.Match(busqueda, @"\b(\d+(?:[.,]\d+)?)\s*(?:""|pulg|mm|cm|m)\b", RegexOptions.CultureInvariant) is { Success: true } medida)
        {
            lista.Add(Texto("MEDIDA", medida.Groups[1].Value, medida.Value, "medida", 0.85m));
        }

        if (mapa.ContainsKey("MATERIAL"))
        {
            var material = busqueda.Contains("acero", StringComparison.Ordinal) ? "acero"
                : busqueda.Contains("bronce", StringComparison.Ordinal) ? "bronce"
                : busqueda.Contains("inox", StringComparison.Ordinal) || busqueda.Contains("ac inox", StringComparison.Ordinal) ? "inoxidable" : null;
            if (material is not null)
            {
                lista.Add(Texto("MATERIAL", material, material, "material", 0.85m));
            }
        }

        if (mapa.ContainsKey("CALIBRE"))
        {
            var calibre = Regex.Match(busqueda, @"\bcal(?:\.|ibre)?\s*([0-9/]+)\b", RegexOptions.CultureInvariant);
            if (calibre.Success)
            {
                var valor = calibre.Groups[1].Value;
                var conocido = CalibresConocidos.Any(item => string.Equals(item, valor, StringComparison.OrdinalIgnoreCase));
                lista.Add(new AtributoExtraido(
                    "CALIBRE",
                    AttributeRole.Identity,
                    valor,
                    null,
                    calibre.Value,
                    "calibre",
                    conocido ? 0.85m : 0.2m,
                    !conocido));
            }
            else if (Regex.IsMatch(original, @"calibre\s+\w+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            {
                var fragmento = Regex.Match(original, @"calibre\s+\w+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant).Value;
                lista.Add(new AtributoExtraido(
                    "CALIBRE",
                    AttributeRole.Identity,
                    null,
                    null,
                    fragmento,
                    "calibre-desconocido",
                    0,
                    true));
            }
        }

        if (mapa.ContainsKey("ACABADO"))
        {
            var acabado = busqueda.Contains("galvan", StringComparison.Ordinal) ? "galvanizado"
                : busqueda.Contains("pavon", StringComparison.Ordinal) ? "pavonado"
                : busqueda.Contains("zinc", StringComparison.Ordinal) ? "zincado" : null;
            if (acabado is not null)
            {
                lista.Add(Texto("ACABADO", acabado, acabado, "acabado", 0.85m));
            }
        }

        if (mapa.ContainsKey("CANTIDAD_EMPAQUE") && Regex.Match(busqueda, @"\bx\s*(\d+)\s*(?:und|unidades|pzs|piezas)\b", RegexOptions.CultureInvariant) is { Success: true } cantidad)
        {
            var valor = int.Parse(cantidad.Groups[1].Value, CultureInfo.InvariantCulture);
            lista.Add(new AtributoExtraido("CANTIDAD_EMPAQUE", AttributeRole.Presentation, valor.ToString(CultureInfo.InvariantCulture), valor, cantidad.Value, "cantidad-empaque", 0.85m, false));
        }

        return lista;
    }

    private static AtributoExtraido Texto(string codigo, string valor, string fragmento, string regla, decimal confianza) =>
        new(codigo, AttributeRole.Identity, valor, null, fragmento, regla, confianza, false);

    private static AtributoExtraido Decimal(string codigo, decimal valor, string fragmento, string regla) =>
        new(codigo, AttributeRole.Presentation, null, valor, fragmento, regla, 0.9m, false);
}