using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Arquitectos.Application.Pricing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace Arquitectos.Infrastructure.Pricing;

public sealed class ClientePricingHomecenter : IPricingServicio
{
    public const int MaximoLote = 100;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly OpcionesPricing _opciones;
    private readonly SesionPricing _sesion;

    public ClientePricingHomecenter(HttpClient http, IOptions<OpcionesPricing> opciones, SesionPricing sesion)
    {
        _http = http;
        _opciones = opciones.Value;
        _sesion = sesion;
    }

    public async Task<ConsultaProductosPricing> BuscarAsync(
        string? nombre,
        string? sku,
        string? ciudad,
        int pagina,
        int tamano,
        CancellationToken cancellationToken)
    {
        var nombreLimpio = nombre?.Trim();
        var skuLimpio = sku?.Trim();
        if (string.IsNullOrWhiteSpace(nombreLimpio) && string.IsNullOrWhiteSpace(skuLimpio))
        {
            throw new PricingException("Indique el nombre o el número de producto.", StatusCodes.Status400BadRequest);
        }

        var consulta = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["page"] = Math.Max(1, pagina).ToString(),
            ["pageSize"] = Math.Clamp(tamano <= 0 ? 20 : tamano, 1, 50).ToString()
        };
        if (!string.IsNullOrWhiteSpace(skuLimpio))
        {
            consulta["sku"] = skuLimpio;
        }
        else
        {
            consulta["nombre"] = nombreLimpio;
        }

        if (!string.IsNullOrWhiteSpace(ciudad))
        {
            consulta["ciudad"] = ciudad.Trim();
        }

