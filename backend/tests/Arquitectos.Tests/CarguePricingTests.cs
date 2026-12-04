using Arquitectos.Application.Pricing;
using Arquitectos.Infrastructure.Pricing;
using ClosedXML.Excel;

namespace Arquitectos.Tests;

public sealed class CarguePricingTests
{
    [Fact]
    public async Task El_excel_busca_el_codigo_y_toma_el_precio_de_la_ciudad()
    {
        using var libro = new XLWorkbook();
        var hoja = libro.AddWorksheet("Productos");
        hoja.Cell(1, 1).Value = "Código";
        hoja.Cell(1, 2).Value = "Cantidad";
        hoja.Cell(2, 1).Value = 647447;
        hoja.Cell(2, 2).Value = 3;
        hoja.Cell(3, 1).Value = "999";
        hoja.Cell(3, 2).Value = 1;
        using var memoria = new MemoryStream();
        libro.SaveAs(memoria);
        memoria.Position = 0;

        var cargue = new CarguePricingServicio(new PricingFijo());
        var resultado = await cargue.CargarAsync(memoria, "lista.xlsx", "armenia", CancellationToken.None);

        var linea = Assert.Single(resultado.Lineas);
        Assert.Equal("647447", linea.Ean);
        Assert.Equal("Calentador 20 L", linea.Nombre);
        Assert.Equal("Armenia", linea.Ciudad);
        Assert.Equal(250000, linea.Precio);
        Assert.Equal(3, linea.Cantidad);
        Assert.Equal(["999"], resultado.NoEncontrados);
    }

    [Fact]
    public void La_cantidad_del_excel_se_toma_junto_al_precio_de_homecenter()
    {
        using var libro = new XLWorkbook();
        var hoja = libro.AddWorksheet("Homecenter Bogotá");
        hoja.Cell(1, 1).Value = "Código";
        hoja.Cell(1, 2).Value = "Descripción";
        hoja.Cell(1, 3).Value = "Precio";
        hoja.Cell(1, 4).Value = "Cantidad";
        hoja.Cell(2, 1).Value = 3109023;
        hoja.Cell(2, 2).Value = "Macetero elevado";
        hoja.Cell(2, 3).Value = 669900;
        hoja.Cell(2, 4).Value = 4;
        using var memoria = new MemoryStream();
        libro.SaveAs(memoria);
        memoria.Position = 0;

        var lectura = CarguePricingServicio.Leer(memoria, "lista.xlsx");

        var pedido = Assert.Single(lectura.Pedidos);
        Assert.Equal("3109023", pedido.Codigo);
        Assert.Equal(4, pedido.Cantidad);
    }

    [Fact]
    public void El_formato_de_homecenter_usa_codigo_descripcion_y_precio()
    {
        using var libro = new XLWorkbook();
        var hoja = libro.AddWorksheet("Homecenter Bogotá");
        hoja.Cell(1, 1).Value = "Código";
        hoja.Cell(1, 2).Value = "Descripción";
        hoja.Cell(1, 3).Value = "Precio";
        hoja.Cell(1, 4).Value = "Cantidad";
        hoja.Cell(2, 1).Value = 3109023;
        hoja.Cell(2, 2).Value = "Macetero elevado";
        hoja.Cell(2, 3).Value = 669900;
        hoja.Cell(2, 4).Value = 1;
        hoja.Cell(3, 1).Value = "CH6797";
        hoja.Cell(3, 2).Value = "Accesorio";
        hoja.Cell(3, 3).Value = 1000;
        hoja.Cell(3, 4).Value = 2;
        for (var fila = 4; fila <= 51; fila++)
        {
            hoja.Cell(fila, 1).Value = 4000000 + fila;
            hoja.Cell(fila, 2).Value = "Producto";
            hoja.Cell(fila, 3).Value = 1000;
            hoja.Cell(fila, 4).Value = fila == 51 ? 50 : 1;
        }

        using var memoria = new MemoryStream();
        libro.SaveAs(memoria);
        memoria.Position = 0;
        var lectura = CarguePricingServicio.Leer(memoria, "homecenter_50_productos.xlsx");

        Assert.Equal("bogota", lectura.Ciudad);
        Assert.Equal(50, lectura.Pedidos.Count);
        Assert.Equal("3109023", lectura.Pedidos[0].Codigo);
        Assert.Equal(1, lectura.Pedidos[0].Cantidad);
        Assert.Equal(2, lectura.Pedidos[1].Cantidad);
        Assert.Equal(50, lectura.Pedidos[^1].Cantidad);
        Assert.Contains("Macetero", lectura.Pedidos[0].Descripcion);
        Assert.Contains(lectura.Pedidos, pedido => pedido.Codigo == "CH6797");
    }

    private sealed class PricingFijo : IPricingServicio
    {
        public Task<ConsultaProductosPricing> BuscarAsync(string? nombre, string? sku, string? ciudad, int pagina, int tamano, CancellationToken cancellationToken)
        {
            var consulta = new ConsultaProductosPricing();
            if (sku == "647447")
            {
                consulta.Products.Add(new ProductoPricing
                {
                    Ean = "SIN-647447",
                    Name = "Calentador 20 L",
                    Brand = "Challenger",
                    Offers =
                    [
                        new OfertaPricing { City = "Bogotá", EffectivePrice = 240000, ScrapeDay = "2026-12-02" },
                        new OfertaPricing { City = "Armenia", EffectivePrice = 250000, ScrapeDay = "2026-12-02", ProductLink = "https://ejemplo" }
                    ]
                });
            }

            return Task.FromResult(consulta);
        }

        public Task<HistoricoPricing> HistoricoAsync(string codigo, int dias, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<LoteProductosPricing> BuscarLoteAsync(IReadOnlyList<string> skus, string? ciudad, CancellationToken cancellationToken)
        {
            var lote = new LoteProductosPricing();
            foreach (var sku in skus)
            {
                if (sku == "647447")
                {
                    lote.Products.Add(new ProductoPricing
                    {
                        Sku = "647447",
                        Ean = "SIN-647447",
                        Name = "Calentador 20 L",
                        Brand = "Challenger",
                        Offers =
                        [
                            new OfertaPricing { City = "Bogotá", EffectivePrice = 240000, ScrapeDay = "2026-12-02" },
                            new OfertaPricing { City = "Armenia", EffectivePrice = 250000, ScrapeDay = "2026-12-02", ProductLink = "https://ejemplo" }
                        ]
                    });
                }
                else
                {
                    lote.NotFound.Add(sku);
                }
            }

            return Task.FromResult(lote);
        }
    }
}
