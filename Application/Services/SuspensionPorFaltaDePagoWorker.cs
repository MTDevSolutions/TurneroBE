using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Application.Services;

/// <summary>
/// Suspende las cuentas con la gracia vencida. Una pasada por hora: la gracia se mide en días, y así
/// un reinicio del server no corre el corte un día entero.
/// </summary>
public class SuspensionPorFaltaDePagoWorker(
    IServiceScopeFactory scopeFactory,
    TimeProvider reloj,
    ILogger<SuspensionPorFaltaDePagoWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Intervalo = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var procesador = scope.ServiceProvider.GetRequiredService<ProcesadorSuspensiones>();
                await procesador.ProcesarAsync(reloj.GetUtcNow().UtcDateTime, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Una pasada fallida (ej. DB caída) no debe tumbar el host.
                logger.LogError(ex, "Error en la pasada de suspensión por falta de pago.");
            }

            await Task.Delay(Intervalo, stoppingToken);
        }
    }
}
