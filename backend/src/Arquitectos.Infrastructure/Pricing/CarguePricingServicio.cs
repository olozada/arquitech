using System.Globalization;
using System.Text;
using Arquitectos.Application.Pricing;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Http;

namespace Arquitectos.Infrastructure.Pricing;

public sealed class CarguePricingServicio : ICarguePricing
{
    public const int MaximoCodigos = 200;

    private readonly IPricingServicio _pricing;

    public CarguePricingServicio(IPricingServicio pricing)
    {
        _pricing = pricing;
    }

    public async Task<CarguePricingDto> CargarAsync(
        Stream archivo,
        string nombreArchivo,
        string? ciudad,
        CancellationToken cancellationToken)
    {
        var lectura = Leer(archivo, nombreArchivo);
        var ciudadConsulta = string.IsNullOrWhiteSpace(ciudad) ? lectura.Ciudad : ciudad.Trim();
        var lote = await _pricing.BuscarLoteAsync(
            lectura.Pedidos.Select(pedido => pedido.Codigo).ToList(),
            ciudadConsulta,
            cancellationToken);
        var porSku = new Dictionary<string, ProductoPricing>(StringComparer.OrdinalIgnoreCase);
        foreach (var producto in lote.Products)
        {
            var sku = string.IsNullOrWhiteSpace(producto.Sku) ? producto.Ean : producto.Sku;
            if (!string.IsNullOrWhiteSpace(sku))
            {
                porSku.TryAdd(sku.Trim(), producto);
            }
        }

        var lineas = new List<LineaCarguePricingDto>();
        var noEncontrados = new List<string>();
        var sinPrecio = new List<string>();
        foreach (var pedido in lectura.Pedidos)
        {
            if (!porSku.TryGetValue(pedido.Codigo, out var producto))
            {
                noEncontrados.Add(pedido.Codigo);
                continue;
            }

            var nombre = Nombre(producto.Name, pedido.Descripcion);
            if (string.IsNullOrWhiteSpace(nombre))
            {
                noEncontrados.Add(pedido.Codigo);
                continue;
            }

            var oferta = Elegir(producto, ciudadConsulta);
            if (oferta?.EffectivePrice is not decimal precio)
            {
                sinPrecio.Add(pedido.Codigo);
                continue;
            }

            var codigo = !string.IsNullOrWhiteSpace(producto.Sku)
                ? producto.Sku.Trim()
                : string.IsNullOrWhiteSpace(producto.Ean) ? pedido.Codigo : producto.Ean;
            lineas.Add(new LineaCarguePricingDto(
                codigo,
                nombre,
                string.IsNullOrWhiteSpace(producto.Brand) ? null : producto.Brand.Trim(),
                string.IsNullOrWhiteSpace(oferta.City) ? ciudadConsulta ?? "" : oferta.City,
                decimal.Round(precio, 2, MidpointRounding.AwayFromZero),
                pedido.Cantidad,
                oferta.ScrapeDay,
                oferta.ProductLink));
        }

        return new CarguePricingDto(lineas, noEncontrados, sinPrecio);
    }

    internal static LecturaExcel Leer(Stream archivo, string nombreArchivo)
    {
        if (!Path.GetExtension(nombreArchivo).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            throw new PricingException("El archivo debe ser Excel .xlsx.", StatusCodes.Status400BadRequest);
        }

        XLWorkbook libro;
        try
        {
            libro = new XLWorkbook(archivo);
        }
        catch (Exception)
        {
            throw new PricingException("No se pudo leer el Excel.", StatusCodes.Status400BadRequest);
        }

        using (libro)
        {
            var hoja = libro.Worksheets.FirstOrDefault();
            var usada = hoja?.RangeUsed();
            if (hoja is null || usada is null)
            {
                throw new PricingException("El Excel no tiene filas.", StatusCodes.Status400BadRequest);
            }

            var primera = usada.FirstRow().RowNumber();
            var ultima = usada.LastRow().RowNumber();
            var columnaInicial = usada.FirstColumn().ColumnNumber();
            var columnas = usada.ColumnCount();
            var encabezados = Enumerable.Range(0, columnas)
                .Select(indice => Normalizar(Texto(hoja.Cell(primera, columnaInicial + indice))))
                .ToList();
            var codigo = Indice(encabezados, "codigo", "sku", "numero", "referencia");
            var cantidad = Indice(encabezados, "cantidad", "cantidades", "cant", "qty", "unidades", "unidad");
            var descripcion = Indice(encabezados, "descripcion", "nombre", "producto");
            var inicio = primera + 1;
            if (codigo < 0)
            {
                codigo = 0;
                descripcion = columnas > 1 ? 1 : -1;
                cantidad = -1;
                inicio = primera;
            }

            var acumulado = new Dictionary<string, (decimal Cantidad, string? Descripcion)>(StringComparer.OrdinalIgnoreCase);
            for (var fila = inicio; fila <= ultima; fila++)
            {
                var codigoTexto = Codigo(hoja.Cell(fila, columnaInicial + codigo));
                if (codigoTexto.Length == 0 || EsEncabezado(codigoTexto))
                {
                    continue;
                }

                var unidades = 1m;
                if (cantidad >= 0)
                {
                    var textoCantidad = Texto(hoja.Cell(fila, columnaInicial + cantidad));
                    if (textoCantidad.Length > 0)
                    {
                        if (!decimal.TryParse(textoCantidad, NumberStyles.Number, CultureInfo.InvariantCulture, out unidades)
                            && !decimal.TryParse(textoCantidad, NumberStyles.Number, new CultureInfo("es-CO"), out unidades))
                        {
                            throw new PricingException($"La cantidad del código {codigoTexto} no es válida.", StatusCodes.Status400BadRequest);
                        }

                        if (unidades <= 0)
                        {
                            throw new PricingException($"La cantidad del código {codigoTexto} debe ser mayor que cero.", StatusCodes.Status400BadRequest);
                        }
                    }
                }

                var texto = descripcion >= 0 ? Texto(hoja.Cell(fila, columnaInicial + descripcion)) : "";
                if (acumulado.TryGetValue(codigoTexto, out var previo))
                {
                    acumulado[codigoTexto] = (previo.Cantidad + unidades, string.IsNullOrWhiteSpace(previo.Descripcion) ? texto : previo.Descripcion);
                }
                else
                {
                    acumulado[codigoTexto] = (unidades, string.IsNullOrWhiteSpace(texto) ? null : texto);
                }
            }

            if (acumulado.Count == 0)
            {
                throw new PricingException("El Excel no tiene productos.", StatusCodes.Status400BadRequest);
            }

            if (acumulado.Count > MaximoCodigos)
            {
                throw new PricingException($"El Excel admite hasta {MaximoCodigos} códigos.", StatusCodes.Status400BadRequest);
            }

            return new LecturaExcel(
                CiudadDeHoja(hoja.Name),
                acumulado.Select(item => new PedidoExcel(item.Key, item.Value.Cantidad, item.Value.Descripcion)).ToList());
        }
    }

