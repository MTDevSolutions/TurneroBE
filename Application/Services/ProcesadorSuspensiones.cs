using Application.Interfaces;
using Microsoft.Extensions.Logging;
using Shared.Constantes;

namespace Application.Services;

/// <summary>
/// Suspende las cuentas activas con la gracia vencida. Es una suspensión automática: registrar el
/// cobro la levanta sola. Los datos no se tocan (bloqueo ≠ borrado).
/// </summary>
public class ProcesadorSuspensiones(
    ITenantRepository repository,
    ITenantEstadoService tenantEstadoService,
    IUnitOfWork uow,
    ILogger<ProcesadorSuspensiones> logger)
{
    /// <summary>Devuelve cuántas cuentas suspendió.</summary>
    public async Task<int> ProcesarAsync(DateTime ahora, CancellationToken cancellationToken = default)
    {
        var vencidas = await repository.ActivasConGraciaVencidaAsync(ahora, cancellationToken);
        if (vencidas.Count == 0) return 0;

        foreach (var tenant in vencidas)
        {
            tenant.Estado = CteEstadosTenant.Suspendido;
            tenant.MotivoSuspension = CtePlataforma.MotivoFaltaDePago;
            tenant.SuspendidoEn = ahora;
            tenant.SuspensionAutomatica = true;
        }

        await uow.GuardarAsync(cancellationToken);

        foreach (var tenant in vencidas)
        {
            tenantEstadoService.InvalidarCache(tenant.Id);
            logger.LogInformation("Cuenta {TenantId} suspendida por falta de pago (gracia hasta {FinGracia:yyyy-MM-dd}).",
                tenant.Id, tenant.FechaFinGracia);
        }

        return vencidas.Count;
    }
}
