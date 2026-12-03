using Arquitectos.Application.Pricing;
using Arquitectos.Infrastructure.Informes;
using Microsoft.AspNetCore.Http;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace Arquitectos.Infrastructure.Pricing;

public static class GeneradorPdfPricing
{
    public static byte[] Generar(string? nombre, IReadOnlyList<CotizacionPricingLineaSolicitud>? lineas, bool sinPrecios = false)
    {
        if (lineas is null || lineas.Count == 0)
        {
            throw new PricingException("Agregue productos antes de imprimir.", StatusCodes.Status400BadRequest);
        }

        if (lineas.Count > CotizacionPricingServicio.MaximoLineas)
        {
            throw new PricingException($"El informe admite hasta {CotizacionPricingServicio.MaximoLineas} productos.", StatusCodes.Status400BadRequest);
        }

        var filas = lineas.Select(linea =>
        {
            var articulo = (linea.Nombre ?? "").Trim();
            if (string.IsNullOrWhiteSpace(articulo))
            {
                throw new PricingException("Cada producto necesita un nombre.", StatusCodes.Status400BadRequest);
            }

            if (linea.Precio < 0 || linea.Cantidad <= 0)
            {
                throw new PricingException("El precio y la cantidad deben ser mayores que cero.", StatusCodes.Status400BadRequest);
            }

            var subtotal = decimal.Round(linea.Precio * linea.Cantidad, 2, MidpointRounding.AwayFromZero);
            return (codigo: CodigoVisible(linea.Ean), articulo, ciudad: (linea.Ciudad ?? "").Trim(), linea.Precio, linea.Cantidad, subtotal);
        }).ToList();

        var fecha = FechaBogota();
        var tituloCotizacion = string.IsNullOrWhiteSpace(nombre) ? null : nombre.Trim();
        var ciudades = filas.Select(fila => fila.ciudad).Where(ciudad => ciudad.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return Document.Create(documento =>
        {
            documento.Page(pagina =>
            {
                FormatoDocumentoObra.Preparar(pagina);
                pagina.Content().Column(columna =>
                {
                    columna.Spacing(4);
                    FormatoDocumentoObra.MembreteYTitulo(columna, sinPrecios ? "Solicitud de cotización" : "Informe de Pricing");
                    columna.Item().Text($"Fecha: {FormatoDocumentoObra.Fecha(fecha)}");
                    if (tituloCotizacion is not null)
                    {
                        columna.Item().Text(tituloCotizacion);
                    }

                    if (ciudades.Count > 0)
                    {
                        columna.Item().Text($"Ciudad: {string.Join(", ", ciudades)}");
                    }

                    columna.Item().PaddingTop(8).Table(tabla =>
                    {
                        tabla.ColumnsDefinition(columnas =>
                        {
                            columnas.ConstantColumn(58);
                            columnas.RelativeColumn(6);
                            if (!sinPrecios)
                            {
                                columnas.ConstantColumn(72);
                            }

                            columnas.ConstantColumn(52);
                            if (!sinPrecios)
                            {
                                columnas.ConstantColumn(78);
                            }
                        });
                        tabla.Header(encabezado =>
                        {
                            FormatoDocumentoObra.Encabezado(encabezado.Cell(), "Código");
                            FormatoDocumentoObra.Encabezado(encabezado.Cell(), "Descripción");
                            if (!sinPrecios)
                            {
                                FormatoDocumentoObra.Encabezado(encabezado.Cell(), "Precio");
                            }

                            FormatoDocumentoObra.Encabezado(encabezado.Cell(), "Cantidad");
                            if (!sinPrecios)
                            {
                                FormatoDocumentoObra.Encabezado(encabezado.Cell(), "Total");
                            }
                        });
                        foreach (var fila in filas)
                        {
                            TextoLinea(tabla.Cell(), fila.codigo);
                            TextoLinea(tabla.Cell(), fila.articulo);
                            if (!sinPrecios)
                            {
                                TextoLinea(tabla.Cell(), FormatoDocumentoObra.Moneda(fila.Precio), derecha: true);
                            }

                            TextoLinea(tabla.Cell(), FormatoDocumentoObra.Cantidad(fila.Cantidad), derecha: true);
                            if (!sinPrecios)
                            {
                                TextoLinea(tabla.Cell(), FormatoDocumentoObra.Moneda(fila.subtotal), derecha: true);
                            }
                        }
                    });

                    if (!sinPrecios)
                    {
                        FormatoDocumentoObra.ValorTotal(columna, filas.Sum(fila => fila.subtotal));
                    }
                });
                FormatoDocumentoObra.Pie(pagina);
            });
        }).GeneratePdf();
    }

    private static void TextoLinea(IContainer celda, string texto, bool derecha = false)
    {
        var contenido = FormatoDocumentoObra.Celda(celda);
        if (derecha)
        {
            contenido = contenido.AlignRight();
        }

        var linea = texto.Replace("\r", " ").Replace("\n", " ");
        contenido.Text(descriptor =>
        {
            descriptor.ClampLines(1);
            descriptor.Span(linea);
        });
    }

    private static string CodigoVisible(string? ean)
    {
        var texto = (ean ?? "").Trim();
        var partes = texto.Split('-', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (partes.Length >= 3 && partes[0].Equals("SIN", StringComparison.OrdinalIgnoreCase))
        {
            return string.Join("-", partes.Skip(2));
        }

        return texto;
    }

    private static DateOnly FechaBogota()
    {
        var zona = TimeZoneInfo.FindSystemTimeZoneById(
            OperatingSystem.IsWindows() ? "SA Pacific Standard Time" : "America/Bogota");
        var hoy = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zona);
        return DateOnly.FromDateTime(hoy);
    }
}