    private static string? Nombre(string? consultado, string? delArchivo)
    {
        var nombre = consultado?.Trim();
        if (!string.IsNullOrWhiteSpace(nombre))
        {
            return nombre;
        }

        var archivo = delArchivo?.Trim();
        return string.IsNullOrWhiteSpace(archivo) ? null : archivo;
    }

    private static bool EsEncabezado(string codigo) =>
        Normalizar(codigo) is "codigo" or "sku" or "numero" or "referencia";

    private static string? CiudadDeHoja(string nombre)
    {
        var texto = Normalizar(nombre);
        string[] ciudades = ["bogota", "medellin", "barranquilla", "cartagena", "santamarta", "manizales", "armenia", "pereira", "cali", "bucaramanga"];
        return ciudades.FirstOrDefault(ciudad => texto.Contains(ciudad, StringComparison.Ordinal));
    }

    internal sealed record LecturaExcel(string? Ciudad, IReadOnlyList<PedidoExcel> Pedidos);

    internal sealed record PedidoExcel(string Codigo, decimal Cantidad, string? Descripcion);

    private static OfertaPricing? Elegir(ProductoPricing producto, string? ciudad)
    {
        if (!string.IsNullOrWhiteSpace(ciudad))
        {
            var buscada = Normalizar(ciudad);
            var encontrada = producto.Offers.FirstOrDefault(oferta => Normalizar(oferta.City) == buscada);
            if (encontrada is not null)
            {
                return encontrada;
            }
        }

        return producto.Offers.FirstOrDefault(oferta => Normalizar(oferta.City) == "bogota")
            ?? producto.Offers.FirstOrDefault();
    }

    private static int Indice(IReadOnlyList<string> encabezados, params string[] nombres)
    {
        for (var i = 0; i < encabezados.Count; i++)
        {
            if (nombres.Any(nombre => encabezados[i] == nombre || encabezados[i].Contains(nombre, StringComparison.Ordinal)))
            {
                return i;
            }
        }

        return -1;
    }

    private static string Codigo(IXLCell celda)
    {
        if (celda.DataType == XLDataType.Number)
        {
            var numero = celda.GetDouble();
            return Math.Abs(numero - Math.Round(numero)) < 0.0000001
                ? Math.Round(numero).ToString("0", CultureInfo.InvariantCulture)
                : numero.ToString(CultureInfo.InvariantCulture);
        }

        return Texto(celda).Trim();
    }

    private static string Texto(IXLCell celda)
    {
        if (celda.IsEmpty())
        {
            return "";
        }

        if (celda.DataType == XLDataType.Number)
        {
            return celda.GetDouble().ToString(CultureInfo.InvariantCulture);
        }

        return celda.GetString().Trim();
    }

    private static string Normalizar(string valor)
    {
        var texto = valor.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var limpio = new StringBuilder(texto.Length);
        foreach (var caracter in texto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(caracter) != UnicodeCategory.NonSpacingMark && !char.IsWhiteSpace(caracter))
            {
                limpio.Append(caracter);
            }
        }

        return limpio.ToString().Normalize(NormalizationForm.FormC);
    }
}
