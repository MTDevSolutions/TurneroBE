using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Application.Services;

/// <summary>Baja los feriados del año actual y del siguiente al arrancar y después una vez por día.</summary>
public class FeriadosWorker(
    IServiceScopeFactory scopeFactory,
    TimeProvider reloj,
    ILogger<FeriadosWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Intervalo = TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var anio = reloj.GetUtcNow().Year;
            foreach (var a in new[] { anio, anio + 1 })
            {
                try
                {
                    using var scope = scopeFactory.CreateScope();
                    await scope.ServiceProvider.GetRequiredService<SincronizadorFeriados>().SincronizarAsync(a, stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // Una pasada fallida (ej. DB caída) no debe tumbar el host.
                    logger.LogError(ex, "Error sincronizando los feriados de {Anio}.", a);
                }
            }
            await Task.Delay(Intervalo, stoppingToken);
        }
    }
}
