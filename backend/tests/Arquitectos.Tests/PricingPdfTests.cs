using Arquitectos.Application.Pricing;
using Arquitectos.Infrastructure.Pricing;
using Microsoft.AspNetCore.Http;
using QuestPDF.Infrastructure;

namespace Arquitectos.Tests;

public sealed class PricingPdfTests
{
    public PricingPdfTests()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    [Fact]
    public void El_informe_incluye_los_productos_de_la_cotizacion()
    {
        var pdf = GeneradorPdfPricing.Generar("Cotización 02/12/2026", [
            new CotizacionPricingLineaSolicitud("3109023", "Macetero elevado", null, "Bogotá", 669900, 1, null, null),
            new CotizacionPricingLineaSolicitud("CH6797", "Cerradura", null, "Bogotá", 45900, 2, null, null),
        ]);

        Assert.True(pdf.Length > 100);
        Assert.Equal((byte)'%', pdf[0]);
        Assert.Equal((byte)'P', pdf[1]);
        Assert.Equal((byte)'D', pdf[2]);
        Assert.Equal((byte)'F', pdf[3]);

        var solicitud = GeneradorPdfPricing.Generar("Cotización 02/12/2026", [
            new CotizacionPricingLineaSolicitud("3109023", "Macetero elevado", null, "Bogotá", 669900, 1, null, null),
        ], sinPrecios: true);
        Assert.True(solicitud.Length > 100);
        Assert.NotEqual(pdf, solicitud);
    }

    [Fact]
    public void Sin_productos_no_se_imprime()
    {
        var error = Assert.Throws<PricingException>(() => GeneradorPdfPricing.Generar(null, []));
        Assert.Equal(StatusCodes.Status400BadRequest, error.CodigoEstado);
    }
}
