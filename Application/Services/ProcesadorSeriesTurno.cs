using Application.Interfaces;
using Domain.Entities;
using Microsoft.Extensions.Logging;
using Shared.Constantes;

namespace Application.Services;

/// <summary>
/// Una pasada de turnos fijos: a las series sin fin les genera las repeticiones que entraron en la
/// ventana de <see cref="CteSeriesTurno.SemanasAnticipacion"/> semanas. Las fechas que se superponen
/// se saltean. Sin aviso al paciente: a cada turno le llega su recordatorio, que pide confirmar.
/// Separada del BackgroundService para poder probarla sin host.
/// </summary>
public class ProcesadorSeriesTurno(
    ISerieTurnoRepository series,
    GeneradorSerieTurno generador,
    RegistroHistorialTurno registro,
    IUnitOfWork uow,
    ILogger<ProcesadorSeriesTurno> logger)
{
    /// <summary>Devuelve cuántos turnos generó.</summary>
    public async Task<int> ProcesarAsync(DateTime ahora, CancellationToken cancellationToken)
    {
        var limite = ahora.AddDays(7 * CteSeriesTurno.SemanasAnticipacion);
        var lote = await series.ListarParaExtenderAsync(limite, CteSeriesTurno.MaxPorPasada, cancellationToken);

        var generados = 0;
        foreach (var serie in lote)
        {
            // Paciente dado de baja: su turno fijo termina (los turnos ya agendados quedan).
            if (!serie.Paciente.Activo)
            {
                serie.Activa = false;
                serie.ProximoInicio = null;
                await GuardarAsync(serie, 0, cancellationToken);
                continue;
            }

            var creados = await generador.GenerarAsync(serie, serie.TenantId, ahora, ahora, limite, [], cancellationToken);
            foreach (var t in creados)
                registro.Creado(t, CteHistorialTurno.OrigenSistema, "turno fijo: fecha agregada automáticamente");
            generados += await GuardarAsync(serie, creados.Count, cancellationToken);
        }
        return generados;
    }

    // Cada serie se guarda sola: si una choca (otro turno se agendó justo en ese hueco), se descarta su
    // pasada y la próxima la vuelve a intentar, sin frenar a las demás.
    private async Task<int> GuardarAsync(SerieTurno serie, int creados, CancellationToken cancellationToken)
    {
        try
        {
            return await uow.IntentarGuardarAsync(cancellationToken) ? creados : 0;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            uow.DescartarPendientes();
            logger.LogWarning(ex, "No se pudo extender el turno fijo {SerieId}.", serie.Id);
            return 0;
        }
    }
}
