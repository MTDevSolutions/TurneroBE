using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Application.Services;

/// <summary>Worker de turnos fijos: una pasada por hora (la ventana es de semanas, alcanza de sobra).</summary>
public class SeriesTurnoWorker(
    IServiceScopeFactory scopeFactory,
    TimeProvider reloj,
    ILogger<SeriesTurnoWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Intervalo = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var procesador = scope.ServiceProvider.GetRequiredService<ProcesadorSeriesTurno>();
                await procesador.ProcesarAsync(reloj.GetUtcNow().UtcDateTime, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Una pasada fallida (ej. DB caída) no debe tumbar el host.
                logger.LogError(ex, "Error en la pasada de turnos fijos.");
            }

            await Task.Delay(Intervalo, stoppingToken);
        }
    }
}
