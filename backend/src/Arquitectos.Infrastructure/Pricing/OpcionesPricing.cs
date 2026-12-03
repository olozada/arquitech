namespace Arquitectos.Infrastructure.Pricing;

public sealed class OpcionesPricing
{
    public const string Seccion = "Pricing";

    public string BaseUrl { get; set; } = "https://pricing.celuwebcloud.com";

    public string Usuario { get; set; } = "";

    public string Contrasena { get; set; } = "";
}

public sealed class SesionPricing
{
    private readonly SemaphoreSlim _puerta = new(1, 1);
    private string? _token;
    private DateTimeOffset _venceEn;

    public bool Vigente =>
        !string.IsNullOrEmpty(_token) && _venceEn > DateTimeOffset.UtcNow.AddSeconds(30);

    public async Task<string> ObtenerAsync(
        Func<CancellationToken, Task<(string Token, DateTimeOffset Vence)>> renovar,
        CancellationToken cancellationToken)
    {
        if (Vigente)
        {
            return _token!;
        }

        await _puerta.WaitAsync(cancellationToken);
        try
        {
            if (Vigente)
            {
                return _token!;
            }

            var (token, vence) = await renovar(cancellationToken);
            _token = token;
            _venceEn = vence;
            return token;
        }
        finally
        {
            _puerta.Release();
        }
    }

    public void Invalidar()
    {
        _token = null;
        _venceEn = DateTimeOffset.MinValue;
    }
}