        var ruta = QueryHelpers.AddQueryString("api/public/homecenter/productos", consulta);
        var resultado = await ConsultarAsync<ConsultaProductosPricing>(ruta, cancellationToken);
        return resultado ?? new ConsultaProductosPricing();
    }

    public async Task<HistoricoPricing> HistoricoAsync(string codigo, int dias, CancellationToken cancellationToken)
    {
        var codigoLimpio = codigo?.Trim();
        if (string.IsNullOrWhiteSpace(codigoLimpio))
        {
            throw new PricingException("Indique el código del producto.", StatusCodes.Status400BadRequest);
        }

        var diasValidos = Math.Clamp(dias <= 0 ? 30 : dias, 1, 365);
        var ruta = QueryHelpers.AddQueryString(
            $"api/public/homecenter/productos/{Uri.EscapeDataString(codigoLimpio)}/historico",
            new Dictionary<string, string?> { ["dias"] = diasValidos.ToString() });
        var resultado = await ConsultarAsync<HistoricoPricing>(ruta, cancellationToken);
        return resultado ?? new HistoricoPricing { Ean = codigoLimpio };
    }

    public async Task<LoteProductosPricing> BuscarLoteAsync(
        IReadOnlyList<string> skus,
        string? ciudad,
        CancellationToken cancellationToken)
    {
        var codigos = (skus ?? [])
            .Select(sku => sku?.Trim() ?? "")
            .Where(sku => sku.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (codigos.Count == 0)
        {
            return new LoteProductosPricing();
        }

        var lote = new LoteProductosPricing();
        var ciudadLimpia = string.IsNullOrWhiteSpace(ciudad) ? null : ciudad.Trim();
        foreach (var bloque in codigos.Chunk(MaximoLote))
        {
            var cuerpo = new Dictionary<string, object> { ["skus"] = bloque };
            if (ciudadLimpia is not null)
            {
                cuerpo["ciudad"] = ciudadLimpia;
            }

            var parcial = await EnviarJsonAsync<RespuestaLote>(
                "api/public/homecenter/productos/lote",
                cuerpo,
                cancellationToken);
            if (parcial is null)
            {
                continue;
            }

            lote.Products.AddRange(parcial.Products.Select(Aplanar));
            lote.NotFound.AddRange(parcial.NotFound);
        }

        return lote;
    }

    private async Task<T?> ConsultarAsync<T>(string ruta, CancellationToken cancellationToken)
    {
        for (var intento = 0; intento < 5; intento++)
        {
            var token = await TokenAsync(cancellationToken);
            using var respuesta = await EnviarAsync(ruta, token, cancellationToken);
            if (respuesta.StatusCode == HttpStatusCode.Unauthorized)
            {
                _sesion.Invalidar();
                continue;
            }

            if (respuesta.StatusCode == HttpStatusCode.TooManyRequests)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(700 * (intento + 1)), cancellationToken);
                continue;
            }

            return await LeerAsync<T>(respuesta, cancellationToken);
        }

        throw new PricingException(
            "Homecenter limitó las consultas. Espere un momento y vuelva a cargar el Excel.",
            StatusCodes.Status429TooManyRequests);
    }

    private async Task<string> TokenAsync(CancellationToken cancellationToken)
    {
        return await _sesion.ObtenerAsync(async ct =>
        {
            if (string.IsNullOrWhiteSpace(_opciones.Usuario) || string.IsNullOrWhiteSpace(_opciones.Contrasena))
            {
                throw new PricingException(
                    "Pricing no está configurado. Defina PRICING_USUARIO y PRICING_CONTRASENA.",
                    StatusCodes.Status503ServiceUnavailable);
            }

            using var respuesta = await _http.PostAsJsonAsync(
                "api/public/homecenter/login",
                new LoginPricing(_opciones.Usuario, _opciones.Contrasena),
                Json,
                ct);
            var sesion = await LeerAsync<RespuestaLogin>(respuesta, ct);
            if (sesion is null || string.IsNullOrWhiteSpace(sesion.Token))
            {
                throw new PricingException("Homecenter no devolvió una sesión de pricing.");
            }

            var vence = sesion.ExpiresAt ?? DateTimeOffset.UtcNow.AddHours(1);
            return (sesion.Token, vence);
        }, cancellationToken);
    }

    private async Task<T?> EnviarJsonAsync<T>(string ruta, object cuerpo, CancellationToken cancellationToken)
    {
        for (var intento = 0; intento < 5; intento++)
        {
            var token = await TokenAsync(cancellationToken);
            using var solicitud = new HttpRequestMessage(HttpMethod.Post, ruta);
            solicitud.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            solicitud.Content = JsonContent.Create(cuerpo, options: Json);
            using var respuesta = await _http.SendAsync(solicitud, cancellationToken);
            if (respuesta.StatusCode == HttpStatusCode.Unauthorized)
            {
                _sesion.Invalidar();
                continue;
            }

            if (respuesta.StatusCode == HttpStatusCode.TooManyRequests)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(700 * (intento + 1)), cancellationToken);
                continue;
            }

            return await LeerAsync<T>(respuesta, cancellationToken);
        }

        throw new PricingException(
            "Homecenter limitó las consultas. Espere un momento y vuelva a cargar el Excel.",
            StatusCodes.Status429TooManyRequests);
    }

    private async Task<HttpResponseMessage> EnviarAsync(string ruta, string token, CancellationToken cancellationToken)
    {
        using var solicitud = new HttpRequestMessage(HttpMethod.Get, ruta);
        solicitud.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _http.SendAsync(solicitud, cancellationToken);
    }

    private static async Task<T?> LeerAsync<T>(HttpResponseMessage respuesta, CancellationToken cancellationToken)
    {
        if (respuesta.IsSuccessStatusCode)
        {
            return await respuesta.Content.ReadFromJsonAsync<T>(Json, cancellationToken);
        }

        var detalle = await respuesta.Content.ReadAsStringAsync(cancellationToken);
        var mensaje = respuesta.StatusCode == HttpStatusCode.Unauthorized
            ? "La sesión de pricing no fue aceptada."
            : "No se pudo consultar el pricing de Homecenter.";
        if (detalle.Contains("no encontrado", StringComparison.OrdinalIgnoreCase)
            || respuesta.StatusCode == HttpStatusCode.NotFound)
        {
            mensaje = "No se encontró el producto en pricing.";
        }

        throw new PricingException(mensaje, (int)respuesta.StatusCode >= 500
            ? StatusCodes.Status502BadGateway
            : StatusCodes.Status400BadRequest);
    }

    private static ProductoPricing Aplanar(ItemLote item)
    {
        var producto = item.Product ?? new ProductoPricing
        {
            Ean = item.Ean ?? "",
            Name = item.Name ?? "",
            Brand = item.Brand,
            ImageLink = item.ImageLink,
            Offers = item.Offers ?? []
        };
        if (string.IsNullOrWhiteSpace(producto.Sku))
        {
            producto.Sku = item.Sku?.Trim() ?? "";
        }

        return producto;
    }

    private sealed class RespuestaLote
    {
        public List<ItemLote> Products { get; set; } = [];

        public List<string> NotFound { get; set; } = [];
    }

    private sealed class ItemLote
    {
        public string Sku { get; set; } = "";

        public ProductoPricing? Product { get; set; }

        public string? Ean { get; set; }

        public string? Name { get; set; }

        public string? Brand { get; set; }

        public string? ImageLink { get; set; }

        public List<OfertaPricing>? Offers { get; set; }
    }

    private sealed record LoginPricing(string Usuario, string Contrasena);

    private sealed class RespuestaLogin
    {
        public string? Token { get; set; }

        public DateTimeOffset? ExpiresAt { get; set; }
    }
}
