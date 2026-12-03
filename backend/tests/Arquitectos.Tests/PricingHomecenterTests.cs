using System.Net;
using System.Text.Json;
using Arquitectos.Infrastructure.Pricing;
using Microsoft.Extensions.Options;

namespace Arquitectos.Tests;

public sealed class PricingHomecenterTests
{
    [Fact]
    public async Task La_sesion_se_reutiliza_hasta_que_vence()
    {
        var controlador = new ControladorPricing();
        using var http = new HttpClient(controlador) { BaseAddress = new Uri("https://pricing.test/") };
        var cliente = new ClientePricingHomecenter(
            http,
            Options.Create(new OpcionesPricing { Usuario = "oscar", Contrasena = "secreto" }),
            new SesionPricing());

        await cliente.BuscarAsync("taladro", null, "bogota", 1, 20, CancellationToken.None);
        await cliente.BuscarAsync(null, "420725", null, 1, 20, CancellationToken.None);

        Assert.Equal(1, controlador.Logins);
        Assert.Equal(2, controlador.Busquedas);
        Assert.Contains("nombre=taladro", controlador.Rutas[0], StringComparison.Ordinal);
        Assert.Contains("ciudad=bogota", controlador.Rutas[0], StringComparison.Ordinal);
        Assert.Contains("sku=420725", controlador.Rutas[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_nombre_y_numero_consulta_solo_el_numero()
    {
        var controlador = new ControladorPricing();
        using var http = new HttpClient(controlador) { BaseAddress = new Uri("https://pricing.test/") };
        var cliente = new ClientePricingHomecenter(
            http,
            Options.Create(new OpcionesPricing { Usuario = "oscar", Contrasena = "secreto" }),
            new SesionPricing());

        await cliente.BuscarAsync("calentador", "647447", "armenia", 1, 20, CancellationToken.None);

        Assert.Contains("sku=647447", controlador.Rutas[0], StringComparison.Ordinal);
        Assert.DoesNotContain("nombre=", controlador.Rutas[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_lote_envia_los_codigos_y_la_ciudad()
    {
        var controlador = new ControladorPricing();
        using var http = new HttpClient(controlador) { BaseAddress = new Uri("https://pricing.test/") };
        var cliente = new ClientePricingHomecenter(
            http,
            Options.Create(new OpcionesPricing { Usuario = "oscar", Contrasena = "secreto" }),
            new SesionPricing());

        var lote = await cliente.BuscarLoteAsync(["647447", "455629"], "bogota", CancellationToken.None);

        Assert.Equal(HttpMethod.Post, controlador.Metodos[0]);
        Assert.Contains("/productos/lote", controlador.Rutas[0], StringComparison.Ordinal);
        Assert.Contains("647447", controlador.Cuerpos[0], StringComparison.Ordinal);
        Assert.Contains("bogota", controlador.Cuerpos[0], StringComparison.Ordinal);
        Assert.Equal("647447", lote.Products[0].Sku);
        Assert.Equal("Calentador", lote.Products[0].Name);
        Assert.Equal(250000, lote.Products[0].Offers[0].EffectivePrice);
        Assert.Equal(["455629"], lote.NotFound);
    }

    [Fact]
    public async Task El_lote_de_mas_de_cien_codigos_se_parte()
    {
        var controlador = new ControladorPricing();
        using var http = new HttpClient(controlador) { BaseAddress = new Uri("https://pricing.test/") };
        var cliente = new ClientePricingHomecenter(
            http,
            Options.Create(new OpcionesPricing { Usuario = "oscar", Contrasena = "secreto" }),
            new SesionPricing());

        var codigos = Enumerable.Range(1, 101).Select(numero => numero.ToString()).ToList();
        await cliente.BuscarLoteAsync(codigos, null, CancellationToken.None);

        Assert.Equal(2, controlador.Lotes);
        Assert.DoesNotContain("ciudad", controlador.Cuerpos[0], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Si_el_lote_responde_401_se_renueva_la_sesion()
    {
        var controlador = new ControladorPricing { Rechazos = 1 };
        using var http = new HttpClient(controlador) { BaseAddress = new Uri("https://pricing.test/") };
        var cliente = new ClientePricingHomecenter(
            http,
            Options.Create(new OpcionesPricing { Usuario = "oscar", Contrasena = "secreto" }),
            new SesionPricing());

        var lote = await cliente.BuscarLoteAsync(["3109023"], "bogota", CancellationToken.None);

        Assert.Equal(2, controlador.Logins);
        Assert.Equal("647447", lote.Products[0].Sku);
    }

    [Fact]
    public async Task Sin_credenciales_no_consulta_el_servicio()
    {
        var controlador = new ControladorPricing();
        using var http = new HttpClient(controlador) { BaseAddress = new Uri("https://pricing.test/") };
        var cliente = new ClientePricingHomecenter(http, Options.Create(new OpcionesPricing()), new SesionPricing());

        var error = await Assert.ThrowsAsync<Application.Pricing.PricingException>(() =>
            cliente.BuscarAsync("cemento", null, null, 1, 80, CancellationToken.None));

        Assert.Equal(0, controlador.Logins);
        Assert.Equal(503, error.CodigoEstado);
    }

    private sealed class ControladorPricing : HttpMessageHandler
    {
        public int Logins { get; private set; }

        public int Busquedas { get; private set; }

        public int Lotes { get; private set; }

        public int Rechazos { get; set; }

        public List<string> Rutas { get; } = [];

        public List<string> Cuerpos { get; } = [];

        public List<HttpMethod> Metodos { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var ruta = request.RequestUri?.PathAndQuery ?? "";
            if (ruta.Contains("/login", StringComparison.Ordinal))
            {
                Logins++;
                return Json(HttpStatusCode.OK, new
                {
                    token = "abc",
                    expiresAt = DateTimeOffset.UtcNow.AddHours(2)
                });
            }

            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Equal("abc", request.Headers.Authorization?.Parameter);
            if (Rechazos > 0)
            {
                Rechazos--;
                return new HttpResponseMessage(HttpStatusCode.Unauthorized);
            }

            if (ruta.Contains("/lote", StringComparison.Ordinal))
            {
                Lotes++;
                Metodos.Add(request.Method);
                Rutas.Add(ruta);
                Cuerpos.Add(request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken));
                return Json(HttpStatusCode.OK, new
                {
                    products = new[]
                    {
                        new
                        {
                            sku = "647447",
                            product = new
                            {
                                ean = "SIN-647447",
                                name = "Calentador",
                                brand = "Challenger",
                                offers = new[] { new { city = "Bogotá", effectivePrice = 250000 } }
                            }
                        },
                        new
                        {
                            sku = "3109023",
                            product = new
                            {
                                ean = "SIN-3109023",
                                name = "Macetero",
                                brand = "Homecenter",
                                offers = new[] { new { city = "Bogotá", effectivePrice = 669900 } }
                            }
                        }
                    },
                    notFound = new[] { "455629" }
                });
            }

            Busquedas++;
            Rutas.Add(ruta);
            return Json(HttpStatusCode.OK, new
            {
                page = 1,
                pageSize = 20,
                totalProducts = 0,
                totalPages = 0,
                products = Array.Empty<object>()
            });
        }

        private static HttpResponseMessage Json(HttpStatusCode codigo, object cuerpo)
        {
            var json = JsonSerializer.Serialize(cuerpo, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            return new HttpResponseMessage(codigo)
            {
                Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
            };
        }
    }
}
