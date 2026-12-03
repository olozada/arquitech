using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Arquitectos.Infrastructure.Mpsi;

public sealed class TrabajadorImportacionMpsi : BackgroundService
{
    private readonly IServiceScopeFactory _ambitos;
    private readonly ILogger<TrabajadorImportacionMpsi> _registro;

    public TrabajadorImportacionMpsi(IServiceScopeFactory ambitos, ILogger<TrabajadorImportacionMpsi> registro)
    {
        _ambitos = ambitos;
        _registro = registro;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (!await EsSqlServerAsync(stoppingToken))
        {
            return;
        }

        await EjecutarPasoAsync(servicio => servicio.RecuperarAsync(stoppingToken), stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            var tomo = await EjecutarPasoAsync(servicio => servicio.EjecutarSiguienteAsync(stoppingToken), stoppingToken);
            if (tomo is not true)
            {
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    private async Task<bool> EsSqlServerAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var ambito = _ambitos.CreateAsyncScope();
            var contexto = ambito.ServiceProvider.GetRequiredService<ArquitectosDbContext>();
            return contexto.Database.ProviderName?.Contains("SqlServer", StringComparison.Ordinal) == true;
        }
        catch (Exception excepcion) when (!cancellationToken.IsCancellationRequested)
        {
            _registro.LogError(excepcion, "No se pudo revisar el proveedor de base de datos del trabajador MPSI.");
            return false;
        }
    }

    private async Task<bool?> EjecutarPasoAsync(Func<ImportacionMpsiServicio, Task> paso, CancellationToken cancellationToken)
    {
        try
        {
            await using var ambito = _ambitos.CreateAsyncScope();
            var servicio = ambito.ServiceProvider.GetRequiredService<ImportacionMpsiServicio>();
            await paso(servicio);
            return null;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception excepcion)
        {
            _registro.LogError(excepcion, "Falló un ciclo de importación MPSI.");
            return false;
        }
    }

    private async Task<bool> EjecutarPasoAsync(Func<ImportacionMpsiServicio, Task<bool>> paso, CancellationToken cancellationToken)
    {
        try
        {
            await using var ambito = _ambitos.CreateAsyncScope();
            var servicio = ambito.ServiceProvider.GetRequiredService<ImportacionMpsiServicio>();
            return await paso(servicio);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception excepcion)
        {
            _registro.LogError(excepcion, "Falló un ciclo de importación MPSI.");
            return false;
        }
    }
}
