using System.Globalization;
using System.Text;
using System.Text.Json;
using Arquitectos.Application.Mpsi;
using ClosedXML.Excel;

namespace Arquitectos.Infrastructure.Mpsi;

public sealed record FilaCruda(
    int Numero,
    IReadOnlyList<string?> Textos,
    IReadOnlyDictionary<int, decimal> Numeros,
    string Payload,
    bool Formula,
    bool FormulaSinValor);

public sealed record HojaImportada(
    string Nombre,
    bool Visible,
    int EncabezadoSugerido,
    IReadOnlyList<string> Encabezados,
    IReadOnlyDictionary<string, int?> MapeoSugerido,
    IReadOnlyList<FilaCruda> Filas);

public static class LectorImportacionMpsi
{
    private static readonly Dictionary<string, string[]> Sinonimos = new(StringComparer.Ordinal)
    {
        ["codigo"] = ["codigo", "cod", "ref", "referencia"],
        ["descripcion"] = ["descripcion", "desc", "producto"],
        ["unidad"] = ["unidad", "und", "um"],
        ["precio"] = ["precio", "valor", "vlr"],
        ["gtin"] = ["gtin", "ean", "codigo de barras"],
        ["marca"] = ["marca"],
        ["referenciaFabricante"] = ["referencia fabricante", "mpn", "ref fabricante"]
    };

    public static string? Leer(Stream archivo, out IReadOnlyList<HojaImportada> hojas, CancellationToken cancellationToken = default)
    {
        hojas = [];
        try
        {
            using var libro = new XLWorkbook(archivo);
            if (libro.Worksheets.Count > ValidadorLibroMpsi.HojasMaximas)
            {
                return $"El libro supera las {ValidadorLibroMpsi.HojasMaximas} hojas.";
            }

            var leidas = new List<HojaImportada>();
            foreach (var hoja in libro.Worksheets)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var columnas = hoja.LastColumnUsed()?.ColumnNumber() ?? 0;
                var ultima = hoja.LastRowUsed()?.RowNumber() ?? 0;
                if (columnas > ValidadorLibroMpsi.ColumnasMaximas)
                {
                    return $"La hoja {hoja.Name} supera las {ValidadorLibroMpsi.ColumnasMaximas} columnas.";
                }

                if (ultima > ValidadorLibroMpsi.FilasMaximas)
                {
                    return $"La hoja {hoja.Name} supera las {ValidadorLibroMpsi.FilasMaximas} filas.";
                }

                var encabezado = DetectarEncabezado(hoja, Math.Min(ultima, 20));
                var titulos = FilaTexto(hoja, encabezado, columnas);
                var filas = new List<FilaCruda>();
                for (var numero = encabezado + 1; numero <= ultima; numero++)
                {
                    filas.Add(LeerFila(hoja, numero, columnas));
                }

                leidas.Add(new HojaImportada(
                    hoja.Name,
                    hoja.Visibility == XLWorksheetVisibility.Visible,
                    encabezado,
                    titulos,
                    Sugerir(titulos),
                    filas));
            }

            hojas = leidas;
            return null;
        }
        catch (Exception)
        {
            return "No se pudo abrir el libro.";
        }
    }

    public static int DetectarEncabezado(IXLWorksheet hoja, int hasta)
    {
        for (var fila = 1; fila <= hasta; fila++)
        {
            var textos = 0;
            var columna = hoja.LastColumnUsed()?.ColumnNumber() ?? 0;
            for (var indice = 1; indice <= columna; indice++)
            {
                var celda = hoja.Cell(fila, indice);
                if (celda.DataType == XLDataType.Text && !string.IsNullOrWhiteSpace(celda.GetString()))
                {
                    textos++;
                }
            }

            if (textos >= 3)
            {
                return fila;
            }
        }

        return 1;
    }

    public static IReadOnlyDictionary<string, int?> Sugerir(IReadOnlyList<string> encabezados)
    {
        var mapa = new Dictionary<string, int?>(StringComparer.Ordinal);
        foreach (var campo in Sinonimos.Keys)
        {
            int? columna = null;
            for (var indice = 0; indice < encabezados.Count; indice++)
            {
                var normal = Normalizar(encabezados[indice]);
                if (Sinonimos[campo].Contains(normal, StringComparer.Ordinal))
                {
                    columna = indice + 1;
                    break;
                }
            }

            mapa[campo] = columna;
        }

        return mapa;
    }

    private static FilaCruda LeerFila(IXLWorksheet hoja, int numero, int columnas)
    {
        var textos = new List<string?>(columnas);
        var numeros = new Dictionary<int, decimal>();
        var formula = false;
        var formulaSinValor = false;
        for (var indice = 1; indice <= columnas; indice++)
        {
            var celda = hoja.Cell(numero, indice);
            if (celda.HasFormula)
            {
                formula = true;
                if (celda.CachedValue.IsBlank)
                {
                    formulaSinValor = true;
                    textos.Add(null);
                    continue;
                }
            }

            if (celda.DataType == XLDataType.Number || (celda.HasFormula && celda.CachedValue.IsNumber))
            {
                var valor = celda.HasFormula ? celda.CachedValue.GetNumber() : celda.GetDouble();
                numeros[indice] = (decimal)valor;
                textos.Add(valor.ToString(CultureInfo.InvariantCulture));
            }
            else
            {
                var texto = celda.GetString();
                textos.Add(string.IsNullOrWhiteSpace(texto) ? null : texto);
            }
        }

        return new FilaCruda(numero, textos, numeros, JsonSerializer.Serialize(textos), formula, formulaSinValor);
    }

    public static FilaEntrada ConMapeo(FilaCruda fila, MapeoColumnas mapeo)
    {
        string? Texto(int? columna) => columna is int indice && indice > 0 && indice <= fila.Textos.Count ? fila.Textos[indice - 1] : null;
        decimal? Numero(int columna) => fila.Numeros.TryGetValue(columna, out var valor) ? valor : null;
        return new FilaEntrada(
            fila.Numero,
            Texto(mapeo.Codigo),
            Texto(mapeo.Descripcion),
            Texto(mapeo.Unidad),
            Texto(mapeo.Precio),
            Numero(mapeo.Precio),
            fila.Payload,
            fila.FormulaSinValor,
            fila.Formula);
    }

    private static List<string> FilaTexto(IXLWorksheet hoja, int fila, int columnas)
    {
        var textos = new List<string>(columnas);
        for (var indice = 1; indice <= columnas; indice++)
        {
            textos.Add(hoja.Cell(fila, indice).GetString().Trim());
        }

        return textos;
    }

    public static string Normalizar(string texto)
    {
        var form = texto.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(form.Length);
        foreach (var caracter in form)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(caracter) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(caracter);
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}

public sealed record MapeoColumnas(int Codigo, int Descripcion, int Unidad, int Precio, int? Gtin, int? Marca, int? ReferenciaFabricante);
